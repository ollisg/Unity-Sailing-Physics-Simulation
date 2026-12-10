using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// The rest of the fleet in an Altea race, replayed from their GPS tracks: no physics, a hull and a flat sail each.
///  - Position: Catmull-Rom through the 2 s track samples (the tracker logged about every 3 s).
///  - Heading: the track's course over ground (6 s window), smoothed; held while a boat is nearly stopped.
///  - Sail: set by the true wind angle (boom = TWA / 2 - 8°, 4° to 85°, chosen), to leeward; gybes swing it over.
///  - Height and tilt: the wave surface under the boat.
/// The tracks are not in the repository (third-party data): tools/race_conditions.py writes them to
/// ResearchMaterial/altea2025/fleet (docs/race-altea.md). Without them the race runs alone.
/// </summary>
[AddComponentMenu("")]
public class FleetReplay : MonoBehaviour
{
    public const string Folder = "ResearchMaterial/altea2025/fleet";

    [Serializable] class Fleet { public Track[] boats; }
    [Serializable] class Track { public string sail; public float t0, dt; public int[] x, y, h; }

    class Ghost
    {
        public Track track;
        public Transform root, boom;
        public float heading, boomAngle;
        public bool ready;
    }

    readonly List<Ghost> _ghosts = new List<Ghost>();
    Vector2 _shift;
    Func<float> _clock;
    Func<float, float> _windFrom;
    GerstnerWaveController _sea;

    /// <summary>Loads race <paramref name="race"/>; false when the track file is missing.</summary>
    public bool Load(int race, Vector2 shift, Func<float> clock, Func<float, float> windFrom, Transform ownBoat)
    {
        string path = Path.Combine(ProjectPaths.Root, Folder, $"race_{race}.json");
        if (!File.Exists(path)) return false;
        var fleet = JsonUtility.FromJson<Fleet>(File.ReadAllText(path));
        _shift = shift; _clock = clock; _windFrom = windFrom;
        _sea = FindAnyObjectByType<GerstnerWaveController>();

        // The look: the own boat's hull mesh and mast height, so the fleet matches it in size.
        MeshFilter hull = null;
        foreach (var mf in ownBoat.GetComponentsInChildren<MeshFilter>(true))
            if (mf.name == "Hull1") { hull = mf; break; }
        Vector3 gooseneck = Find(ownBoat, "Gooseneck", new Vector3(0f, 1.38f, 1.0f));
        Vector3 top = Find(ownBoat, "MastTop", gooseneck + new Vector3(0f, 5.3f, 0f));
        var sailMat = BuoyBuilder.ColourMaterial(new Color(0.93f, 0.93f, 0.9f));
        var mastMat = BuoyBuilder.ColourMaterial(new Color(0.6f, 0.6f, 0.62f));
        var hullMat = BuoyBuilder.ColourMaterial(new Color(0.85f, 0.86f, 0.88f));
        Mesh sail = SailMesh(top.y - gooseneck.y, 2.9f);

        foreach (var track in fleet.boats)
        {
            if (track.x == null || track.x.Length < 4) continue;
            var root = new GameObject("Sail " + track.sail).transform;
            root.SetParent(transform, false);
            if (hull != null)
            {
                var h = new GameObject("Hull").transform;
                h.SetParent(root, false);
                Matrix4x4 m = ownBoat.worldToLocalMatrix * hull.transform.localToWorldMatrix;
                h.localPosition = m.GetColumn(3);
                h.localRotation = m.rotation;
                h.localScale = m.lossyScale;
                h.gameObject.AddComponent<MeshFilter>().sharedMesh = hull.sharedMesh;
                var r = hull.GetComponent<MeshRenderer>();
                h.gameObject.AddComponent<MeshRenderer>().sharedMaterials =
                    r != null ? r.sharedMaterials : new[] { hullMat };
            }
            else Part(root, PrimitiveType.Capsule, new Vector3(0f, 0.15f, 0f), new Vector3(1.4f, 2.1f, 0.4f),
                      Quaternion.Euler(90f, 0f, 0f), hullMat);
            float mastLength = top.y - gooseneck.y + 1.2f;
            Part(root, PrimitiveType.Cylinder, new Vector3(gooseneck.x, gooseneck.y - 1.2f + 0.5f * mastLength, gooseneck.z),
                 new Vector3(0.06f, 0.5f * mastLength, 0.06f), Quaternion.identity, mastMat);
            var boom = new GameObject("Boom").transform;
            boom.SetParent(root, false);
            boom.localPosition = gooseneck;
            var s = new GameObject("Sail").transform;
            s.SetParent(boom, false);
            s.gameObject.AddComponent<MeshFilter>().sharedMesh = sail;
            var sr = s.gameObject.AddComponent<MeshRenderer>();
            sr.sharedMaterial = sailMat;
            Part(boom, PrimitiveType.Cylinder, new Vector3(0f, 0f, -1.45f), new Vector3(0.05f, 1.45f, 0.05f),
                 Quaternion.Euler(90f, 0f, 0f), mastMat);
            root.gameObject.SetActive(false);
            _ghosts.Add(new Ghost { track = track, root = root, boom = boom });
        }
        return true;
    }

    public int Count => _ghosts.Count;

    /// <summary>Median world (x, z) of the boats sailing at race time t, and how many there are.</summary>
    public Vector2 Middle(float t, out int n)
    {
        var xs = new List<float>(); var zs = new List<float>();
        foreach (var g in _ghosts)
        {
            float f = (t - g.track.t0) / g.track.dt;
            if (f < 0f || f > g.track.x.Length - 1) continue;
            Vector2 p = P(g.track, Mathf.RoundToInt(f)) + _shift;
            xs.Add(p.x); zs.Add(p.y);
        }
        n = xs.Count;
        if (n == 0) return Vector2.zero;
        xs.Sort(); zs.Sort();
        return new Vector2(xs[n / 2], zs[n / 2]);
    }

    /// <summary>Median distance (m) of the boats' closest pass to a world point, over the whole race.</summary>
    public float ClosestPass(Vector2 point)
    {
        var d = new List<float>();
        foreach (var g in _ghosts)
        {
            float best = float.MaxValue;
            for (int i = 0; i < g.track.x.Length; i++) best = Mathf.Min(best, Vector2.Distance(P(g.track, i) + _shift, point));
            d.Add(best);
        }
        if (d.Count == 0) return float.NaN;
        d.Sort();
        return d[d.Count / 2];
    }

    static Vector3 Find(Transform boat, string name, Vector3 fallback)
    {
        foreach (var t in boat.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return boat.InverseTransformPoint(t.position);
        return fallback;
    }

    static void Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    /// <summary>A flat triangle: tack at the gooseneck, head up the mast, clew at the boom's end. Both sides drawn.</summary>
    static Mesh SailMesh(float luff, float foot)
    {
        var m = new Mesh { name = "Flat sail" };
        m.vertices = new[] { Vector3.zero, new Vector3(0f, luff, 0f), new Vector3(0f, 0.05f, -foot),
                             Vector3.zero, new Vector3(0f, luff, 0f), new Vector3(0f, 0.05f, -foot) };
        m.normals = new[] { Vector3.right, Vector3.right, Vector3.right, Vector3.left, Vector3.left, Vector3.left };
        m.triangles = new[] { 0, 1, 2, 3, 5, 4 };
        m.RecalculateBounds();
        return m;
    }

    void Update()
    {
        if (_clock == null) return;
        float t = _clock();
        float dt = Time.deltaTime;
        float wind = _windFrom(t);
        foreach (var g in _ghosts)
        {
            var k = g.track;
            float f = (t - k.t0) / k.dt;
            int n = k.x.Length;
            bool on = f >= 0f && f <= n - 1;
            if (g.root.gameObject.activeSelf != on) g.root.gameObject.SetActive(on);
            if (!on) { g.ready = false; continue; }

            int i = Mathf.Min((int)f, n - 2);
            float u = f - i;
            Vector2 p = CatmullRom(P(k, i - 1), P(k, i), P(k, i + 1), P(k, i + 2), u) + _shift;
            float target = Mathf.LerpAngle(k.h[i], k.h[i + 1], u);
            if (!g.ready) { g.heading = target; g.ready = true; }
            else g.heading = Mathf.LerpAngle(g.heading, target, 1f - Mathf.Exp(-dt / 0.8f));

            // flat sail to leeward
            float rel = Mathf.DeltaAngle(g.heading, wind);           // wind from starboard: positive
            float boom = Mathf.Clamp(0.5f * Mathf.Abs(rel) - 8f, 4f, 85f) * (rel >= 0f ? 1f : -1f);
            g.boomAngle = Mathf.MoveTowardsAngle(g.boomAngle, boom, 90f * dt);
            g.boom.localRotation = Quaternion.Euler(0f, g.boomAngle, 0f);

            // ride the waves
            var pos = new Vector3(p.x, 0f, p.y);
            Quaternion yaw = Quaternion.Euler(0f, g.heading, 0f);
            Vector3 up = Vector3.up;
            if (_sea != null)
            {
                Vector3 fwd = yaw * Vector3.forward, side = yaw * Vector3.right;
                float hf = _sea.GetHeight(pos + fwd * 1.5f), hb = _sea.GetHeight(pos - fwd * 1.5f);
                float hs = _sea.GetHeight(pos + side * 0.7f), hp = _sea.GetHeight(pos - side * 0.7f);
                pos.y = 0.25f * (hf + hb + hs + hp);
                up = Vector3.Cross(fwd * 3f + Vector3.up * (hf - hb), side * 1.4f + Vector3.up * (hs - hp)).normalized;
                if (up.y < 0f) up = -up;
            }
            g.root.SetPositionAndRotation(pos, Quaternion.FromToRotation(Vector3.up, up) * yaw);
        }
    }

    static Vector2 P(Track k, int i)
    {
        i = Mathf.Clamp(i, 0, k.x.Length - 1);
        return new Vector2(k.x[i] * 0.1f, k.y[i] * 0.1f);
    }

    static Vector2 CatmullRom(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float u) =>
        0.5f * (2f * b + (c - a) * u + (2f * a - 5f * b + 4f * c - d) * u * u + (3f * b - a - 3f * c + d) * u * u * u);
}
