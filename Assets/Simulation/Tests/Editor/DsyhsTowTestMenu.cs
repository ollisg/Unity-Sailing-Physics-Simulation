using UnityEditor;
using UnityEngine;

/// <summary>Tools > Boat > Tests > Tow DSYHS Sysser 1: see DsyhsTowTest.</summary>
public static class DsyhsTowTestMenu
{
    [MenuItem("Tools/Boat/Tests/Tow DSYHS Sysser 1 (diagnostic)")]
    static void Run() { PlayerPrefs.SetInt(DsyhsTowTest.RequestKey, 1); PlayerPrefs.Save(); EditorApplication.isPlaying = true; }
}
