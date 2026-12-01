using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class CourtBuild
{
    [MenuItem("Build/Projection Shift/Build Windows Player")]
    public static void BuildWindows()
    {
        Build(BuildTarget.StandaloneWindows64, "Builds/ProjectionShift/ProjectionShift.exe");
        System.IO.File.Copy("Docs/ProjectionShift-README.txt", "Builds/ProjectionShift/README.txt", true);
    }

    [MenuItem("Build/Projection Shift/Build Web Player")]
    public static void BuildWeb()
    {
        Build(BuildTarget.WebGL, "Builds/ProjectionShiftWeb");
    }

    private static void Build(BuildTarget target, string destination)
    {
        string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
        string[] chapters = { "Assets/Demo/Demo.unity", "Assets/Demo/BrokenGallery.unity", "Assets/Demo/RegisterPress.unity",
            "Assets/Demo/BellTower.unity", "Assets/Demo/SealCircuit.unity", "Assets/Demo/ForkArchive.unity",
            "Assets/Demo/FerryExchange.unity", "Assets/Demo/BlindEmboss.unity", "Assets/Demo/Counterproof.unity",
            "Assets/Demo/LastImpression.unity" };
        if (!scenes.SequenceEqual(chapters))
            throw new InvalidOperationException("The build scene list must match the ten playable courts in order.");
        BuildReport report = BuildPipeline.BuildPlayer(scenes, destination, target, BuildOptions.StrictMode);
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException(target + " build failed: " + report.summary.result);
    }
}