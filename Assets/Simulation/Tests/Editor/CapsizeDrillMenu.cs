using UnityEditor;
using UnityEngine;

/// <summary>Tools > Boat > Tests > Run Capsize Drill: adds CapsizeDrill to the boat (once) and enters Play mode.</summary>
public static class CapsizeDrillMenu
{
    [MenuItem("Tools/Boat/Tests/Run Capsize Drill (video comparison, not in the suite)")]
    public static void Run()
    {
        var b = Object.FindAnyObjectByType<HullBuoyancy>(FindObjectsInactive.Include);
        if (b == null) { Debug.LogError("No HullBuoyancy in the scene."); return; }
        var t = b.GetComponent<CapsizeDrill>();
        if (t == null) t = Undo.AddComponent<CapsizeDrill>(b.gameObject);
        if (!EditorApplication.isPlaying)
        {
            PlayerPrefs.SetInt(CapsizeDrill.RequestKey, 1);
            PlayerPrefs.Save();
            EditorApplication.isPlaying = true;
        }
        else t.RunDrill();
    }
}
