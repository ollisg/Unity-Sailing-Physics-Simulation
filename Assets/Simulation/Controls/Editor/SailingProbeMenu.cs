using UnityEditor;
using UnityEngine;

public static class SailingProbeMenu
{
    [MenuItem("Tools/Boat/Tests/Run Sailing Probe (diagnostic)")]
    static void Run() { PlayerPrefs.SetInt(SailingProbe.RequestKey, 1); PlayerPrefs.Save(); EditorApplication.isPlaying = true; }
    [MenuItem("Tools/Boat/Tests/Run Sailing Probe, flat sea (diagnostic)")]
    static void RunFlat() { PlayerPrefs.SetInt(SailingProbe.RequestKey, 2); PlayerPrefs.Save(); EditorApplication.isPlaying = true; }
}
// 1796121666
