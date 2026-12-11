using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// The boats the start menu offers, and for each what it can do: races, free sail, tests. A boat is either the one in
/// the scene (the ILCA 7, with its rig, sailor and every force script) or a bare hull built from a mesh for showing and
/// for its own tests (the Delft Sysser 1, towed only). To add a boat: add an entry in All() with its tests; a boat that
/// can sail needs a rigged prefab in the scene first (only the ILCA 7 has one so far).
/// </summary>
public static class BoatCatalog
{
    public class Test
    {
        public string name, detail, time;
        public bool graded;
        public Action start;
    }

    public class Boat
    {
        public string name, kind, about;
        /// <summary>Facts that do not come from the scene, each with where it comes from.</summary>
        public string[] facts;
        /// <summary>Races and free sail need a rig and a sailor; null = it can sail, else why not.</summary>
        public string cannotSail;
        /// <summary>Null: the boat in the scene (HullBuoyancy). Else the OBJ shown, relative to the project folder.</summary>
        public string meshPath;
        public float meshScale = 1f;
        /// <summary>Height the menu camera looks at above the waterline (m): mid-mast for a rigged boat.</summary>
        public float lookHeight = 1f;
        public List<Test> tests = new List<Test>();
    }

    public static List<Boat> All()
    {
        var boats = new List<Boat>();

        var ilca = new Boat
        {
            name = "ILCA 7",
            kind = "Single-handed Olympic dinghy (the Laser)",
            about = "The boat this simulation was built around: hull, foils, sail, boom, cloth and an 80 kg sailor, " +
                    "each its own model (docs/physics-overview.md). Its tank, tunnel and sailing data are what the tests grade against.",
            facts = new[]
            {
                "All-up mass|167 kg with an 80 kg sailor (chosen)",
                "Hull data|Day and Nixon 2014 tank tests",
                "Sail data|ORC sail tables, wind tunnel",
            },
            lookHeight = 2.4f,
        };
        void Suite(string name, string detail, string time, bool graded, TestCategory category) =>
            ilca.tests.Add(new Test { name = name, detail = detail, time = time, graded = graded, start = () => LaunchSuite(category) });
        Suite("Run all", "Hydrostatics, sail aerodynamics and hydrodynamics", "6 min", true, TestCategory.All);
        Suite("Hydrostatics", "Floating, heel and righting moment in calm water", "1.5 min", true, TestCategory.Hydrostatics);
        Suite("Sail aerodynamics", "Sail force against wind angle, speed and sheet", "2.5 min", true, TestCategory.SailAerodynamics);
        Suite("Hydrodynamics", "Towed resistance, motion decay, waves", "2 min", true, TestCategory.Hydrodynamics);
        Suite("Speed", "Sailed by the test sailor against the ILCA speed figures", "5 min", true, TestCategory.Speed);
        Suite("Tack comparison", "Tacks against a measured ILCA 7 study", "2 min", true, TestCategory.TackPaper);
        Suite("Tack", "Tacks in flat water and waves", "5 min", false, TestCategory.Tack);
        Suite("Speed variants", "Speed legs with one thing changed at a time", "12 min", false, TestCategory.SpeedVariants);
        Suite("Both buoyancy modes", "Hydrostatics with columns and with plane", "2.5 min", false, TestCategory.BuoyancyModes);
        boats.Add(ilca);

        float lam = DsyhsTowTest.FullScale;
        float tonnes = Physical.WaterDensity * DsyhsTowTest.ModelVolume * lam * lam * lam / 1000f;
        var sysser = new Boat
        {
            name = "Delft Sysser 1",
            kind = "Yacht hull of the Delft series, at full size",
            about = "The parent hull of the TU Delft systematic yacht hull series (CC0), scaled from the 1.6 m tank model " +
                    "to a 10 m waterline. A bare hull with no keel, rudder or rig: it is towed, to test the General hull " +
                    "model on a hull it was never fitted to.",
            facts = new[]
            {
                $"Waterline|{DsyhsTowTest.ModelLwl * lam:F1} m (tank model × {lam:g})",
                $"Displacement|{tonnes:F1} t in sea water",
                "Hull data|TU Delft towing tank (DSYHS)",
            },
            cannotSail = "Bare hull: no keel, rudder or rig yet",
            meshPath = DsyhsTowTest.ObjPath,
            meshScale = lam,
            lookHeight = 0.5f,
        };
        sysser.tests.Add(new Test { name = "Tow at full size", detail = "10 m waterline, Froude-scaled speeds, against the tank scaled up",
                                    time = "4.5 min", graded = false, start = () => DsyhsTowTest.Launch(true) });
        sysser.tests.Add(new Test { name = "Tow at model scale", detail = "1.6 m tank model at the tank's own speeds",
                                    time = "2 min", graded = false, start = () => DsyhsTowTest.Launch(false) });
        boats.Add(sysser);

        return boats;
    }

    static void LaunchSuite(TestCategory category)
    {
        var hull = UnityEngine.Object.FindAnyObjectByType<HullBuoyancy>(FindObjectsInactive.Include);
        if (hull == null) { Debug.LogError("Start menu: no HullBuoyancy in the scene."); return; }
        BoatTestSuite.Launch(hull, category);
    }

    /// <summary>The mesh of a hull-only boat, or null (missing file, or a build without the project folder).</summary>
    public static Mesh LoadMesh(Boat boat) =>
        boat.meshPath == null ? null : ObjMesh.Read(Path.Combine(ProjectPaths.Root, boat.meshPath), boat.meshScale);
}
