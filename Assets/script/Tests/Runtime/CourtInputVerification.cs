using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

// This route uses virtual input devices and the same Update loop as a human player.
public static class CourtInputVerification
{
    private static Keyboard keyboard;
    private static Mouse mouse;
    private static IEnumerator<KeyboardState> route;
    private static int lastFrame = -1;
    private static double deadline;
    private static ProjectionSeamDemo Player => UnityEngine.Object.FindFirstObjectByType<ProjectionSeamDemo>();
    private static Vector3 Foot => Player.transform.position;
    private static Camera View => Player.GetComponentInChildren<Camera>();
    private static string Chapter => SceneManager.GetActiveScene().name;

    private static Action<int> finish;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CheckStandaloneArguments()
    {
        if (Application.isEditor || !Application.isBatchMode ||
            Array.IndexOf(Environment.GetCommandLineArgs(), "-verifyCourts") < 0) return;
        Begin(Application.Quit);
    }

    public static void Begin(Action<int> onFinished)
    {
        Application.runInBackground = true;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        keyboard = InputSystem.AddDevice<Keyboard>();
        mouse = InputSystem.AddDevice<Mouse>();
        Time.captureDeltaTime = 1f / 30;
        lastFrame = -1;
        deadline = Time.realtimeSinceStartupAsDouble + 160;
        finish = onFinished;
        route = Play();
        InputSystem.onBeforeUpdate += Feed;
    }

    private static void ReportQuit()
    {
        Debug.Log("COURT PASS  released cursor and Q exited the standalone player");
    }

    private static void Feed()
    {
        if (InputState.currentUpdateType != InputUpdateType.Dynamic || lastFrame == Time.frameCount) return;
        lastFrame = Time.frameCount;
        try
        {
            if (Time.realtimeSinceStartupAsDouble > deadline) throw new TimeoutException("Playthrough timed out");
            if (route.MoveNext()) InputSystem.QueueStateEvent(keyboard, route.Current);
            else Finish(0);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            Finish(1);
        }
    }

    private static void Finish(int code)
    {
        InputSystem.onBeforeUpdate -= Feed;
        finish(code);
    }

    private static void Check(bool ok, string description)
    {
        if (!ok) throw new InvalidOperationException($"{description}: {Chapter} foot={Foot} ortho={View.orthographic} cursor={Cursor.lockState}");
        Debug.Log("COURT PASS  " + description);
    }

    private static void Snapshot(string name)
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-courtSnapshots") < 0) return;
        var camera = View;
        var original = camera.targetTexture;
        var previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(1280, 720, 24);
        var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            pixels.Apply();
            var directory = System.IO.Path.GetDirectoryName(Application.consoleLogPath);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(directory, name + ".png"), pixels.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = original;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.Destroy(pixels);
        }
    }

    private static KeyboardState Keys(params Key[] keys) => new KeyboardState(keys);
    private static IEnumerable<KeyboardState> Hold(int frames, params Key[] keys)
    {
        for (int i = 0; i < frames; i++) yield return Keys(keys);
        yield return Keys();
    }

    private static IEnumerable<KeyboardState> ShiftAndSettle(params Key[] keys)
    {
        bool toOrtho = !View.orthographic;
        yield return Keys(keys);
        for (int frame = 0; frame < 100; frame++)
        {
            yield return Keys();
            float projectionW = View.projectionMatrix.m33;
            if (toOrtho ? View.orthographic : projectionW == 0f) yield break;
        }
        throw new TimeoutException("Camera did not finish shifting");
    }

    // Steer along the two camera-relative ground axes towards an authored waypoint.
    private static IEnumerable<KeyboardState> Go(float x, float z)
    {
        for (int frame = 0; frame < 240; frame++)
        {
            Vector3 local = Player.transform.InverseTransformDirection(new Vector3(x - Foot.x, 0, z - Foot.z));
            var keys = new List<Key>(2);
            if (Mathf.Abs(local.x) > .09f) keys.Add(local.x > 0 ? Key.D : Key.A);
            if (Mathf.Abs(local.z) > .09f) keys.Add(local.z > 0 ? Key.W : Key.S);
            if (keys.Count == 0) { yield return Keys(); yield break; }
            yield return Keys(keys.ToArray());
        }
        throw new InvalidOperationException($"Waypoint ({x},{z}) unreachable in {Chapter} at {Foot}");
    }

    private static IEnumerable<KeyboardState> Continue()
    {
        foreach (var k in Hold(1, Key.E)) yield return k;
        foreach (var k in Hold(4)) yield return k;
    }

    private static IEnumerable<KeyboardState> VerifyPress()
    {
        Check(Chapter == "RegisterPress", "gallery continues to the register press");
        var register = UnityEngine.Object.FindFirstObjectByType<SlidingRegister>();
        Snapshot("RegisterPressOpening");
        foreach (var k in Go(0, 1.85f)) yield return k;
        for (int i = 0; i < 300 && Mathf.Abs(register.Offset) < 2f; i++) yield return Keys();
        foreach (var k in ShiftAndSettle(Key.LeftShift, Key.F)) yield return k;
        float held = register.Offset;
        foreach (var k in Hold(12, Key.F, Key.W)) yield return k;
        Check(!register.Docked && register.Offset == held && Foot.z < 2.01f, "an early exposure freezes the landing and refuses the seam");
        foreach (var k in ShiftAndSettle(Key.LeftShift)) yield return k;
        for (int i = 0; i < 300 && Mathf.Abs(register.Offset) > .32f; i++) yield return Keys();
        foreach (var k in ShiftAndSettle(Key.LeftShift, Key.F)) yield return k;
        foreach (var k in Hold(6, Key.W)) yield return k;
        Check(register.Docked && Foot.z > 8, "timed exposure enables the crossing");
        Snapshot("RegisterPressHeld");
        foreach (var k in ShiftAndSettle(Key.LeftShift)) yield return k;
        float offset = register.Offset, localX = Foot.x - offset;
        foreach (var k in Hold(15)) yield return k;
        Check(Mathf.Abs(register.Offset - offset) > .4f && Mathf.Abs(Foot.x - register.Offset - localX) < .02f,
            "unfreezing carries the rider with the landing");
        foreach (var k in ShiftAndSettle(Key.LeftShift)) yield return k;
        foreach (var k in Go(register.Offset, 10.7f)) yield return k;
        foreach (var k in ShiftAndSettle(Key.LeftShift)) yield return k;
        foreach (var k in Continue()) yield return k;
    }

    private static IEnumerable<KeyboardState> CrossArrow(float x, bool north)
    {
        foreach (var k in Go(x, north ? 1.8f : 8.22f)) yield return k;
        if (!View.orthographic)
            foreach (var k in ShiftAndSettle(Key.LeftShift)) yield return k;
        foreach (var k in Hold(1, Key.F)) yield return k;
        foreach (var k in Hold(7, north ? Key.W : Key.S)) yield return k;
    }

    private static IEnumerable<KeyboardState> VerifyCircuit()
    {
        Check(Chapter == "SealCircuit", "tower continues to the seal circuit");
        var seal = UnityEngine.Object.FindFirstObjectByType<SurveySeal>();
        Snapshot("SealCircuitOpening");
        foreach (var k in Continue()) yield return k;
        Check(Chapter == "SealCircuit" && !seal.Collected, "empty return ring cannot end the survey");
        for (int attempt = 0; attempt < 2; attempt++)
        {
            foreach (var k in CrossArrow(-5, true)) yield return k;
            foreach (var k in Hold(16, Key.S)) yield return k;
            Check(Foot.z >= 8f, "arrival stroke refuses backtracking");
            foreach (var k in CrossArrow(-3, false)) yield return k;
            foreach (var k in Go(4, -.55f)) yield return k;
            Check(!seal.Collected && Mathf.Abs(Foot.y - 3) < .01f, "flattened seal stays on the plinth");
            foreach (var k in ShiftAndSettle(Key.LeftShift)) yield return k;
            Check(seal.Collected, "perspective takes the impression");
            if (attempt == 0)
            {
                foreach (var k in Hold(1, Key.R)) yield return k;
                Check(!seal.Collected && Foot.x == -4 && !View.orthographic, "reset clears the seal and restores dispatch");
            }
        }
        foreach (var k in CrossArrow(5, true)) yield return k;
        Check(Foot.z > 8 && Foot.x > 1, "seal leaves by the drying racks");
        foreach (var k in CrossArrow(3, false)) yield return k;
        Check(Foot.x < -1 && Foot.z < 2, "last arrow leads back to dispatch");
        foreach (var k in Go(-4, -.55f)) yield return k;
        foreach (var k in ShiftAndSettle(Key.LeftShift)) yield return k;
        foreach (var k in Continue()) yield return k;
    }

    private static IEnumerable<KeyboardState> SetView(bool ortho)
    {
        if (View.orthographic != ortho)
            foreach (var k in ShiftAndSettle(Key.LeftShift)) yield return k;
    }

    private static IEnumerable<KeyboardState> FinishAt(float x, float z)
    {
        foreach (var k in Go(x, z)) yield return k;
        foreach (var k in SetView(false)) yield return k;
        foreach (var k in Continue()) yield return k;
    }

    private static IEnumerable<KeyboardState> VerifyArchive()
    {
        Check(Chapter == "ForkArchive", "seal circuit continues to the fork archive");
        Snapshot("ForkArchive");
        var seal = UnityEngine.Object.FindFirstObjectByType<SurveySeal>();
        foreach (var k in CrossArrow(4, true)) yield return k;
        foreach (var k in FinishAt(4, 10.65f)) yield return k;
        Check(Chapter == "ForkArchive" && Foot.z > 10 && !seal.Collected, "east arch waits for the west folio");
        foreach (var k in CrossArrow(4, false)) yield return k;
        foreach (var k in CrossArrow(-4, true)) yield return k;
        foreach (var k in Go(-4, 10.65f)) yield return k;
        foreach (var k in SetView(false)) yield return k;
        Check(seal.Collected, "archive seal collected in west stacks");
        foreach (var k in CrossArrow(-4, false)) yield return k;
        foreach (var k in CrossArrow(4, true)) yield return k;
        foreach (var k in FinishAt(4, 10.65f)) yield return k;
    }

    private static IEnumerable<KeyboardState> FreezeDock(SlidingRegister ferry, float stop)
    {
        foreach (var k in SetView(false)) yield return k;
        for (int i = 0; i < 300 && Mathf.Abs(ferry.Offset - stop) > .18f; i++) yield return Keys();
        foreach (var k in SetView(true)) yield return k;
        Check(ferry.AtStop(stop) && !ferry.AtStop(-stop), $"ferry exposes only its {stop} stop");
    }

    private static IEnumerable<KeyboardState> Ride(SlidingRegister ferry, int direction)
    {
        int source = -direction;
        foreach (var k in FreezeDock(ferry, source * 4)) yield return k;
        foreach (var k in CrossArrow(source * 5, true)) yield return k;
        Check(Foot.z > 8, "rider boarded at the departure dock");
        if (Chapter == "LastImpression" && direction < 0)
        {
            Check(GameObject.Find("Postmaster with suitcase").transform.parent.name == "Passenger berth", "postmaster boards the return ferry");
            Snapshot("ReturnPassenger");
        }
        float local = Foot.x - ferry.Offset;
        foreach (var k in FreezeDock(ferry, direction * 4)) yield return k;
        Check(Mathf.Abs(Foot.x - ferry.Offset - local) < .03f, "rider travelled to opposite dock");
        foreach (var k in CrossArrow(ferry.Offset + direction, false)) yield return k;
        Check(Foot.z < 2 && Mathf.Abs(Foot.x - direction * 5) < 1.2f, "rider leaves through the other gangway");
    }

    private static IEnumerable<KeyboardState> VerifyFerry(bool final)
    {
        Check(Chapter == (final ? "LastImpression" : "FerryExchange"), "entered " + (final ? "final return voyage" : "ferry exchange"));
        Snapshot(Chapter);
        var ferry = UnityEngine.Object.FindFirstObjectByType<SlidingRegister>();
        foreach (var k in Ride(ferry, 1)) yield return k;
        if (final)
        {
            var seal = UnityEngine.Object.FindFirstObjectByType<SurveySeal>();
            foreach (var k in Go(5, -.65f)) yield return k;
            Check(seal.Collected, "final east station gives the blind impression");
            var clerk = GameObject.Find("Postmaster with suitcase").transform;
            Check(clerk.parent.name == "Clerk at east bank", "postmaster waits at the ticket window");
            Snapshot("EastTicketWindow");
            foreach (var k in Ride(ferry, -1)) yield return k;
            Check(clerk.parent.name == "Passenger at west bank", "postmaster arrives on the west bank");
            foreach (var k in Go(-5, -.65f)) yield return k;
            Snapshot("PostalHomecoming");
            foreach (var k in SetView(false)) yield return k;
            foreach (var k in Go(-5, 1.15f)) yield return k;
            foreach (var k in Continue()) yield return k;
            Check(Chapter == "LastImpression", "leaving the final ring cancels replay");
            foreach (var k in FinishAt(-5, -.65f)) yield return k;
        }
        else
            foreach (var k in FinishAt(5, -.65f)) yield return k;
    }

    private static IEnumerable<KeyboardState> VerifyBlindRoom()
    {
        Check(Chapter == "BlindEmboss", "ferry leads to the embossing bed");
        var seal = UnityEngine.Object.FindFirstObjectByType<SurveySeal>();
        Snapshot("BlindEmboss");
        foreach (var k in CrossArrow(-2, true)) yield return k;
        foreach (var k in SetView(false)) yield return k;
        foreach (var k in Go(2.6f, 10.95f)) yield return k;
        Check(seal.BlindEmboss && !seal.Collected, "perspective cannot read the blind die");
        Check(!GameObject.Find("Revealed writing"), "letter stays blank in perspective");
        foreach (var k in SetView(true)) yield return k;
        Check(seal.Collected, "orthographic exposure reveals the impression underfoot");
        Check(GameObject.Find("Revealed writing"), "orthographic view exposes the letter on the easel");
        Snapshot("EmbossedLetter");
        foreach (var k in CrossArrow(3, false)) yield return k;
        foreach (var k in FinishAt(5, -.6f)) yield return k;
    }

    private static IEnumerable<KeyboardState> VerifyGate()
    {
        Check(Chapter == "Counterproof", "blind emboss leads to the shutter");
        var seal = UnityEngine.Object.FindFirstObjectByType<SurveySeal>();
        var gate = GameObject.Find("Locked shutter");
        foreach (var k in CrossArrow(0, true)) yield return k;
        foreach (var k in CrossArrow(4, false)) yield return k;
        Check(Foot.z >= 8 && gate.activeSelf && !seal.Collected, "east shutter blocks an attempted passage");
        Snapshot("Counterproof");
        foreach (var k in CrossArrow(-4, false)) yield return k;
        foreach (var k in Go(-6, -.55f)) yield return k;
        foreach (var k in SetView(false)) yield return k;
        Check(seal.Collected && !gate.activeSelf, "west counterseal opens the shutter");
        foreach (var k in CrossArrow(-6, true)) yield return k;
        foreach (var k in CrossArrow(4, false)) yield return k;
        Check(Foot.x > 4 && Foot.z < 2, "unlocked ink leads to the release dock");
        foreach (var k in FinishAt(6, -.55f)) yield return k;
    }

    private static IEnumerator<KeyboardState> Play()
    {
        foreach (var k in Hold(5)) yield return k;
        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
        yield return Keys();
        InputSystem.QueueStateEvent(mouse, new MouseState());
        yield return Keys();
        yield return Keys();
        float initialYaw = Player.transform.eulerAngles.y;
        InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(180, 0));
        yield return Keys();
        Check(Mathf.Abs(Mathf.DeltaAngle(initialYaw, Player.transform.eulerAngles.y)) > 5, "mouse rotates perspective");
        foreach (var k in ShiftAndSettle(Key.LeftShift)) yield return k;
        float orthoYaw = Player.transform.eulerAngles.y;
        InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(-110, 0));
        yield return Keys();
        Check(View.orthographic && Mathf.Abs(Mathf.DeltaAngle(orthoYaw, Player.transform.eulerAngles.y)) > 5, "mouse rotates orthographic view");
        foreach (var k in Hold(1, Key.R)) yield return k;
        Check(Chapter == "Demo" && !View.orthographic, "First Court starts in perspective");
        Vector3 start = Foot;
        Snapshot("FirstCourtPostbox");
        foreach (var k in Hold(1, Key.Escape)) yield return k;
        foreach (var k in Hold(8, Key.W)) yield return k;
        Check(Foot == start, "Esc suspends movement");
        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
        yield return Keys();
        InputSystem.QueueStateEvent(mouse, new MouseState());
        yield return Keys();
        foreach (var k in Hold(36, Key.W)) yield return k;
        Check(Mathf.Abs(Foot.z - 2f) < .01f, "perspective refuses crossing at near lip");
        Vector3 eye = View.transform.localPosition;
        yield return Keys(Key.LeftShift, Key.F, Key.W);
        float firstBlend = View.projectionMatrix.m33;
        yield return Keys(Key.W);
        float secondBlend = View.projectionMatrix.m33;
        Vector3 secondPose = View.transform.localPosition;
        Check(firstBlend > 0 && firstBlend < secondBlend && secondBlend < 1 &&
            secondPose != eye && Foot.z <= 2.001f, "camera and projection interpolate while the seam stays closed");
        yield return Keys(Key.RightShift, Key.W);
        Check(View.projectionMatrix.m33 > 0 && View.projectionMatrix.m33 < secondBlend &&
            Vector3.Distance(View.transform.localPosition, eye) < Vector3.Distance(secondPose, eye),
            "a second Shift reverses the unfinished blend");
        foreach (var k in Hold(3)) yield return k;
        Check(View.transform.localPosition == eye && View.projectionMatrix.m33 == 0, "reversal restores the native eye projection");
        foreach (var k in ShiftAndSettle(Key.LeftShift, Key.F)) yield return k;
        foreach (var k in Hold(5, Key.W)) yield return k;
        Check(Foot.z > 8, "first seam opens");
        Vector3 farLanding = Foot;
        foreach (var k in ShiftAndSettle(Key.RightShift)) yield return k;
        Check(!View.orthographic && Foot == farLanding, "perspective preserves far landing");
        foreach (var k in ShiftAndSettle(Key.RightShift)) yield return k;
        foreach (var k in Hold(9, Key.S)) yield return k;
        Check(Foot.z <= 2, "return to A");
        Time.captureDeltaTime = .2f;
        foreach (var k in Hold(2, Key.W, Key.D)) yield return k;
        Check(Foot.z >= 8 && Foot.z < 10 && Mathf.Approximately(Foot.y, -1.5f), "long diagonal step stays on far platform");
        Time.captureDeltaTime = 1f / 30;
        foreach (var k in Hold(12, Key.W)) yield return k;
        foreach (var k in Go(-2, 9.5f)) yield return k;
        foreach (var k in Hold(1, Key.E)) yield return k;
        Check(Chapter == "Demo", "orthographic ring cannot advance");
        yield return Keys(Key.RightShift);
        float departing = View.projectionMatrix.m33;
        yield return Keys(Key.E);
        Check(Chapter == "Demo" && View.projectionMatrix.m33 > 0 && View.projectionMatrix.m33 < departing && departing < 1,
            "return projection interpolates on the goal ring before completion");
        yield return Keys(Key.RightShift);
        foreach (var k in Hold(12)) yield return k;
        Check(View.orthographic, "unfinished return on the ring can be reversed");
        foreach (var k in ShiftAndSettle(Key.RightShift)) yield return k;
        Vector3 ending = Foot;
        foreach (var k in Hold(12)) yield return k;
        Check(Chapter == "Demo", "waiting on an eligible ring does not advance");
        foreach (var k in Hold(1, Key.Enter)) yield return k;
        Check(Chapter == "Demo", "main Enter leaves an eligible ring in this court");
        foreach (var k in Hold(1, Key.NumpadEnter)) yield return k;
        Check(Chapter == "Demo", "keypad Enter leaves an eligible ring in this court");
        float ringYaw = Player.transform.eulerAngles.y;
        InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(100, 0));
        yield return Keys();
        Check(Mathf.Abs(Mathf.DeltaAngle(ringYaw, Player.transform.eulerAngles.y)) > 3, "mouse look remains active on the ring");
        foreach (var k in Go(-2, 11.4f)) yield return k;
        foreach (var k in Continue()) yield return k;
        Check(Chapter == "Demo" && Vector3.Distance(Foot, ending) > 1.5f, "walking off cancels E");
        foreach (var k in Go(-2, 9.5f)) yield return k;
        foreach (var k in Hold(1, Key.R)) yield return k;
        Check(Foot == start && !View.orthographic, "R from the exit ring restores spawn and view");
        foreach (var k in Hold(31, Key.F, Key.W, Key.LeftShift)) yield return k;
        foreach (var k in Go(-2, 9.5f)) yield return k;
        foreach (var k in ShiftAndSettle(Key.LeftShift)) yield return k;
        foreach (var k in Hold(1, Key.E)) yield return k;
        foreach (var k in Hold(4)) yield return k;
        Check(Chapter == "BrokenGallery", "E loads Broken Gallery");
        Snapshot("BrokenGalleryPerspective");
        foreach (float x in new[] { 1.22f, 1.78f, 3.22f, 3.78f })
        {
            foreach (var k in Hold(1, Key.R)) yield return k;
            foreach (var k in Go(2.5f, 1.2f)) yield return k;
            foreach (var k in ShiftAndSettle(Key.F, Key.LeftShift)) yield return k;
            foreach (var k in Go(x, 1.82f)) yield return k;
            foreach (var k in Hold(5, Key.W)) yield return k;
            Check((Foot.z >= 8) == (x > 1.5f && x < 3.5f), $"short edge threshold at X={x}");
        }
        foreach (var k in Hold(1, Key.R)) yield return k;
        float yaw = Player.transform.eulerAngles.y;
        foreach (var k in ShiftAndSettle(Key.LeftShift, Key.F)) yield return k;
        foreach (var k in Hold(30, Key.W)) yield return k;
        Check(Mathf.Abs(Foot.y - 2) < .01f && Mathf.Abs(Mathf.DeltaAngle(yaw, Player.transform.eulerAngles.y)) < .1f, "white edge rejects F and crossing");
        foreach (var k in Go(2.5f, 1.85f)) yield return k;
        foreach (var k in Hold(1, Key.F)) yield return k;
        Snapshot("BrokenGalleryOrtho");
        foreach (var k in Hold(6, Key.F, Key.W)) yield return k;
        Check(Foot.z > 8, "short ink segment reaches B");
        foreach (var k in Go(3, 11)) yield return k;
        foreach (var k in ShiftAndSettle(Key.LeftShift)) yield return k;
        foreach (var k in Hold(1, Key.E)) yield return k;
        foreach (var k in Hold(4)) yield return k;
        foreach (var k in VerifyPress()) yield return k;
        Check(Chapter == "BellTower", "register press continues to Bell Tower");
        Snapshot("BellTowerPerspective");
        foreach (var k in Hold(1, Key.R)) yield return k;
        Check(Vector3.Distance(Foot, new Vector3(-7,2,0)) < .01f && !View.orthographic, "R restores this chapter");
        foreach (var k in ShiftAndSettle(Key.F, Key.LeftShift)) yield return k;
        foreach (var k in Go(-7,1.85f)) yield return k;
        foreach (var k in Hold(4, Key.W)) yield return k;
        Check(Foot.z > 8, "left arch reaches gallery");
        foreach (var k in Hold(7, Key.S)) yield return k;
        Check(Mathf.Approximately(Foot.y, 2), "gallery left door returns to A");
        foreach (var k in Hold(9, Key.W)) yield return k;
        foreach (var k in Go(4,8.22f)) yield return k;
        foreach (var k in Hold(5, Key.S)) yield return k;
        Check(Mathf.Approximately(Foot.y, 0), "old angle refuses right door");
        foreach (var k in Hold(5, Key.F, Key.S)) yield return k;
        Check(Mathf.Approximately(Foot.y, 4), "backwards crossing lands on C");
        Snapshot("HarbourClock");
        foreach (var k in Go(7,0)) yield return k;
        foreach (var k in ShiftAndSettle(Key.LeftShift)) yield return k;
        foreach (var k in Hold(1, Key.E)) yield return k;
        foreach (var k in Hold(4)) yield return k;
        foreach (var k in VerifyCircuit()) yield return k;
        foreach (var k in VerifyArchive()) yield return k;
        foreach (var k in VerifyFerry(false)) yield return k;
        foreach (var k in VerifyBlindRoom()) yield return k;
        foreach (var k in VerifyGate()) yield return k;
        foreach (var k in VerifyFerry(true)) yield return k;
        Check(Chapter == "Demo" && !View.orthographic, "ending replays chapter one");
        if (!Application.isEditor)
        {
            foreach (var k in Hold(1, Key.Escape)) yield return k;
            Application.quitting += ReportQuit;
            yield return Keys(Key.Q);
            foreach (var k in Hold(30)) yield return k;
            Application.quitting -= ReportQuit;
            throw new InvalidOperationException("Q did not exit the player");
        }
    }
}
