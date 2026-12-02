using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds the placeholder course marks from primitives: a flat float, a mast and a lamp
/// (BuoyLight) on top. The pivot is at the waterline. Assign your own prefab in the LevelLoader
/// to replace it; a prefab with a BuoyLight component gets the same status control.
/// </summary>
public static class BuoyBuilder
{
    static Material _base;
    static readonly Dictionary<Color, Material> _byColour = new Dictionary<Color, Material>();

    /// <summary>The render pipeline's default material, copied so the shared one is never edited.</summary>
    public static Material BaseMaterial()
    {
        if (_base == null)
        {
            var probe = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _base = new Material(probe.GetComponent<Renderer>().sharedMaterial) { name = "Level base" };
            Object.Destroy(probe);
        }
        return _base;
    }

    /// <summary>One shared material per colour, so repeated loads do not pile up materials.</summary>
    public static Material ColourMaterial(Color color)
    {
        if (_byColour.TryGetValue(color, out var m) && m != null) return m;
        m = new Material(BaseMaterial()) { name = "Level " + ColorUtility.ToHtmlStringRGB(color) };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color); // URP Lit
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);         // built-in
        _byColour[color] = m;
        return m;
    }

    /// <summary>A buoy about <paramref name="diameter"/> metres wide, with its lamp at the top.</summary>
    public static GameObject Create(float diameter, Color bodyColor)
    {
        float d = diameter;
        var root = new GameObject("Buoy");

        // Float: a flattened sphere, half under the waterline
        Part(root.transform, PrimitiveType.Sphere, "Float", new Vector3(0f, 0.1f * d, 0f),
             new Vector3(d, 0.8f * d, d), ColourMaterial(bodyColor));

        // Mast from the top of the float up to the lamp
        Part(root.transform, PrimitiveType.Cylinder, "Mast", new Vector3(0f, 1.05f * d, 0f),
             new Vector3(0.12f * d, 0.55f * d, 0.12f * d), ColourMaterial(new Color(0.25f, 0.25f, 0.28f)));

        // Lamp: its material is cloned and driven by BuoyLight
        Vector3 lampPos = new Vector3(0f, 1.7f * d, 0f);
        var lamp = Part(root.transform, PrimitiveType.Sphere, "Lamp", lampPos,
                        Vector3.one * (0.35f * d), BaseMaterial());

        var lightGo = new GameObject("Light");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = lampPos + Vector3.up * (0.2f * d);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 12f;
        light.intensity = 8f;
        light.shadows = LightShadows.None;

        var status = root.AddComponent<BuoyLight>();
        status.lampRenderer = lamp.GetComponent<Renderer>();
        status.pointLight = light;
        return root;
    }

    static GameObject Part(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        Object.Destroy(go.GetComponent<Collider>()); // scenery for now; a trigger comes with race logic
        return go;
    }
}
