using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class RoomFlow
{
    private readonly Transform goal;
    private readonly GameObject finishStroke;
    private readonly Scene scene;
    public BoxCollider GoalPlatform { get; }
    public SurveySeal Seal { get; }
    public bool Complete { get; private set; }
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
        if (inPerspective && (!Seal || Seal.Collected) && StandingOnGoal(support, foot))
        {
            Complete = true;
            if (finishStroke) finishStroke.SetActive(true);
        }
    }

    public void Reset()
    {
        Complete = false;
        if (Seal) Seal.Restart();
        if (finishStroke) finishStroke.SetActive(false);
    }

    public void Advance()
    {
        if (Complete) SceneManager.LoadScene(LastChapter ? 0 : scene.buildIndex + 1);
    }
}
