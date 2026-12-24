using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Splashes where the hull hits the water: landing after being airborne, or the bow driving into a wave. Visual only:
/// nothing here pushes on the boat. Added at start by HullVisuals (Spray on), not in a headless run. HullSpray is the
/// steady sheet off the hull's side; this is the burst on impact.
///
/// The hull mesh below the deck is gathered into patches (HullWaterline's stations along it, port and starboard, below and
/// above the resting waterline). A patch that was dry and reaches the water with a speed into it, v = (hull velocity − water
/// velocity) · outward normal, above Min Entry Speed throws a burst from where the water meets that side:
///   drops  = Drops Per Area · patch area · (v − Min Entry Speed)        (chosen)
///   speed  = Jet Factor · v, at most Max Jet Speed                      (assumed: the sheet leaves a body entering
///                                                                        water at about twice its entry speed)
///   way    = up along the hull's surface as it lies then (HullSpray.SheetWay), so heel turns it
/// and a patch of foam left on the water. All sizes are chosen by eye and grow with the boat's length. The drops fly in
/// SprayDrops, which keeps them out of the hull.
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
    [Tooltip("Clusters of drops per m² of hull entering, per m/s of entry speed above the threshold (chosen).")]
    [Min(0f)] public float dropsPerArea = 230f;
    [Tooltip("Size of a cluster of drops as drawn on a dinghy (m); larger boats draw larger ones.")]
    [Min(0.001f)] public float dropSize = 0.15f;
    [Tooltip("Size of a cloud of froth on a dinghy (m); it grows as it fades.")]
    [Min(0.01f)] public float frothSize = 0.34f;
    [Tooltip("A wet patch of hull that stops going down against the water and starts going up throws a splash if it went " +
             "down at least this fast (m/s, chosen; low, so nearly every plunge ends in one). 0 = turn off this trigger.")]
    [Min(0f)] public float turnSpeed = 0.12f;
    [Tooltip("Foam laid per second on the water at the hardest impacts; softer ones lay less and smaller patches (0 = none). 7 for every impact until 2026-12-17: the author found the foam too much.")]
    [Min(0f)] public float foamStrength = 5f;
    [Tooltip("Extra drops at the bow: the foremost third of the hull throws up to this many times more (2026-12-19, the author's request; chosen).")]
    [Min(0f)] public float bowBoost = 2.5f;

    /// <summary>Diagnostics: bursts thrown at the bottom of a plunge and at a dry patch reaching the water; plunges ended in the water (also those too slow for a burst).</summary>
    public int turnBursts, entryBursts, turnsSeen;

    const int Stations = HullWaterline.Stations;
    const float DryMargin = 0.03f;      // a patch counts as dry again this far out of the water (m)
    const float Again = 0.3f;           // and splashes no sooner than this after its last splash (s)
    const float FoamTime = 0.25f;       // how long an impact keeps laying foam (s)

    class Patch
    {
        public Vector3 centre, normal;  // root-local
        public float area, x;
        public int point;               // its side of its station in HullWaterline
        public bool wet;
        public float wait, turnWait, dive;   // dive: the fastest down against the water in this plunge (m/s)
    }

    struct Foam { public Vector4 stamp; public float until; }

    readonly List<Patch> _patches = new List<Patch>();
    readonly List<Foam> _foam = new List<Foam>();
    HullBuoyancy _hull;
    HullVisuals _visuals;
    Rigidbody _rb;
    GerstnerWaveController _waves;
    HullWaterline _line;
    SprayDrops _white;
    float _scale = 1f;
    bool _ready, _primed;

    void Start()
    {
        _hull = GetComponent<HullBuoyancy>();
        _visuals = GetComponent<HullVisuals>();
        _rb = GetComponent<Rigidbody>();
        _waves = _hull != null ? _hull.waves : null;
        _line = _visuals != null ? _visuals.Waterline : null;
        if (_rb != null && _waves != null && _line != null) _white = SprayDrops.For(_hull, _rb);
        if (_white == null || !BuildPatches()) { enabled = false; return; }
        _ready = true;
    }

    // the hull below its deck, in patches along it, per side, below and above the resting waterline
    bool BuildPatches()
    {
        Vector3[] v = _hull.LocalVertices;
        int[] t = _hull.Triangles;
        var cut = _visuals.WakeSource;
        if (v == null || t == null || cut == null || cut.Stations < 2) return false;
        Vector3 fwd = _hull.LocalForward, side = _hull.LocalSide, up = _hull.LocalUp;
        float volume = 0f;
        for (int i = 0; i + 2 < t.Length; i += 3) volume += Vector3.Dot(v[t[i]], Vector3.Cross(v[t[i + 1]], v[t[i + 2]]));
        float outward = volume >= 0f ? 1f : -1f;               // the mesh's winding
        _scale = Mathf.Sqrt(Mathf.Max(_line.X1 - _line.X0, 1f) / 4.2f);    // 1 on the dinghy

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
            int station = Mathf.Clamp((int)((Vector3.Dot(m, fwd) - _line.X0) / _line.Spacing), 0, Stations - 1);
            int sd = Vector3.Dot(m, side) > _line.MidSide ? 1 : 0;
            int high = Vector3.Dot(m, up) > cut.Waterline ? 1 : 0;
            int k = station * 4 + sd * 2 + high;
            centres[k] += m * area; normals[k] += n * area; areas[k] += area;
        }
        for (int k = 0; k < cells.Length; k++)
        {
            if (areas[k] < 1e-4f) continue;
            var p = new Patch { centre = centres[k] / areas[k], normal = normals[k].normalized, area = areas[k] };
            p.x = Vector3.Dot(p.centre, fwd);
            p.point = k / 2;
            _patches.Add(p);
        }
        return _patches.Count > 0;
    }

    void OnEnable() { GerstnerWaveController.FoamEmitters.Add(this); _primed = false; }

    void OnDisable()
    {
        GerstnerWaveController.FoamEmitters.Remove(this);
        _foam.Clear();
    }

    void OnDestroy()
    {
        if (_white != null) Destroy(_white.gameObject);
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

    void FixedUpdate() { using (PerfMarkers.SplashFixed.Auto()) VisualStep(); }

    void VisualStep()
    {
        if (!_ready) return;
        for (int i = _foam.Count - 1; i >= 0; i--)
            if (Time.time > _foam[i].until) _foam.RemoveAt(i);
        if (_rb.isKinematic) { _primed = false; return; }

        _line.Refresh(_waves);
        Vector3 hullRun = _rb.linearVelocity; hullRun.y = 0f;
        float dt = Time.fixedDeltaTime;
        foreach (var p in _patches)
        {
            p.wait -= dt; p.turnWait -= dt;
            Vector3 at = transform.TransformPoint(p.centre);
            ref HullWaterline.Point w = ref _line.points[p.point];      // the water at this side of the station, looked up once for its patches
            float h = w.height;
            Vector3 waterV = w.water;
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
                        Burst(p, w, dive, Mathf.Min(dive - turnSpeed, 5f), hullRun);
                    }
                }
            }
            else p.dive = 0f;

            if (!_primed || was || !p.wet || p.wait > 0f) continue;
            float entry = Vector3.Dot(_rb.GetPointVelocity(at) - waterV, n);
            if (entry <= minEntrySpeed) continue;
            p.wait = Again; entryBursts++;
            Burst(p, w, entry, Mathf.Min(entry - minEntrySpeed, 5f), hullRun);
        }
        _primed = true;
    }

    void Burst(Patch p, in HullWaterline.Point w, float entry, float excess, Vector3 hullRun)
    {
        if (!w.touching) return;
        float bow = Mathf.Clamp01(((p.x - _line.X0) / (_line.X1 - _line.X0) - 0.65f) / 0.35f);      // 0 aft of the foremost third, 1 at the stem
        int count = Mathf.Min(Mathf.RoundToInt(dropsPerArea * p.area * (excess + 0.15f) * (1f + bowBoost * bow)), 120);   // + 0.15: a slow entry still throws a few
        if (count <= 0) return;

        Vector3 along = transform.TransformDirection(_hull.LocalForward);
        Vector3 away = HullSpray.SheetWay(w, 18f, 62f, out float angle), edge = w.at + away * 0.05f;
        float jet = Mathf.Min(jetFactor * entry, maxJetSpeed), g = Physics.gravity.magnitude, length = _line.Spacing;
        Vector3 carried = w.water + hullRun * 0.2f;
        for (int c = 0; c < count; c++)
        {
            bool froth = c % 3 == 0;
            float q = _white.Rnd(0f, 1f), speed = jet * (froth ? 0.2f + 0.4f * q : 0.35f + 0.75f * q * q), a = angle * _white.Rnd(0.65f, 1.35f);
            Vector3 way = (away + along * _white.Rnd(-0.35f, 0.35f)).normalized * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
            Vector3 at = edge + along * (_white.Rnd(-0.6f, 0.6f) * length) + Vector3.up * _white.Rnd(0f, 0.05f * _scale);
            float life = 2f * speed * Mathf.Sin(a) / g + _white.Rnd(0.12f, 0.25f);
            if (froth) _white.Cloud(at, carried + way * speed, life + 0.2f, frothSize * _scale * _white.Rnd(0.6f, 1.3f), _white.Rnd(0.4f, 0.75f));
            else _white.Drop(at, carried + way * speed, life, dropSize * _scale * _white.Rnd(0.6f, 1.6f) * (1.1f - 0.65f * q), _white.Rnd(0.7f, 1f) * (1f - 0.45f * q));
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
}
