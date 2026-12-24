using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The wake a moving hull leaves, as marks on the fine foam map (WakeFoamMap). Picture only: nothing pushes on the boat.
/// Added at start by HullVisuals (Foam Amount above 0), not in a headless run.
///
/// Drawn after what is seen behind a dinghy: the middle, the width of the stern, is left smooth and nearly free of foam;
/// white water trails from the two edges of the stern and, weaker, from the hull's widest part forward of them; and small
/// crests leave the hull at about 35° to its course and slide out and back, so they line the wake in a V. Everything here
/// is chosen by eye from that description; none of it is a flow calculation (the sim's own wake waves are the hull wave
/// map's, HullWakeSource). A side lifted out of the water stops marking it.
///
/// Two more, 2026-12-17 (both chosen by eye):
///  - Contact foam: a thin line of foam at every point of the waterline where the hull touches the water, also at rest
///    and in waves. It is thicker the faster the water runs past that point (the hull's velocity there against the
///    water's, as in HullSpray) and where a wave climbs the side. It is laid weakly, so it fades in about a second.
/// Since 2026-12-23 the wake's two edges also shed whirls (WakeEddies) that roll the foam up, and the edge that lies deeper in the
/// water, the leeward one of a heeled boat, leaves the most foam.
///
///  - Water displaced by the hull: the shape the water shader gives the sea around the hull (IHullShape): a heap at the
///    bow, troughs along the sides, and the sea's waves calmed to the hull's own water plane near and behind it.
/// </summary>
public class HullWake : MonoBehaviour, GerstnerWaveController.IFoamEmitter, GerstnerWaveController.IHullShape
{
    [Tooltip("Speed through the water (m/s) below which the edges leave no foam.")]
    [Min(0f)] public float minSpeed = 0.5f;
    [Tooltip("Speed through the water (m/s) at which the edge foam is at full strength.")]
    [Min(0.1f)] public float fullSpeed = 3.8f;
    [Tooltip("Height of the small crests (1 = as tuned). 0 = none.")]
    [Min(0f)] public float crestAmount = 1f;
    [Tooltip("How much of the white water trails from the stern and the hull's widest part: the edge lines, the foam " +
             "that drifts out from them and the specks in the middle (1 = as before 2026-12-17, picture only; chosen by eye " +
             "after the author found the foam too much). 0 = none. The small crests and the contact foam have their own settings.")]
    [Min(0f)] public float wakeFoam = 0.75f;
    [Tooltip("Foam along every part of the hull that touches the water, also at rest (1 = as tuned). It fades in about " +
             "a second. 0 = none.")]
    [Min(0f)] public float contactFoam = 1f;
    [Tooltip("Contact foam: strength laid per second at the busiest point (chosen).")]
    [Min(0f)] public float contactGain = 1.4f;
    [Tooltip("Contact foam: half-width of the band on a dinghy (m, chosen).")]
    [Min(0.01f)] public float contactWidth = 0.10f;
    [Tooltip("Contact foam: how far out from the waterline the band sits, in band half-widths (chosen).")]
    [Min(0f)] public float contactOut = 0.8f;
    [Tooltip("Whirls at the edges of the wake that roll the foam up (1 = as tuned, chosen by eye from film). 0 = none: the foam " +
             "lines lie still, as before 2026-12-23.")]
    [Min(0f)] public float eddies = 1f;
    [Tooltip("How much the hull shapes the water around it: the bow heap, side troughs and the calmed sea (1 = as tuned, picture " +
             "only). 0 = none.")]
    [Min(0f)] public float displacement = 1f;

    const float CrestLife = 4.5f;      // s
    const int MaxCrests = 160;
    const float DriftLife = 4.5f;       // s, the foam that spreads out from the edges
    const int MaxDrifts = 240;

    struct Crest { public Vector2 at, way; public float speed, age, amp; }
    struct Drift { public Vector2 at, way; public float speed, age, amp; }

    HullBuoyancy _hull;
    HullVisuals _visuals;
    Rigidbody _rb;
    GerstnerWaveController _waves;
    readonly List<GerstnerWaveController.FoamStamp> _marks = new List<GerstnerWaveController.FoamStamp>(8);
    readonly List<Crest> _crests = new List<Crest>(MaxCrests);
    readonly List<Drift> _drifts = new List<Drift>(MaxDrifts);
    readonly WakeEddies _whirls = new WakeEddies();
    HullWaterline _line;
    int _shed;
    float _nextLeft, _nextRight;       // travel at which each edge sheds its next whirl
    float _edgeX, _edgeHalf, _wideX, _wideHalf, _scale, _run, _travel;
    int _spawned;
    bool _ready;
    float _midX, _halfLen;
    /// <summary>Diagnostics: contact stamps laid last frame, how many waterline points were skipped as dry, the last rise.</summary>
    public int contactStamps, contactDry;
    public float lastRise;

    void Start()
    {
        _hull = GetComponent<HullBuoyancy>();
        _visuals = GetComponent<HullVisuals>();
        _rb = GetComponent<Rigidbody>();
        _waves = _hull != null ? _hull.waves : null;
        var cut = _visuals != null ? _visuals.WakeSource : null;
        if (_rb == null || _waves == null || cut == null || cut.Stations < 8) { enabled = false; return; }

        int n = cut.Stations;
        cut.WaterlineStation(0, out float first, out _, out _);
        cut.WaterlineStation(n - 1, out float last, out _, out _);
        float length = last - first;
        _scale = Mathf.Sqrt(Mathf.Max(length, 1f) / 4.2f);     // 1 on the dinghy
        for (int i = 0; i < n; i++)
        {
            cut.WaterlineStation(i, out float x, out float half, out _);
            if (half > _wideHalf) { _wideHalf = half; _wideX = x; }
        }
        cut.WaterlineStation(n / 8, out _edgeX, out float sternHalf, out _);
        _edgeHalf = Mathf.Max(sternHalf, 0.7f * _wideHalf);    // the sheet leaves a narrow stern wider than the stern is
        _midX = 0.5f * (first + last);
        _halfLen = 0.5f * (last - first);
        _line = _visuals.Waterline;
        _ready = true;
    }

    void OnEnable()
    {
        GerstnerWaveController.FoamEmitters.Add(this);
        GerstnerWaveController.HullShapes.Add(this);
        WakeEddies.All.Add(_whirls);
    }

    void OnDisable()
    {
        GerstnerWaveController.FoamEmitters.Remove(this);
        GerstnerWaveController.HullShapes.Remove(this);
        WakeEddies.All.Remove(_whirls);
        _marks.Clear(); _crests.Clear(); _drifts.Clear(); _whirls.Clear();
    }

    /// <summary>The hull's shape in the water, for the water shader (see GerstnerWaveController.HullShape).</summary>
    public bool GetHullShape(out GerstnerWaveController.HullShape s)
    {
        s = default;
        if (!_ready || displacement <= 0f) return false;
        float wet = Mathf.Clamp01(_hull.SubmergedVolume / Mathf.Max(_visuals.WakeSource.RestVolume, 1e-4f));
        if (wet <= 0f) return false;
        Vector3 f = transform.TransformDirection(_hull.LocalForward);
        f.y = 0f;
        if (f.sqrMagnitude < 1e-6f) return false;
        f.Normalize();
        Vector3 c = transform.TransformPoint(_hull.LocalForward * _midX + _hull.LocalUp * _visuals.WakeSource.Waterline);
        var fp = _waves.SampleFootprint(c, f, _halfLen, _wideHalf, _rb.linearVelocity);
        Vector3 v = _rb.linearVelocity;
        s.centre = new Vector2(c.x, c.z);
        s.forward = new Vector2(f.x, f.z);
        s.halfLength = _halfLen;
        s.halfBeam = Mathf.Max(_wideHalf, 0.1f);
        s.planeY = fp.height; s.slopeX = fp.slopeX; s.slopeZ = fp.slopeZ;
        s.speed = new Vector2(v.x, v.z).magnitude;
        s.strength = displacement * wet;
        return true;
    }

    /// <summary>Foam at every point where the hull's waterline meets the water. Worked out from the pose as drawn this frame.</summary>
    void CollectContact(List<GerstnerWaveController.FoamStamp> dst)
    {
        contactStamps = contactDry = 0;
        if (!_ready || _line == null) return;             // the waves can ask between OnEnable and Start, before _hull is set
        float amount = _visuals.foamAmount * contactFoam;
        if (amount <= 0f || _rb.isKinematic) return;
        Vector3 ahead3 = transform.TransformDirection(_hull.LocalForward);
        Vector2 ahead = new Vector2(ahead3.x, ahead3.z);
        if (ahead.sqrMagnitude < 1e-6f) return;
        ahead.Normalize();
        _line.Refresh(_waves);
        const int N = HullWaterline.Stations;
        for (int k = 0; k <= 2 * N; k++)
        {
            bool tip = k == 2 * N;                                      // the stem, ahead of the foremost station
            ref HullWaterline.Point p = ref _line.points[tip ? k - 1 : k];
            lastRise = p.height - p.at.y;
            if (!p.touching) { contactDry++; continue; }
            Vector3 n = tip ? ahead3 : p.normal;
            n.y = 0f;
            n = n.sqrMagnitude < 1e-6f ? ahead3 : n.normalized;
            Vector3 rel = p.hull - p.water;
            float flow = new Vector2(rel.x, rel.z).magnitude;
            float strong = 0.7f + 0.5f * Mathf.Min(flow / 2.5f, 1.6f) + 0.45f * Mathf.Clamp(p.sweep, 0f, 2f)
                      + 0.3f * Mathf.Min(Mathf.Abs(rel.y), 1.5f) + (p.buried ? 1.5f * Mathf.Clamp(lastRise, 0f, 0.3f) : 0f);
            // uneven along the hull and in time, as the small waves pass it
            strong *= 0.55f + 0.9f * Mathf.PerlinNoise(_travel * 1.6f + 0.6f * (k / 2), 2.2f + 5f * (k & 1));
            strong = Mathf.Min(strong, 2.4f) * amount;
            // a dinghy flares out above its waterline, so the foam is laid a hand's width outside the line to show from above
            float w = (contactWidth + 0.05f * strong) * _scale;
            contactStamps++;
            Vector3 at = tip ? p.at + ahead3 * (0.5f * _line.Spacing) : p.at;
            dst.Add(new GerstnerWaveController.FoamStamp
            {
                at = new Vector2(at.x, at.z) + new Vector2(n.x, n.z) * (contactOut * w),
                along = tip ? new Vector2(-ahead.y, ahead.x) : ahead,
                length = tip ? 0.1f : 0.65f * _line.Spacing, width = w,
                fresh = contactGain * strong, old = Mathf.Max(strong - 1.4f, 0f) * 0.1f
            });
        }
    }

    public void CollectFoam(List<GerstnerWaveController.FoamStamp> dst)
    {
        CollectContact(dst);
        dst.AddRange(_marks);
        foreach (var d in _drifts)
        {
            float left = d.amp * (1f - d.age / DriftLife);
            dst.Add(new GerstnerWaveController.FoamStamp
            {
                at = d.at, along = new Vector2(-d.way.y, d.way.x),
                length = (0.15f + 0.05f * d.age) * _scale, width = (0.13f + 0.05f * d.age) * _scale,
                fresh = 2f * left, old = 1.2f * left
            });
        }
        foreach (var c in _crests)
        {
            float amp = c.amp * Mathf.Clamp01(c.age / 0.25f) * (1f - c.age / CrestLife);
            dst.Add(new GerstnerWaveController.FoamStamp
            {
                at = c.at, along = new Vector2(-c.way.y, c.way.x),   // a crest lies across the way it travels
                length = (0.3f + 0.22f * c.age) * _scale, width = (0.24f + 0.06f * c.age) * _scale,
                fresh = c.age < 0.8f ? 1.2f * amp * _run : 0f, old = 0.3f * amp * _run,
                ripple = amp
            });
        }
    }

    void FixedUpdate() { using (PerfMarkers.WakeFixed.Auto()) VisualStep(); }

    void VisualStep()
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
        _whirls.Step(dt);
        float amount = _visuals.foamAmount;
        if (_rb.isKinematic || amount <= 0f) return;
        float foam = amount * wakeFoam;                 // the edge lines, drifts and specks; the crests keep 'amount'

        Vector3 fwdL = _hull.LocalForward, sideL = _hull.LocalSide, upL = _hull.LocalUp;
        float level = _visuals.WakeSource.Waterline;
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
                old = speck > 0.55f ? Rate(0.5f * foam * _run * (speck - 0.55f) * 3f, len) : 0f
            });
        }

        for (int s = -1; s <= 1; s += 2)
        {
            float wander = ((Mathf.PerlinNoise(_travel * 0.8f, s * 5.1f + 9f) - 0.5f) * 0.55f + (Mathf.PerlinNoise(_travel * 3.1f, s * 3.7f + 21f) - 0.5f) * 0.4f) * _scale;
            float clump = Mathf.Max(2.0f * Mathf.PerlinNoise(_travel * 1.7f, s * 2.3f + 4f) + 1.8f * Mathf.PerlinNoise(_travel * 4.3f, s * 6.1f + 14f) - 1.3f, 0f);   // patches, never a ruled line
            Vector3 edge = Local(_edgeX, s * _edgeHalf), wide = Local(_wideX, s * _wideHalf);
            // the edge that lies deeper drags more water: to leeward when the boat heels
            float deep = _waves.SampleWater(edge, out _) - edge.y;
            float share = Mathf.Clamp(0.75f + 3.5f * deep / _scale, 0f, 1.7f);
            clump *= share;
            if (_run > 0f && deep > -0.15f * _scale)
            {
                float len = 0.22f * _scale;
                _marks.Add(new GerstnerWaveController.FoamStamp
                {
                    at = new Vector2(edge.x, edge.z) + right * (s * (wander + 0.1f * _scale)), along = ahead,
                    length = len, width = (0.14f + 0.1f * _run + 0.08f * Mathf.Min(clump, 2f)) * _scale,
                    fresh = Rate(2.2f * foam * _run * clump, len), old = Rate(2.4f * foam * _run * clump, len)
                });
            }
            if (_run > 0f && Wet(wide))
            {
                float len = 0.3f * _scale;
                _marks.Add(new GerstnerWaveController.FoamStamp
                {
                    at = new Vector2(wide.x, wide.z) + right * (s * (wander + 0.08f * _scale)), along = ahead,
                    length = len, width = 0.24f * _scale,
                    fresh = Rate(1.0f * foam * _run * clump, len), old = Rate(0.6f * foam * _run * clump, len)
                });
            }

            // the edge rolls up: a whirl every hand to arm's length of travel, turning so that the water inside runs after the boat
            ref float next = ref (s < 0 ? ref _nextLeft : ref _nextRight);
            if (eddies > 0f && share > 0.1f && u > 0.4f && _travel >= next)
            {
                float power = Mathf.PerlinNoise(_travel * 5.3f, s * 1.7f + 33f), size = Mathf.PerlinNoise(_travel * 6.7f, s * 2.9f + 41f);
                next = _travel + (size < 0.42f ? 0.3f : Mathf.Lerp(0.5f, 1.5f, power)) * _scale;     // small ones close together, big ones apart
                float speed = eddies * Mathf.Min(0.17f * u, 0.75f) * Mathf.Lerp(0.4f, 1.7f, power) * Mathf.Min(share, 1.2f);
                if (size < 0.36f) speed *= -0.7f;                       // now and then one turns the other way
                _whirls.Add(new Vector2(edge.x, edge.z) + right * (s * (0.14f + 0.7f * (power - 0.5f)) * _scale), Mathf.Lerp(0.10f, 0.52f, size) * _scale, -speed * s);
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
                    speed = Mathf.Min(0.22f * u, 1f) * (0.4f + 1.3f * chance), amp = foam * _run * (0.3f + 1.4f * chance)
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
