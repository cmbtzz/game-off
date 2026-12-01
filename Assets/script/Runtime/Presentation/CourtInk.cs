using UnityEngine;

internal sealed class CourtInk
{
    private readonly Mesh inkMesh;
    private readonly Material inkMaterial;

    public CourtInk(Mesh mesh, Material material)
    {
        inkMesh = mesh;
        inkMaterial = material;
    }

    public GameObject DrawCourt(SeamPair[] authoredPairs, Transform goal)
    {
        if (authoredPairs != null)
            foreach (SeamPair pair in authoredPairs)
            {
                DrawEdge(pair.first);
                DrawEdge(pair.second);
                if (pair.oneWay) DrawArrow(pair.first);
            }
        if (!inkMesh || !inkMaterial) return null;
        return Stroke(goal, goal.position + Vector3.up * .045f, goal.lossyScale.x * .85f, .055f);
    }

    private void DrawEdge(InkEdge edge)
    {
        Vector3 middle = edge.Midpoint;
        float inward = edge.north ? -1f : 1f;
        Stroke(edge.platform.transform, middle + new Vector3(0f, 0.009f, inward * 0.045f), edge.span.y - edge.span.x, 0.09f);
        Stroke(edge.platform.transform, edge.Point(edge.span.x) + new Vector3(0f, 0.01f, inward * 0.16f), 0.045f, 0.32f);
        Stroke(edge.platform.transform, edge.Point(edge.span.y) + new Vector3(0f, 0.01f, inward * 0.16f), 0.045f, 0.32f);
    }

    private void DrawArrow(InkEdge edge)
    {
        float outward = edge.north ? 1f : -1f;
        Vector3 tip = edge.Midpoint - Vector3.forward * (.24f * outward) + Vector3.up * .02f;
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 tail = tip + new Vector3(side * .3f, 0f, -.45f * outward);
            var stroke = Stroke(edge.platform.transform, (tail + tip) * .5f, .075f, Vector3.Distance(tip, tail));
            // Rotate in world space before reparenting to the non-uniformly scaled slab.
            stroke.transform.SetParent(null, true);
            stroke.transform.rotation = Quaternion.LookRotation(tip - tail);
            stroke.transform.SetParent(edge.platform.transform.parent, true);
        }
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
}
