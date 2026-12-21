using UnityEditor;
using UnityEngine;

/// <summary>Tools > Boat > Tests > Run Centre Of Mass Check: see CentreOfMassCheck.</summary>
public static class CentreOfMassCheckMenu
{
    [MenuItem("Tools/Boat/Tests/Run Centre Of Mass Check (diagnostic)")]
    static void Run() { PlayerPrefs.SetInt(CentreOfMassCheck.RequestKey, 1); PlayerPrefs.Save(); EditorApplication.isPlaying = true; }
}
