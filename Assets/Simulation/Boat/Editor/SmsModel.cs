using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The looks of the boat SMS, built by DelftYachtBuilder: the Delft hull's own surface painted, with a deck, coachroof,
/// cockpit, wheel and rails on it, and a freestanding carbon mast, boom and square-topped mainsail. The hull below the deck
/// is the physics hull's shape; the deck fittings are only a picture (no mass, no wind drag, no water forces). The mast, boom
/// and sail meshes are read by BoomRig and SailCloth, so their shape does matter: rings on the mast every 0.15 m, the sail
/// one flat sheet with its luff corner the highest. Dimensions are chosen. Writes meshes, textures and materials to
/// Assets/Graphics/SMS.
/// </summary>
public static class SmsModel
{
    const string Folder = "Assets/Graphics/SMS";

    // ---- rig (m; heights above the deck)
    public const float BoomHeight = 1.81f;     // gooseneck
    public const float MastHeight = 15.3f;     // top of the mast (16.5 m above the water)
    public const float RakeDeg = 3f;           // the mast leans aft
    const float MastRadiusFoot = 0.15f, MastRadiusTop = 0.075f;
    const float Luff = 13.15f, Foot = 7.5f, HeadWidth = 3.3f, Roach = 0.45f;   // 75 m²
    const float BoomLength = 7.6f;
    const float TexAft = 8.2f, TexUp = 13.4f;  // metres the sail texture covers

    public struct Rig
    {
        public Transform mast, boom, sail, gooseneck;
        public float area, centreHeight;       // the sail's area (m²) and the height of its centroid as a share of its height
    }

    // ------------------------------------------------------------------ materials
    // Neighbouring faces that meet at an edge get different paints, so the shape reads in any light (2026-12-23; before, hull, roof and
    // cockpit were one white that hid their edges; the scene's light is strong, so a paint above about 0.6 burns out to white): topsides dark blue between white stripes, roof white on grey walls, sand-coloured deck.
    enum M { Gelcoat, Antifoul, Stripe, Navy, Deck, Teak, Glass, Metal, Carbon, Wall }

    static Material[] Materials()
    {
        Directory.CreateDirectory(Folder);
        Texture2D teak = SaveTexture("Teak", TeakPixels(512, 512), 512, 512, true);
        var list = new Material[Enum.GetValues(typeof(M)).Length];
        list[(int)M.Gelcoat] = Lit("Gelcoat", new Color(0.56f, 0.57f, 0.56f), 0f, 0.45f);
        list[(int)M.Antifoul] = Lit("Antifoul", new Color(0.36f, 0.075f, 0.055f), 0f, 0.30f);
        list[(int)M.Stripe] = Lit("Stripe", new Color(0.62f, 0.61f, 0.57f), 0f, 0.50f);
        list[(int)M.Navy] = Lit("Navy", new Color(0.045f, 0.135f, 0.235f), 0f, 0.72f);
        list[(int)M.Deck] = Lit("Deck", new Color(0.42f, 0.36f, 0.27f), 0f, 0.12f);
        list[(int)M.Teak] = Lit("Teak", Color.white, 0f, 0.25f, teak);
        list[(int)M.Glass] = Lit("Glass", new Color(0.03f, 0.05f, 0.07f), 0.2f, 0.95f);
        list[(int)M.Metal] = Lit("Metal", new Color(0.75f, 0.76f, 0.78f), 1f, 0.70f);
        list[(int)M.Carbon] = Lit("Carbon", new Color(0.045f, 0.047f, 0.05f), 0.3f, 0.62f);
        list[(int)M.Wall] = Lit("Wall", new Color(0.22f, 0.26f, 0.29f), 0f, 0.35f);
        return list;
    }

    static Material Lit(string name, Color colour, float metallic, float smoothness, Texture2D map = null)
    {
        string path = Folder + "/SMS " + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        m.shader = shader;
        m.SetColor("_BaseColor", colour); m.SetColor("_Color", colour);
        m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", smoothness);
        m.SetTexture("_BaseMap", map); m.SetTexture("_MainTex", map);
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ a mesh with one part per material
    class Builder
    {
        readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly Dictionary<M, List<int>> _t = new Dictionary<M, List<int>>();

        List<int> Tris(M m) { if (!_t.TryGetValue(m, out var l)) _t[m] = l = new List<int>(); return l; }

        void Vertex(Vector3 p, Vector3 n) { _v.Add(p); _n.Add(n); _uv.Add(new Vector2(p.x, p.z) * 0.8f); }

        /// <summary>A triangle with given corner normals, wound to face the way they point.</summary>
        public void Smooth(M m, Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), na + nb + nc) < 0f) { (b, c) = (c, b); (nb, nc) = (nc, nb); }
            var l = Tris(m); int i = _v.Count;
            Vertex(a, na); Vertex(b, nb); Vertex(c, nc);
            l.Add(i); l.Add(i + 1); l.Add(i + 2);
        }

        /// <summary>A flat triangle facing 'out'.</summary>
        public void Tri(M m, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-10f) return;
            n.Normalize(); if (Vector3.Dot(n, outward) < 0f) n = -n;
            Smooth(m, a, b, c, n, n, n);
        }

        public void Quad(M m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward) { Tri(m, a, b, c, outward); Tri(m, a, c, d, outward); }

        /// <summary>A round tube through the points; radius may change along it. Ends are capped.</summary>
        public void Tube(M m, IList<Vector3> p, Func<int, float> radius, int sides = 8, bool closed = false)
        {
            int count = p.Count;
            var rings = new Vector3[count][]; var dirs = new Vector3[count][];
            Vector3 side = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                Vector3 before = p[closed ? (i + count - 1) % count : Mathf.Max(i - 1, 0)];
                Vector3 after = p[closed ? (i + 1) % count : Mathf.Min(i + 1, count - 1)];
                Vector3 t = (after - before).normalized;
                if (i == 0) side = Vector3.Cross(t, Mathf.Abs(t.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                side = Vector3.ProjectOnPlane(side, t).normalized;
                Vector3 other = Vector3.Cross(t, side);
                rings[i] = new Vector3[sides]; dirs[i] = new Vector3[sides];
                for (int k = 0; k < sides; k++)
                {
                    float a = 2f * Mathf.PI * k / sides;
                    dirs[i][k] = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                    rings[i][k] = p[i] + dirs[i][k] * radius(i);
                }
            }
            int spans = closed ? count : count - 1;
            for (int i = 0; i < spans; i++)
            {
                int j = (i + 1) % count;
                for (int k = 0; k < sides; k++)
                {
                    int l = (k + 1) % sides;
                    Smooth(m, rings[i][k], rings[j][k], rings[j][l], dirs[i][k], dirs[j][k], dirs[j][l]);
                    Smooth(m, rings[i][k], rings[j][l], rings[i][l], dirs[i][k], dirs[j][l], dirs[i][l]);
                }
            }
            if (closed) return;
            foreach (int end in new[] { 0, count - 1 })
            {
                Vector3 outward = end == 0 ? p[0] - p[1] : p[count - 1] - p[count - 2];
                for (int k = 0; k < sides; k++) Tri(m, p[end], rings[end][k], rings[end][(k + 1) % sides], outward);
            }
        }

        public void Rod(M m, Vector3 a, Vector3 b, float radius, int sides = 8) => Tube(m, new[] { a, b }, _ => radius, sides);

        public GameObject Make(string name, Transform parent, Material[] materials, string asset)
        {
            // written into the asset there is, so the prefab keeps it (CopySerialized would leave the old shape on the graphics card)
            string path = Folder + "/" + asset + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool made = mesh == null;
            if (made) mesh = new Mesh { name = asset }; else mesh.Clear();
            if (_v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(_v); mesh.SetNormals(_n); mesh.SetUVs(0, _uv);
            var used = new List<Material>();
            mesh.subMeshCount = _t.Count;
            int s = 0;
            foreach (var kv in _t) { mesh.SetTriangles(kv.Value, s++); used.Add(materials[(int)kv.Key]); }
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            if (made) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = used.ToArray();
            return go;
        }
    }

    /// <summary>Gives a foil blade (keel, rudder) the antifouling paint.</summary>
    public static void Paint(Transform blade) => blade.GetComponent<MeshRenderer>().sharedMaterial = Materials()[(int)M.Antifoul];

    /// <summary>Paints the SMS again after a change of colours here: the hull's mesh (its parts by paint) and materials. The boat, its
    /// rig and its masses stay as they are; Build SMS makes all of it anew.</summary>
    [MenuItem("Tools/Boat/Boats/Repaint SMS")]
    public static void Repaint()
    {
        if (Application.isPlaying) { Debug.LogError("SmsModel: not in Play."); return; }
        const string prefab = "Assets/Resources/Boats/SMS.prefab";
        var boat = PrefabUtility.LoadPrefabContents(prefab);
        var hull = boat.transform.Find("Hull"); var painted = boat.transform.Find("Hull and deck");
        if (hull == null || painted == null) { Debug.LogError("SmsModel: the SMS prefab has no Hull or Hull and deck."); PrefabUtility.UnloadPrefabContents(boat); return; }
        var spare = new GameObject("SMS paint");
        Hull(spare.transform, hull.GetComponent<MeshFilter>().sharedMesh, hull.localScale.x);
        painted.GetComponent<MeshFilter>().sharedMesh = spare.GetComponentInChildren<MeshFilter>().sharedMesh;
        painted.GetComponent<MeshRenderer>().sharedMaterials = spare.GetComponentInChildren<MeshRenderer>().sharedMaterials;
        UnityEngine.Object.DestroyImmediate(spare);
        PrefabUtility.SaveAsPrefabAsset(boat, prefab);
        PrefabUtility.UnloadPrefabContents(boat);
        AssetDatabase.SaveAssets();
        Debug.Log("SmsModel: SMS painted.");
    }

    // ------------------------------------------------------------------ hull, deck, fittings
    public static void Hull(Transform root, Mesh delft, float lam)
    {
        var materials = Materials();
        var b = new Builder();
        Vector3[] v = delft.vertices, n = delft.normals;
        int[] t = delft.triangles;
        float deckY = delft.bounds.max.y * lam;

        // the sheer line: the half breadth of the flat deck against z
        var sheer = new SortedDictionary<float, float>();
        var skin = new List<int>();
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3 a = v[t[i]] * lam, c = v[t[i + 1]] * lam, d = v[t[i + 2]] * lam;
            bool deck = Mathf.Min(a.y, c.y, d.y) > deckY - 0.02f;
            if (!deck) { skin.Add(i); continue; }
            foreach (var p in new[] { a, c, d })
            {
                float z = Mathf.Round(p.z * 100f) / 100f;
                sheer.TryGetValue(z, out float w);
                sheer[z] = Mathf.Max(w, Mathf.Abs(p.x));
            }
        }
        var sz = new List<float>(sheer.Keys); var sw = new List<float>(sheer.Values);
        float zAft = sz[0], zBow = sz[sz.Count - 1];
        float Half(float z)
        {
            if (z <= sz[0]) return sw[0];
            for (int i = 1; i < sz.Count; i++)
                if (z <= sz[i]) return Mathf.Lerp(sw[i - 1], sw[i], Mathf.InverseLerp(sz[i - 1], sz[i], z));
            return sw[sw.Count - 1];
        }

        // ---- the hull's own surface, painted in bands by height
        float[] cuts = { -10f, 0.05f, 0.17f, 0.97f, 1.03f, 10f };
        M[] bands = { M.Antifoul, M.Stripe, M.Navy, M.Stripe, M.Navy };
        foreach (int i in skin)
        {
            var tri = new List<(Vector3 p, Vector3 n)>();
            for (int k = 0; k < 3; k++) tri.Add((v[t[i + k]] * lam, n[t[i + k]]));
            for (int band = 0; band < bands.Length; band++)
            {
                var poly = Clip(Clip(tri, cuts[band], true), cuts[band + 1], false);
                for (int k = 1; k + 1 < poly.Count; k++)
                    b.Smooth(bands[band], poly[0].p, poly[k].p, poly[k + 1].p, poly[0].n, poly[k].n, poly[k + 1].n);
            }
        }

        // ---- the deck, with the cockpit cut out of it
        const float cockpitFront = -1.0f, cockpitAft = -5.6f, floorY = 0.66f, camber = 0.10f;
        float DeckY(float x, float z) { float h = Mathf.Max(Half(z), 0.05f); float u = Mathf.Clamp(x / h, -1f, 1f); return deckY + camber * (1f - u * u) * Mathf.Min(1f, h); }
        float Well(float z) => Mathf.Clamp(Half(z) - 0.40f, 0.1f, 1.05f);
        Vector3 D(float x, float z, float lift = 0f) => new Vector3(x, DeckY(x, z) + lift, z);

        var zs = new List<float>(sz) { cockpitFront, cockpitAft };
        for (float z = zAft; z < zBow; z += 0.3f) zs.Add(z);
        zs.Sort();
        for (int i = 0; i + 1 < zs.Count; i++)
        {
            float z0 = zs[i], z1 = zs[i + 1];
            if (z1 - z0 < 1e-3f) continue;
            bool well = z0 >= cockpitAft - 1e-3f && z1 <= cockpitFront + 1e-3f;
            foreach (float side in new[] { -1f, 1f })
            {
                float in0 = well ? Well(z0) : 0f, in1 = well ? Well(z1) : 0f;
                const int across = 4;
                for (int k = 0; k < across; k++)
                {
                    float x00 = side * Mathf.Lerp(in0, Half(z0), k / (float)across), x01 = side * Mathf.Lerp(in0, Half(z0), (k + 1f) / across);
                    float x10 = side * Mathf.Lerp(in1, Half(z1), k / (float)across), x11 = side * Mathf.Lerp(in1, Half(z1), (k + 1f) / across);
                    b.Quad(M.Deck, D(x00, z0), D(x01, z0), D(x11, z1), D(x10, z1), Vector3.up);
                }
                // toe rail
                Vector3 e0 = D(side * (Half(z0) - 0.03f), z0, 0.035f), e1 = D(side * (Half(z1) - 0.03f), z1, 0.035f);
                b.Rod(M.Teak, e0, e1, 0.035f, 6);
                if (!well) continue;
                // cockpit: side wall, floor, bench, coaming
                Vector3 w0 = D(side * in0, z0), w1 = D(side * in1, z1);
                Vector3 f0 = new Vector3(side * in0, floorY, z0), f1 = new Vector3(side * in1, floorY, z1);
                b.Quad(M.Wall, w0, w1, f1, f0, new Vector3(-side, 0f, 0f));
                b.Quad(M.Teak, new Vector3(0f, floorY, z0), f0, f1, new Vector3(0f, floorY, z1), Vector3.up);
                const float benchY = 0.98f, bench = 0.34f;
                if (in0 > 0.6f && in1 > 0.6f)
                {
                    Vector3 i0 = new Vector3(side * (in0 - bench), benchY, z0), i1 = new Vector3(side * (in1 - bench), benchY, z1);
                    Vector3 o0 = new Vector3(side * in0, benchY, z0), o1 = new Vector3(side * in1, benchY, z1);
                    b.Quad(M.Teak, i0, o0, o1, i1, Vector3.up);
                    b.Quad(M.Wall, i0, i1, new Vector3(i1.x, floorY, z1), new Vector3(i0.x, floorY, z0), new Vector3(-side, 0f, 0f));
                }
                Coaming(b, side, z0, z1, in0, in1, DeckY(side * in0, z0), DeckY(side * in1, z1));
            }
        }
        // cockpit ends
        foreach (float z in new[] { cockpitFront, cockpitAft })
        {
            float w = Well(z);
            var face = new Vector3(0f, 0f, z > -3f ? -1f : 1f);
            for (int k = 0; k < 8; k++)
            {
                float x0 = Mathf.Lerp(-w, w, k / 8f), x1 = Mathf.Lerp(-w, w, (k + 1) / 8f);
                b.Quad(M.Wall, new Vector3(x0, floorY, z), new Vector3(x1, floorY, z), D(x1, z), D(x0, z), face);
            }
        }

        // ---- coachroof with windows
        const float roofFront = 3.7f, roofAft = cockpitFront, roofHeight = 0.50f;
        float RoofHalf(float z) => Mathf.Clamp(Half(z) - 0.55f, 0.25f, 1.15f) * Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(roofFront, 2.2f, z));
        float RoofRise(float z) => roofHeight * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(roofFront, 2.4f, z));
        Vector3[] Section(float z)
        {
            float w = RoofHalf(z), h = RoofRise(z);
            float[] xs = { -1f, -0.90f, -0.55f, 0f, 0.55f, 0.90f, 1f };
            float[] ys = { 0f, 0.94f, 1.10f, 1.16f, 1.10f, 0.94f, 0f };
            var s = new Vector3[xs.Length];
            for (int k = 0; k < xs.Length; k++) s[k] = new Vector3(xs[k] * w, DeckY(xs[k] * w, z) + ys[k] * h - (k == 0 || k == xs.Length - 1 ? 0.01f : 0f), z);
            return s;
        }
        int roofSteps = 24;
        for (int i = 0; i < roofSteps; i++)
        {
            float z0 = Mathf.Lerp(roofAft, roofFront, i / (float)roofSteps), z1 = Mathf.Lerp(roofAft, roofFront, (i + 1f) / roofSteps);
            var a = Section(z0); var c = Section(z1);
            for (int k = 0; k + 1 < a.Length; k++)
            {
                var outward = new Vector3(k == 0 ? -1f : k == a.Length - 2 ? 1f : 0f, k == 0 || k == a.Length - 2 ? 0.2f : 1f, 0f);
                b.Quad(k == 0 || k == a.Length - 2 ? M.Wall : M.Gelcoat, a[k], a[k + 1], c[k + 1], c[k], outward);
            }
        }
        var back = Section(roofAft);
        for (int k = 1; k + 1 < back.Length; k++) b.Tri(M.Wall, back[0], back[k], back[k + 1], Vector3.back);
        // windows: along both sides, a little proud of the wall
        const float winAft = -0.6f, winFront = 2.7f; const int panes = 20;
        foreach (float side in new[] { -1f, 1f })
            for (int i = 0; i < panes; i++)
            {
                Vector3 At(float z, float up)
                {
                    var s = Section(z);
                    Vector3 foot = side < 0f ? s[0] : s[6], top = side < 0f ? s[1] : s[5];
                    return Vector3.Lerp(foot, top, up) + new Vector3(side * 0.008f, 0f, 0f);
                }
                float u0 = i / (float)panes, u1 = (i + 1f) / panes;
                float z0 = Mathf.Lerp(winAft, winFront, u0), z1 = Mathf.Lerp(winAft, winFront, u1);
                float Top(float u) => 0.80f - 0.38f * Mathf.InverseLerp(0.65f, 1f, u);
                b.Quad(M.Glass, At(z0, 0.34f), At(z1, 0.34f), At(z1, Top(u1)), At(z0, Top(u0)), new Vector3(side, 0.2f, 0f));
            }
        // companionway door and sliding hatch
        float doorZ = roofAft - 0.006f;
        b.Quad(M.Teak, new Vector3(-0.34f, floorY + 0.12f, doorZ), new Vector3(0.34f, floorY + 0.12f, doorZ),
                       new Vector3(0.34f, deckY + 0.44f, doorZ), new Vector3(-0.34f, deckY + 0.44f, doorZ), Vector3.back);
        Hatch(b, new Vector3(0f, deckY + 0.67f, -0.45f), 0.8f, 0.8f);
        Hatch(b, new Vector3(0f, deckY + 0.68f, 1.5f), 0.6f, 0.6f);

        // ---- wheel, winches
        var pedestal = new Vector3(0f, floorY, -4.25f);
        b.Rod(M.Gelcoat, pedestal, pedestal + Vector3.up * 0.86f, 0.09f, 12);
        var hub = new Vector3(0f, floorY + 0.90f, -4.38f);
        var ring = new List<Vector3>();
        for (int k = 0; k < 32; k++) { float a = 2f * Mathf.PI * k / 32f; ring.Add(hub + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.52f); }
        b.Tube(M.Metal, ring, _ => 0.022f, 8, true);
        for (int k = 0; k < 6; k++) { float a = 2f * Mathf.PI * k / 6f; b.Rod(M.Metal, hub, hub + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.52f, 0.012f, 6); }
        b.Rod(M.Metal, hub, pedestal + Vector3.up * 0.86f, 0.035f);
        foreach (float side in new[] { -1f, 1f })
            foreach (float z in new[] { -2.0f, -3.3f })
            {
                var foot = D(side * (Well(z) + 0.17f), z, 0.02f);
                b.Rod(M.Metal, foot, foot + Vector3.up * 0.16f, 0.085f, 12);
                b.Rod(M.Carbon, foot + Vector3.up * 0.16f, foot + Vector3.up * 0.19f, 0.095f, 12);
            }

        // ---- guard rails: stanchions, two lines, a pulpit at the bow and across the stern
        float[] posts = { -6.45f, -5.0f, -3.5f, -2.0f, -0.5f, 1.0f, 2.5f, 4.0f, 5.3f };
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 Post(float z, float h) => D(side * Mathf.Max(Half(z) - 0.09f, 0.02f), z, h);
            for (int i = 0; i < posts.Length; i++)
            {
                b.Rod(M.Metal, Post(posts[i], 0f), Post(posts[i], 0.62f), 0.016f, 6);
                if (i + 1 >= posts.Length) continue;
                bool stiff = i == 0 || i == posts.Length - 2;       // the pulpits are tube, the rest wire
                b.Rod(M.Metal, Post(posts[i], 0.62f), Post(posts[i + 1], 0.62f), stiff ? 0.016f : 0.007f, 6);
                b.Rod(M.Metal, Post(posts[i], 0.33f), Post(posts[i + 1], 0.33f), 0.006f, 5);
            }
            b.Rod(M.Metal, Post(5.3f, 0.62f), D(0f, zBow - 0.12f, 0.68f), 0.016f, 6);
            b.Rod(M.Metal, D(0f, zBow - 0.12f, 0f), D(0f, zBow - 0.12f, 0.68f), 0.016f, 6);
            b.Rod(M.Metal, Post(-6.45f, 0.62f), D(0f, -6.5f, 0.62f), 0.016f, 6);
        }

        // ---- windows in the topsides
        foreach (float side in new[] { -1f, 1f })
            foreach (float centre in new[] { 2.6f, 1.2f, -2.9f })
            {
                const int parts = 12; const float length = 0.85f;
                for (int i = 0; i < parts; i++)
                {
                    Vector3 At(float u, float top)
                    {
                        float z = centre + (u - 0.5f) * length;
                        float round = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(2f * u - 1f, 4f)));
                        float y = 0.66f + top * 0.085f * round;
                        return new Vector3(side * (HullHalf(v, t, skin, lam, y, z) + 0.006f), y, z);
                    }
                    float u0 = i / (float)parts, u1 = (i + 1f) / parts;
                    b.Quad(M.Glass, At(u0, -1f), At(u1, -1f), At(u1, 1f), At(u0, 1f), new Vector3(side, 0f, 0f));
                }
            }

        b.Make("Hull and deck", root, materials, "SMS Hull");
    }

    static void Coaming(Builder b, float side, float z0, float z1, float w0, float w1, float y0, float y1)
    {
        const float high = 0.14f, wide = 0.16f;
        Vector3 a0 = new Vector3(side * w0, y0, z0), a1 = new Vector3(side * w1, y1, z1);
        Vector3 ta0 = a0 + Vector3.up * high, ta1 = a1 + Vector3.up * high;
        Vector3 to0 = ta0 + new Vector3(side * wide * 0.7f, 0f, 0f), to1 = ta1 + new Vector3(side * wide * 0.7f, 0f, 0f);
        Vector3 o0 = a0 + new Vector3(side * wide, -0.02f, 0f), o1 = a1 + new Vector3(side * wide, -0.02f, 0f);
        b.Quad(M.Wall, a0, a1, ta1, ta0, new Vector3(-side, 0f, 0f));
        b.Quad(M.Teak, ta0, ta1, to1, to0, Vector3.up);
        b.Quad(M.Gelcoat, to0, to1, o1, o0, new Vector3(side, 0.5f, 0f));
    }

    static void Hatch(Builder b, Vector3 centre, float width, float length)
    {
        Vector3 x = Vector3.right * width * 0.5f, z = Vector3.forward * length * 0.5f, y = Vector3.up * 0.025f;
        b.Quad(M.Glass, centre - x - z + y, centre + x - z + y, centre + x + z + y, centre - x + z + y, Vector3.up);
        b.Tube(M.Metal, new[] { centre - x - z + y, centre + x - z + y, centre + x + z + y, centre - x + z + y }, _ => 0.02f, 6, true);
    }

    // half breadth of the hull's surface at this height and z (0 if the line across misses it)
    static float HullHalf(Vector3[] v, int[] t, List<int> skin, float lam, float y, float z)
    {
        float most = 0f;
        foreach (int i in skin)
        {
            Vector3 a = v[t[i]] * lam, c = v[t[i + 1]] * lam, d = v[t[i + 2]] * lam;
            float den = (c.z - d.z) * (a.y - d.y) + (d.y - c.y) * (a.z - d.z);
            if (Mathf.Abs(den) < 1e-9f) continue;
            float l1 = ((c.z - d.z) * (y - d.y) + (d.y - c.y) * (z - d.z)) / den;
            float l2 = ((d.z - a.z) * (y - d.y) + (a.y - d.y) * (z - d.z)) / den;
            float l3 = 1f - l1 - l2;
            if (l1 < -1e-5f || l2 < -1e-5f || l3 < -1e-5f) continue;
            most = Mathf.Max(most, Mathf.Abs(l1 * a.x + l2 * c.x + l3 * d.x));
        }
        return most;
    }

    // the part of a triangle (or polygon) above (or below) a height
    static List<(Vector3 p, Vector3 n)> Clip(List<(Vector3 p, Vector3 n)> poly, float y, bool above)
    {
        var result = new List<(Vector3 p, Vector3 n)>();
        for (int i = 0; i < poly.Count; i++)
        {
            var a = poly[i]; var b = poly[(i + 1) % poly.Count];
            float da = above ? a.p.y - y : y - a.p.y, db = above ? b.p.y - y : y - b.p.y;
            if (da >= 0f) result.Add(a);
            if (da * db < 0f)
            {
                float u = da / (da - db);
                result.Add((Vector3.Lerp(a.p, b.p, u), Vector3.Lerp(a.n, b.n, u).normalized));
            }
        }
        return result;
    }

    // ------------------------------------------------------------------ mast, boom, sail
    // the mast's radius at a height above the deck: straight to 4 m, then tapering to the top
    static float MastRadius(float h) => Mathf.Lerp(MastRadiusFoot, MastRadiusTop, Mathf.InverseLerp(4f, MastHeight, h));

    /// <summary>The mast's mean diameter between two heights above the deck (m), for its wind drag.</summary>
    public static float MeanMastDiameter(float from, float to)
    {
        const int N = 100;
        float sum = 0f;
        for (int i = 0; i < N; i++) sum += 2f * MastRadius(Mathf.Lerp(from, to, (i + 0.5f) / N));
        return sum / N;
    }

    public static Rig MakeRig(Transform root, float deckY, float mastZ)
    {
        var materials = Materials();
        float rake = Mathf.Tan(RakeDeg * Mathf.Deg2Rad);
        // z of the mast's centre and its radius at a height above the deck
        float Centre(float h) => mastZ - rake * h;
        float Radius(float h) => MastRadius(h);

        // ---- mast (its object sits at the deck)
        var mb = new Builder();
        var line = new List<Vector3>();
        int rings = Mathf.CeilToInt((MastHeight + 0.2f) / 0.15f);
        for (int i = 0; i <= rings; i++)
        {
            float h = Mathf.Lerp(-0.2f, MastHeight, i / (float)rings);
            line.Add(new Vector3(0f, h, Centre(h) - mastZ));
        }
        mb.Tube(M.Carbon, line, i => Radius(line[i].y), 16);
        var mast = mb.Make("Mast", root, materials, "SMS Mast").transform;
        mast.localPosition = new Vector3(0f, deckY, mastZ);
        var top = new GameObject("MastTop").transform;
        top.SetParent(mast, false);
        top.localPosition = new Vector3(0f, MastHeight, Centre(MastHeight) - mastZ);

        // ---- boom (its object sits at the gooseneck, pointing aft)
        float neckY = deckY + BoomHeight, neckZ = Centre(BoomHeight) - Radius(BoomHeight) - 0.02f;
        var bb = new Builder();
        var spar = new[] { new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, -BoomLength * 0.5f), new Vector3(0f, 0f, -BoomLength) };
        bb.Tube(M.Carbon, spar, i => i == 1 ? 0.14f : 0.11f, 12);
        bb.Tube(M.Metal, new[] { new Vector3(0f, 0f, -BoomLength), new Vector3(0f, 0f, -BoomLength - 0.05f) }, _ => 0.115f, 12);
        var boom = bb.Make("Boom", root, materials, "SMS Boom").transform;
        boom.localPosition = new Vector3(0f, neckY, neckZ);
        var neck = new GameObject("Gooseneck").transform;
        neck.SetParent(boom, false);

        // ---- sail: rows from the foot to the head, columns from the luff to the leech
        const int up = 22, along = 9;          // coarse on purpose: a 44 x 18 grid made SailCloth unstable (constant jerking, 2026-12-16)
        float tackY = 0.16f;                                   // above the gooseneck (the foot sits on the boom)
        var verts = new Vector3[(up + 1) * (along + 1)];
        var uvs = new Vector2[verts.Length];
        var tris = new List<int>();
        float LuffZ(float y) => Centre(BoomHeight + y) - Radius(BoomHeight + y) - 0.02f;     // world z, y above the gooseneck
        for (int i = 0; i <= up; i++)
        {
            float h = i / (float)up;
            float yLuff = tackY + h * Luff, yLeech = tackY + h * (Luff - 0.12f);            // the head slopes down aft
            float width = Mathf.Lerp(Foot, HeadWidth, h) + Roach * Mathf.Sin(Mathf.PI * h);
            var luff = new Vector3(0f, neckY + yLuff, LuffZ(yLuff));
            var leech = new Vector3(0f, neckY + yLeech, LuffZ(yLeech) - width);
            for (int j = 0; j <= along; j++)
            {
                int k = i * (along + 1) + j;
                verts[k] = Vector3.Lerp(luff, leech, j / (float)along);
                float aft = LuffZ(verts[k].y - neckY) - verts[k].z;
                uvs[k] = new Vector2(aft / TexAft, (verts[k].y - neckY) / TexUp);
            }
        }
        for (int i = 0; i < up; i++)
            for (int j = 0; j < along; j++)
            {
                int a = i * (along + 1) + j, b = a + 1, c = a + along + 1, d = c + 1;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }
        float area = 0f, moment = 0f;
        for (int i = 0; i < tris.Count; i += 3)
        {
            Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]];
            float s = 0.5f * Vector3.Cross(b - a, c - a).magnitude;
            area += s; moment += s * (a.y + b.y + c.y) / 3f;
        }
        var sailMesh = new Mesh { name = "SMS Sail" };
        sailMesh.vertices = verts; sailMesh.uv = uvs; sailMesh.SetTriangles(tris, 0);
        sailMesh.RecalculateNormals(); sailMesh.RecalculateBounds();
        string path = Folder + "/SMS Sail.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(sailMesh, path);
        var sail = new GameObject("Sail");
        sail.transform.SetParent(root, false);
        sail.AddComponent<MeshFilter>().sharedMesh = sailMesh;
        sail.AddComponent<MeshRenderer>().sharedMaterial = SailMaterial();

        return new Rig
        {
            mast = mast, boom = boom, sail = sail.transform, gooseneck = neck, area = area,
            centreHeight = (moment / area - (neckY + tackY)) / Luff,
        };
    }

    static Material SailMaterial()
    {
        const int w = 1024, h = 1792;
        // the logo reads left to right from either side: the texture for the other face is drawn with it mirrored
        Texture2D front = SaveTexture("Sail Starboard", SailPixels(w, h, false), w, h, false);
        Texture2D back = SaveTexture("Sail Port", SailPixels(w, h, true), w, h, false);
        string path = Folder + "/SMS Sail.mat";
        var shader = Shader.Find("Sailing/Two Faced Sail");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        m.shader = shader;
        m.SetTexture("_StarboardMap", front); m.SetTexture("_PortMap", back);
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ textures
    static Texture2D SaveTexture(string name, Color32[] pixels, int w, int h, bool repeat)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.SetPixels32(pixels); tex.Apply();
        string path = Folder + "/SMS " + name + ".png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        imp.anisoLevel = 8; imp.maxTextureSize = 2048; imp.npotScale = TextureImporterNPOTScale.None;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Color32[] TeakPixels(int w, int h)
    {
        // planks running along v (the boat's length), 8 to a tile, with dark caulking between
        var p = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int plank = x * 8 / w;
                float inPlank = x * 8f / w - plank;
                float shade = 0.90f + 0.16f * Mathf.PerlinNoise(plank * 7.3f, 0.5f)
                              + 0.14f * (Mathf.PerlinNoise(x * 0.09f, y * 0.006f + plank) - 0.5f);
                Color c = new Color(0.55f, 0.38f, 0.23f) * shade;
                if (inPlank < 0.07f) c = new Color(0.09f, 0.08f, 0.07f);
                p[y * w + x] = c;
            }
        return p;
    }

    static Color32[] SailPixels(int w, int h, bool mirrorLogo)
    {
        var p = new Color32[w * h];
        // corners in metres (aft of the luff, above the gooseneck)
        Vector2 tack = new Vector2(0f, 0.16f), clew = new Vector2(Foot, 0.16f), head = new Vector2(0f, Luff), peak = new Vector2(HeadWidth, Luff - 0.12f);
        float Width(float y) { float u = Mathf.Clamp01((y - 0.16f) / Luff); return Mathf.Lerp(Foot, HeadWidth, u) + Roach * Mathf.Sin(Mathf.PI * u); }
        Color cloth = new Color(0.90f, 0.90f, 0.875f), dark = new Color(0.30f, 0.32f, 0.35f), navy = new Color(0.07f, 0.11f, 0.24f), red = new Color(0.66f, 0.09f, 0.07f);
        const float logoCentre = 2.55f, logoBase = 7.6f, letterH = 1.45f, letterW = 0.92f, gap = 0.28f, stroke = 0.115f;
        for (int py = 0; py < h; py++)
            for (int px = 0; px < w; px++)
            {
                float aft = (px + 0.5f) / w * TexAft, y = (py + 0.5f) / h * TexUp;
                var at = new Vector2(aft, y);
                float wide = Width(y);
                Color c = cloth * (0.985f + 0.03f * Mathf.PerlinNoise(aft * 3f, y * 3f));
                // panel seams and the radiating yarns of a laminate sail
                if (Mathf.Repeat(y + 0.10f * aft, 1.15f) < 0.025f) c *= 0.90f;
                foreach (var corner in new[] { tack, clew, peak })
                {
                    Vector2 d = at - corner; float r = d.magnitude, a = Mathf.Atan2(d.y, d.x);
                    if (r > 0.05f && r < 6f && Mathf.Repeat(a * 9f, 1f) < 0.05f) c = Color.Lerp(c, dark, 0.14f * (1f - r / 6f));
                    float patch = corner == peak ? 1.1f : 0.95f;
                    float scallop = 1f + 0.18f * Mathf.Cos(a * 14f);
                    if (r < patch * scallop) c = Color.Lerp(c, dark, r < patch * 0.6f ? 0.45f : 0.25f);
                }
                if ((at - head).magnitude < 0.7f) c = Color.Lerp(c, dark, 0.35f);
                // batten pockets, from the leech to the luff
                for (int k = 1; k <= 5; k++)
                {
                    float line = k * Luff / 6f - 0.05f * (wide - aft);
                    if (Mathf.Abs(y - line) < 0.05f) c = Color.Lerp(c, dark, 0.38f);
                }
                // draft stripes
                foreach (float share in new[] { 0.30f, 0.79f })
                    if (Mathf.Abs(y - share * Luff - 0.12f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(aft / wide))) < 0.045f) c = navy;
                // tapes along the luff, foot and leech
                if (aft < 0.14f || y < 0.28f || aft > wide - 0.07f) c = Color.Lerp(c, dark, 0.5f);
                // the name
                float x = (aft - logoCentre) * (mirrorLogo ? -1f : 1f);
                float total = 3f * letterW + 2f * gap;
                float lx = x + total * 0.5f, ly = y - logoBase;
                if (lx > -0.2f && lx < total + 0.2f && ly > -0.2f && ly < letterH + 0.2f)
                {
                    int letter = Mathf.Clamp(Mathf.FloorToInt((lx + gap * 0.5f) / (letterW + gap)), 0, 2);
                    var q = new Vector2((lx - letter * (letterW + gap)) / letterW, ly / letterH);
                    if (InLetter(letter == 1, q, letterW, letterH, stroke)) c = navy;
                }
                if (Mathf.Abs(y - (logoBase - 0.35f)) < 0.09f && Mathf.Abs(aft - logoCentre) < total * 0.5f) c = red;
                c.a = 1f;
                p[py * w + px] = c;
            }
        return p;
    }

    // the letters S and M as thick strokes on a unit square
    static bool InLetter(bool m, Vector2 q, float width, float height, float stroke)
    {
        Vector2[] path = m
            ? new[] { new Vector2(0f, 0f), new Vector2(0.06f, 1f), new Vector2(0.5f, 0.42f), new Vector2(0.94f, 1f), new Vector2(1f, 0f) }
            : new[] { new Vector2(0.97f, 0.80f), new Vector2(0.75f, 0.98f), new Vector2(0.30f, 1f), new Vector2(0.05f, 0.82f), new Vector2(0.06f, 0.62f), new Vector2(0.28f, 0.52f),
                      new Vector2(0.74f, 0.47f), new Vector2(0.95f, 0.35f), new Vector2(0.95f, 0.17f), new Vector2(0.72f, 0.01f), new Vector2(0.26f, 0f), new Vector2(0.02f, 0.19f) };
        var p = new Vector2(q.x * width, q.y * height);
        for (int i = 0; i + 1 < path.Length; i++)
        {
            Vector2 a = new Vector2(path[i].x * width, path[i].y * height), b = new Vector2(path[i + 1].x * width, path[i + 1].y * height);
            float u = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
            if ((p - a - (b - a) * u).magnitude < stroke) return true;
        }
        return false;
    }
}
