using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class RoomFlow
{
    private readonly Transform goal;
    private readonly GameObject finishStroke;
    private readonly Scene scene;
    public BoxCollider GoalPlatform { get; }
    public SurveySeal Seal { get; }
    public bool CanAdvance { get; private set; }
    public bool LastChapter => scene.buildIndex == SceneManager.sceneCountInBuildSettings - 1;

    public RoomFlow(Scene scene, Transform goal, BoxCollider goalPlatform, GameObject finishStroke, SurveySeal seal)
    {
        this.scene = scene;
        this.goal = goal;
        GoalPlatform = goalPlatform;
        this.finishStroke = finishStroke;
        Seal = seal;
    }

    public bool StandingOnGoal(BoxCollider support, Vector3 foot)
    {
        Vector3 offset = foot - goal.position;
        return support == GoalPlatform && Mathf.Abs(offset.x) <= Mathf.Abs(goal.lossyScale.x) * .5f
            && Mathf.Abs(offset.z) <= Mathf.Abs(goal.lossyScale.z) * .5f;
    }

    public void CheckGoal(bool inPerspective, bool inOrtho, BoxCollider support, Vector3 foot)
    {
        if (Seal) Seal.Observe(inPerspective, inOrtho, support, foot);
        CanAdvance = inPerspective && (!Seal || Seal.Collected) && StandingOnGoal(support, foot);
        if (finishStroke && finishStroke.activeSelf != CanAdvance) finishStroke.SetActive(CanAdvance);
    }

    public void Reset()
    {
        CanAdvance = false;
        if (Seal) Seal.Restart();
        if (finishStroke) finishStroke.SetActive(false);
    }

    public void Advance()
    {
        if (CanAdvance) SceneManager.LoadScene(LastChapter ? 0 : scene.buildIndex + 1);
    }
}
