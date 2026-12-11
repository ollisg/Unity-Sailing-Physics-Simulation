using UnityEditor;
using UnityEngine;

/// <summary>Tools > Boat > Tests > Tow DSYHS Sysser 1: see DsyhsTowTest.</summary>
public static class DsyhsTowTestMenu
{
    [MenuItem("Tools/Boat/Tests/Tow DSYHS Sysser 1 (diagnostic)")]
    static void Run() { PlayerPrefs.SetInt(DsyhsTowTest.RequestKey, 1); PlayerPrefs.Save(); EditorApplication.isPlaying = true; }

    [MenuItem("Tools/Boat/Tests/Tow DSYHS Sysser 1, full size (diagnostic)")]
    static void RunFull() { PlayerPrefs.SetInt(DsyhsTowTest.RequestKey, 2); PlayerPrefs.Save(); EditorApplication.isPlaying = true; }

    [MenuItem("Tools/Boat/Tests/Tow DSYHS Sysser 1 with keel and rudder (diagnostic)")]
    static void RunAppended() { PlayerPrefs.SetInt(DsyhsTowTest.RequestKey, 3); PlayerPrefs.Save(); EditorApplication.isPlaying = true; }
}
