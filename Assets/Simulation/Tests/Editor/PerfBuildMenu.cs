using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Tools > Boat > Perf > Build Probe Player: builds a development player of the open scene for PerfProbe, because the
/// Editor can't switch off the Game view's VSync or take the Editor's own overhead out of the numbers.
/// Reads the output path from the first line of Temp/build_perf.flag and writes the result to Temp/build_perf_result.txt.
///
/// A player of this project draws nothing as it is: the renderer asset lists a ScreenSpaceAmbientOcclusion feature that is
/// switched off, the player strips its shaders, and URP still calls Create() on it, which throws every frame
/// ("Couldn't find the required resources for the ScreenSpaceAmbientOcclusion render feature"). For the probe build the
/// feature is taken out of the renderer asset for the duration of the build and the asset file is put back afterwards.
/// </summary>
public static class PerfBuildMenu
{
    [MenuItem("Tools/Boat/Perf/Build Probe Player")]
    public static void Build()
    {
        string root = Path.Combine(Application.dataPath, "..");
        string flag = Path.Combine(root, "Temp", "build_perf.flag");
        string result = Path.Combine(root, "Temp", "build_perf_result.txt");
        if (!File.Exists(flag)) { File.WriteAllText(result, "no Temp/build_perf.flag"); return; }
        string outPath = File.ReadAllLines(flag)[0].Trim();
        File.Delete(flag);

        bool timing = PlayerSettings.enableFrameTimingStats;
        PlayerSettings.enableFrameTimingStats = true;   // GPU and render thread times in FrameTimingManager
        var backups = new Dictionary<string, string>();
        try
        {
            StripInactiveSsao(backups);
            string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { scene },
                locationPathName = outPath,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.Development,
            };
            BuildReport rep = BuildPipeline.BuildPlayer(opts);
            File.WriteAllText(result, $"{rep.summary.result} {rep.summary.totalTime.TotalSeconds:F0}s errors {rep.summary.totalErrors} ssaoStripped {backups.Count} -> {outPath}");
        }
        finally
        {
            foreach (var kv in backups) { File.WriteAllText(kv.Key, kv.Value); AssetDatabase.ImportAsset(kv.Key, ImportAssetOptions.ForceUpdate); }
            PlayerSettings.enableFrameTimingStats = timing;
        }
    }

    // Empties the renderer feature list of every renderer whose only feature is a switched-off SSAO.
    static void StripInactiveSsao(Dictionary<string, string> backups)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:UniversalRendererData"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            if (data == null || data.rendererFeatures.Count == 0) continue;
            bool onlyDeadSsao = true;
            foreach (var f in data.rendererFeatures)
                if (f != null && !(f.GetType().Name == "ScreenSpaceAmbientOcclusion" && !f.isActive)) onlyDeadSsao = false;
            if (!onlyDeadSsao) continue;
            backups[path] = File.ReadAllText(path);
            var so = new SerializedObject(data);
            so.FindProperty("m_RendererFeatures").ClearArray();
            var map = so.FindProperty("m_RendererFeatureMap");
            if (map != null) map.ClearArray();
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(data);
        }
    }
}
