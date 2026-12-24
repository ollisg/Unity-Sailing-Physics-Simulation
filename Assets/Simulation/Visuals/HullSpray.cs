using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spray thrown off the hull where its side meets the water fast. Picture only: nothing here pushes on the boat.
/// Added at start by HullVisuals (Spray on), not in a headless run.
///
/// At every point where the water meets the hull as it lies now (HullWaterline: heel, trim and waves included) the surface
/// pushes into the water at v_n = (hull point velocity − water velocity) · outward normal, and the water's edge runs out along the
/// hull at c = v_n / sin(angle between hull and water): the flatter the side lies on the water, the faster. Above a threshold a
/// thin sheet leaves the hull:
///   direction   = up along the hull's own surface there, as whisker spray does under a planing hull. So heel turns it: low and far to
///                 leeward, where the side lies flatter on the water, short and steep to windward. Held within Lowest and Steepest Angle.
///   speed       = Jet Factor · c           (2: the sheet ahead of a wedge entering water runs at about twice the speed of the
///                                           water's edge, Wagner's theory). c grows with the boat's speed, so the throw's
///                                           length and height grow with its square; nothing else sets the range.
///   amount      = Drops Per Metre · (c − Min Closing Speed) per metre of waterline and second (chosen)
/// The bow wave also breaks along the sides, from just behind the bow aft: there c is at least Side Froth · boat speed (above 1.2 m/s), which
/// gives the low white band seen on both sides of a running Laser in the London 2012 film (chosen by eye from it).
/// Part of the sheet stays together as froth near the hull, the rest tears into strings of drops. Wind, air drag and the hull
/// itself act on both in SprayDrops. Where they come down they leave foam. The burst of a hull hitting the water is HullSplash.
/// </summary>
public class HullSpray : MonoBehaviour, GerstnerWaveController.IFoamEmitter
{
    [Tooltip("Speed of the water's edge out along the hull (m/s) above which a sheet leaves the hull (chosen).")]
    [Min(0f)] public float minClosingSpeed = 0.15f;
    [Tooltip("Jet speed / speed of the water's edge along the hull (theory for a wedge: about 2).")]
    [Min(0f)] public float jetFactor = 2f;
    [Tooltip("Lowest angle of the sheet above the water (degrees, chosen): a flat bottom still throws a little upward.")]
    [Range(0f, 80f)] public float lowestAngle = 14f;
    [Tooltip("Steepest angle of the sheet above the water (degrees, chosen): a side that stands upright still throws outward.")]
    [Range(0f, 85f)] public float steepestAngle = 58f;
    [Tooltip("Clusters of drops per metre of waterline per second, per m/s above the threshold (chosen).")]
    [Min(0f)] public float dropsPerMetre = 380f;
    [Tooltip("Share of the clusters that stay near the hull as froth (chosen).")]
    [Range(0f, 1f)] public float frothShare = 0.4f;
    [Tooltip("Size of a cluster of drops as drawn on a dinghy (m).")]
    [Min(0.001f)] public float dropSize = 0.15f;
    [Tooltip("Size of a cloud of froth as drawn on a dinghy (m).")]
    [Min(0.001f)] public float frothSize = 0.27f;
    [Tooltip("Extra drops at the bow: the foremost third of the hull throws up to this many times more (2026-12-19, the author's request; chosen).")]
    [Min(0f)] public float bowBoost = 2.5f;
    [Tooltip("Low froth along the sides where the bow wave breaks: its water runs out at this share of the boat's speed (chosen by eye from film). 0 = none.")]
    [Range(0f, 0.5f)] public float sideFroth = 0.21f;
    [Tooltip("Foam the spray leaves where it comes down (1 = as tuned, chosen). 0 = none.")]
    [Min(0f)] public float landedFoam = 1f;

    HullBuoyancy _hull;
    HullVisuals _visuals;
    Rigidbody _rb;
    GerstnerWaveController _waves;
    HullWaterline _line;
    SprayDrops _white;
    readonly List<GerstnerWaveController.FoamStamp> _landed = new List<GerstnerWaveController.FoamStamp>(64);
    readonly float[] _carry = new float[2 * HullWaterline.Stations];        // fractional drops waiting, per point
    float _scale = 1f, _travel;
    bool _ready;

    void Start()
    {
        _hull = GetComponent<HullBuoyancy>();
        _visuals = GetComponent<HullVisuals>();
        _rb = GetComponent<Rigidbody>();
        _waves = _hull != null ? _hull.waves : null;
        _line = _visuals != null ? _visuals.Waterline : null;
        if (_rb != null && _waves != null && _line != null) _white = SprayDrops.For(_hull, _rb);
        if (_white == null) { enabled = false; return; }
        _scale = Mathf.Sqrt(Mathf.Max(_line.X1 - _line.X0, 1f) / 4.2f);     // 1 on the dinghy
        _ready = true;
    }

    void OnEnable() => GerstnerWaveController.FoamEmitters.Add(this);
    void OnDisable()
    {
        GerstnerWaveController.FoamEmitters.Remove(this);
        _landed.Clear();
        if (_white != null) _white.Clear();
    }

    void OnDestroy() { if (_white != null) Destroy(_white.gameObject); }

    public void CollectFoam(List<GerstnerWaveController.FoamStamp> dst) => dst.AddRange(_landed);

    /// <summary>The way a sheet leaves the hull at this point: up along its surface, held between two angles above the water.</summary>
    internal static Vector3 SheetWay(in HullWaterline.Point p, float lowest, float steepest, out float angle)
    {
        Vector3 level = new Vector3(p.normal.x, 0f, p.normal.z);
        level = level.sqrMagnitude > 1e-6f ? level.normalized : new Vector3(p.along.x, 0f, p.along.z).normalized;
        float outward = Vector3.Dot(p.along, level);
        angle = Mathf.Clamp(Mathf.Atan2(p.along.y, outward) * Mathf.Rad2Deg, lowest, steepest) * Mathf.Deg2Rad;
        return level;
    }

    void LateUpdate() { using (PerfMarkers.SprayLate.Auto()) VisualStep(); }

    void VisualStep()
    {
        _landed.Clear();
        float dt = Time.deltaTime;
        if (!_ready || _rb.isKinematic || dt <= 0f) return;
        Vector3 run = _rb.linearVelocity; run.y = 0f;
        _travel += run.magnitude * dt;
        if (run.sqrMagnitude < 0.04f && Mathf.Abs(_rb.linearVelocity.y) + _rb.angularVelocity.magnitude < 0.3f) return;   // lying still
        _line.Refresh(_waves);
        float g = Physics.gravity.magnitude, spacing = _line.Spacing;
        Vector3 fwd = transform.TransformDirection(_hull.LocalForward);
        Vector2 ahead = new Vector2(fwd.x, fwd.z).normalized;
        float u = Mathf.Max(Vector3.Dot(run, fwd), 0f), breaking = sideFroth * Mathf.Max(u - 1.2f, 0f) * 1.45f;
        for (int k = 0; k < _carry.Length; k++)
        {
            ref HullWaterline.Point p = ref _line.points[k];
            float place = (k / 2 + 0.5f) / HullWaterline.Stations;           // 0 at the stern, 1 at the stem
            float sweep = Mathf.Max(p.sweep, breaking * Mathf.SmoothStep(0f, 1f, (0.92f - place) / 0.2f) * Mathf.SmoothStep(0f, 1f, (place - 0.05f) / 0.25f));
            float excess = p.touching ? sweep - minClosingSpeed : 0f;
            if (excess <= 0f) { _carry[k] = 0f; continue; }
            float bow = Mathf.Clamp01((place - 0.65f) / 0.35f);
            // the sheet comes in gusts along the hull, as small waves pass it
            float gust = 0.35f + 1.3f * Mathf.PerlinNoise(_travel * 1.9f + 0.35f * (k / 2), 3.1f + 7.7f * (k & 1));
            _carry[k] += dropsPerMetre * gust * excess * (1f + bowBoost * bow) * spacing * dt;
            int count = Mathf.Min((int)_carry[k], 40);
            _carry[k] = Mathf.Min(_carry[k] - count, 1f);
            Vector3 level = SheetWay(p, lowestAngle, steepestAngle, out float angle);
            float jet = Mathf.Min(jetFactor * sweep, 10f);
            Vector3 carried = p.water + run * 0.12f;                        // the hull drags a little water along
            for (int c = 0; c < count; c++)
            {
                bool froth = _white.Rnd(0f, 1f) < frothShare;
                // most of a sheet is slow, thick water; a few strings leave at the full jet speed
                float q = _white.Rnd(0f, 1f), v = jet * (froth ? 0.25f + 0.4f * q : 0.35f + 0.75f * q * q);
                float a = angle * _white.Rnd(0.7f, 1.3f);
                Vector3 at = p.at + level * (0.04f + 0.05f * _white.Rnd(0f, 1f)) + fwd * (_white.Rnd(-0.5f, 0.5f) * spacing);
                Vector3 way = (level + fwd * _white.Rnd(-0.22f, 0.12f)).normalized * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
                float rise = v * Mathf.Sin(a) + p.water.y, life = 2f * Mathf.Max(rise, 0f) / g + _white.Rnd(0.10f, 0.22f);
                if (froth) _white.Cloud(at, carried + way * v, life + 0.15f, frothSize * _scale * _white.Rnd(0.6f, 1.4f) * (0.7f + 0.3f * Mathf.Min(excess, 2f)), _white.Rnd(0.45f, 0.8f));
                else _white.Drop(at, carried + way * v, life, dropSize * _scale * _white.Rnd(0.6f, 1.6f) * (1.1f - 0.65f * q), _white.Rnd(0.7f, 1f) * (1f - 0.45f * q));   // the fastest strings are the thinnest
            }
            // where the middle of this sheet comes down: a ragged patch, not a line
            float patchy = Mathf.Max(gust - 0.55f, 0f) * landedFoam;
            if (patchy <= 0f) continue;
            float vm = 0.5f * jet, flight = 2f * vm * Mathf.Sin(angle) / g;
            Vector3 down = p.at + level * (0.1f + vm * Mathf.Cos(angle) * flight);
            float strong = Mathf.Min(excess, 1.6f) * patchy;
            float len = 0.75f * spacing, rate = strong * Mathf.Max(u, 1f) / (1.06f * len);   // a mark sweeping past leaves the same at any speed
            _landed.Add(new GerstnerWaveController.FoamStamp
            {
                at = new Vector2(down.x, down.z), along = ahead,
                length = len, width = (0.10f + 0.07f * Mathf.Min(jet, 5f)) * _scale,
                fresh = 0.9f * rate, old = 0.45f * rate
            });
        }
    }
}
