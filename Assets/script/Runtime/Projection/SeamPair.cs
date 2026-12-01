using System;
using UnityEngine;

[Serializable]
public struct InkEdge
{
    public BoxCollider platform;
    public bool north;
    public Vector2 span; // World X interval on this static, axis-aligned platform.

    public Vector3 Point(float x)
    {
        Bounds bounds = platform.bounds;
        return new Vector3(x, bounds.max.y, north ? bounds.max.z : bounds.min.z);
    }

    public Vector3 Midpoint => Point((span.x + span.y) * 0.5f);
    public bool Contains(float x) => x >= span.x && x <= span.y;
}

[Serializable]
public struct SeamPair
{
    public InkEdge first;
    public InkEdge second;

    public bool From(BoxCollider platform, out InkEdge exit, out InkEdge entry)
    {
        bool forward = first.platform == platform;
        exit = forward ? first : second;
        entry = forward ? second : first;
        return exit.platform == platform;
    }
}
