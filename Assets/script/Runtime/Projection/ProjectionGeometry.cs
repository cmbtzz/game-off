using UnityEngine;

// A query in world units. The caller decides whether to commit the candidate landing.
internal static class ProjectionGeometry
{
    public static bool TryGetEntry(Camera view, float seamTolerance, float crossingX, InkEdge exit, InkEdge arrival, out Vector3 entry)
    {
        entry = default;
        if (!view.orthographic || !exit.AtStop || !arrival.AtStop)
            return false;

        Vector3 source = exit.Point(crossingX);
        Vector3 left = arrival.Point(arrival.MinX);
        Vector3 right = arrival.Point(arrival.MaxX);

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
            && InView(view, view.WorldToViewportPoint(source)) && InView(view, view.WorldToViewportPoint(entry));
    }

    private static bool InView(Camera view, Vector3 point)
    {
        return point.z >= view.nearClipPlane && point.z <= view.farClipPlane
            && point.x >= 0f && point.x <= 1f && point.y >= 0f && point.y <= 1f;
    }
}
