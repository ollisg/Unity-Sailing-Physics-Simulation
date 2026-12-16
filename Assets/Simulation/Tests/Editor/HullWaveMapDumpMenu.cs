using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Diagnostic (Play mode): saves the hull wave map (GerstnerWaveController, Hull Waves) as a picture in Temp/, seen from
/// above with north up: red where the water is raised, blue where it is lowered (±5 cm full colour). Two lines from the
/// hull's position, behind its motion, mark the 19.47° half-angle of a deep-water Kelvin wedge for comparison. The
/// Console gives the boat's speed and the map's height range.
/// </summary>
public static class HullWaveMapDumpMenu
{
    [MenuItem("Tools/Boat/Save Hull Wave Map (diagnostic)")]
    static void Save()
    {
        var sea = Object.FindAnyObjectByType<GerstnerWaveController>();
        var rt = sea != null ? sea.HullWaveMap : null;
        if (!Application.isPlaying || rt == null) { Debug.LogWarning("HullWaveMapDump: needs Play mode with Hull Waves on."); return; }
        int n = rt.width;
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(n, n, TextureFormat.RGBAFloat, false, true);
        tex.ReadPixels(new Rect(0, 0, n, n), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        Color[] px = tex.GetPixels();
        Object.DestroyImmediate(tex);

        float lo = float.MaxValue, hi = float.MinValue, headMax = 0f;
        int bad = 0;
        foreach (var c in px)
        {
            if (float.IsNaN(c.r) || float.IsNaN(c.g) || float.IsInfinity(c.r)) { bad++; continue; }
            lo = Mathf.Min(lo, c.r); hi = Mathf.Max(hi, c.r); headMax = Mathf.Max(headMax, c.b);
        }
        const float full = 0.05f;
        var img = new Texture2D(n, n, TextureFormat.RGB24, false);
        var outPx = new Color[n * n];
        for (int i = 0; i < px.Length; i++)
        {
            float t = Mathf.Clamp(px[i].r / full, -1f, 1f);
            Color col = t >= 0f ? Color.Lerp(Color.white, new Color(0.8f, 0.1f, 0.1f), t) : Color.Lerp(Color.white, new Color(0.1f, 0.2f, 0.8f), -t);
            if (px[i].b > 0.002f) col = Color.Lerp(col, Color.black, 0.35f);   // under the hull's pressure head
            outPx[i] = col;
        }

        var hull = Object.FindAnyObjectByType<HullBuoyancy>();
        string boat = "no boat";
        if (hull != null)
        {
            var rb = hull.GetComponent<Rigidbody>();
            Vector3 v = rb != null ? rb.linearVelocity : Vector3.zero; v.y = 0f;
            Vector3 p = hull.transform.position;
            float texel = sea.HullWaveMapSize / n;
            Vector2 o = sea.HullWaveMapOrigin;
            Vector2 c = new Vector2((p.x - o.x) / texel, (p.z - o.y) / texel);
            boat = $"boat at {v.magnitude:F2} m/s ({v.magnitude / Physical.Knot:F1} kn), heading {Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg:F0}°";
            if (v.sqrMagnitude > 0.01f)
            {
                Vector2 back = -new Vector2(v.x, v.z).normalized;
                foreach (float s in new[] { -1f, 1f })
                {
                    float a = s * 19.47f * Mathf.Deg2Rad;
                    Vector2 d = new Vector2(back.x * Mathf.Cos(a) - back.y * Mathf.Sin(a), back.x * Mathf.Sin(a) + back.y * Mathf.Cos(a));
                    for (float r = 0f; r < n; r += 0.5f)
                    {
                        int x = Mathf.RoundToInt(c.x + d.x * r), y = Mathf.RoundToInt(c.y + d.y * r);
                        if (x < 0 || y < 0 || x >= n || y >= n) break;
                        if (((int)r / 4) % 2 == 0) outPx[y * n + x] = new Color(0.1f, 0.6f, 0.1f);
                    }
                }
            }
        }
        img.SetPixels(outPx);
        img.Apply();
        string dir = Path.Combine(Application.dataPath, "..", "Temp");
        string file = Path.Combine(dir, $"hullwave_{System.DateTime.Now:HHmmss}.png");
        File.WriteAllBytes(file, img.EncodeToPNG());
        Object.DestroyImmediate(img);
        Debug.Log($"HullWaveMapDump: {sea.hullWaveModel} model, height {lo * 100f:F1} to {hi * 100f:F1} cm, " +
                  $"head up to {headMax * 100f:F1} cm, {bad} bad texels, {boat}; saved {Path.GetFileName(file)}");
    }
}
