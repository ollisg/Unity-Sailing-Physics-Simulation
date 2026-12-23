using UnityEditor;
using UnityEngine;

/// <summary>Tools > Boat > Tests: runs the boat test suite (all categories, or one) in Play mode. See BoatTestSuite.</summary>
public static class BoatTestSuiteMenu
{
    [MenuItem("Tools/Boat/Tests/Run All Tests")]
    static void All() { Run(TestCategory.All); }

    [MenuItem("Tools/Boat/Tests/Run Hydrostatics Only (calm water, no wind)")]
    static void Hydro() { Run(TestCategory.Hydrostatics); }

    [MenuItem("Tools/Boat/Tests/Run Sail Aerodynamics Only")]
    static void Aero() { Run(TestCategory.SailAerodynamics); }

    [MenuItem("Tools/Boat/Tests/Run Hydrodynamics Only (towing, decay, waves)")]
    static void Hydrodynamics() { Run(TestCategory.Hydrodynamics); }

    [MenuItem("Tools/Boat/Tests/Run Speed Test (against ILCA figures)")]
    static void Speed() { Run(TestCategory.Speed); }

    [MenuItem("Tools/Boat/Tests/Run Speed Variants (diagnostic)")]
    static void SpeedVariants() { Run(TestCategory.SpeedVariants); }

    [MenuItem("Tools/Boat/Tests/Run Tack Test (diagnostic)")]
    static void Tack() { Run(TestCategory.Tack); }

    [MenuItem("Tools/Boat/Tests/Run Tack Comparison (against an ILCA 7 study)")]
    static void TackPaper() { Run(TestCategory.TackPaper); }

    [MenuItem("Tools/Boat/Tests/Run Video Tack (London 2012, video comparison)")]
    static void TackVideo() { Run(TestCategory.TackVideo); }

    [MenuItem("Tools/Boat/Tests/Run Video Gybe (London 2012 leeward mark, video comparison)")]
    static void GybeVideo() { Run(TestCategory.GybeVideo); }

    [MenuItem("Tools/Boat/Tests/Run GPS Speed Comparison (ILCA 7 fleets, Miami)")]
    static void SpeedGps() { Run(TestCategory.SpeedGps); }

    [MenuItem("Tools/Boat/Tests/Run Hydrostatics In Both Buoyancy Modes (columns vs plane)")]
    static void Modes() { Run(TestCategory.BuoyancyModes); }

    static void Run(TestCategory which)
    {
        var h = Object.FindAnyObjectByType<HullBuoyancy>(FindObjectsInactive.Include);
        if (h == null) { Debug.LogError("No HullBuoyancy in the scene."); return; }
        if (EditorApplication.isPlaying) { BoatTestSuite.Launch(h, which); return; }
        PlayerPrefs.SetInt(BoatTestSuite.RequestKey, (int)which + 1);
        PlayerPrefs.Save();
        EditorApplication.isPlaying = true;
    }
}
