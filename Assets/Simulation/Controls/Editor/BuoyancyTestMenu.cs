using UnityEditor;
using UnityEngine;

/// <summary>Tools > Boat > Run Buoyancy Tests: adds BuoyancyTest to the boat (once) and enters Play mode.</summary>
public static class BuoyancyTestMenu
{
    [MenuItem("Tools/Boat/Run Buoyancy Tests")]
    public static void Run()
    {
        var b = Object.FindAnyObjectByType<HullBuoyancy>(FindObjectsInactive.Include);
        if (b == null) { Debug.LogError("No HullBuoyancy in the scene. Run Tools > Boat > Add Buoyancy And Controls first."); return; }
        var t = b.GetComponent<BuoyancyTest>();
        if (t == null) t = Undo.AddComponent<BuoyancyTest>(b.gameObject);
        if (!EditorApplication.isPlaying)
        {
            PlayerPrefs.SetInt(BuoyancyTest.RequestKey, 1);
            PlayerPrefs.Save();
            EditorApplication.isPlaying = true;
        }
        else t.RunTests();
    }
}
