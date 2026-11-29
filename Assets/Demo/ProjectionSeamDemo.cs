using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class ProjectionSeamDemo : MonoBehaviour
{
    [SerializeField] private Camera view;
    [SerializeField] private BoxCollider platformA;
    [SerializeField] private BoxCollider platformB;
    [SerializeField] private Transform goal;
    [SerializeField] private Transform playerBody;
    [SerializeField] private Transform leftHip;
    [SerializeField] private Transform rightHip;
    [SerializeField] private BoxCollider goalPlatform;
    [SerializeField] private SeamPair[] seams;
    [SerializeField] private Mesh inkMesh;
    [SerializeField] private Material inkMaterial;
    [SerializeField] private string chapterTitle = "First Court";
    [SerializeField, Min(0.1f)] private float walkSpeed = 3.5f;
    [SerializeField, Min(0.01f)] private float mouseSensitivity = 0.10f;
    [SerializeField, Min(0.1f)] private float orthographicSize = 2.2f;
    [SerializeField, Min(0.05f)] private float viewTransitionSeconds = 0.32f;
    [SerializeField, Min(0.01f)] private float seamTolerance = 0.16f;

    private const float EdgeInset = 0.18f;
    private const float OrbitDistance = 12f;
    private const float StepLength = 1.75f; // Two alternating steps per second at the default walk speed.

    private BoxCollider currentPlatform;
    private Vector3 spawn;
    private Vector3 eyePosition;
    private float stridePhase;
    private float spawnYaw;
    private float spawnPitch;
    private float yaw;
    private float pitch;
    private bool targetOrtho;
    private float viewProgress; // 0 = eye, 1 = overhead orbit.
    private bool BetweenViews => viewProgress > 0f && viewProgress < 1f;
    private Renderer[] figureRenderers;
    private MaterialPropertyBlock figureProperties;
    private float figureVisibility;
    private static readonly int Visibility = Shader.PropertyToID("_FigureVisibility");
    private bool complete;
    private bool ignoreNextLookDelta;
    private bool mouseCaptured;
    private bool MouseCaptured => mouseCaptured && (Application.isBatchMode || Cursor.lockState == CursorLockMode.Locked);
    private GameObject finishStroke;
    private GUIStyle titleStyle;
    private GUIStyle labelStyle;

    private void Awake()
    {
        if (!view || !platformA || !platformB || !playerBody || !goal)
        {
            Debug.LogError("Missing camera, player body, goal or platform in " + gameObject.scene.name, this);
            enabled = false;
            return;
        }
        if (!goalPlatform) goalPlatform = platformB;
        if (seams == null || seams.Length == 0)
            seams = new[] { new SeamPair { first = FullEdge(platformA, true), second = FullEdge(platformB, false) } };
        else
            foreach (SeamPair pair in seams)
            {
                DrawEdge(pair.first);
                DrawEdge(pair.second);
            }
        spawn = transform.position;
        spawn.y = platformA.bounds.max.y;
        eyePosition = view.transform.localPosition;
        figureRenderers = playerBody.GetComponentsInChildren<Renderer>(true);
        figureProperties = new MaterialPropertyBlock();
        spawnYaw = transform.eulerAngles.y;
        spawnPitch = Mathf.DeltaAngle(0f, view.transform.localEulerAngles.x);
        if (inkMesh && inkMaterial)
            finishStroke = Stroke(goal, goal.position + Vector3.up * .045f, goal.lossyScale.x * .85f, .055f);
        ResetDemo();
        Debug.Log($"Projection Shift loaded {gameObject.scene.name} ({seams.Length} seam pairs).", this);
    }

    private static InkEdge FullEdge(BoxCollider platform, bool north)
    {
        Bounds b = platform.bounds;
        return new InkEdge { platform = platform, north = north, span = new Vector2(b.min.x + EdgeInset, b.max.x - EdgeInset) };
    }

    private void DrawEdge(InkEdge edge)
    {
        Vector3 middle = edge.Midpoint;
        float inward = edge.north ? -1f : 1f;
        Stroke(edge.platform.transform, middle + new Vector3(0f, 0.009f, inward * 0.045f), edge.span.y - edge.span.x, 0.09f);
        Stroke(edge.platform.transform, edge.Point(edge.span.x) + new Vector3(0f, 0.01f, inward * 0.16f), 0.045f, 0.32f);
        Stroke(edge.platform.transform, edge.Point(edge.span.y) + new Vector3(0f, 0.01f, inward * 0.16f), 0.045f, 0.32f);
    }

    private GameObject Stroke(Transform parent, Vector3 position, float width, float depth)
    {
        var line = new GameObject("Ink stroke", typeof(MeshFilter), typeof(MeshRenderer));
        line.transform.SetPositionAndRotation(position, Quaternion.identity);
        line.transform.localScale = new Vector3(width, 0.012f, depth);
        line.transform.SetParent(parent, true);
        line.GetComponent<MeshFilter>().sharedMesh = inkMesh;
        line.GetComponent<MeshRenderer>().sharedMaterial = inkMaterial;
        return line;
    }

    private void Start()
    {
        CaptureMouse();
    }

    private void OnDisable()
    {
        ReleaseMouse();
    }

    private void ReleaseMouse()
    {
        mouseCaptured = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) ReleaseMouse();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            ReleaseMouse();
            return;
        }

        Mouse mouse = Mouse.current;
        if (!MouseCaptured)
        {
            if (keyboard.qKey.wasPressedThisFrame)
                Application.Quit();
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                CaptureMouse();
            return;
        }

        if (keyboard.rKey.wasPressedThisFrame)
        {
            ResetDemo();
            return;
        }

        if (complete)
        {
            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
                AdvanceChapter();
            return;
        }
        if (keyboard.fKey.isPressed)
            Align();
        else if (mouse != null && !ignoreNextLookDelta)
        {
            Vector2 delta = mouse.delta.ReadValue() * mouseSensitivity;
            yaw = Mathf.Repeat(yaw + delta.x, 360f);
            pitch = Mathf.Clamp(pitch - delta.y, -75f, 75f);
        }
        ignoreNextLookDelta = false;

        if (keyboard.leftShiftKey.wasPressedThisFrame || keyboard.rightShiftKey.wasPressedThisFrame)
            targetOrtho = !targetOrtho;
        // Retain intermediate frames even when a hitch outlasts the transition.
        float increment = Mathf.Min(Time.deltaTime / viewTransitionSeconds, 1f / 3f);
        viewProgress = Mathf.MoveTowards(viewProgress, targetOrtho ? 1f : 0f, increment);
        UpdateView();

        Vector2 axes = new Vector2(
            (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f),
            (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f));
        Vector3 localStep = new Vector3(axes.x, 0f, axes.y).normalized * (walkSpeed * Time.deltaTime);
        Walk(transform.rotation * localStep);
        complete = viewProgress == 0f && StandingOnGoal();
        if (complete && finishStroke) finishStroke.SetActive(true);
    }

    private bool LastChapter => gameObject.scene.buildIndex == SceneManager.sceneCountInBuildSettings - 1;

    private void AdvanceChapter()
    {
        SceneManager.LoadScene(LastChapter ? 0 : gameObject.scene.buildIndex + 1);
    }

    private void Align()
    {
        if (!SelectEdge(transform.position.x, out InkEdge source, out InkEdge target)) return;
        Vector3 direction = target.Midpoint - source.Midpoint;
        Vector3 angles = Quaternion.LookRotation(direction.z > 0f ? direction : -direction).eulerAngles;
        yaw = angles.y;
        pitch = Mathf.DeltaAngle(0f, angles.x);
    }

    private void ResetDemo()
    {
        currentPlatform = platformA;
        stridePhase = 0f;
        if (leftHip) leftHip.localRotation = Quaternion.identity;
        if (rightHip) rightHip.localRotation = Quaternion.identity;
        complete = false;
        if (finishStroke) finishStroke.SetActive(false);
        transform.position = spawn;
        yaw = spawnYaw;
        pitch = spawnPitch;
        ignoreNextLookDelta = true;
        viewProgress = 0f;
        targetOrtho = false;
        UpdateView();
    }

    private void UpdateView()
    {
        float blend = Mathf.SmoothStep(0f, 1f, viewProgress);
        float orbitPitch = Mathf.Clamp(pitch, 8f, 75f);
        if (viewProgress == 1f) pitch = orbitPitch;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        Quaternion tilt = Quaternion.Euler(Mathf.Lerp(pitch, orbitPitch, blend), 0f, 0f);
        Vector3 orbit = playerBody.localPosition - Quaternion.Euler(orbitPitch, 0f, 0f) * Vector3.forward * OrbitDistance;
        Vector3 cameraPosition = Vector3.Lerp(eyePosition, orbit, blend);
        view.transform.SetLocalPositionAndRotation(cameraPosition, tilt);
        view.orthographic = viewProgress == 1f;
        view.orthographicSize = orthographicSize;
        if (BetweenViews)
        {
            BlendProjection(blend, Vector3.Dot(eyePosition - cameraPosition, tilt * Vector3.forward));
        }
        else
        {
            view.ResetProjectionMatrix();
        }

        bool showFigure = blend > 0f;
        if (playerBody.gameObject.activeSelf != showFigure)
            playerBody.gameObject.SetActive(showFigure);
        if (showFigure && (BetweenViews || figureVisibility < 1f))
        {
            figureVisibility = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .55f, blend));
            foreach (Renderer part in figureRenderers)
            {
                part.GetPropertyBlock(figureProperties);
                figureProperties.SetFloat(Visibility, figureVisibility);
                part.SetPropertyBlock(figureProperties);
            }
        }
    }

    private void BlendProjection(float blend, float pullback)
    {
        // Normalize the perspective frustum at a reference plane in front of the
        // player. Its screen size stays stable as the camera dollies backwards.
        float focus = orthographicSize / Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * .5f) + Mathf.Max(0f, pullback);
        float fov = 2f * Mathf.Atan(orthographicSize / focus) * Mathf.Rad2Deg;
        float halfWidth = orthographicSize * view.aspect;
        var perspective = Matrix4x4.Perspective(fov, view.aspect, view.nearClipPlane, view.farClipPlane);
        var ortho = Matrix4x4.Ortho(-halfWidth, halfWidth, -orthographicSize, orthographicSize, view.nearClipPlane, view.farClipPlane);
        var projection = new Matrix4x4();
        for (int row = 0; row < 4; row++)
            projection.SetRow(row, Vector4.Lerp(perspective.GetRow(row) / focus, ortho.GetRow(row), blend));
        view.projectionMatrix = projection;
    }

    private void Walk(Vector3 step)
    {
        Vector3 foot = transform.position;
        Vector3 next = foot + step;
        Bounds bounds = currentPlatform.bounds;
        bool north = step.z > 0f;
        float edgeZ = north ? bounds.max.z : bounds.min.z;
        if (step.z != 0f && (north ? next.z >= edgeZ : next.z <= edgeZ))
        {
            float fraction = Mathf.Clamp01((edgeZ - foot.z) / step.z);
            float crossingX = foot.x + fraction * step.x;
            if (SelectEdge(crossingX, out InkEdge source, out InkEdge target) && source.north == north
                && TryGetEntry(crossingX, source, target, out Vector3 entry))
            {
                next = entry + (1f - fraction) * step;
                currentPlatform = target.platform;
            }
        }

        Bounds support = currentPlatform.bounds;
        next.x = Mathf.Clamp(next.x, support.min.x + EdgeInset, support.max.x - EdgeInset);
        bool southExit = false, northExit = false;
        foreach (SeamPair pair in seams)
            if (pair.From(currentPlatform, out InkEdge edge, out _))
            {
                if (edge.north) northExit = true;
                else southExit = true;
            }
        next.z = Mathf.Clamp(next.z, support.min.z + (southExit ? 0f : EdgeInset),
            support.max.z - (northExit ? 0f : EdgeInset));
        next.y = support.max.y;
        transform.position = next;

        if (view.orthographic && leftHip && rightHip)
        {
            Vector2 displacement = new Vector2(next.x - foot.x, next.z - foot.z);
            // Limit the visual stride to the distance walked even on a seam handoff.
            float walked = Mathf.Min(displacement.magnitude, step.magnitude);
            stridePhase = walked > 0.00001f ? Mathf.Repeat(stridePhase + walked * Mathf.PI / StepLength, 2f * Mathf.PI) : 0f;
            float swing = 26f * Mathf.Sin(stridePhase);
            leftHip.localRotation = Quaternion.Euler(swing, 0f, 0f);
            rightHip.localRotation = Quaternion.Euler(-swing, 0f, 0f);
        }
    }

    private bool SelectEdge(float x, out InkEdge source, out InkEdge target)
    {
        foreach (SeamPair pair in seams)
            if (pair.From(currentPlatform, out source, out target) && source.Contains(x))
                return true;
        source = target = default;
        return false;
    }

    private bool TryGetEntry(float crossingX, InkEdge exit, InkEdge arrival, out Vector3 entry)
    {
        entry = default;
        if (!view.orthographic)
            return false;

        Vector3 source = exit.Point(crossingX);
        Vector3 left = arrival.Point(arrival.span.x);
        Vector3 right = arrival.Point(arrival.span.y);

        // Match the point under the player's feet to the nearest point on the
        // projected receiving edge. A change in yaw can shift that point along the edge.
        Vector3 sight = view.transform.forward;
        Vector3 projectedEdge = Vector3.ProjectOnPlane(right - left, sight);
        if (projectedEdge.sqrMagnitude < 0.0001f)
            return false;

        float t = Vector3.Dot(source - left, projectedEdge) / projectedEdge.sqrMagnitude;
        entry = Vector3.Lerp(left, right, t);
        Vector3 separation = Vector3.ProjectOnPlane(entry - source, sight);
        return separation.sqrMagnitude <= seamTolerance * seamTolerance
            && InView(view.WorldToViewportPoint(source)) && InView(view.WorldToViewportPoint(entry));
    }

    private bool InView(Vector3 point)
    {
        return point.z >= view.nearClipPlane && point.z <= view.farClipPlane
            && point.x >= 0f && point.x <= 1f && point.y >= 0f && point.y <= 1f;
    }

    private bool StandingOnGoal()
    {
        Vector3 offset = transform.position - goal.position;
        return currentPlatform == goalPlatform && Mathf.Abs(offset.x) <= Mathf.Abs(goal.lossyScale.x) * 0.5f
            && Mathf.Abs(offset.z) <= Mathf.Abs(goal.lossyScale.z) * 0.5f;
    }

    private void CaptureMouse()
    {
        mouseCaptured = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        ignoreNextLookDelta = true;
    }

    private void OnGUI()
    {
        Color ink = new Color(0.10f, 0.10f, 0.10f);
        titleStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, normal = { textColor = ink } };
        labelStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true, normal = { textColor = ink } };

        bool marked = SelectEdge(transform.position.x, out InkEdge edge, out InkEdge arrival);
        bool ready = marked && TryGetEntry(transform.position.x, edge, arrival, out _);
        string mode = BetweenViews ? "SHIFTING" : view.orthographic ? "ORTHO" : "PERSPECTIVE";
        string objective;
        if (complete)
            objective = LastChapter ? "Survey complete. Enter to replay all three courts." : "Court complete. Enter to continue.";
        else if (BetweenViews) objective = targetOrtho ? "Flattening the court..." : "Restoring perspective...";
        else if (StandingOnGoal()) objective = "Press Shift to restore perspective and finish.";
        else if (currentPlatform == goalPlatform) objective = "Walk onto the target ring.";
        else if (!marked) objective = currentPlatform == platformB ? "Follow the gallery to the ink line beneath the twin arch." : "Find an inked edge. Look to your right.";
        else if (!view.orthographic) objective = "Reach the ring. Press Shift to flatten the court.";
        else if (!ready) objective = "Seam closed. Hold F or turn to line up the ink.";
        else if (!edge.north && arrival.platform == platformA && seams.Length > 1)
            objective = "This arch returns to the start. Find the twin arch on your right.";
        else objective = edge.north ? "Seam open. Cross the ink line (W)." : "Seam open. Back across the ink line (S).";

        const int padding = 16;
        float width = Mathf.Min(525f, Screen.width - padding * 2f);
        if (width <= 0f)
            return;

        float textWidth = Mathf.Max(1f, width - 24f);
        string controls = !MouseCaptured ? "Click to resume   ·   Q Quit"
            : complete ? "Enter Continue   ·   R Restart court   ·   Esc Release mouse"
            : "WASD Move   ·   Mouse Look   ·   Shift View   ·   F Align   ·   R Reset   ·   Esc Mouse";
        float hintHeight = labelStyle.CalcHeight(new GUIContent(objective), textWidth);
        float keysHeight = labelStyle.CalcHeight(new GUIContent(controls), textWidth);
        Color previousColor = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, 0.94f);
        GUI.DrawTexture(new Rect(padding, padding, width, 37f + hintHeight), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(padding, Screen.height - padding - keysHeight - 8f, width, keysHeight + 8f), Texture2D.whiteTexture);
        GUI.color = ink;
        GUI.DrawTexture(new Rect(padding, padding, 3f, 37f + hintHeight), Texture2D.whiteTexture);
        GUI.color = previousColor;
        GUI.Label(new Rect(28f, 21f, textWidth, 23f), $"{chapterTitle}  /  {currentPlatform.name}  /  {mode}", titleStyle);
        GUI.Label(new Rect(28f, 44f, textWidth, hintHeight), objective, labelStyle);
        GUI.Label(new Rect(28f, Screen.height - padding - keysHeight - 4f, textWidth, keysHeight), controls, labelStyle);

        if (!MouseCaptured)
        {
            GUI.Label(new Rect(padding, 55f + hintHeight, width, 30f), "Click the view to capture the mouse.", labelStyle);
            return;
        }

        if (viewProgress != 0f)
            return;

        float x = Screen.width * 0.5f;
        float y = Screen.height * 0.5f;
        GUI.color = ink;
        GUI.DrawTexture(new Rect(x - 4f, y, 9f, 1f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(x, y - 4f, 1f, 9f), Texture2D.whiteTexture);
        GUI.color = previousColor;
    }
}
