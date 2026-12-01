using UnityEngine;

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
    [SerializeField] private SlidingRegister slidingRegister;
    [SerializeField] private SurveySeal surveySeal;
    [SerializeField] private Mesh inkMesh;
    [SerializeField] private Material inkMaterial;
    [SerializeField] private string chapterTitle = "First Court";
    [SerializeField, TextArea] private string routeHint;
    [SerializeField, Min(0.1f)] private float walkSpeed = 3.5f;
    [SerializeField, Min(0.01f)] private float mouseSensitivity = 0.10f;
    [SerializeField, Min(0.1f)] private float orthographicSize = 2.2f;
    [SerializeField, Min(0.05f)] private float viewTransitionSeconds = 0.32f;
    [SerializeField, Min(0.01f)] private float seamTolerance = 0.16f;

    private CameraRig rig;
    private PlayerMotor motor;
    private PaperFigure figure;
    private RoomFlow room;
    private CourtHud hud;
    private PostalStory story;
    private readonly CourtInput input = new CourtInput();

    private void Awake()
    {
        if (!view || !platformA || !platformB || !playerBody || !goal)
        {
            Debug.LogError("Missing camera, player body, goal or platform in " + gameObject.scene.name, this);
            enabled = false;
            return;
        }

        story = GetComponent<PostalStory>();
        motor = new PlayerMotor(transform, platformA, platformB, seams);
        rig = new CameraRig(view, transform, playerBody);
        figure = new PaperFigure(playerBody, leftHip, rightHip);
        var finishStroke = new CourtInk(inkMesh, inkMaterial).DrawCourt(seams, goal);
        if (slidingRegister) slidingRegister.Initialize();
        room = new RoomFlow(gameObject.scene, goal, goalPlatform ? goalPlatform : platformB, finishStroke, surveySeal);
        hud = new CourtHud(view, rig, motor, room, slidingRegister);
        ResetDemo();
        Debug.Log($"Projection Shift loaded {gameObject.scene.name} ({motor.PairCount} seam pairs).", this);
    }

    private void Start()
    {
        if (Application.platform != RuntimePlatform.WebGLPlayer) input.Capture();
    }
    private void OnDisable() => input.Release();

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) input.Release();
    }

    private void Update()
    {
        if (!input.Read()) return;
        if (input.ResetPressed)
        {
            ResetDemo();
            return;
        }

        if (input.AlignHeld)
        {
            if (motor.SelectEdge(motor.Foot.x, out InkEdge source, out InkEdge target))
                rig.Align(target.Midpoint - source.Midpoint);
        }
        else
        {
            rig.Look(input.Look * mouseSensitivity);
        }

        rig.Tick(input.ShiftPressed, Time.deltaTime, viewTransitionSeconds, orthographicSize);
        if (slidingRegister) motor.Carry(slidingRegister.Step(Time.deltaTime, rig.InPerspective, motor.CurrentPlatform));
        figure.SetVisibility(rig.Blend);

        Vector3 step = transform.rotation * input.Move * (walkSpeed * Time.deltaTime);
        float walked = motor.Walk(step, view, seamTolerance);
        if (rig.InOrtho) figure.Walk(walked);
        room.CheckGoal(rig.InPerspective, rig.InOrtho, motor.CurrentPlatform, motor.Foot);
        story?.Observe(rig.InOrtho, surveySeal && surveySeal.Collected, motor.CurrentPlatform);
        if (input.ContinuePressed) room.Advance();
    }

    private void ResetDemo()
    {
        if (slidingRegister) slidingRegister.Restart();
        motor.Reset();
        rig.Reset(orthographicSize);
        figure.Reset();
        room.Reset();
        story?.Restart();
        input.IgnoreNextLook();
    }

    private void OnGUI()
    {
        story?.Draw(room != null && room.CanAdvance);
        hud?.Draw(chapterTitle, routeHint, input.Captured, seamTolerance);
    }
}
