using System;
using UnityEngine;

[Serializable]
public struct InkEdge
{
    public BoxCollider platform;
    public bool north;
    public Vector2 span; // World X interval at the platform's authored position.
    public SlidingRegister slide;
    public float dockOffset; // Travel coordinate of this particular ferry stop.
    public bool AtStop => !slide || slide.AtStop(dockOffset);
    public float MinX => span.x + (slide ? slide.Offset : 0f);
    public float MaxX => span.y + (slide ? slide.Offset : 0f);

    public Vector3 Point(float x)
    {
        Bounds bounds = platform.bounds;
        return new Vector3(x, bounds.max.y, north ? bounds.max.z : bounds.min.z);
    }

    public Vector3 Midpoint => Point((MinX + MaxX) * 0.5f);
    public bool Contains(float x) => x >= MinX && x <= MaxX;
}

[Serializable]
public struct SeamPair
{
    public InkEdge first;
    public InkEdge second;
    public bool oneWay;
    public SurveySeal requiredSeal;

    public bool From(BoxCollider platform, out InkEdge exit, out InkEdge entry)
    {
        bool forward = first.platform == platform;
        exit = forward ? first : second;
        entry = forward ? second : first;
        return exit.platform == platform && (forward || !oneWay) && (!requiredSeal || requiredSeal.Collected);
    }
}
