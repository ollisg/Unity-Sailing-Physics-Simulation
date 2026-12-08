using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Boat > Physics Hull: chooses which mesh the water sees. The physics hull (buoyancy, and every force of the
/// general hull model) can be a simpler mesh than the one you see; the visual hull Hull1 stays for the picture and for the
/// mass model's hull shell. The simple mesh must sit where the visual hull is (exported from the same Blender scene) and
/// be closed below the deck. It is put in the boat as an invisible child named PhysicsHull, at its own place in its file,
/// next to Hull1, and Hull Buoyancy > Hull points to it. Saves the scene.
/// </summary>
public static class PhysicsHullSetup
{
    const string SimplifiedModel = "Assets/Graphics/Models/ILCA7simplifiedhull.fbx";
    const string ChildName = "PhysicsHull";

    [MenuItem("Tools/Boat/Physics Hull/Use ILCA7 Simplified Hull")]
    public static void UseSimplified() => Use(SimplifiedModel);

    [MenuItem("Tools/Boat/Physics Hull/Use Visual Hull (Hull1)")]
    public static void UseVisual() => Use(null);

    static void Use(string modelPath)
    {
        if (EditorApplication.isPlaying) { Debug.LogError("PhysicsHullSetup: stop Play first."); return; }
        var hb = Object.FindAnyObjectByType<HullBuoyancy>(FindObjectsInactive.Include);
        if (hb == null) { Debug.LogError("PhysicsHullSetup: no HullBuoyancy in the open scene."); return; }
        MeshFilter visual = null;
        foreach (var mf in hb.GetComponentsInChildren<MeshFilter>(true)) if (mf.name == "Hull1") { visual = mf; break; }
        if (visual == null) { Debug.LogError("PhysicsHullSetup: no Hull1 under the boat."); return; }

        // remove an earlier physics hull
        var old = visual.transform.parent.Find(ChildName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        MeshFilter target = visual;
        if (modelPath != null)
        {
            var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (importer == null) { Debug.LogError($"PhysicsHullSetup: {modelPath} not found."); return; }
            if (!importer.isReadable) { importer.isReadable = true; importer.SaveAndReimport(); }   // vertices read at run time
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(go, "Add physics hull");
            go.name = ChildName;
            // keep the model's own place and scale from its file, relative to the boat model like Hull1's file
            go.transform.SetParent(visual.transform.parent, false);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            target = go.GetComponentInChildren<MeshFilter>(true);
            if (target == null) { Debug.LogError("PhysicsHullSetup: the model has no mesh."); Undo.DestroyObjectImmediate(go); return; }

            // how well it lines up with the visual hull (in the boat's space)
            Bounds a = BoundsIn(hb.transform, visual), b = BoundsIn(hb.transform, target);
            Debug.Log($"PhysicsHullSetup: {modelPath} ({target.sharedMesh.vertexCount} vertices, {target.sharedMesh.triangles.Length / 3} " +
                      $"triangles) as the physics hull. Bounds in the boat's space: visual {a.min:F3} .. {a.max:F3}, physics {b.min:F3} .. {b.max:F3}.");
        }
        Undo.RecordObject(hb, "Set physics hull");
        hb.hull = target;
        EditorUtility.SetDirty(hb);
        EditorSceneManager.MarkSceneDirty(hb.gameObject.scene);
        EditorSceneManager.SaveScene(hb.gameObject.scene);
        if (modelPath == null) Debug.Log("PhysicsHullSetup: the visual hull Hull1 is the physics hull again.");
    }

    static Bounds BoundsIn(Transform root, MeshFilter mf)
    {
        var v = mf.sharedMesh.vertices;
        var m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
        var bnd = new Bounds(m.MultiplyPoint3x4(v[0]), Vector3.zero);
        foreach (var p in v) bnd.Encapsulate(m.MultiplyPoint3x4(p));
        return bnd;
    }
}
