using UnityEditor;
using UnityEngine;

/// <summary>Tools > Boat > Tests > Run Held-Boat Forces: see HeldBoatTest.</summary>
public static class HeldBoatTestMenu
{
    [MenuItem("Tools/Boat/Tests/Run Held-Boat Forces (diagnostic)")]
    static void Run() { PlayerPrefs.SetInt(HeldBoatTest.RequestKey, 1); PlayerPrefs.Save(); EditorApplication.isPlaying = true; }
}
