using UnityEngine;

// The moving landing and its ink share this parent. Shift holds its last visible pose.
public sealed class SlidingRegister : MonoBehaviour
{
    [SerializeField] private BoxCollider landing;
    [SerializeField, Min(.1f)] private float travel = 3f;
    [SerializeField, Min(1f)] private float period = 9f;
    [SerializeField, Min(.05f)] private float dockWidth = 1.1f;
    private float phase;
    private Vector3 origin;
    public float Offset { get; private set; }
    public bool Docked => AtStop(0f);
    public bool AtStop(float stop) => Mathf.Abs(Offset - stop) <= dockWidth;

    public void Initialize() => origin = transform.position;

    public void Restart()
    {
        phase = 0f;
        MoveTo(travel);
    }

    public Vector3 Step(float dt, bool inPerspective, BoxCollider support)
    {
        if (!inPerspective) return Vector3.zero;
        phase = Mathf.Repeat(phase + dt / period, 1f);
        float previous = Offset;
        MoveTo(travel * Mathf.Cos(phase * 2f * Mathf.PI));
        return support == landing ? Vector3.right * (Offset - previous) : Vector3.zero;
    }

    private void MoveTo(float offset)
    {
        Offset = offset;
        transform.position = origin + Vector3.right * offset;
        Physics.SyncTransforms();
    }
}
