using UnityEngine;

internal sealed class CameraRig
{
    private const float OrbitDistance = 12f;
    private readonly Camera view;
    private readonly Transform root;
    private readonly Transform orbitTarget;
    private readonly Vector3 eyePosition;
    private readonly float spawnYaw;
    private readonly float spawnPitch;
    private float yaw;
    private float pitch;
    private float viewProgress;
    public bool TargetOrtho { get; private set; }
    public bool InPerspective => viewProgress == 0f;
    public bool InOrtho => viewProgress == 1f;
    public bool BetweenViews => !InPerspective && !InOrtho;
    public float Blend => Mathf.SmoothStep(0f, 1f, viewProgress);

    public CameraRig(Camera view, Transform root, Transform orbitTarget)
    {
        this.view = view;
        this.root = root;
        this.orbitTarget = orbitTarget;
        eyePosition = view.transform.localPosition;
        spawnYaw = root.eulerAngles.y;
        spawnPitch = Mathf.DeltaAngle(0f, view.transform.localEulerAngles.x);
    }

    public void Reset(float orthographicSize)
    {
        yaw = spawnYaw;
        pitch = spawnPitch;
        TargetOrtho = false;
        viewProgress = 0f;
        ApplyPose(orthographicSize);
    }

    public void Look(Vector2 delta)
    {
        yaw = Mathf.Repeat(yaw + delta.x, 360f);
        pitch = Mathf.Clamp(pitch - delta.y, -75f, 75f);
    }

    public void Align(Vector3 direction)
    {
        Vector3 angles = Quaternion.LookRotation(direction.z > 0f ? direction : -direction).eulerAngles;
        yaw = angles.y;
        pitch = Mathf.DeltaAngle(0f, angles.x);
    }

    public void Tick(bool toggle, float dt, float duration, float orthographicSize)
    {
        if (toggle) TargetOrtho = !TargetOrtho;
        float increment = Mathf.Min(dt / duration, 1f / 3f);
        viewProgress = Mathf.MoveTowards(viewProgress, TargetOrtho ? 1f : 0f, increment);
        ApplyPose(orthographicSize);
    }

    private void ApplyPose(float orthographicSize)
    {
        float blend = Blend;
        float orbitPitch = Mathf.Clamp(pitch, 8f, 75f);
        if (viewProgress == 1f) pitch = orbitPitch;
        root.rotation = Quaternion.Euler(0f, yaw, 0f);
        Quaternion tilt = Quaternion.Euler(Mathf.Lerp(pitch, orbitPitch, blend), 0f, 0f);
        Vector3 orbit = orbitTarget.localPosition - Quaternion.Euler(orbitPitch, 0f, 0f) * Vector3.forward * OrbitDistance;
        Vector3 cameraPosition = Vector3.Lerp(eyePosition, orbit, blend);
        view.transform.SetLocalPositionAndRotation(cameraPosition, tilt);
        view.orthographic = viewProgress == 1f;
        view.orthographicSize = orthographicSize;
        if (BetweenViews)
        {
            BlendProjection(orthographicSize, blend, Vector3.Dot(eyePosition - cameraPosition, tilt * Vector3.forward));
        }
        else
        {
            view.ResetProjectionMatrix();
        }
    }

    private void BlendProjection(float orthographicSize, float blend, float pullback)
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
}
