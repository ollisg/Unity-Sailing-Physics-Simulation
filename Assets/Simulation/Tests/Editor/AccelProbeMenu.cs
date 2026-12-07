using UnityEditor;
using UnityEngine;

/// <summary>Tools > Boat > Tests > Run Acceleration Probe: see AccelProbe.</summary>
public static class AccelProbeMenu
{
    [MenuItem("Tools/Boat/Tests/Run Acceleration Probe (diagnostic)")]
    static void Run() { PlayerPrefs.SetInt(AccelProbe.RequestKey, 1); PlayerPrefs.Save(); EditorApplication.isPlaying = true; }
}
