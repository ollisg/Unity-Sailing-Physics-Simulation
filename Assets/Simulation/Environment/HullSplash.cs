using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Splashes where the hull hits the water: landing after being airborne, or the bow driving into a wave. Visual only:
/// nothing here pushes on the boat. Added at start by HullBuoyancy (Spray on), not in a headless run. HullSpray is the
/// steady sheet off the hull's side; this is the burst on impact.
///
/// The hull mesh below the deck is gathered into patches (Stations along it, port and starboard, below and above the
/// resting waterline). A patch that was dry and reaches the water with a speed into it, v = (hull velocity − water
/// velocity) · outward normal, above Min Entry Speed throws a burst from the hull's edge there:
///   drops  = Drops Per Area · patch area · (v − Min Entry Speed)        (chosen)
///   speed  = Jet Factor · v, at most Max Jet Speed                      (assumed: the sheet leaves a body entering
///                                                                        water at about twice its entry speed)
///   way    = out from the hull and up at 25 to 65 degrees, with half the boat's own velocity (chosen)
/// with a few soft puffs of mist, and a patch of foam left on the water. All sizes are chosen by eye and grow with the
/// boat's length.
///
/// A second trigger (2026-12-17, the author's request): a wet patch whose vertical velocity against the water turns from
/// going down to going up has just stopped a plunge, so it throws a burst there, sized by the fastest it went down since
/// the plunge began (Turn Speed and above). That is the moment a bow stops in a wave and the bottom slams.
/// </summary>
public class HullSplash : MonoBehaviour, GerstnerWaveController.IFoamEmitter
{
    [Tooltip("Speed into the water (m/s) below which a patch of hull makes no splash (chosen).")]
    [Min(0f)] public float minEntrySpeed = 0.3f;
    [Tooltip("Jet speed / entry speed (assumed).")]
    [Min(0f)] public float jetFactor = 2f;
    [Tooltip("Fastest a drop leaves the hull (m/s, chosen).")]
    [Min(0f)] public float maxJetSpeed = 9f;
    [Tooltip("Drops per m² of hull entering, per m/s of entry speed above the threshold (chosen).")]
    [Min(0f)] public float dropsPerArea = 300f;
    [Tooltip("Size of a drop as drawn on a dinghy (m); larger boats draw larger ones.")]
    [Min(0.001f)] public float dropSize = 0.065f;
    [Tooltip("Size of a mist puff as it appears on a dinghy (m); it grows as it fades.")]
    [Min(0.01f)] public float mistSize = 0.45f;
    [Tooltip("Air drag on the drops (Unity's particle drag, scaled by speed). Low: water leaves a hull in clumps that fly " +
             "further than single small drops (chosen).")]
    [Min(0f)] public float drag = 0.08f;
    [Tooltip("A wet patch of hull that stops going down against the water and starts going up throws a splash if it went " +
             "down at least this fast (m/s, chosen; low, so nearly every plunge ends in one). 0 = turn off this trigger.")]
    [Min(0f)] public float turnSpeed = 0.12f;
    [Tooltip("Foam laid per second on the water at the hardest impacts; softer ones lay less and smaller patches (0 = none). 7 for every impact until 2026-12-17: the author found the foam too much.")]
    [Min(0f)] public float foamStrength = 5f;
    [Tooltip("Extra drops at the bow: the foremost third of the hull throws up to this many times more (2026-12-19, the author's request; chosen).")]
    [Min(0f)] public float bowBoost = 3f;
    [Tooltip("Slowest sideways speed of a drop away from the hull, as a share of the boat's speed, plus 0.5 m/s: a drop that leaves slower than the hull widens is overtaken and seen inside it (2026-12-19; chosen).")]
    [Min(0f)] public float outwardShare = 0.7f;
    [Tooltip("Most drops in the air at once.")]
    [Min(10)] public int maxDrops = 8000;

    /// <summary>Diagnostics: bursts thrown at the bottom of a plunge and at a dry patch reaching the water; plunges ended in the water (also those too slow for a burst).</summary>
    public int turnBursts, entryBursts, turnsSeen;

    const int Stations = 16;
    const float DryMargin = 0.03f;      // a patch counts as dry again this far out of the water (m)
    const float Again = 0.3f;           // and splashes no sooner than this after its last splash (s)
    const float FoamTime = 0.25f;       // how long an impact keeps laying foam (s)

    class Patch
    {
        public Vector3 centre, normal;  // root-local
        public float area, x, up, side, lateral, halfBeam;
        public bool wet;
        public float wait, turnWait, dive;   // dive: the fastest down against the water in this plunge (m/s)
    }

    struct Foam { public Vector4 stamp; public float until; }

    readonly List<Patch> _patches = new List<Patch>();
    readonly List<Foam> _foam = new List<Foam>();
    HullBuoyancy _hull;
    Rigidbody _rb;
    GerstnerWaveController _waves;
    ParticleSystem _drops, _mist;
    float _scale = 1f, _stationLength, _midSide, _x0, _x1;
    bool _ready, _primed;

    void Start()
    {
        _hull = GetComponent<HullBuoyancy>();
        _rb = GetComponent<Rigidbody>();
        _waves = _hull != null ? _hull.waves : null;
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (_hull == null || _rb == null || _waves == null || sh == null || !BuildPatches()) { enabled = false; return; }
        _drops = MakeSystem("Hull Splash", sh, Dot(), maxDrops, 1f, drag);
        var dr = _drops.GetComponent<ParticleSystemRenderer>();
        dr.renderMode = ParticleSystemRenderMode.Stretch;      // a drop in flight reads as a short streak
        dr.velocityScale = 0.03f; dr.lengthScale = 1.2f;
        _mist = MakeSystem("Hull Splash Mist", sh, Puff(), 1200, 0.3f, 0.35f);   // mist is slowed much more
        var grow = _mist.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.8f));
        _ready = true;
    }

    // the hull below its deck, in patches along it, per side, below and above the resting waterline
    bool BuildPatches()
    {
        Vector3[] v = _hull.LocalVertices;
        int[] t = _hull.Triangles;
        var cut = _hull.WakeSource;
        if (v == null || t == null || cut == null || cut.Stations < 2) return false;
        Vector3 fwd = _hull.LocalForward, side = _hull.LocalSide, up = _hull.LocalUp;
        float x0 = float.MaxValue, x1 = float.MinValue, s0 = float.MaxValue, s1 = float.MinValue, volume = 0f;
        for (int i = 0; i < v.Length; i++)
        {
            float x = Vector3.Dot(v[i], fwd), s = Vector3.Dot(v[i], side);
            x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); s0 = Mathf.Min(s0, s); s1 = Mathf.Max(s1, s);
        }
        for (int i = 0; i + 2 < t.Length; i += 3) volume += Vector3.Dot(v[t[i]], Vector3.Cross(v[t[i + 1]], v[t[i + 2]]));
        float outward = volume >= 0f ? 1f : -1f;               // the mesh's winding
        _midSide = 0.5f * (s0 + s1);
        _stationLength = (x1 - x0) / Stations;
        _x0 = x0; _x1 = x1;
        _scale = Mathf.Sqrt(Mathf.Max(x1 - x0, 1f) / 4.2f);    // 1 on the dinghy

        var cells = new Patch[Stations * 4];
        var centres = new Vector3[cells.Length];
        var normals = new Vector3[cells.Length];
        var areas = new float[cells.Length];
        for (int i = 0; i + 2 < t.Length; i += 3)
        {
            Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
            Vector3 cross = Vector3.Cross(b - a, c - a) * outward;
            float area = 0.5f * cross.magnitude;
            if (area < 1e-7f) continue;
            Vector3 n = cross.normalized, m = (a + b + c) / 3f;
            if (Vector3.Dot(n, up) > 0.7f) continue;           // the deck
            int station = Mathf.Clamp((int)((Vector3.Dot(m, fwd) - x0) / _stationLength), 0, Stations - 1);
            int sd = Vector3.Dot(m, side) > _midSide ? 1 : 0;
            int high = Vector3.Dot(m, up) > cut.Waterline ? 1 : 0;
            int k = station * 4 + sd * 2 + high;
            centres[k] += m * area; normals[k] += n * area; areas[k] += area;
        }
        for (int k = 0; k < cells.Length; k++)
        {
            if (areas[k] < 1e-4f) continue;
            var p = new Patch { centre = centres[k] / areas[k], normal = normals[k].normalized, area = areas[k] };
            p.x = Vector3.Dot(p.centre, fwd);
            p.up = Vector3.Dot(p.centre, up);
            p.side = (k / 2) % 2 == 1 ? 1f : -1f;
            p.lateral = Mathf.Abs(Vector3.Dot(p.centre, side) - _midSide);
            float best = float.MaxValue;
            for (int i = 0; i < cut.Stations; i++)
            {
                cut.WaterlineStation(i, out float x, out float half, out _);
                if (Mathf.Abs(x - p.x) < best) { best = Mathf.Abs(x - p.x); p.halfBeam = half; }
            }
            _patches.Add(p);
        }
        return _patches.Count > 0;
    }

    void OnEnable() { GerstnerWaveController.FoamEmitters.Add(this); _primed = false; }

    void OnDisable()
    {
        GerstnerWaveController.FoamEmitters.Remove(this);
        _foam.Clear();
        if (_drops != null) _drops.Clear();
        if (_mist != null) _mist.Clear();
    }

    void OnDestroy()
    {
        if (_drops != null) Destroy(_drops.gameObject);
        if (_mist != null) Destroy(_mist.gameObject);
    }

    public void CollectFoam(List<GerstnerWaveController.FoamStamp> dst)
    {
        foreach (var f in _foam)
            dst.Add(new GerstnerWaveController.FoamStamp
            {
                at = new Vector2(f.stamp.x, f.stamp.y), along = Vector2.right, length = f.stamp.z, width = f.stamp.z,
                fresh = 0.55f * f.stamp.w, old = 0.3f * f.stamp.w, smooth = 1f
            });
    }

    void FixedUpdate()
    {
        if (!_ready) return;
        for (int i = _foam.Count - 1; i >= 0; i--)
            if (Time.time > _foam[i].until) _foam.RemoveAt(i);
        if (_rb.isKinematic) { _primed = false; return; }

        Vector3 fwdL = _hull.LocalForward, sideL = _hull.LocalSide, upL = _hull.LocalUp;
        Vector3 hullRun = _rb.linearVelocity; hullRun.y = 0f;
        float dt = Time.fixedDeltaTime;
        foreach (var p in _patches)
        {
            p.wait -= dt; p.turnWait -= dt;
            Vector3 at = transform.TransformPoint(p.centre);
            float h = _waves.SampleWater(at, out Vector3 waterV);
            float depth = h - at.y;
            bool was = p.wet;
            if (depth >= 0f) p.wet = true;
            else if (depth < -DryMargin) p.wet = false;
            Vector3 n = transform.TransformDirection(p.normal);

            // the bottom of a plunge: going down, then going up, in the water
            if (p.wet && turnSpeed > 0f)
            {
                float vy = (_rb.GetPointVelocity(at) - waterV).y;
                if (vy < 0f) p.dive = Mathf.Max(p.dive, -vy);
                else if (p.dive > 0f)
                {
                    float dive = p.dive;
                    p.dive = 0f;
                    if (_primed && dive >= 0.05f) turnsSeen++;
                    if (_primed && dive >= turnSpeed && p.turnWait <= 0f)
                    {
                        p.turnWait = Again; turnBursts++;
                        Burst(p, fwdL, sideL, upL, n, dive, Mathf.Min(dive - turnSpeed, 5f), h, waterV, hullRun);
                    }
                }
            }
            else p.dive = 0f;

            if (!_primed || was || !p.wet || p.wait > 0f) continue;
            float entry = Vector3.Dot(_rb.GetPointVelocity(at) - waterV, n);
            if (entry <= minEntrySpeed) continue;
            p.wait = Again; entryBursts++;
            Burst(p, fwdL, sideL, upL, n, entry, Mathf.Min(entry - minEntrySpeed, 5f), h, waterV, hullRun);
        }
        _primed = true;
    }

    void Burst(Patch p, Vector3 fwdL, Vector3 sideL, Vector3 upL, Vector3 n, float entry, float excess, float water, Vector3 waterV, Vector3 hullRun)
    {
        float bowT = Mathf.Clamp01((((p.x - _x0) / Mathf.Max(_x1 - _x0, 0.01f)) - 0.65f) / 0.35f);      // 0 aft of the foremost third, 1 at the stem
        int count = Mathf.Min(Mathf.RoundToInt(dropsPerArea * p.area * (excess + 0.15f) * (1f + bowBoost * bowT)), 500);   // + 0.15: a slow entry still throws a few
        if (count <= 0) return;

        Vector3 right = transform.TransformDirection(sideL), along = transform.TransformDirection(fwdL);
        Vector3 level = new Vector3(n.x, 0f, n.z);
        Vector3 away = level + new Vector3(right.x, 0f, right.z) * (1.4f * p.side);   // 0.6 until 2026-12-19: at the bow the level normal points ahead and the hull ran over the drops
        away = away.sqrMagnitude > 1e-6f ? away.normalized : new Vector3(right.x, 0f, right.z) * p.side;
        // from the hull's edge there, so the sheet does not start inside the hull
        Vector3 edge = transform.TransformPoint(fwdL * p.x + sideL * (_midSide + p.side * Mathf.Max(p.lateral, p.halfBeam)) + upL * p.up);
        edge += new Vector3(right.x, 0f, right.z).normalized * (0.18f * _scale * p.side);   // clear of the side, not on it
        edge.y = water;
        float jet = Mathf.Min(jetFactor * entry, maxJetSpeed);
        float g = Physics.gravity.magnitude;
        Vector3 carried = waterV + hullRun * 0.5f;
        var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int c = 0; c < count; c++)
        {
            float speed = jet * Rnd(0.3f, 1.1f), rise = Rnd(20f, 55f) * Mathf.Deg2Rad;
            Vector3 way = (away + along * Rnd(-0.35f, 0.35f)).normalized * Mathf.Cos(rise) + Vector3.up * Mathf.Sin(rise);
            // sideways away from the hull at least as fast as the hull widens under it (boat speed times its share, and 0.5 m/s)
            float lateral = speed * Vector3.Dot(way, new Vector3(right.x, 0f, right.z).normalized * p.side);
            float needed = outwardShare * hullRun.magnitude + 0.8f;
            if (lateral < needed) speed *= Mathf.Min(needed / Mathf.Max(lateral, 0.05f), 4f);
            ep.position = edge + along * (Rnd(-0.5f, 0.5f) * _stationLength) + Vector3.up * Rnd(0f, 0.1f * _scale);
            ep.velocity = carried + way * speed;
            ep.startLifetime = 2f * speed * Mathf.Sin(rise) / g + 0.15f;
            ep.startSize = dropSize * _scale * Rnd(0.5f, 1.6f);
            ep.startColor = HullSpray.Lit(Rnd(0.6f, 0.95f));
            _drops.Emit(ep, 1);
        }
        int puffs = 1 + count / 14;
        for (int c = 0; c < puffs; c++)
        {
            float speed = jet * Rnd(0.2f, 0.65f);
            ep.position = edge + along * (Rnd(-0.5f, 0.5f) * _stationLength) + Vector3.up * Rnd(0.05f, 0.3f * _scale);
            ep.velocity = carried + (away + Vector3.up * Rnd(0.5f, 1.3f)).normalized * speed;
            ep.startLifetime = Rnd(0.5f, 1.0f) * _scale;
            ep.startSize = mistSize * _scale * Rnd(0.7f, 1.4f);
            ep.startColor = HullSpray.Lit(Rnd(0.3f, 0.6f));
            ep.rotation = Rnd(0f, 360f);
            _mist.Emit(ep, 1);
        }
        // foam in proportion to how hard the hit was: a slow entry or a gentle turn leaves a small, faint patch, a slam a big one
        // (before 2026-12-17 every burst laid the same full-strength patch, 0.6 m or more, which piled up into a white band)
        float hard = Mathf.Clamp01(excess / 1.2f);
        if (foamStrength > 0f && hard > 0.05f && _foam.Count < 64)
        {
            Vector3 at = edge + away * (0.3f * _scale);
            _foam.Add(new Foam { stamp = new Vector4(at.x, at.z, (0.3f + 0.3f * Mathf.Min(excess, 3f)) * _scale, foamStrength * hard), until = Time.time + FoamTime });
        }
    }

    // its own generator: Unity's shared one also picks the sea's seed
    readonly System.Random _rnd = new System.Random(2);
    float Rnd(float lo, float hi) => lo + (hi - lo) * (float)_rnd.NextDouble();

    internal static ParticleSystem MakeSystem(string name, Shader sh, Texture2D tex, int max, float gravity, float air)
    {
        var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = gravity;
        main.maxParticles = max;
        main.playOnAwake = false;
        var em = ps.emission; em.enabled = false;
        var shape = ps.shape; shape.enabled = false;
        var lim = ps.limitVelocityOverLifetime;
        lim.enabled = true; lim.limit = 1000f; lim.drag = air;
        lim.multiplyDragByParticleVelocity = true; lim.multiplyDragByParticleSize = false;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.75f, 0.65f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.material = HullSpray.MakeMaterial(sh, tex);
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        ps.Play();
        return ps;
    }

    static Texture2D Dot() => Disc(32, (dx, dy, r) => Mathf.Clamp01((1f - r) * 1.6f));

    // a ragged cloud of fine droplets rather than a smooth round blob
    internal static Texture2D Puff() => Disc(64, (dx, dy, r) =>
    {
        float noise = 0.65f * Mathf.PerlinNoise(dx * 3.1f + 7.3f, dy * 3.1f + 1.9f) + 0.35f * Mathf.PerlinNoise(dx * 9.7f + 2.1f, dy * 9.7f + 5.3f);
        float fall = Mathf.Clamp01(1f - r);
        return Mathf.Clamp01((noise - 0.35f) * 2.6f) * fall;
    });

    static Texture2D Disc(int n, System.Func<float, float, float, float> alpha)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha(dx, dy, Mathf.Sqrt(dx * dx + dy * dy))));
        }
        tex.Apply();
        return tex;
    }
}
