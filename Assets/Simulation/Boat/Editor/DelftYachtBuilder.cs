using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Boat > Boats > Build SMS: makes the boat SMS (until 2026-12-16 "Delft Sysser 1 Sailing"), a sailing version of the Delft yacht hull
/// (docs/boats.md, docs/openfoam-method.md) as a new prefab and BoatSettings asset in Assets/Resources/Boats, from
/// parts that exist: the Delft hull (the DSYHS OBJ at 6.25 times its size), the series' standard keel and rudder
/// (lofted blades, as DsyhsTowTest builds them), and the ILCA's mast, boom and sail scaled up by RigScale. The ILCA's
/// BoomRig, BoatControls, FoilForces and HullBuoyancy settings are copied and then changed for a yacht. Rebuilds
/// (replaces) the two assets each time; the existing Delft Sysser 1 asset and prefab (the towed picture) are not touched.
/// Masses, centre of gravity height, rig position and sail area are assumed (a 9.4 t cruiser-racer of this length), see
/// the numbers below. Not in Play.
/// </summary>
public static class DelftYachtBuilder
{
    const string Folder = "Assets/Resources/Boats";
    const string ObjPath = "Assets/Graphics/Models/DSYHS/Sysser01.obj";
    const string TablePath = "Assets/Resources/HullTables/Sysser1_full_size_pressure_drag.csv";
    const string Name = "SMS";
    const float Lam = 6.25f;           // DSYHS model to the 10 m boat
    const float RigScale = 3.0f;       // the ILCA's rig to the yacht's (mast 18 m above the deck, boom 8.2 m, cloth 75 m2; 2.3 and 44 m2 until 2026-12-14: under-canvassed)
    // of the hull's length, near the stem as on a catboat: one big mainsail has to carry the whole sail plan. 0.295 (the ILCA's) gave strong
    // weather helm (2026-12-12); at 0.15 the boat could not be got going by hand, it rounded up into the wind (2026-12-16, docs/results-log.md)
    const float MastFromBow = 0.05f;
    // the rudder's span as a multiple of the series' standard rudder (0.6 m, 0.41 m² full size): 1.38 m, 0.95 m², usual for a 10 m yacht (chosen).
    // With the standard one it could not hold the boat against the round-up at low speed (2026-12-16)
    const float RudderDeep = 2.3f;
    const float StartSheet = 45f;      // degrees: Free Sail starts from rest, and sheeted hard in the boat only slides sideways (chosen)
    // the DSYHS standard keel and rudder (model scale, m), as in DsyhsTowTest; leading edges forward of the aft end of the waterline
    const float KeelRoot = 0.414f, KeelTip = 0.262f, KeelSpan = 0.219f, KeelSweep = 45f, KeelThick = 0.15f, KeelLe = 1.083f;
    const float RudderRoot = 0.124f, RudderTip = 0.096f, RudderSpan = 0.096f, RudderSweep = 5.4f, RudderThick = 0.12f, RudderLe = 0.124f;
    // masses (kg), assumed: they add up to the 9.4 t the hull displaces (9.183 m3 in sea water)
    const float HullMass = 2900f, KeelMass = 3600f, MastMass = 250f, RudderMass = 60f, BoomMass = 80f, SailMass = 35f, TotalMass = 9412.6f;

    [MenuItem("Tools/Boat/Boats/Build SMS")]
    public static void Build()
    {
        if (Application.isPlaying) { Debug.LogError("DelftYachtBuilder: not in Play."); return; }
        var imp = AssetImporter.GetAtPath(ObjPath) as ModelImporter;
        if (imp != null && !imp.isReadable) { imp.isReadable = true; imp.SaveAndReimport(); }
        Mesh hullMesh = null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(ObjPath)) if (o is Mesh m) { hullMesh = m; break; }
        var table = AssetDatabase.LoadAssetAtPath<TextAsset>(TablePath);
        var ilcaPrefab = PrefabUtility.LoadPrefabContents(Folder + "/ILCA 7.prefab");
        var delftPrefab = PrefabUtility.LoadPrefabContents(Folder + "/Delft Sysser 1.prefab");
        if (hullMesh == null) { Debug.LogError("DelftYachtBuilder: no hull mesh in " + ObjPath); return; }
        Material hullMat = delftPrefab.GetComponentInChildren<MeshRenderer>().sharedMaterial;

        // ---- the settings asset first (the prefab's Boat Identity points at it)
        string assetPath = Folder + "/" + Name + ".asset", prefabPath = Folder + "/" + Name + ".prefab";
        AssetDatabase.DeleteAsset(assetPath);
        var settings = ScriptableObject.CreateInstance<BoatSettings>();
        settings.displayName = "SMS";
        settings.kind = "Cruiser-racer hull of the Delft series with a keel, rudder and one big mainsail";
        settings.description = "The parent hull of the TU Delft yacht hull series (CC0) at a 10 m waterline and 9.4 t, with the series' standard keel, a deeper rudder and " +
                               "the ILCA's rig scaled up into one big mainsail (75 m2). The hull's water forces come from OpenFOAM and the tank (docs/openfoam-method.md); " +
                               "masses, the rig and its position are assumed. A first sailing version: turning is not validated.";
        settings.menuOrder = 20; settings.menuLookHeight = 4f;
        settings.hullForceTable = table;
        settings.tests = new List<BoatTest> { BoatTest.YachtStability, BoatTest.YachtSpeed, BoatTest.YachtTurning };
        settings.stats = new List<BoatSettings.Stat>
        {
            new BoatSettings.Stat { label = "Hull data", value = "TU Delft towing tank (DSYHS), OpenFOAM" },
            new BoatSettings.Stat { label = "Rig", value = "One mainsail, the ILCA's rig x " + RigScale + " (assumed)" },
            new BoatSettings.Stat { label = "Mass", value = "9.4 t with 3.6 t of keel (assumed split)" },
        };
        settings.sailArea = new BoatSettings.Setting(BoomRig.ClothArea * RigScale * RigScale) { use = true };
        AssetDatabase.CreateAsset(settings, assetPath);

        // ---- the boat
        var root = new GameObject(Name);
        var ilcaRoot = ilcaPrefab.transform;
        CopyComponent(ilcaPrefab.GetComponent<Rigidbody>(), root);
        var rb = root.GetComponent<Rigidbody>();

        var hull = new GameObject("Hull");
        hull.transform.SetParent(root.transform, false);
        hull.transform.localScale = Vector3.one * Lam;
        hull.AddComponent<MeshFilter>().sharedMesh = hullMesh;
        hull.AddComponent<MeshRenderer>().sharedMaterial = hullMat;
        Bounds hb = hullMesh.bounds;
        float deckY = hb.max.y * Lam, bowZ = hb.max.z * Lam, length = hb.size.z * Lam;

        float aft = -0.5f * 1.6f * Lam;        // aft end of the waterline
        Transform keel = Blade(root.transform, "Keel", hullMesh, aft + KeelLe * Lam, KeelRoot * Lam, KeelTip * Lam, KeelSpan * Lam, KeelSweep, KeelThick, 0.03f * Lam, hullMat);
        Transform rudder = Blade(root.transform, "Rudder", hullMesh, aft + RudderLe * Lam, RudderRoot * Lam, RudderTip * Lam, RudderSpan * Lam * RudderDeep, RudderSweep, RudderThick, 0f, hullMat);

        // ---- the rig: the ILCA's mast, boom and sail, scaled and moved onto this deck
        var ilMast = ilcaRoot.Find("Mast");
        Vector3 baseOld = new Vector3(0f, ilMast.GetComponent<Renderer>().bounds.min.y, ilMast.position.z);
        baseOld = ilcaRoot.InverseTransformPoint(new Vector3(ilMast.position.x, baseOld.y, ilMast.position.z));
        Vector3 baseNew = new Vector3(0f, deckY, bowZ - MastFromBow * length);
        var copies = new Dictionary<string, Transform>();
        foreach (string n in new[] { "Boom", "Mast", "MastCurve", "Sail" })
        {
            var src = ilcaRoot.Find(n);
            var dst = Object.Instantiate(src.gameObject, root.transform).transform;
            dst.name = n;
            dst.localPosition = baseNew + RigScale * (ilcaRoot.InverseTransformPoint(src.position) - baseOld);
            dst.localRotation = Quaternion.Inverse(ilcaRoot.rotation) * src.rotation;
            dst.localScale = src.localScale * RigScale;
            copies[n] = dst;
        }

        // ---- the components
        CopyComponent(ilcaPrefab.GetComponent<HullBuoyancy>(), root);
        var buoy = root.GetComponent<HullBuoyancy>();
        buoy.hull = hull.GetComponent<MeshFilter>(); buoy.hullForceTable = null;

        CopyComponent(ilcaPrefab.GetComponent<BoomRig>(), root);
        var rig = root.GetComponent<BoomRig>();
        rig.boat = rb; rig.boom = copies["Boom"]; rig.sail = copies["Sail"]; rig.mast = copies["Mast"];
        rig.gooseneck = copies["Boom"].Find("Gooseneck"); rig.rotateWithMast = new Transform[0];
        rig.boomMass = BoomMass; rig.sailMass = SailMass;
        rig.sailArea = BoomRig.ClothArea * RigScale * RigScale;
        rig.wing.tunnelArea = rig.sailArea;                        // the tunnel's plate force scales with this yacht's sail
        rig.wing.bentRakeDeg = 0f;                                 // a keel-stepped mast, not the ILCA's bending one
        rig.wing.deckBelowBoom = rig.wing.deckBelowBoom * RigScale;
        rig.sheetMaxAngle = StartSheet;

        CopyComponent(ilcaPrefab.GetComponent<FoilForces>(), root);
        var foils = root.GetComponent<FoilForces>();
        foils.foils = new[]
        {
            new FoilForces.Foil { name = "Keel", part = keel, endPlate = 1.6f },
            new FoilForces.Foil { name = "Rudder", part = rudder, isRudder = true, endPlate = 1.3f },
        };
        foils.rudderAngle = 0f; foils.boardUp = 0f;

        var mass = root.AddComponent<BoatMassModel>();
        float fittings = TotalMass - HullMass - KeelMass - MastMass - RudderMass - BoomMass - SailMass;
        mass.fixedParts = new List<BoatMassModel.FixedPart>
        {
            new BoatMassModel.FixedPart { part = hull.transform, mass = HullMass, hollow = true },
            new BoatMassModel.FixedPart { part = keel, mass = KeelMass, hollow = false },
            new BoatMassModel.FixedPart { part = copies["Mast"], mass = MastMass, hollow = false },
            new BoatMassModel.FixedPart { part = rudder, mass = RudderMass, hollow = false },
        };
        mass.fittingsMass = fittings;                              // engine, tanks, interior, rigging, deck gear (assumed)
        mass.fittingsAftDown = new Vector2(1.45f, 0.5f);          // aft: so the boat floats level (the Stability test; with the 44 m2 rig 0.3 m floated 1.2 deg bow down)
        mass.fittingsSize = new Vector3(2.2f, 0.6f, 5f);
        // the fittings' 1.45 m was found with the mast at 0.15: further aft by what the rig moved forward, to stay level
        mass.fittingsAftDown += new Vector2((0.15f - MastFromBow) * length * (MastMass + BoomMass + SailMass) / fittings, 0f);

        CopyComponent(ilcaPrefab.GetComponent<BoatControls>(), root);
        var ctl = root.GetComponent<BoatControls>();
        ctl.rig = rig; ctl.sailor = null; ctl.autoSailor = false; ctl.depowerHeel = 20f;

        var id = root.AddComponent<BoatIdentity>();
        id.settings = settings;

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
        PrefabUtility.UnloadPrefabContents(ilcaPrefab);
        PrefabUtility.UnloadPrefabContents(delftPrefab);
        settings.prefab = prefab;
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
        Debug.Log($"DelftYachtBuilder: wrote {prefabPath} and {assetPath}. Fittings mass {fittings:F0} kg, mast base at z {baseNew.z:F2} m, deck {deckY:F2} m, sail {settings.sailArea.value:F1} m2.");
    }

    static void CopyComponent(Component from, GameObject to)
    {
        var c = to.GetComponent(from.GetType());
        if (c == null) c = to.AddComponent(from.GetType());
        EditorUtility.CopySerialized(from, c);
    }

    // lowest y of the hull's surface at x ~ 0 and the given z (model scale mesh): where a blade's root meets the hull
    static float HullBottomY(Mesh mesh, float z)
    {
        Vector3[] v = mesh.vertices; int[] t = mesh.triangles;
        float x = 1e-3f, low = float.MaxValue;
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3 a = v[t[i]], b = v[t[i + 1]], d = v[t[i + 2]];
            float den = (b.z - d.z) * (a.x - d.x) + (d.x - b.x) * (a.z - d.z);
            if (Mathf.Abs(den) < 1e-12f) continue;
            float l1 = ((b.z - d.z) * (x - d.x) + (d.x - b.x) * (z - d.z)) / den;
            float l2 = ((d.z - a.z) * (x - d.x) + (a.x - d.x) * (z - d.z)) / den;
            float l3 = 1f - l1 - l2;
            if (l1 < -1e-5f || l2 < -1e-5f || l3 < -1e-5f) continue;
            low = Mathf.Min(low, l1 * a.y + l2 * b.y + l3 * d.y);
        }
        return low < float.MaxValue ? low : 0f;
    }

    /// <summary>A tapered, swept blade under the hull (a copy of DsyhsTowTest.Blade, with its mesh saved as an asset).</summary>
    static Transform Blade(Transform boat, string name, Mesh hullModel, float leRootZ, float cr, float ct, float span, float sweepDeg, float tc, float upInto, Material mat)
    {
        float rootY = HullBottomY(hullModel, (leRootZ - 0.5f * cr) / Lam) * Lam;
        float qcRoot = leRootZ - 0.25f * cr, qcTip = qcRoot - span * Mathf.Tan(sweepDeg * Mathf.Deg2Rad);
        float leTip = qcTip + 0.25f * ct, k = upInto / span;
        float leTop = leRootZ + (leRootZ - leTip) * k, cTop = cr + (cr - ct) * k;
        float yTop = rootY + upInto, yTip = rootY - span;
        var v = new List<Vector3>();
        void Section(float le, float c, float y)
        {
            float h = 0.5f * tc * c;
            v.Add(new Vector3(0f, y, le)); v.Add(new Vector3(h, y, le - 0.3f * c)); v.Add(new Vector3(0f, y, le - c)); v.Add(new Vector3(-h, y, le - 0.3f * c));
        }
        Section(leTop, cTop, yTop); Section(leTip, ct, yTip);
        var tris = new List<int>();
        Vector3 mid = Vector3.zero; foreach (var p in v) mid += p; mid /= v.Count;
        void Tri(int a, int b, int c)
        {
            if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), (v[a] + v[b] + v[c]) / 3f - mid) < 0f) { int s = b; b = c; c = s; }
            tris.Add(a); tris.Add(b); tris.Add(c);
        }
        for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; Tri(i, j, 4 + j); Tri(i, 4 + j, 4 + i); }
        Tri(0, 1, 2); Tri(0, 2, 3); Tri(4, 5, 6); Tri(4, 6, 7);
        var mesh = new Mesh { name = Name + " " + name };
        mesh.SetVertices(v); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        string meshPath = Folder + "/" + Name + " " + name + ".asset";
        AssetDatabase.DeleteAsset(meshPath);
        AssetDatabase.CreateAsset(mesh, meshPath);
        var go = new GameObject(name);
        go.transform.SetParent(boat, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go.transform;
    }
}
