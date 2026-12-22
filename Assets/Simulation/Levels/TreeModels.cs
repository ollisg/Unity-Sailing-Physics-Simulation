using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The trees of the archipelago as meshes and one leaf texture, made in code when a level asks for them (LevelTrees): Scots
/// pine, Norway spruce and silver birch, a few shapes of each. A picture only; every size and colour here is chosen by eye.
///  - A crown is made of flat cards that show a tuft of needles or a spray of leaves (the texture's tiles). The cards'
///    normals point out of the crown, so it is lit as one soft volume and not as single cards.
///  - Each shape is made twice from the same plan: near (all cards) and mid (fewer, larger cards and a plainer trunk).
///    The far picture is drawn from the near mesh by LevelTrees.
/// Vertex colour: rgb = tint with the shade inside the crown, a = how much the wind moves the point (0 trunk, 1 twig ends).
/// </summary>
public static class TreeModels
{
    public enum Species { Pine, Spruce, Birch }

    public class Shape
    {
        public Species species;
        public Mesh near, mid;
        public float height;    // m, at scale 1
    }

    /// <summary>Shapes of each species.</summary>
    public const int Variants = 3;

    // the texture: four square tiles side by side
    const int Tile = 256;
    const int PineTile = 0, SpruceTile = 1, BirchTile = 2, BarkTile = 3;

    /// <summary>All shapes: the species in order, Variants of each.</summary>
    public static Shape[] Make()
    {
        var shapes = new List<Shape>();
        for (int s = 0; s < 3; s++)
        for (int v = 0; v < Variants; v++)
        {
            var species = (Species)s;
            int seed = 101 + 17 * s + 5 * v;
            var shape = new Shape { species = species };
            shape.near = Build(species, seed, false, out shape.height);
            shape.mid = Build(species, seed, true, out _);
            shapes.Add(shape);
        }
        return shapes.ToArray();
    }

    static Mesh Build(Species species, int seed, bool mid, out float height)
    {
        var b = new Builder { r = new System.Random(seed), mid = mid };
        switch (species)
        {
            case Species.Pine: height = Pine(b); break;
            case Species.Spruce: height = Spruce(b); break;
            default: height = Birch(b); break;
        }
        return b.ToMesh(species + (mid ? " mid" : " near"));
    }

    // ---------------------------------------------------------------- the three trees

    // A tall bare trunk, grey below and orange above, with flat clumps of needles at the ends of a few crooked limbs.
    static float Pine(Builder b)
    {
        float h = b.Range(13.5f, 16.5f);
        Vector3 lean = new Vector3(b.Range(-0.7f, 0.7f), 0f, b.Range(-0.7f, 0.7f));
        Vector3 Trunk(float t) => new Vector3(0f, h * t, 0f) + lean * (t * t) + new Vector3(Mathf.Sin(t * 5f + h) * 0.12f, 0f, Mathf.Cos(t * 4f + h) * 0.12f) * t;
        Color low = new Color(0.36f, 0.30f, 0.26f), high = new Color(0.72f, 0.42f, 0.24f);
        b.Trunk(Trunk, 0.21f, 0.05f, 0.94f, t => Color.Lerp(low, high, Mathf.InverseLerp(0.25f, 0.5f, t)), 0f);

        int clumps = 11;
        float turn = b.Range(0f, 360f), crown = b.Range(0.46f, 0.56f);
        for (int i = 0; i < clumps; i++)
        {
            float u = i / (clumps - 1f);                       // 0 lowest limb, 1 the top
            float t = Mathf.Lerp(crown, 0.95f, u);
            turn += 137.5f + b.Range(-25f, 25f);
            float reach = Mathf.Lerp(2.5f, 0.15f, Mathf.Pow(u, 1.6f)) * b.Range(0.7f, 1.15f);
            Vector3 from = Trunk(t - 0.05f * (1f - u));
            Vector3 at = Trunk(t) + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * reach + Vector3.up * b.Range(0.1f, 0.7f);
            b.Limb(from, at, 0.075f, 0.03f, high * 0.85f);
            float wide = Mathf.Lerp(1.55f, 1.15f, u) * b.Range(0.85f, 1.15f);
            var size = new Vector3(wide, wide * 0.55f, wide);
            b.Clump(at, size, 30, 1.35f, PineTile, new Color(0.86f, 1f, 0.92f), Trunk(0.75f), 0.55f);
        }
        // a few dead stubs below the crown
        for (int i = 0; i < 4; i++)
        {
            Vector3 p = Trunk(b.Range(0.25f, crown));
            Vector3 d = Quaternion.Euler(0f, b.Range(0f, 360f), 0f) * new Vector3(0f, 0.15f, 1f);
            if (!b.mid) b.Limb(p, p + d * b.Range(0.4f, 1f), 0.03f, 0.012f, low);
        }
        return h;
    }

    // A narrow cone of drooping branches in rings, nearly down to the ground.
    static float Spruce(Builder b)
    {
        float h = b.Range(15f, 18.5f), foot = b.Range(0.05f, 0.1f), wide = b.Range(2.3f, 2.9f);
        Vector3 Trunk(float t) => new Vector3(0f, h * t, 0f);
        b.Trunk(Trunk, 0.22f, 0.02f, 0.99f, t => Color.Lerp(new Color(0.34f, 0.26f, 0.21f), new Color(0.13f, 0.12f, 0.09f), t * 8f), 0f);   // in the crown's shade
        int rings = b.mid ? 15 : 32;
        for (int i = 0; i < rings; i++)
        {
            float u = 1f - Mathf.Pow(1f - (i + 0.5f) / rings, 1.35f);      // closer together towards the top
            float y = h * Mathf.Lerp(foot, 0.985f, u);
            float reach = wide * Mathf.Pow(1f - u, 0.85f) + 0.22f;
            int n = b.mid ? (u < 0.7f ? 5 : 3) : (u < 0.7f ? 8 : 5);
            float first = b.Range(0f, 360f);
            for (int k = 0; k < n; k++)
            {
                float yaw = first + 360f * (k + b.Range(-0.25f, 0.25f)) / n;
                float len = reach * b.Range(0.7f, 1.2f);
                // low branches hang, the top ones reach up
                float rise = Mathf.Lerp(-0.42f, 0.55f, Mathf.Pow(u, 2.2f)) + b.Range(-0.08f, 0.08f);
                b.Branch(new Vector3(0f, y + b.Range(-0.15f, 0.15f), 0f), yaw, len, rise, (b.mid ? 1.5f : 0.95f) * Mathf.Lerp(1.05f, 0.75f, u), SpruceTile,
                         Color.Lerp(new Color(0.80f, 0.92f, 0.86f), new Color(1f, 1f, 0.92f), u));
            }
        }
        // the leading shoot
        b.Card(new Vector3(0f, h - 0.35f, 0f), Vector3.right, Vector3.up, 0.3f, 0.6f, Vector3.up, Color.white, SpruceTile, 0.4f);
        b.Card(new Vector3(0f, h - 0.35f, 0f), Vector3.forward, Vector3.up, 0.3f, 0.6f, Vector3.up, Color.white, SpruceTile, 0.4f);
        return h;
    }

    // A white, slightly crooked trunk with rising limbs and an airy, hanging crown.
    static float Birch(Builder b)
    {
        float h = b.Range(12.5f, 16f);
        Vector3 lean = new Vector3(b.Range(-0.6f, 0.6f), 0f, b.Range(-0.6f, 0.6f));
        Vector3 Trunk(float t) => new Vector3(0f, h * t, 0f) + lean * t * t;
        Color white = new Color(1f, 0.99f, 0.95f);
        b.Trunk(Trunk, 0.15f, 0.02f, 0.93f, t => Color.Lerp(white, new Color(0.45f, 0.38f, 0.34f), Mathf.InverseLerp(0.6f, 0.9f, t)), 1f);
        int limbs = 13;
        float turn = b.Range(0f, 360f);
        for (int i = 0; i < limbs; i++)
        {
            float u = i / (limbs - 1f), t = Mathf.Lerp(0.27f, 0.9f, u);
            turn += 137.5f + b.Range(-20f, 20f);
            float round = Mathf.Sin(Mathf.PI * Mathf.Lerp(0.22f, 0.93f, u));     // widest in the lower middle
            float reach = 2.25f * round * b.Range(0.75f, 1.1f);
            Vector3 from = Trunk(t);
            Vector3 at = from + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * reach + Vector3.up * (0.5f + 0.35f * reach);
            b.Limb(from, at, 0.04f, 0.012f, new Color(0.55f, 0.48f, 0.43f));
            float wide = Mathf.Lerp(0.95f, 1.5f, round) * b.Range(0.9f, 1.1f);
            b.Clump(at + Vector3.down * 0.35f, new Vector3(wide, wide * 1.05f, wide), 24, 1.3f, BirchTile, Color.white, Trunk(0.6f), 0.35f);
        }
        return h;
    }

    // ---------------------------------------------------------------- mesh parts

    class Builder
    {
        public System.Random r;
        public bool mid;
        readonly List<Vector3> _p = new List<Vector3>();
        readonly List<Vector3> _n = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<Color32> _c = new List<Color32>();
        readonly List<int> _t = new List<int>();

        public float Range(float a, float b) => a + (b - a) * (float)r.NextDouble();

        Vector3 InBall()
        {
            for (;;)
            {
                var v = new Vector3(Range(-1f, 1f), Range(-1f, 1f), Range(-1f, 1f));
                if (v.sqrMagnitude <= 1f) return v;
            }
        }

        static Vector2 InTile(int tile, float u, float v)
        {
            const float inset = 0.012f;      // keeps the smaller mips from reading the next tile
            return new Vector2((tile + Mathf.Lerp(inset, 1f - inset, u)) / 4f, Mathf.Lerp(inset, 1f - inset, v));
        }

        void Vertex(Vector3 p, Vector3 n, Vector2 uv, Color c, float sway)
        {
            _p.Add(p); _n.Add(n); _uv.Add(uv);
            c.a = sway;
            _c.Add(c);
        }

        void Quad(int first)
        {
            _t.Add(first); _t.Add(first + 1); _t.Add(first + 2);
            _t.Add(first); _t.Add(first + 2); _t.Add(first + 3);
        }

        /// <summary>A card of half sizes w, h around a point.</summary>
        public void Card(Vector3 at, Vector3 right, Vector3 up, float w, float h, Vector3 normal, Color tint, int tile, float sway)
        {
            int k = _p.Count;
            Vertex(at - right * w - up * h, normal, InTile(tile, 0f, 0f), tint, sway);
            Vertex(at - right * w + up * h, normal, InTile(tile, 0f, 1f), tint, sway);
            Vertex(at + right * w + up * h, normal, InTile(tile, 1f, 1f), tint, sway);
            Vertex(at + right * w - up * h, normal, InTile(tile, 1f, 0f), tint, sway);
            Quad(k);
        }

        /// <summary>A cloud of cards in an ellipsoid; darker towards its inside, its underside and the crown's middle.</summary>
        public void Clump(Vector3 at, Vector3 size, int cards, float cardSize, int tile, Color tint, Vector3 crown, float sway)
        {
            float half = 0.5f * cardSize;
            if (mid) { cards = Mathf.Max(4, cards / 5); half *= 1.75f; size *= 0.8f; }
            for (int i = 0; i < cards; i++)
            {
                Vector3 q = InBall();
                q = q.normalized * Mathf.Pow(q.magnitude, 0.45f);       // mostly near the outside
                Vector3 p = at + Vector3.Scale(q, size);
                Vector3 face = (q + 0.7f * InBall()).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, face);
                side = side.sqrMagnitude < 1e-4f ? Vector3.right : side.normalized;
                // the leaves hang: the card's up stays near the world's
                Vector3 up = Vector3.Cross(face, side);
                float s = half * Range(0.75f, 1.2f);
                Vector3 n = (q * 0.8f + (p - crown).normalized * 0.6f + Vector3.up * 0.35f).normalized;
                float shade = Mathf.Lerp(0.5f, 1.04f, Mathf.Clamp01(0.5f + 0.42f * q.y + 0.16f * q.magnitude)) * Range(0.9f, 1.08f);
                Card(p, side, up, s, s, n, tint * shade, tile, sway);
            }
        }

        /// <summary>A spruce branch: a flat spray and a hanging one along it, bent down towards the tip.</summary>
        public void Branch(Vector3 root, float yaw, float len, float rise, float width, int tile, Color tint)
        {
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            Vector3 outward = q * Vector3.forward, side = q * Vector3.right;
            Vector3 a = root + outward * 0.05f;
            Vector3 m = root + outward * (0.55f * len) + Vector3.up * (0.55f * len * rise);
            Vector3 e = root + outward * len + Vector3.up * (len * rise * 0.8f);
            for (int k = 0; k < 2; k++)
            {
                bool flat = k == 0;
                Vector3 across = flat ? side * (0.5f * width) : Vector3.up * (0.36f * width);
                Vector3 hang = flat ? Vector3.zero : Vector3.down * (0.2f * width);
                Vector3 n = flat ? (Vector3.up * 0.9f + outward * 0.7f).normalized : (outward + Vector3.up * 0.45f).normalized;
                int i = _p.Count;
                float dark = 0.42f, light = Range(0.88f, 1.08f);
                Vertex(a - across + hang, n, InTile(tile, 0f, 0f), tint * dark, 0f);
                Vertex(a + across + hang, n, InTile(tile, 1f, 0f), tint * dark, 0f);
                Vertex(m - across + hang, n, InTile(tile, 0f, 0.55f), tint * (0.8f * light), 0.2f);
                Vertex(m + across + hang, n, InTile(tile, 1f, 0.55f), tint * (0.8f * light), 0.2f);
                Vertex(e - across + hang, n, InTile(tile, 0f, 1f), tint * light, 0.45f);
                Vertex(e + across + hang, n, InTile(tile, 1f, 1f), tint * light, 0.45f);
                for (int j = 0; j < 2; j++)
                {
                    int o = i + 2 * j;
                    _t.Add(o); _t.Add(o + 2); _t.Add(o + 3);
                    _t.Add(o); _t.Add(o + 3); _t.Add(o + 1);
                }
            }
        }

        /// <summary>A round trunk along a curve, thinning upwards. bark: 0 the rough half of the tile, 1 the birch half.</summary>
        public void Trunk(System.Func<float, Vector3> curve, float r0, float r1, float top, System.Func<float, Color> tint, float bark)
        {
            int sides = mid ? 4 : 8, rings = mid ? 4 : 9;
            float length = curve(top).y;
            int k = _p.Count;
            for (int i = 0; i <= rings; i++)
            {
                float t = top * i / rings;
                float radius = Mathf.Lerp(r0, r1, i / (float)rings) + (i == 0 ? 0.35f * r0 : 0f);
                Vector3 c = curve(t) + (i == 0 ? Vector3.down * 0.5f : Vector3.zero);     // into the ground
                for (int j = 0; j <= sides; j++)
                {
                    float a = 2f * Mathf.PI * j / sides;
                    var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    // the tile is not repeated: up and down along it, mirrored, every 3 m
                    float v = Mathf.PingPong(t * length / 3f, 1f);
                    Vertex(c + d * radius, d, InTile(BarkTile, 0.5f * bark + 0.03f + 0.44f * j / sides, v), tint(t), 0f);
                }
            }
            for (int i = 0; i < rings; i++)
            for (int j = 0; j < sides; j++)
            {
                int o = k + i * (sides + 1) + j, u = o + sides + 1;
                _t.Add(o); _t.Add(u); _t.Add(u + 1);
                _t.Add(o); _t.Add(u + 1); _t.Add(o + 1);
            }
        }

        /// <summary>A thin limb: three sides, straight.</summary>
        public void Limb(Vector3 from, Vector3 to, float r0, float r1, Color tint)
        {
            if (mid && r0 < 0.05f) return;
            Vector3 d = (to - from).normalized;
            Vector3 a = Vector3.Cross(d, Vector3.up);
            a = a.sqrMagnitude < 1e-4f ? Vector3.right : a.normalized;
            Vector3 b = Vector3.Cross(d, a);
            int k = _p.Count;
            for (int i = 0; i < 2; i++)
            for (int j = 0; j < 3; j++)
            {
                float w = 2f * Mathf.PI * j / 3f;
                Vector3 n = a * Mathf.Cos(w) + b * Mathf.Sin(w);
                Vertex((i == 0 ? from : to) + n * (i == 0 ? r0 : r1), n, InTile(BarkTile, 0.05f + 0.13f * j, i * 0.5f), tint, 0f);
            }
            for (int j = 0; j < 3; j++)
            {
                int o = k + j, p = k + (j + 1) % 3;
                _t.Add(o); _t.Add(o + 3); _t.Add(p + 3);
                _t.Add(o); _t.Add(p + 3); _t.Add(p);
            }
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            m.SetVertices(_p); m.SetNormals(_n); m.SetUVs(0, _uv); m.SetColors(_c);
            m.SetTriangles(_t, 0);
            m.RecalculateBounds();
            m.UploadMeshData(false);
            return m;
        }
    }

    // ---------------------------------------------------------------- the texture

    /// <summary>The needles, leaves and bark: 4 tiles of 256 pixels, alpha = where there is leaf.</summary>
    public static Texture2D MakeTexture()
    {
        var px = new Color32[4 * Tile * Tile];
        var rnd = new System.Random(7);
        float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
        // what the empty parts blend to in the smaller mips
        Color32[] back = { new Color32(50, 74, 38, 0), new Color32(32, 54, 34, 0), new Color32(88, 116, 44, 0), new Color32(120, 110, 100, 255) };
        for (int y = 0; y < Tile; y++)
        for (int x = 0; x < 4 * Tile; x++) px[y * 4 * Tile + x] = back[x / Tile];

        void Dot(int tile, float x, float y, float radius, Color c)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(x - radius)), x1 = Mathf.Min(Tile - 1, Mathf.CeilToInt(x + radius));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(y - radius)), y1 = Mathf.Min(Tile - 1, Mathf.CeilToInt(y + radius));
            for (int j = y0; j <= y1; j++)
            for (int i = x0; i <= x1; i++)
            {
                float a = Mathf.Clamp01(radius + 0.5f - Mathf.Sqrt((i - x) * (i - x) + (j - y) * (j - y)));
                if (a <= 0f) continue;
                int k = j * 4 * Tile + tile * Tile + i;
                Color old = px[k];
                Color mix = Color.Lerp(old, c, a);
                mix.a = Mathf.Max(old.a, a);
                px[k] = mix;
            }
        }
        void Line(int tile, Vector2 a, Vector2 b, float w0, float w1, Color c0, Color c1)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude));
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                Vector2 p = Vector2.Lerp(a, b, t);
                Dot(tile, p.x, p.y, Mathf.Lerp(w0, w1, t), Color.Lerp(c0, c1, t));
            }
        }
        static Vector2 Dir(float deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));
        static Color Rgb(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);

        // pine: tufts of long needles fanning up and out, thick in the middle of the tile
        for (int i = 0; i < 46; i++)
        {
            Vector2 o = Dir(R(0f, 360f)) * (Mathf.Sqrt(R(0f, 1f)) * 82f);
            Vector2 at = new Vector2(128f, 122f) + new Vector2(o.x, o.y * 0.8f);
            float light = Mathf.Lerp(0.62f, 1.12f, i / 45f);           // the later ones lie on top
            Line(PineTile, at - Dir(90f + R(-50f, 50f)) * 22f, at, 1.6f, 1.2f, Rgb(92, 66, 44), Rgb(110, 84, 50));
            for (int k = 0; k < 34; k++)
            {
                float l = R(20f, 36f);
                Color c = Color.Lerp(Rgb(42, 68, 40), Rgb(104, 132, 66), R(0f, 1f)) * light;
                Line(PineTile, at, at + Dir(90f + R(-125f, 125f)) * l, 1.15f, 0.6f, c * 0.75f, c);
            }
        }

        // spruce: a branch seen from above, the root at the bottom; side twigs with short needles, narrowing to the tip
        for (int pass = 0; pass < 2; pass++)
        for (int i = 0; i < 34; i++)
        {
            float t = i / 33f, y = Mathf.Lerp(4f, 236f, t);
            for (int s = -1; s <= 1; s += 2)
            {
                float l = Mathf.Lerp(118f, 20f, Mathf.Pow(t, 1.25f)) * R(0.72f, 1f) * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(t * 6f));
                Vector2 a = new Vector2(128f, y), d = Dir(90f - s * R(48f, 68f)), b = a + d * l;
                b.y = Mathf.Min(b.y, 250f);
                float light = pass == 0 ? 0.6f : R(0.82f, 1.12f);
                Line(SpruceTile, a, b, 1.3f, 0.8f, Rgb(70, 52, 36) * light, Rgb(66, 84, 48) * light);
                int n = Mathf.CeilToInt(l / 2.4f);
                for (int k = 0; k < n; k++)
                {
                    Vector2 q = Vector2.Lerp(a, b, k / (float)n);
                    Color c = Color.Lerp(Rgb(24, 48, 32), Rgb(66, 98, 54), R(0f, 1f)) * light;
                    float w = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                    Line(SpruceTile, q, q + Dir(w + R(25f, 60f)) * R(6f, 11f), 1.1f, 0.6f, c * 0.8f, c);
                    Line(SpruceTile, q, q + Dir(w - R(25f, 60f)) * R(6f, 11f), 1.1f, 0.6f, c * 0.8f, c);
                }
            }
        }

        // birch: thin hanging twigs with small leaves
        for (int i = 0; i < 30; i++)
        {
            Vector2 o = Dir(R(0f, 360f)) * (Mathf.Sqrt(R(0f, 1f)) * 84f);
            Vector2 a = new Vector2(128f + o.x, 158f + 0.75f * o.y), b = a + new Vector2(R(-26f, 26f), -R(50f, 88f));
            b.y = Mathf.Max(b.y, 10f);
            Line(BirchTile, a, b, 1.1f, 0.6f, Rgb(84, 62, 48), Rgb(100, 82, 54));
            float light = Mathf.Lerp(0.66f, 1.1f, i / 29f);
            for (int k = 0; k < 26; k++)
            {
                Vector2 q = Vector2.Lerp(a, b, R(0f, 1f)) + Dir(R(0f, 360f)) * R(2f, 13f);
                Color c = Color.Lerp(Rgb(70, 100, 36), Rgb(142, 166, 66), R(0f, 1f)) * light;
                Vector2 d = Dir(R(200f, 340f)) * R(3f, 5f);
                Line(BirchTile, q, q + d, 3.4f, 1.2f, c, c * 0.95f);
            }
        }

        // bark: left half rough plates (tinted by the vertices), right half white with dark dashes
        for (int y = 0; y < Tile; y++)
        for (int x = 0; x < Tile; x++)
        {
            bool birch = x >= Tile / 2;
            float g = birch ? 0.84f + 0.08f * Mathf.PerlinNoise(x * 0.05f, y * 0.3f)
                            : 0.55f + 0.6f * Mathf.PerlinNoise(x * 0.16f, y * 0.045f);
            px[y * 4 * Tile + BarkTile * Tile + x] = new Color(g, g, g, 1f);
        }
        for (int i = 0; i < 60; i++)
        {
            float x = R(132f, 250f), y = R(4f, 250f), l = R(4f, 22f);
            Line(BarkTile, new Vector2(x, y), new Vector2(Mathf.Min(x + l, 253f), y + R(-1.5f, 1.5f)), R(0.7f, 2.2f), 0.5f, Rgb(44, 38, 36), Rgb(80, 72, 68));
        }

        var tex = new Texture2D(4 * Tile, Tile, TextureFormat.RGBA32, 6, false)   // six mips: the tiles do not run together
        {
            name = "Tree leaves", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 2, hideFlags = HideFlags.DontSave
        };
        tex.SetPixels32(px);
        tex.Apply(true, false);
        return tex;
    }
}
