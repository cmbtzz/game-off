using UnityEngine;

internal sealed class PaperFigure
{
    private const float StepLength = 1.75f;
    private static readonly int Visibility = Shader.PropertyToID("_FigureVisibility");
    private readonly Transform playerBody;
    private readonly Transform leftHip;
    private readonly Transform rightHip;
    private readonly Renderer[] figureRenderers;
    private readonly MaterialPropertyBlock figureProperties = new MaterialPropertyBlock();
    private float figureVisibility;
    private float stridePhase;

    public PaperFigure(Transform body, Transform leftHip, Transform rightHip)
    {
        playerBody = body;
        this.leftHip = leftHip;
        this.rightHip = rightHip;
        figureRenderers = body.GetComponentsInChildren<Renderer>(true);
    }

    public void Reset()
    {
        stridePhase = 0f;
        if (leftHip) leftHip.localRotation = Quaternion.identity;
        if (rightHip) rightHip.localRotation = Quaternion.identity;
        SetVisibility(0f);
    }

    public void Walk(float distance)
    {
        if (!leftHip || !rightHip) return;
        stridePhase = distance > .00001f ? Mathf.Repeat(stridePhase + distance * Mathf.PI / StepLength, 2f * Mathf.PI) : 0f;
        float swing = 26f * Mathf.Sin(stridePhase);
        leftHip.localRotation = Quaternion.Euler(swing, 0f, 0f);
        rightHip.localRotation = Quaternion.Euler(-swing, 0f, 0f);
    }

    public void SetVisibility(float blend)
    {
        bool showFigure = blend > 0f;
        if (playerBody.gameObject.activeSelf != showFigure)
            playerBody.gameObject.SetActive(showFigure);
        if (showFigure && (blend < 1f || figureVisibility < 1f))
        {
            figureVisibility = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .55f, blend));
            foreach (Renderer part in figureRenderers)
            {
                part.GetPropertyBlock(figureProperties);
                figureProperties.SetFloat(Visibility, figureVisibility);
                part.SetPropertyBlock(figureProperties);
            }
        }
    }
}
