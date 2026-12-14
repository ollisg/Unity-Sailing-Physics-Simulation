using UnityEditor;
using UnityEngine;

/// <summary>Live pictures of a running GPU water experiment: the surface from above and the flow on the centre plane.</summary>
public sealed class GpuFlowView : EditorWindow
{
    static Texture2D _top, _side;
    static string _caption = "No run yet: Tools > Boat > GPU Flow (experiment).";

    public static void Open() => GetWindow<GpuFlowView>("GPU Flow").minSize = new Vector2(480, 320);

    public static void Show(Texture2D top, Texture2D side, string caption)
    {
        _top = top; _side = side; _caption = caption;
        if (HasOpenInstances<GpuFlowView>()) GetWindow<GpuFlowView>(null, false).Repaint();
    }

    void OnGUI()
    {
        GUILayout.Label(_caption, EditorStyles.boldLabel);
        if (_top == null || _side == null) return;
        GUILayout.Label("From above: water lower than still is blue, higher is red, hull grey. Flow left to right.");
        Picture(_top);
        GUILayout.Label("Centre plane from the side: brighter is faster, white the surface, black air.");
        Picture(_side);
    }

    static void Picture(Texture2D t)
    {
        Rect r = GUILayoutUtility.GetAspectRect((float)t.width / t.height);
        GUI.DrawTexture(r, t, ScaleMode.ScaleToFit);
    }
}
