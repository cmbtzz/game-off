using UnityEngine;

// Scene-authored evidence. The motor and room remain the sole owners of gameplay state.
public sealed class PostalStory : MonoBehaviour
{
    [SerializeField] private Texture2D openingNotice;
    [SerializeField] private Texture2D receipt;
    [SerializeField] private Texture2D encounter;
    [SerializeField] private GameObject impression;
    [SerializeField] private Transform postmaster;
    [SerializeField] private Transform eastWindow;
    [SerializeField] private Transform ferrySeat;
    [SerializeField] private Transform westPier;
    [SerializeField] private BoxCollider ferryDeck;
    [SerializeField] private BoxCollider westBank;
    private Texture2D paper;
    private float displayUntil;
    private bool metPostmaster;
    private bool collectedLastFrame;

    internal void Restart()
    {
        collectedLastFrame = false;
        metPostmaster = false;
        Show(openingNotice, 9f);
        if (impression) impression.SetActive(false);
        PlacePostmaster(eastWindow);
    }

    internal void Observe(bool flat, bool collected, bool complete, BoxCollider platform)
    {
        if (impression && impression.activeSelf != flat) impression.SetActive(flat);
        if (collected && !collectedLastFrame && encounter) Show(encounter, 7f);
        collectedLastFrame = collected;

        if (postmaster && collected)
        {
            if (platform == ferryDeck) metPostmaster = true;
            if (metPostmaster)
                PlacePostmaster(platform == westBank ? westPier : platform == ferryDeck ? ferrySeat : eastWindow);
        }
        if (complete) Show(receipt, float.PositiveInfinity);
    }

    private void PlacePostmaster(Transform anchor)
    {
        if (!postmaster || !anchor || postmaster.parent == anchor) return;
        postmaster.SetParent(anchor, false);
        postmaster.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
    }

    private void Show(Texture2D sheet, float duration)
    {
        paper = sheet;
        displayUntil = Time.time + duration;
    }

    internal void Draw()
    {
        if (!paper || Time.time > displayUntil) return;
        float width = Mathf.Min(Screen.width * .66f, Screen.height * .88f, 690f);
        float height = width * paper.height / paper.width;
        // Leave the controls and the platform directly beneath the player visible.
        var area = new Rect(Screen.width - width - 14f, Screen.height - height - 60f, width, height);
        GUI.DrawTexture(area, paper, ScaleMode.ScaleToFit);
    }
}
