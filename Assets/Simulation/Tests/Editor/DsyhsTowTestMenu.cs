using UnityEditor;
using UnityEngine;

/// <summary>Tools > Boat > Tests > Tow DSYHS Sysser 1: see DsyhsTowTest. Full size tows the Delft boat's prefab.</summary>
public static class DsyhsTowTestMenu
{
    [MenuItem("Tools/Boat/Tests/Tow DSYHS Sysser 1, model scale (diagnostic)")]
    static void Run() { PlayerPrefs.SetInt(DsyhsTowTest.RequestKey, 1); PlayerPrefs.Save(); EditorApplication.isPlaying = true; }

    [MenuItem("Tools/Boat/Tests/Tow DSYHS Sysser 1, full size (diagnostic)")]
    static void RunFull() { PlayerPrefs.SetInt(DsyhsTowTest.RequestKey, 2); PlayerPrefs.Save(); EditorApplication.isPlaying = true; }

    [MenuItem("Tools/Boat/Tests/Tow DSYHS Sysser 1 with keel and rudder, model scale (diagnostic)")]
    static void RunAppended() { PlayerPrefs.SetInt(DsyhsTowTest.RequestKey, 3); PlayerPrefs.Save(); EditorApplication.isPlaying = true; }

    [MenuItem("Tools/Boat/Tests/Tow DSYHS Sysser 1 with keel and rudder, full size (diagnostic)")]
    static void RunAppendedFull() { PlayerPrefs.SetInt(DsyhsTowTest.RequestKey, 4); PlayerPrefs.Save(); EditorApplication.isPlaying = true; }

    [MenuItem("Tools/Boat/Tests/Tow Delft series, dinghy-like hulls (independent, graded)")]
    static void RunSeries() { PlayerPrefs.SetInt(DsyhsTowTest.RequestKey, 7); PlayerPrefs.Save(); EditorApplication.isPlaying = true; }
}
