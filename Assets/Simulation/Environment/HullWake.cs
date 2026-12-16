using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The wake a moving hull leaves, as marks on the fine foam map (WakeFoamMap). Picture only: nothing pushes on the boat.
/// Added at start by HullBuoyancy (Foam Amount above 0), not in a headless run.
///
/// Drawn after what is seen behind a dinghy: the middle, the width of the stern, is left smooth and nearly free of foam;
/// white water trails from the two edges of the stern and, weaker, from the hull's widest part forward of them; and small
/// crests leave the hull at about 35° to its course and slide out and back, so they line the wake in a V. Everything here
/// is chosen by eye from that description; none of it is a flow calculation (the sim's own wake waves are the hull wave
/// map's, HullWakeSource). A side lifted out of the water stops marking it.
/// </summary>
public class HullWake : MonoBehaviour, GerstnerWaveController.IFoamEmitter
{
    [Tooltip("Speed through the water (m/s) below which the edges leave no foam.")]
    [Min(0f)] public float minSpeed = 0.5f;
    [Tooltip("Speed through the water (m/s) at which the edge foam is at full strength.")]
    [Min(0.1f)] public float fullSpeed = 3.8f;
    [Tooltip("Height of the small crests (1 = as tuned). 0 = none.")]
    [Min(0f)] public float crestAmount = 1f;

    const float CrestLife = 4.5f;      // s
    const int MaxCrests = 160;
    const float DriftLife = 4.5f;       // s, the foam that spreads out from the edges
    const int MaxDrifts = 240;

    struct Crest { public Vector2 at, way; public float speed, age, amp; }
    struct Drift { public Vector2 at, way; public float speed, age, amp; }

    HullBuoyancy _hull;
    Rigidbody _rb;
    GerstnerWaveController _waves;
    readonly List<GerstnerWaveController.FoamStamp> _marks = new List<GerstnerWaveController.FoamStamp>(8);
    readonly List<Crest> _crests = new List<Crest>(MaxCrests);
    readonly List<Drift> _drifts = new List<Drift>(MaxDrifts);
    int _shed;
    float _sternX, _edgeX, _edgeHalf, _wideX, _wideHalf, _scale, _run, _travel;
    int _spawned;
    bool _ready;

    void Start()
    {
        _hull = GetComponent<HullBuoyancy>();
        _rb = GetComponent<Rigidbody>();
        _waves = _hull != null ? _hull.waves : null;
        var cut = _hull != null ? _hull.WakeSource : null;
        if (_rb == null || _waves == null || cut == null || cut.Stations < 8) { enabled = false; return; }

        int n = cut.Stations;
        cut.WaterlineStation(0, out float first, out _, out _);
        cut.WaterlineStation(n - 1, out float last, out _, out _);
        float length = last - first;
        _scale = Mathf.Sqrt(Mathf.Max(length, 1f) / 4.2f);     // 1 on the dinghy
        _sternX = first;
        for (int i = 0; i < n; i++)
        {
            cut.WaterlineStation(i, out float x, out float half, out _);
            if (half > _wideHalf) { _wideHalf = half; _wideX = x; }
        }
        cut.WaterlineStation(n / 8, out _edgeX, out float sternHalf, out _);
        _edgeHalf = Mathf.Max(sternHalf, 0.7f * _wideHalf);    // the sheet leaves a narrow stern wider than the stern is
        _ready = true;
    }

    void OnEnable() => GerstnerWaveController.FoamEmitters.Add(this);

    void OnDisable()
    {
        GerstnerWaveController.FoamEmitters.Remove(this);
        _marks.Clear(); _crests.Clear(); _drifts.Clear();
    }

    public void CollectFoam(List<GerstnerWaveController.FoamStamp> dst)
    {
        dst.AddRange(_marks);
        foreach (var d in _drifts)
        {
            float left = d.amp * (1f - d.age / DriftLife);
            dst.Add(new GerstnerWaveController.FoamStamp
            {
                at = d.at, along = new Vector2(-d.way.y, d.way.x),
                length = 0.24f * _scale, width = (0.14f + 0.04f * d.age) * _scale,
                fresh = 2f * left, old = 1.5f * left
            });
        }
        foreach (var c in _crests)
        {
            float amp = c.amp * Mathf.Clamp01(c.age / 0.25f) * (1f - c.age / CrestLife);
            dst.Add(new GerstnerWaveController.FoamStamp
            {
                at = c.at, along = new Vector2(-c.way.y, c.way.x),   // a crest lies across the way it travels
                length = (0.3f + 0.22f * c.age) * _scale, width = (0.24f + 0.06f * c.age) * _scale,
                fresh = c.age < 0.8f ? 1.6f * amp * _run : 0f, old = 0.8f * amp * _run,
                ripple = amp
            });
        }
    }

    void FixedUpdate()
    {
        _marks.Clear();
        if (!_ready) return;
        float dt = Time.fixedDeltaTime;
        for (int i = _crests.Count - 1; i >= 0; i--)
        {
            var c = _crests[i];
            c.age += dt;
            c.at += c.way * (c.speed * dt);
            if (c.age >= CrestLife) _crests.RemoveAt(i); else _crests[i] = c;
        }
        for (int i = _drifts.Count - 1; i >= 0; i--)
        {
            var d = _drifts[i];
            d.age += dt;
            d.at += d.way * (d.speed * Mathf.Exp(-d.age / 2.5f) * dt);   // out fast at first, then coming to rest
            if (d.age >= DriftLife) _drifts.RemoveAt(i); else _drifts[i] = d;
        }
        float amount = _hull.foamAmount;
        if (_rb.isKinematic || amount <= 0f) return;

        Vector3 fwdL = _hull.LocalForward, sideL = _hull.LocalSide, upL = _hull.LocalUp;
        float level = _hull.WakeSource.Waterline;
        Vector3 Local(float x, float s) => transform.TransformPoint(fwdL * x + sideL * s + upL * level);

        // speed through the water, at the stern
        Vector3 stern = Local(_edgeX, 0f);
        _waves.SampleWater(stern, out Vector3 waterV);
        Vector3 rel = _rb.linearVelocity - waterV; rel.y = 0f;
        Vector3 bow = Vector3.ProjectOnPlane(transform.TransformDirection(fwdL), Vector3.up).normalized;
        float u = Mathf.Max(Vector3.Dot(rel, bow), 0f);
        _run = Mathf.Clamp01((u - minSpeed) / Mathf.Max(fullSpeed - minSpeed, 0.1f));
        if (u < 0.15f) return;
        _travel += u * dt;

        Vector2 ahead = new Vector2(bow.x, bow.z), right = new Vector2(ahead.y, -ahead.x);
        // a mark sweeping past at u leaves the same amount behind at any speed: rate = amount · u / its length
        float Rate(float leaves, float halfLength) => leaves * u / (1.06f * halfLength);

        bool Wet(Vector3 p) => _waves.SampleWater(p, out _) - p.y > -0.15f * _scale;   // not lifted clear

        // the middle: flat water as wide as the stern, with a few specks of foam once the boat moves well
        if (Wet(stern))
        {
            float len = 0.6f * _scale;
            float speck = Mathf.PerlinNoise(_travel * 1.3f, 3.7f);
            _marks.Add(new GerstnerWaveController.FoamStamp
            {
                at = new Vector2(stern.x, stern.z), along = ahead, length = len, width = 0.95f * _edgeHalf,
                smooth = Rate(1.2f * Mathf.Clamp01(u / 1.2f), len),
                old = speck > 0.55f ? Rate(0.5f * amount * _run * (speck - 0.55f) * 3f, len) : 0f
            });
        }

        for (int s = -1; s <= 1; s += 2)
        {
            float wander = (Mathf.PerlinNoise(_travel * 0.8f, s * 5.1f + 9f) - 0.5f) * 0.55f * _scale;
            float clump = Mathf.Max(2.6f * Mathf.PerlinNoise(_travel * 1.7f, s * 2.3f + 4f) - 0.55f, 0f);   // patches, never a ruled line
            Vector3 edge = Local(_edgeX, s * _edgeHalf), wide = Local(_wideX, s * _wideHalf);
            if (_run > 0f && Wet(edge))
            {
                float len = 0.35f * _scale;
                _marks.Add(new GerstnerWaveController.FoamStamp
                {
                    at = new Vector2(edge.x, edge.z) + right * (s * (wander + 0.1f * _scale)), along = ahead,
                    length = len, width = (0.22f + 0.1f * _run) * _scale,
                    fresh = Rate(1.8f * amount * _run * clump, len), old = Rate(1.2f * amount * _run * clump, len)
                });
            }
            if (_run > 0f && Wet(wide))
            {
                float len = 0.3f * _scale;
                _marks.Add(new GerstnerWaveController.FoamStamp
                {
                    at = new Vector2(wide.x, wide.z) + right * (s * (wander + 0.08f * _scale)), along = ahead,
                    length = len, width = 0.24f * _scale,
                    fresh = Rate(1.0f * amount * _run * clump, len), old = Rate(0.6f * amount * _run * clump, len)
                });
            }
        }

        // bits of the edge foam carried outward, so the lines spread and break up behind
        float every = 0.22f * _scale;
        if (_run > 0.1f && _travel >= _shed * every)
        {
            _shed = Mathf.FloorToInt(_travel / every) + 1;
            int s = (_shed & 1) == 0 ? 1 : -1;
            Vector3 edge = Local(_edgeX, s * _edgeHalf);
            float chance = Mathf.PerlinNoise(_travel * 2.9f, 6.1f);
            if (Wet(edge) && _drifts.Count < MaxDrifts)
                _drifts.Add(new Drift
                {
                    at = new Vector2(edge.x, edge.z), way = right * s,
                    speed = Mathf.Min(0.22f * u, 1f) * (0.4f + 1.3f * chance), amp = amount * _run * (0.3f + 1.4f * chance)
                });
        }

        // small crests, one side then the other, a set distance apart along the track
        float spacing = 0.28f * _scale;
        if (u < 0.6f || crestAmount <= 0f) return;
        if (_travel < _spawned * spacing) return;
        _spawned = Mathf.FloorToInt(_travel / spacing) + 1;
        int side = (_spawned & 1) == 0 ? 1 : -1;
        bool fromStern = (_spawned & 2) == 0;
        float x0 = fromStern ? _edgeX : _wideX, half = fromStern ? _edgeHalf : _wideHalf;
        Vector3 from = Local(x0, side * half);
        if (!Wet(from) || _crests.Count >= MaxCrests) return;
        float a = (35f + 10f * (Mathf.PerlinNoise(_travel * 2.1f, 1.3f) - 0.5f)) * Mathf.Deg2Rad;
        Vector2 way = ahead * Mathf.Cos(a) + right * (side * Mathf.Sin(a));
        _crests.Add(new Crest
        {
            at = new Vector2(from.x, from.z), way = way,
            speed = Mathf.Min(0.6f * u, 2.2f),
            amp = crestAmount * amount * Mathf.Clamp01((u - 0.5f) / 2.5f) * (0.7f + 0.6f * Mathf.PerlinNoise(_travel * 3.3f, 8.8f))
        });
    }
}
