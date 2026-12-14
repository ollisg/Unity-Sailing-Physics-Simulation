using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Tools > Boat > Tests > Build Headless Player: builds the player that tools/run_headless.sh runs with no window
/// (Menu/HeadlessRun.cs), into Builds/Headless (not in git). Build again after any change under Assets/.
/// </summary>
public static class HeadlessBuildMenu
{
    [MenuItem("Tools/Boat/Tests/Build Headless Player")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("HeadlessBuild: not in Play."); return; }
        string outPath = Path.Combine(ProjectPaths.Root, "Builds", "Headless", "Sailing.app");
        BuildReport rep = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/SampleScene.unity" },
            locationPathName = outPath,
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.None,
        });
        Debug.Log($"HeadlessBuild: {rep.summary.result} in {rep.summary.totalTime.TotalSeconds:F0} s, {rep.summary.totalErrors} errors.");
    }
}
