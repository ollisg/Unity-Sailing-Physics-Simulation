using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>The test runs a boat can offer in the start menu. The runs themselves are code (Menu/BoatCatalog.cs);
/// a BoatSettings asset lists which apply to its boat. Keep the numbers: assets store them.</summary>
public enum BoatTest
{
    RunAll = 0,
    Hydrostatics = 1,
    SailAerodynamics = 2,
    Hydrodynamics = 3,
    Speed = 4,
    TackComparison = 5,
    Tack = 6,
    SpeedVariants = 7,
    BothBuoyancyModes = 8,
    /// <summary>One filmed tack, London 2012, with the video's camera angle (TackTest.video).</summary>
    TackVideo = 9,
    /// <summary>One filmed leeward mark rounding with its gybe, same race, two camera angles (GybeVideoTest).</summary>
    GybeVideo = 10,
    /// <summary>Upwind and downwind speeds against GPS of ILCA 7 fleets, with the wind of two weather stations (SpeedTest.gps).</summary>
    SpeedGps = 11,
    /// <summary>Tows the boat's prefab at its size, upright; the water reads the Sysser 1 OBJ scaled to the prefab's length.</summary>
    DelftTowFullSize = 100,
    /// <summary>Tows the 1.6 m tank model, built from the OBJ file, whatever the boat's prefab.</summary>
    DelftTowModelScale = 101,
    /// <summary>Tows the boat's prefab at its size with the series' standard keel and rudder, upright and heeled at leeway.</summary>
    DelftTowAppended = 102,
    /// <summary>Retired 2026-12-19 (the graded Delft series tow was removed); the value stays so saved settings still load.</summary>
    DelftSeries = 103,
    /// <summary>Ungraded speed legs for a keel yacht, sailed by an automatic helm (YachtTest).</summary>
    YachtSpeed = 110,
    /// <summary>Ungraded turning runs for a keel yacht: rudder put over from a steady beam reach (YachtTest).</summary>
    YachtTurning = 111,
    /// <summary>Static righting curve of the boat as it sails, with its own mass model (YachtTest); nothing moves.</summary>
    YachtStability = 112,
}

/// <summary>
/// One boat: its name and description, the prefab that is the boat, the stats the start menu shows and a few settings
/// put over the prefab's own values. The start menu lists every BoatSettings in Assets/Resources/Boats (docs/boats.md).
/// Make one with Assets > Create > Sailing > Boat Settings, or copy a boat with Assets > Create > Sailing > Copy of
/// Selected Boat (a prefab variant you can change, with its own settings).
///
/// The physics is on the prefab's components (hull, foils, rig, mass): change those there. The settings here replace
/// the prefab's values when Play starts and when the menu picks the boat (BoatIdentity applies them); a setting left
/// off keeps the prefab's value.
/// </summary>
[CreateAssetMenu(menuName = "Sailing/Boat Settings", fileName = "New Boat", order = 0)]
public class BoatSettings : ScriptableObject
{
    [Serializable]
    public struct Stat
    {
        [Tooltip("Short name, e.g. Hull data.")] public string label;
        [Tooltip("The value, with where it comes from, e.g. Day and Nixon 2014 tank tests.")] public string value;
    }

    /// <summary>A number put over the prefab's own value when Use is on.</summary>
    [Serializable]
    public class Setting
    {
        [Tooltip("On: Value replaces the prefab's own. Off: the prefab's value is kept.")] public bool use;
        public float value;
        public Setting() { }
        public Setting(float v) { value = v; }
        public float Or(float prefab) => use ? value : prefab;
    }

    [Header("Name")]
    public string displayName = "New boat";
    [Tooltip("One line under the name in the menu.")]
    public string kind;
    [TextArea(3, 8)] public string description;
    [Tooltip("Place in the start menu: lowest first.")]
    public int menuOrder = 100;
    [Tooltip("A hull for tank comparisons, not a boat to sail: left out of the start menu until Show test hulls (T) is on.")]
    public bool testHull;

    [Header("Model")]
    [Tooltip("The boat. One that sails has HullBuoyancy, a Rigidbody and BoatControls on its root and a rig, as the " +
             "ILCA 7 prefab (copy it to start). One with only renderers is shown on the water and runs only its own tests. " +
             "Empty: the boat already in the scene.")]
    public GameObject prefab;
    [Tooltip("Height above the waterline the menu camera looks at (m): about the middle of the mast.")]
    public float menuLookHeight = 1f;
    [Tooltip("Use the Hull Force Table below. Off: the General hull model works everything out from the mesh (theory).")]
    public bool useHullForceTable = true;
    [Tooltip("Optional CSV of the hull's water forces from CFD and tank (docs/openfoam-method.md), read by the General hull " +
             "model: pressure drag against speed in place of Michell's wave drag and, if it has them, side force, drag and yaw " +
             "moment against heel and leeway in place of the slender-body theory. Empty: theory.")]
    public TextAsset hullForceTable;
    [Tooltip("Multiplies the table's side force from heel and leeway (tuning; 1 = the CFD's).")]
    [Min(0f)] public float hullTableSideFactor = 1f;
    [Tooltip("Multiplies the table's yaw moment from heel and leeway (tuning; 1 = the CFD's).")]
    [Min(0f)] public float hullTableYawFactor = 1f;
    [Tooltip("Why this boat cannot race or free sail, shown in the menu. Empty: it can, if its prefab sails.")]
    public string cannotSail;

    [Header("Stats (shown in the menu)")]
    [Tooltip("Lines shown under the description. Length, beam, all-up mass and sail area are measured from the boat and " +
             "shown as well.")]
    public List<Stat> stats = new List<Stat>();

    [Header("Settings (replace the prefab's values)")]
    [Tooltip("Sailor's body mass (kg): SailorMassModel > Body Mass.")]
    public Setting sailorMass = new Setting(80f);
    [Tooltip("Wet clothing and buoyancy aid carried with the sailor (kg): SailorMassModel > Clothing Mass.")]
    public Setting clothingMass = new Setting(5f);
    [Tooltip("Area the sail's force coefficients multiply (m²): Boom Rig > Sail Area. Replaces Simulation Settings > " +
             "Sail Area for this boat.")]
    public Setting sailArea = new Setting(BoomRig.ClothArea);

    [Header("Tests")]
    [Tooltip("The test runs the menu offers for this boat. The test suite's runs sail this boat; the Delft tows tow their own hull.")]
    public List<BoatTest> tests = new List<BoatTest>();

    /// <summary>The name to show: the display name, or the asset's name.</summary>
    public string Title => string.IsNullOrWhiteSpace(displayName) ? name : displayName;

    /// <summary>Null when the boat can race and free sail, else why not.</summary>
    public string WhyNotSail()
    {
        if (!string.IsNullOrWhiteSpace(cannotSail)) return cannotSail;
        if (prefab == null) return null;   // the scene's boat
        return PrefabSails(prefab) ? null : "Its prefab has no HullBuoyancy, Rigidbody and BoatControls";
    }

    /// <summary>Whether a boat (prefab or instance) has what it needs to float, steer and sail.</summary>
    public static bool PrefabSails(GameObject boat) =>
        boat != null && boat.GetComponent<HullBuoyancy>() != null && boat.GetComponent<Rigidbody>() != null &&
        boat.GetComponent<BoatControls>() != null;
}
