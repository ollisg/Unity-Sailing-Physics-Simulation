using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The boats the start menu offers: every BoatSettings asset in Assets/Resources/Boats, by menu order then name
/// (docs/boats.md). And the test runs a boat's settings can list (BoatTest): what each is called, how long it takes,
/// and how it starts. To add a run: a BoatTest value, its entry in Info, and the value in the boats' Tests lists.
/// </summary>
public static class BoatCatalog
{
    /// <summary>The folder under Resources that holds the boats.</summary>
    public const string Folder = "Boats";

    public class Test
    {
        public string name, detail, time;
        public bool graded;
        /// <summary>The run sails the chosen boat: it needs one that sails.</summary>
        public bool sailsTheBoat;
        /// <summary>Starts the run; given the boat that sails in the scene once the menu has gone, and the boat chosen
        /// in the menu (its settings; a boat that does not sail is not in the scene).</summary>
        public Action<HullBuoyancy, BoatSettings> start;
    }

    public static List<BoatSettings> All()
    {
        var list = new List<BoatSettings>(Resources.LoadAll<BoatSettings>(Folder));
        list.Sort((a, b) => a.menuOrder != b.menuOrder ? a.menuOrder.CompareTo(b.menuOrder) : string.CompareOrdinal(a.Title, b.Title));
        return list;
    }

    public static Test Info(BoatTest t)
    {
        Test Suite(string name, string detail, string time, bool graded, TestCategory category) =>
            new Test { name = name, detail = detail, time = time, graded = graded, sailsTheBoat = true, start = (hull, _) => LaunchSuite(hull, category) };
        switch (t)
        {
            case BoatTest.RunAll: return Suite("Run all", "Hydrostatics, sail aerodynamics and hydrodynamics", "6 min", true, TestCategory.All);
            case BoatTest.Hydrostatics: return Suite("Hydrostatics", "Floating, heel and righting moment in calm water", "1.5 min", true, TestCategory.Hydrostatics);
            case BoatTest.SailAerodynamics: return Suite("Sail aerodynamics", "Sail force against wind angle, speed and sheet", "2.5 min", true, TestCategory.SailAerodynamics);
            case BoatTest.Hydrodynamics: return Suite("Hydrodynamics", "Towed resistance, motion decay, waves", "2 min", true, TestCategory.Hydrodynamics);
            case BoatTest.Speed: return Suite("Speed", "Sailed by the test sailor against the ILCA speed figures", "5 min", true, TestCategory.Speed);
            case BoatTest.TackComparison: return Suite("Tack comparison", "Tacks against a measured ILCA 7 study", "2 min", true, TestCategory.TackPaper);
            case BoatTest.Tack: return Suite("Tack", "Tacks in flat water and waves", "5 min", false, TestCategory.Tack);
            case BoatTest.TackVideo: return Suite("Video tack", "Slingsby's tack in the London 2012 medal race, seen from the helicopter's angle", "12 min", false, TestCategory.TackVideo);
            case BoatTest.GybeVideo: return Suite("Video gybe", "Kontides gybes round the leeward mark in the same race, from the helicopter and then the shore camera", "3 min", false, TestCategory.GybeVideo);
            case BoatTest.SpeedGps: return Suite("GPS speeds", "Upwind, across the wind, broad reach and downwind against the GPS of ILCA 7 race fleets", "20 min", false, TestCategory.SpeedGps);
            case BoatTest.SpeedVariants: return Suite("Speed variants", "Speed legs with one thing changed at a time", "12 min", false, TestCategory.SpeedVariants);
            case BoatTest.BothBuoyancyModes: return Suite("Both buoyancy modes", "Hydrostatics with columns and with plane", "2.5 min", false, TestCategory.BuoyancyModes);
            case BoatTest.YachtSpeed:
                return new Test { name = "Speed legs", detail = "Sailed by an automatic helm at 10 and 15 kn of wind, 45 to 150 degrees to it; not graded",
                                  time = "14 min", sailsTheBoat = true, start = (hull, _) => YachtTest.Launch(hull, false) };
            case BoatTest.YachtTurning:
                return new Test { name = "Turning", detail = "Rudder put over from a steady beam reach: time to turn, speed lost, radius; not graded",
                                  time = "9 min", sailsTheBoat = true, start = (hull, _) => YachtTest.Launch(hull, true) };
            case BoatTest.YachtStability:
                return new Test { name = "Stability", detail = "Righting moment against heel from upright to capsized, with the boat's own weights; nothing moves; not graded",
                                  time = "10 s", sailsTheBoat = true, start = (hull, _) => YachtTest.LaunchStability(hull) };
            case BoatTest.DelftTowFullSize:
                return new Test { name = "Tow the bare hull", detail = "This boat at its size, upright, against the tank's runs scaled up",
                                  time = "4.5 min", start = (_, boat) => DsyhsTowTest.Launch(boat, false) };
            case BoatTest.DelftTowModelScale:
                return new Test { name = "Tow the tank model", detail = "The 1.6 m tank model at the tank's own speeds",
                                  time = "2 min", start = (_, _) => DsyhsTowTest.Launch(null, false) };
            case BoatTest.DelftTowAppended:
                return new Test { name = "Tow with keel and rudder", detail = "This boat at its size with the standard keel and rudder, upright and heeled at leeway: drag, side force and its centre",
                                  time = "20 min", start = (_, boat) => DsyhsTowTest.Launch(boat, true) };
        }
        return new Test { name = t.ToString(), detail = "No run for this test in BoatCatalog.Info", time = "" };
    }

    static void LaunchSuite(HullBuoyancy hull, TestCategory category)
    {
        if (hull == null) { Debug.LogError("Start menu: no boat that sails in the scene."); return; }
        BoatTestSuite.Launch(hull, category);
    }
}
