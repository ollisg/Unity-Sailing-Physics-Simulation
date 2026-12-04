using UnityEditor;
using UnityEngine;

/// <summary>Tools > Boat > Tests > Run Helm Probe: see HelmProbe.</summary>
public static class HelmProbeMenu
{
    [MenuItem("Tools/Boat/Tests/Run Helm Probe (diagnostic)")]
    static void Run() { PlayerPrefs.SetInt(HelmProbe.RequestKey, 1); PlayerPrefs.Save(); EditorApplication.isPlaying = true; }

    [MenuItem("Tools/Boat/Tests/Run Helm Probe, slow-boat variants (diagnostic)")]
    static void Run2() { PlayerPrefs.SetInt(HelmProbe.RequestKey, 2); PlayerPrefs.Save(); EditorApplication.isPlaying = true; }

    [MenuItem("Tools/Boat/Tests/Run Helm Probe, assumption sweeps (diagnostic)")]
    static void Run3() { PlayerPrefs.SetInt(HelmProbe.RequestKey, 3); PlayerPrefs.Save(); EditorApplication.isPlaying = true; }
}
