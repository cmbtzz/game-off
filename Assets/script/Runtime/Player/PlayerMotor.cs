using UnityEngine;

internal sealed class PlayerMotor
{
    private const float EdgeInset = .18f;
    private readonly Transform root;
    private readonly Vector3 spawn;
    private readonly SeamPair[] seams;
    public BoxCollider SpawnPlatform { get; }
    public BoxCollider CurrentPlatform { get; private set; }
    public Vector3 Foot => root.position;
    public void Carry(Vector3 delta) => root.position += delta;
    public int PairCount => seams.Length;

    public PlayerMotor(Transform root, BoxCollider start, BoxCollider other, SeamPair[] authoredPairs)
    {
        this.root = root;
        SpawnPlatform = start;
        spawn = new Vector3(root.position.x, start.bounds.max.y, root.position.z);
        seams = authoredPairs != null && authoredPairs.Length > 0 ? authoredPairs :
            new[] { new SeamPair { first = FullEdge(start, true), second = FullEdge(other, false) } };
    }

    public void Reset()
    {
        CurrentPlatform = SpawnPlatform;
        root.position = spawn;
    }

    private static InkEdge FullEdge(BoxCollider platform, bool north)
    {
        Bounds b = platform.bounds;
        return new InkEdge { platform = platform, north = north, span = new Vector2(b.min.x + EdgeInset, b.max.x - EdgeInset) };
    }

    public float Walk(Vector3 step, Camera view, float tolerance)
    {
        Vector3 foot = root.position;
        Vector3 next = foot + step;
        Bounds bounds = CurrentPlatform.bounds;
        bool north = step.z > 0f;
        float edgeZ = north ? bounds.max.z : bounds.min.z;
        if (step.z != 0f && (north ? next.z >= edgeZ : next.z <= edgeZ))
        {
            float fraction = Mathf.Clamp01((edgeZ - foot.z) / step.z);
            float crossingX = foot.x + fraction * step.x;
            if (SelectEdge(crossingX, out InkEdge source, out InkEdge target, north)
                && ProjectionGeometry.TryGetEntry(view, tolerance, crossingX, source, target, out Vector3 entry))
            {
                next = entry + (1f - fraction) * step;
                CurrentPlatform = target.platform;
            }
        }

        Bounds support = CurrentPlatform.bounds;
        next.x = Mathf.Clamp(next.x, support.min.x + EdgeInset, support.max.x - EdgeInset);
        bool southExit = false, northExit = false;
        foreach (SeamPair pair in seams)
            if (pair.From(CurrentPlatform, out InkEdge edge, out _))
            {
                if (edge.north) northExit = true;
                else southExit = true;
            }
        next.z = Mathf.Clamp(next.z, support.min.z + (southExit ? 0f : EdgeInset),
            support.max.z - (northExit ? 0f : EdgeInset));
        next.y = support.max.y;
        root.position = next;
        // A depth handoff can span the whole court. Animate only the distance walked.
        Vector2 displacement = new Vector2(next.x - foot.x, next.z - foot.z);
        return Mathf.Min(displacement.magnitude, step.magnitude);
    }

    public bool SelectEdge(float x, out InkEdge source, out InkEdge target, bool? north = null)
    {
        foreach (SeamPair pair in seams)
            if (pair.From(CurrentPlatform, out source, out target) && source.Contains(x) && (!north.HasValue || source.north == north.Value))
                return true;
        source = target = default;
        return false;
    }
}
