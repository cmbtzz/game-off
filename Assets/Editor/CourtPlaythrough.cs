using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.InputSystem;

[InitializeOnLoad]
internal static class CourtPlaythrough
{
    private const string Active = "ProjectionShift.Playthrough";

    static CourtPlaythrough()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Active, false)) return;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            CourtInputVerification.Begin(code =>
            {
                SessionState.EraseBool(Active);
                EditorApplication.delayCall += () => EditorApplication.Exit(code);
            });
        };
    }

    public static void Run()
    {
        SessionState.SetBool(Active, true);
        EditorSceneManager.OpenScene("Assets/Demo/Demo.unity");
        EditorApplication.EnterPlaymode();
    }
}
