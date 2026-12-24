using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Gulls round the boat: some glide and flap about it, some sit on the water and fly up when it comes close. Picture only.
///
/// Each bird is a few numbers moved here every frame. It flies at its own airspeed through the moving air, so it is swept along
/// downwind and hangs nearly still when it heads into a fresh wind, and it banks as its turn asks: tan(bank) = v ω / g. Going
/// up it flaps, going down it glides. All of them are one small mesh made here at start, drawn in one call; the wings are
/// bent in the shader (Resources/Gull.shader). Airspeed about a herring gull's (some 9 to 11 m/s), the rest chosen by eye.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Gulls")]
public class Gulls : MonoBehaviour
{
    [Tooltip("Birds in the air at the start.")]
    [Range(0, 60)] public int flying = 9;
    [Tooltip("Birds sitting on the water at the start.")]
    [Range(0, 30)] public int sitting = 5;
    [Tooltip("How far from the boat they keep (m).")]
    [Min(20f)] public float range = 85f;
    [Tooltip("A sitting bird flies up when the boat is this near (m).")]
    [Min(0f)] public float shy = 13f;
    [Tooltip("Wingspan (m). A herring gull's is about 1.4.")]
    [Min(0.1f)] public float wingspan = 1.4f;

    struct Bird
    {
        public Vector3 at, goal;
        public float yaw, turn, bank, pitch, climb, speed, phase, beat, flap, fold, size, wait;
        public bool sits, lands;
    }
    struct Drawn { public Vector3 at; public float yaw, pitch, bank, phase, flap, fold, size, pad0, pad1; }

    Bird[] _b;
    Drawn[] _d;
    GraphicsBuffer _buffer;
    Material _mat;
    Mesh _mesh;
    Transform _boat;
    GerstnerWaveController _sea;
    readonly System.Random _rnd = new System.Random(5);      // its own: Unity's shared one also picks the sea's seed
    float Rnd(float lo, float hi) => lo + (hi - lo) * (float)_rnd.NextDouble();

    void Start()
    {
        var sh = Resources.Load<Shader>("Gull");
        int n = flying + sitting;
        if (sh == null || n == 0 || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { enabled = false; return; }
        _sea = FindAnyObjectByType<GerstnerWaveController>();
        _mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
        _mesh = MakeMesh();
        _buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, n, 48);
        _mat.SetBuffer("_Gulls", _buffer);
        _b = new Bird[n]; _d = new Drawn[n];
        Vector3 centre = Centre();
        for (int i = 0; i < n; i++)
        {
            ref Bird b = ref _b[i];
            float a = Rnd(0f, 6.283f), r = Rnd(0.35f, 1f) * range;
            b.sits = i >= flying;
            b.at = centre + new Vector3(Mathf.Cos(a) * r, b.sits ? 0f : Rnd(5f, 22f), Mathf.Sin(a) * r);
            if (b.sits && !Afloat(b.at)) b.sits = false;
            b.fold = b.sits ? 1f : 0f;
            b.yaw = Rnd(-180f, 180f); b.speed = Rnd(8.5f, 11f); b.beat = Rnd(2.5f, 3.2f); b.phase = Rnd(0f, 6.283f);
            b.size = wingspan * Rnd(0.88f, 1.08f);
            b.wait = Rnd(15f, 90f);
            NewGoal(ref b, centre);
        }
    }

    void OnDestroy()
    {
        _buffer?.Dispose();
        if (_mat != null) Destroy(_mat);
        if (_mesh != null) Destroy(_mesh);
    }

    Vector3 Centre()
    {
        if (_boat == null || !_boat.gameObject.activeInHierarchy)
        {
            var hull = FindAnyObjectByType<HullBuoyancy>();
            _boat = hull != null ? hull.transform : Camera.main != null ? Camera.main.transform : transform;
        }
        Vector3 c = _boat.position; c.y = _sea != null ? _sea.BaseHeight : 0f;
        return c;
    }

    // water under it, deep enough to be clear of the shore
    static bool Afloat(Vector3 p) => Seabed.Active == null || Seabed.Active.BottomY(p.x, p.z) < p.y - 1.5f;

    void NewGoal(ref Bird b, Vector3 centre)
    {
        float a = Rnd(0f, 6.283f), r = Mathf.Sqrt(Rnd(0.02f, 1f)) * range;
        b.goal = new Vector3(Mathf.Cos(a) * r, Rnd(3.5f, 9f) + Rnd(0f, 1f) * Rnd(0f, 18f), Mathf.Sin(a) * r);     // from the boat
        b.lands = r > 2f * shy && Rnd(0f, 1f) < 0.12f && Afloat(centre + new Vector3(b.goal.x, 0f, b.goal.z));
    }

    void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.1f);
        Vector3 centre = Centre();
        Vector3 wind = WeatherController.Instance != null ? WeatherController.Instance.WindVector * 0.8f : Vector3.zero;   // slower near the water
        if (dt > 0f) for (int i = 0; i < _b.Length; i++) Move(ref _b[i], centre, wind, dt);
        for (int i = 0; i < _b.Length; i++)
        {
            ref Bird b = ref _b[i];
            _d[i] = new Drawn { at = b.at, yaw = b.yaw * Mathf.Deg2Rad, pitch = b.pitch * Mathf.Deg2Rad, bank = b.bank * Mathf.Deg2Rad, phase = b.phase, flap = b.flap, fold = b.fold, size = b.size };
        }
        _buffer.SetData(_d);
        // not limited to one camera: with RenderParams.camera set nothing is drawn in the Editor (LevelTrees)
        Graphics.RenderMeshPrimitives(new RenderParams(_mat) { worldBounds = new Bounds(centre, Vector3.one * (6f * range)), shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false },
                                      _mesh, 0, _b.Length);
    }

    void Move(ref Bird b, Vector3 centre, Vector3 wind, float dt)
    {
        Vector3 off = b.at - centre; off.y = 0f;
        float away = off.magnitude;
        b.wait -= dt;
        if (away > 3f * range)                                       // left behind, or the boat was moved: in again from the edge
        {
            float a = Rnd(0f, 6.283f);
            b.at = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (1.6f * range) + Vector3.up * Rnd(8f, 20f);
            b.sits = false; NewGoal(ref b, centre);
            return;
        }
        if (b.sits)
        {
            b.fold = Mathf.MoveTowards(b.fold, 1f, dt * 1.5f); b.flap = Mathf.MoveTowards(b.flap, 0f, dt * 3f);
            b.pitch = Mathf.Lerp(b.pitch, 0f, dt * 4f); b.bank = Mathf.Lerp(b.bank, 0f, dt * 4f);
            Vector3 drift = Vector3.zero;
            float water = _sea != null ? _sea.SampleWater(b.at, out drift) : centre.y;
            b.at += (new Vector3(drift.x, 0f, drift.z) + wind * 0.02f) * dt;
            b.at.y = Mathf.Lerp(b.at.y, water + 0.03f * b.size, 1f - Mathf.Exp(-12f * dt));
            float into = Mathf.Atan2(-wind.x, -wind.z) * Mathf.Rad2Deg;     // sits with its beak to the wind
            b.yaw = Mathf.LerpAngle(b.yaw, into + 20f * Mathf.Sin(b.phase), dt * 0.4f);
            if (away < shy || b.wait <= 0f)
            {
                b.sits = false; b.wait = Rnd(25f, 80f); NewGoal(ref b, centre); b.lands = false;
                b.climb = 1.2f;
                if (away < shy) b.goal = off.normalized * (0.8f * range) + Vector3.up * Rnd(6f, 14f);
            }
            return;
        }

        b.fold = Mathf.MoveTowards(b.fold, 0f, dt * 3f);
        Vector3 to = centre + b.goal - b.at;
        float far = new Vector2(to.x, to.z).magnitude;
        if (far < 9f || b.wait <= 0f) { if (!b.lands) { NewGoal(ref b, centre); b.wait = Rnd(8f, 22f); } }
        // the rig is in the way: round it and over it
        Vector3 want = new Vector3(to.x, 0f, to.z) / Mathf.Max(far, 0.1f);
        if (away < 11f && b.at.y < centre.y + 9f) want = (want + off.normalized * 2.5f * (1f - away / 11f)).normalized;
        Vector3 air = want * b.speed - wind;                         // points so that the wind sweeps it where it wants to go
        float err = Mathf.DeltaAngle(b.yaw, Mathf.Atan2(air.x, air.z) * Mathf.Rad2Deg);
        b.turn = Mathf.Lerp(b.turn, Mathf.Clamp(err * 1.1f, -52f, 52f), 1f - Mathf.Exp(-2.2f * dt));
        b.yaw += b.turn * dt;
        b.bank = Mathf.Atan(b.speed * b.turn * Mathf.Deg2Rad / Physics.gravity.magnitude) * Mathf.Rad2Deg;

        float low = centre.y + 1.2f;
        if (Seabed.Active != null) low = Mathf.Max(low, Seabed.Active.BottomY(b.at.x, b.at.z) + 9f);      // over the trees
        float height = b.lands ? centre.y + Mathf.Clamp(far * 0.16f - 0.6f, 0f, 9f) : Mathf.Max(centre.y + b.goal.y, low);
        float climb = Mathf.Clamp((height - b.at.y) * 0.45f, -1.7f, 1.4f);
        b.climb = Mathf.Lerp(b.climb, climb, 1f - Mathf.Exp(-1.6f * dt));
        float slow = b.lands ? Mathf.Clamp(far / 18f, 0.45f, 1f) : 1f;
        Vector3 fwd = new Vector3(Mathf.Sin(b.yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(b.yaw * Mathf.Deg2Rad));
        b.at += (fwd * (b.speed * slow) + wind + Vector3.up * b.climb) * dt;
        b.pitch = Mathf.Lerp(b.pitch, Mathf.Atan2(b.climb, b.speed) * Mathf.Rad2Deg + (1f - slow) * 25f, dt * 3f);

        // beats when it climbs or slows, and a few beats now and then
        bool beats = b.climb > 0.15f || slow < 0.8f || Mathf.PerlinNoise(Time.time * 0.23f, b.size * 97f + b.beat * 31f) > 0.62f;
        b.flap = Mathf.MoveTowards(b.flap, beats ? 1f : 0f, dt * 1.8f);
        b.phase = Mathf.Repeat(b.phase + 6.283f * b.beat * dt * Mathf.Lerp(0.5f, 1f, b.flap), 6.283f);

        if (b.lands && b.at.y < centre.y + 0.5f)
        {
            if (Afloat(new Vector3(b.at.x, centre.y, b.at.z)) && away > shy) { b.sits = true; b.wait = Rnd(30f, 120f); }
            b.lands = false;
        }
    }

    // ------------------------------------------------------------------ the bird: 1 unit of wingspan, beak to +z
    // colour alpha 1; uv.x: place along the wing, -1..1 (0 = not wing), uv.y: 0 the wing's front edge .. 1 its back edge
    static Mesh MakeMesh()
    {
        var v = new System.Collections.Generic.List<Vector3>(); var c = new System.Collections.Generic.List<Color>();
        var uv = new System.Collections.Generic.List<Vector2>(); var t = new System.Collections.Generic.List<int>();
        Color white = new Color(0.60f, 0.61f, 0.62f), grey = new Color(0.27f, 0.30f, 0.34f), black = new Color(0.05f, 0.05f, 0.06f), beak = new Color(0.62f, 0.36f, 0.05f);

        // body: rings from the beak to the tail (z, height of the middle, half width, half height, colour)
        const int sides = 8;
        (float z, float y, float w, float h, Color col)[] rings =
        {
            (0.232f, 0.006f, 0.001f, 0.001f, beak), (0.200f, 0.010f, 0.009f, 0.010f, beak), (0.196f, 0.012f, 0.018f, 0.020f, white),
            (0.165f, 0.018f, 0.030f, 0.031f, white), (0.130f, 0.010f, 0.029f, 0.032f, white), (0.070f, 0f, 0.046f, 0.048f, white),
            (-0.010f, -0.004f, 0.050f, 0.052f, white), (-0.090f, 0f, 0.034f, 0.034f, white), (-0.140f, 0.004f, 0.026f, 0.014f, white),
            (-0.225f, 0.006f, 0.052f, 0.004f, white), (-0.228f, 0.006f, 0.001f, 0.001f, white),
        };
        for (int r = 0; r < rings.Length; r++)
            for (int k = 0; k < sides; k++)
            {
                float a = 2f * Mathf.PI * (k + 0.5f) / sides; var g = rings[r];
                v.Add(new Vector3(Mathf.Cos(a) * g.w, g.y + Mathf.Sin(a) * g.h, g.z)); uv.Add(Vector2.zero);
                c.Add(g.col);
                if (r + 1 == rings.Length) continue;
                int p = r * sides + k, q = r * sides + (k + 1) % sides;
                t.Add(p); t.Add(q); t.Add(p + sides); t.Add(q); t.Add(q + sides); t.Add(p + sides);
            }

        // wings: strips along the span (share of it, front edge z, back edge z): straight arm, then a swept, pointed hand
        (float s, float front, float back)[] cut =
        {
            (0.06f, 0.075f, -0.075f), (0.25f, 0.092f, -0.062f), (0.45f, 0.108f, -0.040f), (0.62f, 0.092f, -0.036f),
            (0.78f, 0.052f, -0.044f), (0.90f, 0.006f, -0.050f), (1.00f, -0.052f, -0.060f),
        };
        foreach (float side in new[] { -1f, 1f })
        {
            int first = v.Count;
            foreach (var w in cut)
                for (int e = 0; e < 3; e++)
                {
                    v.Add(new Vector3(side * w.s * 0.5f, 0.018f + (e == 1 ? 0.010f * (1f - w.s) : 0f), Mathf.Lerp(w.front, w.back, e * 0.5f)));
                    uv.Add(new Vector2(side * w.s, e * 0.5f));
                    c.Add(w.s > 0.85f ? black : e == 2 && w.s < 0.7f ? white : grey);
                }
            for (int i = 0; i + 1 < cut.Length; i++)
                for (int e = 0; e < 2; e++)
                {
                    int p = first + i * 3 + e, q = p + 3;
                    t.Add(p); t.Add(q); t.Add(p + 1); t.Add(p + 1); t.Add(q); t.Add(q + 1);
                }
        }
        var m = new Mesh { name = "Gull", hideFlags = HideFlags.HideAndDontSave };
        m.SetVertices(v); m.SetColors(c); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }
}
