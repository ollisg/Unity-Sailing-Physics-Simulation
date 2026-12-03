using UnityEditor;
using UnityEngine;

/// <summary>Shows a [Knots] field (stored in m/s) in knots.</summary>
[CustomPropertyDrawer(typeof(KnotsAttribute))]
public class KnotsDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        var shown = new GUIContent(label.text + " (kn)", label.tooltip);
        EditorGUI.BeginProperty(position, shown, property);
        EditorGUI.BeginChangeCheck();
        float knots = Mathf.Round(property.floatValue / KnotsAttribute.MsPerKnot * 100f) / 100f;
        knots = EditorGUI.FloatField(position, shown, knots);
        if (EditorGUI.EndChangeCheck())
            property.floatValue = Mathf.Max(((KnotsAttribute)attribute).min, knots * KnotsAttribute.MsPerKnot);
        EditorGUI.EndProperty();
    }
}
