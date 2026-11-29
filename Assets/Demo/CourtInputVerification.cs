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
        if (!Application.isEditor || Array.IndexOf(Environment.GetCommandLineArgs(), "-courtSnapshots") < 0) return;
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
            System.IO.File.WriteAllBytes("Logs/" + name + ".png", pixels.EncodeToPNG());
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
        foreach (var k in Hold(1, Key.Enter)) yield return k;
        Check(Chapter == "Demo", "orthographic ring cannot advance");
        yield return Keys(Key.RightShift);
        float departing = View.projectionMatrix.m33;
        yield return Keys(Key.Enter);
        Check(Chapter == "Demo" && View.projectionMatrix.m33 > 0 && View.projectionMatrix.m33 < departing && departing < 1,
            "return projection interpolates on the goal ring before completion");
        yield return Keys(Key.RightShift);
        foreach (var k in Hold(12)) yield return k;
        Check(View.orthographic, "unfinished return on the ring can be reversed");
        foreach (var k in ShiftAndSettle(Key.RightShift)) yield return k;
        Vector3 ending = Foot;
        foreach (var k in Hold(8, Key.W)) yield return k;
        Check(Foot == ending, "completion freezes movement");
        foreach (var k in Hold(1, Key.R)) yield return k;
        Check(Foot == start && !View.orthographic, "R from completion restores spawn and view");
        foreach (var k in Hold(31, Key.F, Key.W, Key.LeftShift)) yield return k;
        foreach (var k in Go(-2, 9.5f)) yield return k;
        foreach (var k in ShiftAndSettle(Key.LeftShift)) yield return k;
        foreach (var k in Hold(1, Key.Enter)) yield return k;
        foreach (var k in Hold(4)) yield return k;
        Check(Chapter == "BrokenGallery", "Enter loads Broken Gallery");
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
        foreach (var k in Hold(1, Key.Enter)) yield return k;
        foreach (var k in Hold(4)) yield return k;
        Check(Chapter == "BellTower", "Enter loads Bell Tower");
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
        foreach (var k in Go(7,0)) yield return k;
        foreach (var k in ShiftAndSettle(Key.LeftShift)) yield return k;
        foreach (var k in Hold(1, Key.Enter)) yield return k;
        foreach (var k in Hold(4)) yield return k;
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
