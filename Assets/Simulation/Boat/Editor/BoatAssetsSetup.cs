using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// The boat assets (docs/boats.md).
///  - Tools > Boat > Boats > Make Boat Assets: makes Assets/Resources/Boats with the ILCA 7 (the scene's boat saved as a
///    prefab, the scene's boat becoming an instance of it) and the Delft Sysser 1 (its OBJ hull at full size, a picture
///    for the menu), each with its BoatSettings. Keeps whatever exists, so running it again only adds what is missing.
///    Saves the scene.
///  - Assets > Create > Sailing > Copy of Selected Boat: copies the selected BoatSettings and gives the copy a prefab
///    variant of the original's prefab, to change without touching the original.
/// </summary>
public static class BoatAssetsSetup
{
    const string Folder = "Assets/Resources/Boats";
    const string IlcaSettings = Folder + "/ILCA 7.asset", IlcaPrefab = Folder + "/ILCA 7.prefab";
    const string SysserSettings = Folder + "/Delft Sysser 1.asset", SysserPrefab = Folder + "/Delft Sysser 1.prefab";

    [MenuItem("Tools/Boat/Boats/Make Boat Assets")]
    static void Make()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("BoatAssetsSetup: stop Play first."); return; }
        var hb = Object.FindAnyObjectByType<HullBuoyancy>(FindObjectsInactive.Include);
        if (hb == null) { Debug.LogError("BoatAssetsSetup: no boat (HullBuoyancy) in the open scene."); return; }
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Resources", "Boats");
        Material hullMat = null;
        foreach (var r in hb.GetComponentsInChildren<MeshRenderer>(true)) if (r.name == "Hull1") { hullMat = r.sharedMaterial; break; }

        // ILCA 7: the scene's boat
        var ilca = Settings(IlcaSettings, s =>
        {
            s.displayName = "ILCA 7";
            s.kind = "Single-handed Olympic dinghy (the Laser)";
            s.description = "The boat this simulation was built around: hull, foils, sail, boom, cloth and an 80 kg sailor, " +
                            "each its own model (docs/physics-overview.md). Its tank, tunnel and sailing data are what the tests grade against.";
            s.menuOrder = 0;
            s.menuLookHeight = 2.4f;
            s.stats = new List<BoatSettings.Stat>
            {
                new BoatSettings.Stat { label = "Hull data", value = "Day and Nixon 2014 tank tests" },
                new BoatSettings.Stat { label = "Sail data", value = "ORC sail tables, wind tunnel" },
            };
            s.tests = new List<BoatTest>
            {
                BoatTest.RunAll, BoatTest.Hydrostatics, BoatTest.SailAerodynamics, BoatTest.Hydrodynamics, BoatTest.Speed,
                BoatTest.TackComparison, BoatTest.Tack, BoatTest.SpeedVariants, BoatTest.BothBuoyancyModes,
            };
        });
        GameObject root = hb.gameObject;
        var id = root.GetComponent<BoatIdentity>();
        if (id == null) id = Undo.AddComponent<BoatIdentity>(root);
        Undo.RecordObject(id, "Boat identity");
        id.settings = ilca;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(IlcaPrefab);
        if (prefab == null)
        {
            prefab = PrefabUtility.SaveAsPrefabAssetAndConnect(root, IlcaPrefab, InteractionMode.UserAction);
            Debug.Log($"BoatAssetsSetup: {root.name} saved as {IlcaPrefab} (" +
                      (PrefabUtility.IsPartOfVariantPrefab(prefab) ? "a variant of its model" : "a prefab") + "); the scene's boat is its instance.", prefab);
        }
        else if (PrefabUtility.GetCorrespondingObjectFromSource(root) != prefab)
            Debug.LogWarning($"BoatAssetsSetup: the scene's boat is not an instance of {IlcaPrefab}: the menu will make one from the prefab.", root);
        ilca.prefab = prefab;
        EditorUtility.SetDirty(ilca);

        // Delft Sysser 1: a picture of the towed hull, at full size
        var sysser = Settings(SysserSettings, s =>
        {
            float lam = DsyhsTowTest.FullScale;
            float tonnes = Physical.WaterDensity * DsyhsTowTest.ModelVolume * lam * lam * lam / 1000f;
            s.displayName = "Delft Sysser 1";
            s.testHull = true;
            s.kind = "Yacht hull of the Delft series, at full size";
            s.description = "The parent hull of the TU Delft systematic yacht hull series (CC0), scaled from the 1.6 m tank model " +
                            "to a 10 m waterline. A bare hull with no keel, rudder or rig: it is towed, to test the General hull " +
                            "model on a hull it was never fitted to.";
            s.menuOrder = 10;
            s.menuLookHeight = 0.5f;
            s.cannotSail = "Bare hull: no keel, rudder or rig yet";
            s.stats = new List<BoatSettings.Stat>
            {
                new BoatSettings.Stat { label = "Waterline", value = $"{DsyhsTowTest.ModelLwl * lam:F1} m (tank model × {lam:g})" },
                new BoatSettings.Stat { label = "Displacement", value = $"{tonnes:F1} t in sea water" },
                new BoatSettings.Stat { label = "Hull data", value = "TU Delft towing tank (DSYHS)" },
            };
            s.tests = new List<BoatTest> { BoatTest.DelftTowFullSize, BoatTest.DelftTowAppended };   // at the prefab's size; model scale under Tools
        });
        var picture = AssetDatabase.LoadAssetAtPath<GameObject>(SysserPrefab);
        if (picture == null)
        {
            var mesh = AssetDatabase.LoadAllAssetsAtPath(DsyhsTowTest.ObjPath).OfType<Mesh>().FirstOrDefault();
            if (mesh == null) Debug.LogError($"BoatAssetsSetup: no mesh in {DsyhsTowTest.ObjPath}.");
            var go = new GameObject("Delft Sysser 1");
            go.AddComponent<BoatIdentity>().settings = sysser;
            var hull = new GameObject("Hull");
            hull.transform.SetParent(go.transform, false);
            hull.transform.localScale = Vector3.one * DsyhsTowTest.FullScale;   // the OBJ is the tank model; its origin is on the waterline
            hull.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = hull.AddComponent<MeshRenderer>();
            if (hullMat != null) mr.sharedMaterial = hullMat;
            picture = PrefabUtility.SaveAsPrefabAsset(go, SysserPrefab);
            Object.DestroyImmediate(go);
            Debug.Log($"BoatAssetsSetup: {SysserPrefab} made from {DsyhsTowTest.ObjPath} × {DsyhsTowTest.FullScale:g}.", picture);
        }
        sysser.prefab = picture;
        EditorUtility.SetDirty(sysser);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        Selection.activeObject = ilca;
    }

    static BoatSettings Settings(string path, System.Action<BoatSettings> fill)
    {
        var s = AssetDatabase.LoadAssetAtPath<BoatSettings>(path);
        if (s != null) return s;
        s = ScriptableObject.CreateInstance<BoatSettings>();
        fill(s);
        AssetDatabase.CreateAsset(s, path);
        Debug.Log($"BoatAssetsSetup: made {path}.", s);
        return s;
    }

    [MenuItem("Assets/Create/Sailing/Copy of Selected Boat", false, 1)]
    static void Copy()
    {
        var src = Selection.activeObject as BoatSettings;
        if (src == null) return;
        string dir = Path.GetDirectoryName(AssetDatabase.GetAssetPath(src)).Replace('\\', '/');
        string settingsPath = AssetDatabase.GenerateUniqueAssetPath($"{dir}/{src.Title} copy.asset");
        string title = Path.GetFileNameWithoutExtension(settingsPath);
        var copy = Object.Instantiate(src);
        copy.displayName = title;
        copy.menuOrder = src.menuOrder + 1;
        AssetDatabase.CreateAsset(copy, settingsPath);
        if (src.prefab != null)
        {
            // a variant of the original's prefab, made in a preview scene so the open scene is not touched
            var scene = EditorSceneManager.NewPreviewScene();
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src.prefab, scene);
            var id = inst.GetComponent<BoatIdentity>();
            if (id == null) id = inst.AddComponent<BoatIdentity>();
            id.settings = copy;
            copy.prefab = PrefabUtility.SaveAsPrefabAsset(inst, AssetDatabase.GenerateUniqueAssetPath($"{dir}/{title}.prefab"));
            EditorSceneManager.ClosePreviewScene(scene);
            foreach (var hb in Object.FindObjectsByType<HullBuoyancy>(FindObjectsInactive.Include))
                if (PrefabUtility.GetCorrespondingObjectFromSource(hb.gameObject) == src.prefab && Unapplied(hb.gameObject) > 0)
                    Debug.LogWarning($"BoatAssetsSetup: the scene's {hb.name} has changes that are not in {src.prefab.name}.prefab, so not in the " +
                                     "copy either. To have them: select it, Overrides > Apply All, and copy again.", hb);
        }
        EditorUtility.SetDirty(copy);
        AssetDatabase.SaveAssets();
        Selection.activeObject = copy;
        EditorGUIUtility.PingObject(copy);
        Debug.Log($"BoatAssetsSetup: {settingsPath}" + (copy.prefab != null ? $" with its prefab variant {AssetDatabase.GetAssetPath(copy.prefab)}" : "") +
                  ". It is in the start menu if it is in Assets/Resources/Boats.", copy);
    }

    /// <summary>Changes on a prefab instance that Apply All could put in its prefab: not its place and name, and not
    /// references to scene objects (the water), which a prefab cannot hold.</summary>
    static int Unapplied(GameObject instance)
    {
        int n = PrefabUtility.GetAddedComponents(instance).Count + PrefabUtility.GetAddedGameObjects(instance).Count +
                PrefabUtility.GetRemovedComponents(instance).Count;
        var mods = PrefabUtility.GetPropertyModifications(instance);
        if (mods != null)
            foreach (var m in mods)
            {
                if (PrefabUtility.IsDefaultOverride(m)) continue;
                if (m.objectReference != null && !EditorUtility.IsPersistent(m.objectReference)) continue;
                n++;
            }
        return n;
    }

    [MenuItem("Assets/Create/Sailing/Copy of Selected Boat", true)]
    static bool CanCopy() => Selection.activeObject is BoatSettings;
}
