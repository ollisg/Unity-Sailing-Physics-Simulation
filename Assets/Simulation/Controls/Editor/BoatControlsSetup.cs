using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Tools > Boat > Add Buoyancy And Controls: adds HullBuoyancy and BoatControls to the boat.</summary>
public static class BoatControlsSetup
{
    [MenuItem("Tools/Boat/Add Buoyancy, Foils And Controls")]
    public static void Add()
    {
        var boat = Object.FindAnyObjectByType<BoatMassModel>(FindObjectsInactive.Include);
        if (boat == null) { Debug.LogError("No boat with BoatMassModel in the scene. Run Tools > Boat > Set Up Boat Physics first."); return; }
        var go = boat.gameObject;
        if (go.GetComponent<HullBuoyancy>() == null) Undo.AddComponent<HullBuoyancy>(go);
        if (go.GetComponent<FoilForces>() == null) Undo.AddComponent<FoilForces>(go);
        if (go.GetComponent<BoatControls>() == null) Undo.AddComponent<BoatControls>(go);
        Selection.activeObject = go;
        EditorSceneManager.MarkSceneDirty(go.scene);
        Debug.Log("Added HullBuoyancy, FoilForces and BoatControls to " + go.name + ". The boat turns dynamic when you press Play.", go);
    }
}
