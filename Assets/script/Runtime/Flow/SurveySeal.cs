using UnityEngine;

public sealed class SurveySeal : MonoBehaviour
{
    [SerializeField] private BoxCollider support;
    [SerializeField] private GameObject stamp;
    [SerializeField] private bool blindEmboss;
    [SerializeField] private GameObject lockedGate;
    public bool BlindEmboss => blindEmboss;
    [SerializeField, Min(.1f)] private float radius = .85f;
    public bool Collected { get; private set; }

    public bool Underfoot(BoxCollider platform, Vector3 foot)
    {
        Vector3 offset = foot - transform.position;
        return support == platform && offset.x * offset.x + offset.z * offset.z <= radius * radius;
    }

    public void Observe(bool inPerspective, bool inOrtho, BoxCollider platform, Vector3 foot)
    {
        if (Collected) return;
        bool exposed = blindEmboss ? inOrtho : inPerspective;
        if (blindEmboss && stamp.activeSelf != inOrtho) stamp.SetActive(inOrtho);
        if (!exposed || !Underfoot(platform, foot)) return;
        Collected = true;
        stamp.SetActive(false);
        if (lockedGate) lockedGate.SetActive(false);
    }

    public void Restart()
    {
        Collected = false;
        stamp.SetActive(!blindEmboss);
        if (lockedGate) lockedGate.SetActive(true);
    }
}
