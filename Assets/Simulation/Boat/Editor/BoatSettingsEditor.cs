using UnityEditor;
using UnityEngine;

/// <summary>A BoatSettings setting on one line: the Use box, then the value (greyed while the prefab's is used).</summary>
[CustomPropertyDrawer(typeof(BoatSettings.Setting))]
public class BoatSettingDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);
        var use = property.FindPropertyRelative("use");
        var value = property.FindPropertyRelative("value");
        Rect r = EditorGUI.PrefixLabel(position, label);
        int indent = EditorGUI.indentLevel;
        EditorGUI.indentLevel = 0;
        use.boolValue = EditorGUI.Toggle(new Rect(r.x, r.y, 18f, r.height), use.boolValue);
        using (new EditorGUI.DisabledScope(!use.boolValue))
            EditorGUI.PropertyField(new Rect(r.x + 22f, r.y, r.width - 22f, r.height), value, GUIContent.none);
        EditorGUI.indentLevel = indent;
        EditorGUI.EndProperty();
    }
}

/// <summary>BoatSettings' Inspector: the fields, then what its prefab holds (whether it sails, its own values for the
/// settings, its physics hull's size) and a button to open it.</summary>
[CustomEditor(typeof(BoatSettings))]
public class BoatSettingsEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var s = (BoatSettings)target;
        EditorGUILayout.Space(10f);
        EditorGUILayout.LabelField("The prefab", EditorStyles.boldLabel);
        if (s.prefab == null)
        {
            EditorGUILayout.HelpBox("No prefab: the start menu shows the boat already in the scene, with these settings.", MessageType.Info);
            return;
        }
        string why = s.WhyNotSail();
        EditorGUILayout.HelpBox(why == null
            ? "Sails: races, free sail and every test listed."
            : $"Cannot sail ({why}). The menu shows it riding the waves, and offers only the tests that do not sail it.", MessageType.None);

        var sailor = s.prefab.GetComponentInChildren<SailorMassModel>(true);
        var rig = s.prefab.GetComponentInChildren<BoomRig>(true);
        var hb = s.prefab.GetComponent<HullBuoyancy>();
        if (sailor != null)
            Line("Sailor", $"{sailor.bodyMass:g} kg, clothing {sailor.clothingMass:g} kg" + (s.sailorMass.use || s.clothingMass.use ? " (a setting above replaces it)" : ""));
        if (rig != null)
            Line("Sail area", $"{rig.sailArea:F2} m²; at Play, Simulation Settings > Sail Area" + (s.sailArea.use ? ", then the setting above" : ""));
        if (hb != null && hb.hull != null && hb.hull.sharedMesh != null && hb.hull.sharedMesh.isReadable)
        {
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            Transform t = hb.hull.transform, boat = hb.transform;
            foreach (var v in hb.hull.sharedMesh.vertices)
            {
                Vector3 p = boat.InverseTransformPoint(t.TransformPoint(v));
                lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p);
            }
            Line("Physics hull", $"{hi.z - lo.z:F2} m long, {hi.x - lo.x:F2} m beam ({hb.hull.name})");
        }
        if (hb != null) Line("Hull model", $"{hb.hullModel} on the prefab; at Play, Simulation Settings > Hull Model");
        EditorGUILayout.Space(4f);
        if (GUILayout.Button("Open Prefab")) AssetDatabase.OpenAsset(s.prefab);
    }

    static void Line(string label, string value) => EditorGUILayout.LabelField(label, value, EditorStyles.wordWrappedLabel);
}
