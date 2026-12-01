using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class CourtBuild
{
    [MenuItem("Build/Projection Shift/Build Windows Player")]
    public static void BuildWindows()
    {
        string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
        string[] chapters = { "Assets/Demo/Demo.unity", "Assets/Demo/BrokenGallery.unity", "Assets/Demo/BellTower.unity" };
        if (!scenes.SequenceEqual(chapters))
            throw new InvalidOperationException("Expected First Court, Broken Gallery and Bell Tower in the build scene list.");
        BuildReport report = BuildPipeline.BuildPlayer(scenes, "Builds/ProjectionShift/ProjectionShift.exe",
            BuildTarget.StandaloneWindows64, BuildOptions.StrictMode);
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("Windows build failed: " + report.summary.result);
        System.IO.File.Copy("Docs/ProjectionShift-README.txt", "Builds/ProjectionShift/README.txt", true);
    }
}
