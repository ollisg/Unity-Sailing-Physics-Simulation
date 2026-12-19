using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Spray thrown off the hull where its side meets the water fast. Visual only: nothing here pushes on the boat.
/// Added at start by HullBuoyancy (Spray on), not in a headless run.
///
/// Along the waterline (the stations of HullWakeSource, both sides) the hull's side pushes into the water at the
/// closing speed v_n = (hull point velocity − water velocity) · outward normal; the normal comes from the waterline's
/// slope, so at the bow a moving hull closes on the water at about U · slope, the same quantity as the thin-ship
/// source strength. Above a threshold a thin sheet leaves the hull:
///   jet speed     = Jet Factor · v_n       (assumed 2: the sheet at a body entering water leaves at about twice the
///                                           body's own entry speed)
///   jet direction = outward, tilted Launch Angle above the water (assumed)
///   drops         = Drops Per Metre · (v_n − Min Closing Speed) per metre of waterline and second (chosen)
/// The drops fly under gravity with Unity's particle drag, scaled by their speed (drag on a drop grows with the square of
/// its speed; coefficient chosen near 3 ρ_air C_d / (8 ρ_water r) for drops of about a millimetre).
/// Where the drops come down they leave a little foam (from where they would land without drag), and harder sheets carry
/// some mist. Left out: wind on the drops. The burst of a hull hitting the water is HullSplash.
/// </summary>
public class HullSpray : MonoBehaviour, GerstnerWaveController.IFoamEmitter
{
    [Tooltip("Closing speed of the hull's side on the water (m/s) above which a sheet leaves the hull (chosen).")]
    [Min(0f)] public float minClosingSpeed = 0.35f;
    [Tooltip("Jet speed / closing speed (assumed).")]
    [Min(0f)] public float jetFactor = 2f;
    [Tooltip("Angle of the sheet above the water (degrees, assumed).")]
    [Range(0f, 80f)] public float launchAngle = 35f;
    [Tooltip("Drops per metre of waterline per second, per m/s of closing speed above the threshold (chosen).")]
    [Min(0f)] public float dropsPerMetre = 330f;
    [Tooltip("Drag on the drops (Unity's particle drag, scaled by speed; chosen).")]
    [Min(0f)] public float drag = 0.13f;
    [Tooltip("Size of one drop as drawn (m).")]
    [Min(0.001f)] public float dropSize = 0.06f;
    [Tooltip("Speed (m/s) every drop gets on top of the jet, so that the weak sheet of a slow boat still shows (chosen).")]
    [Min(0f)] public float minThrow = 0.5f;
    [Tooltip("Extra drops and jet speed at the bow: the foremost third of the waterline throws up to this many times more drops (2026-12-19, the author's request; chosen).")]
    [Min(0f)] public float bowBoost = 3f;
    [Tooltip("Slowest sideways speed of a drop away from the hull, as a share of the boat's speed, plus 0.5 m/s: slower drops are overtaken by the widening hull and seen inside it (2026-12-19; chosen).")]
    [Min(0f)] public float outwardShare = 0.7f;
    [Tooltip("Most drops in the air at once.")]
    [Min(10)] public int maxDrops = 5000;

    HullBuoyancy _hull;
    Rigidbody _rb;
    GerstnerWaveController _waves;
    ParticleSystem _ps, _mist;
    readonly List<GerstnerWaveController.FoamStamp> _landed = new List<GerstnerWaveController.FoamStamp>(64);
    float _scale = 1f;
    float[] _carry;        // fractional drops waiting, per station and side
    float _freeboard;      // resting freeboard (m above the waterline), the highest the water can meet the side
    bool _ready;

    void Start()
    {
        _hull = GetComponent<HullBuoyancy>();
        _rb = GetComponent<Rigidbody>();
        _waves = _hull != null ? _hull.waves : null;
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (_hull == null || _rb == null || _waves == null || sh == null)
        {
            if (sh == null) Debug.LogWarning("HullSpray: no URP particle shader in this build; no spray.", this);
            enabled = false; return;
        }
        var go = new GameObject("Hull Spray") { hideFlags = HideFlags.DontSave };
        _ps = go.AddComponent<ParticleSystem>();
        _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = _ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 1f;
        main.maxParticles = maxDrops;
        main.playOnAwake = false;
        main.startSize = dropSize;
        main.startColor = new Color(0.95f, 0.97f, 1f, 0.75f);
        var em = _ps.emission; em.enabled = false;
        var shape = _ps.shape; shape.enabled = false;
        var lim = _ps.limitVelocityOverLifetime;
        lim.enabled = true; lim.limit = 1000f; lim.drag = drag;
        lim.multiplyDragByParticleVelocity = true; lim.multiplyDragByParticleSize = false;
        var col = _ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;   // a fast drop shows as a short streak
        r.velocityScale = 0.025f; r.lengthScale = 1.2f;
        r.material = MakeMaterial(sh, Dot());
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        _ps.Play();
        _mist = HullSplash.MakeSystem("Hull Spray Mist", sh, HullSplash.Puff(), 600, 0.35f, 0.4f);

        float maxUp = float.MinValue;
        foreach (var v in _hull.LocalVertices) maxUp = Mathf.Max(maxUp, Vector3.Dot(v, _hull.LocalUp));
        var w = _hull.WakeSource;
        if (w == null) { enabled = false; return; }
        _freeboard = maxUp - w.Waterline;
        _carry = new float[2 * w.Stations];
        w.WaterlineStation(0, out float first, out _, out _);
        w.WaterlineStation(w.Stations - 1, out float last, out _, out _);
        _scale = Mathf.Sqrt(Mathf.Max(last - first, 1f) / 4.2f);
        _ready = true;
    }

    void OnEnable() => GerstnerWaveController.FoamEmitters.Add(this);
    void OnDisable()
    {
        GerstnerWaveController.FoamEmitters.Remove(this);
        _landed.Clear();
        if (_ps != null) _ps.Clear();
        if (_mist != null) _mist.Clear();
    }

    public void CollectFoam(List<GerstnerWaveController.FoamStamp> dst) => dst.AddRange(_landed);

    /// <summary>White water in the day's light: the particle shader is unlit, so the colour carries the sun and sky.</summary>
    internal static Color Lit(float alpha)
    {
        var sun = RenderSettings.sun;
        Color light = sun != null ? sun.color * sun.intensity : Color.white;
        Color c = light * 0.7f + RenderSettings.ambientSkyColor * 0.45f;
        return new Color(Mathf.Clamp(c.r, 0.35f, 1f), Mathf.Clamp(c.g, 0.38f, 1f), Mathf.Clamp(c.b, 0.42f, 1f), alpha);
    }

    static Texture2D Dot()
    {
        // a soft round dot
        const int n = 32;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
            float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
        }
        tex.Apply();
        return tex;
    }

    /// <summary>A see-through unlit particle material with this picture.</summary>
    internal static Material MakeMaterial(Shader sh, Texture2D tex)
    {
        var m = new Material(sh) { hideFlags = HideFlags.DontSave, renderQueue = (int)RenderQueue.Transparent };
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        return m;
    }

    void OnDestroy()
    {
        if (_ps != null) Destroy(_ps.gameObject);
        if (_mist != null) Destroy(_mist.gameObject);
    }

    void LateUpdate()
    {
        _landed.Clear();
        if (!_ready || _rb.isKinematic) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        var w = _hull.WakeSource;
        var lim = _ps.limitVelocityOverLifetime; lim.drag = drag;
        Vector3 fwdL = _hull.LocalForward, sideL = _hull.LocalSide, upL = _hull.LocalUp;
        Vector3 up = transform.TransformDirection(upL);
        Vector3 side = transform.TransformDirection(sideL);
        float g = Physics.gravity.magnitude;
        float spacing = w.Stations > 1 ? Mathf.Abs(Station(w, 1) - Station(w, 0)) : 0.1f;
        float a = launchAngle * Mathf.Deg2Rad;
        var ep = new ParticleSystem.EmitParams();
        float xFirst = Station(w, 0), xLast = Station(w, w.Stations - 1);
        for (int i = 0; i < w.Stations; i++)
        {
            w.WaterlineStation(i, out float x, out float half, out float slope);
            if (half < 0.01f) continue;
            float keel = w.Keel(i);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 pL = fwdL * x + sideL * (s * half) + upL * w.Waterline;
                Vector3 nL = (fwdL * (-slope) + sideL * s).normalized;
                Vector3 p = transform.TransformPoint(pL), n = transform.TransformDirection(nL);
                n.y = 0f;
                if (n.sqrMagnitude < 1e-6f) continue;
                n.Normalize();
                Vector3 hullV = _rb.GetPointVelocity(p);
                int k = (i << 1) | (s > 0 ? 1 : 0);
                if (Vector3.Dot(hullV, n) + 1.2f < minClosingSpeed) { _carry[k] = 0f; continue; }   // no wave orbit can make up the rest
                float h = _waves.SampleWater(p, out Vector3 waterV);
                float rise = h - p.y;                                       // where the water meets the side, above the resting waterline
                if (rise < keel) { _carry[k] = 0f; continue; }
                rise = Mathf.Min(rise, _freeboard);                          // the side buried: the sheet leaves the deck's edge
                float vn = Vector3.Dot(hullV - waterV, n);
                float excess = vn - minClosingSpeed;
                if (excess <= 0f) { _carry[k] = 0f; continue; }
                float bowT = Mathf.Clamp01((((x - Mathf.Min(xFirst, xLast)) / Mathf.Max(Mathf.Abs(xLast - xFirst), 0.01f)) - 0.65f) / 0.35f);   // 0 aft of the foremost third, 1 at the stem
                _carry[k] += dropsPerMetre * (excess + 0.15f) * (1f + bowBoost * bowT) * spacing * dt;
                int count = Mathf.Min((int)_carry[k], 64);
                _carry[k] -= count;
                Vector3 at = p + up * rise, along = transform.TransformDirection(fwdL);
                for (int c = 0; c < count; c++)
                {
                    float vj = (jetFactor * vn + minThrow) * Rnd(0.6f, 1.1f);
                    float aj = a + Rnd(-0.2f, 0.2f);
                    Vector3 dir = n * Mathf.Cos(aj) + Vector3.up * Mathf.Sin(aj);
                    // sideways away from the hull at least as fast as the hull widens under it
                    float lateral = vj * Mathf.Cos(aj) * Mathf.Abs(Vector3.Dot(n, side));
                    float needed = outwardShare * hullV.magnitude + 0.8f;
                    if (lateral < needed) vj *= Mathf.Min(needed / Mathf.Max(lateral, 0.05f), 4f);
                    // started just clear of the side and the surface, where they can be seen
                    ep.position = at + n * 0.2f + Vector3.up * 0.04f + along * (Rnd(-0.5f, 0.5f) * spacing);
                    ep.velocity = waterV + hullV * 0.3f + dir * vj;   // part of the hull's own motion goes with the sheet
                    ep.startLifetime = 2f * vj * Mathf.Sin(Mathf.Max(aj, 0.1f)) / g + 0.15f;   // up and back down, without drag
                    ep.startSize = dropSize * Rnd(0.6f, 1.4f);
                    ep.startColor = Lit(Rnd(0.6f, 0.95f));
                    ep.applyShapeToPosition = false;
                    _ps.Emit(ep, 1);
                }
                if (count == 0) continue;
                // where this sheet comes down
                float flight = 2f * jetFactor * vn * Mathf.Sin(a) / g;
                Vector3 down = p + (waterV + hullV * 0.3f + n * (jetFactor * vn * Mathf.Cos(a))) * flight;
                _landed.Add(new GerstnerWaveController.FoamStamp
                {
                    at = new Vector2(down.x, down.z), along = new Vector2(along.x, along.z).normalized,
                    length = 0.14f * _scale, width = 0.12f * _scale,
                    fresh = Mathf.Min(excess, 1.5f) * 2.5f, old = Mathf.Min(excess, 1.5f)
                });
                // a harder sheet breaks into mist
                if (excess > 0.6f && Rnd(0f, 1f) < (excess - 0.6f) * 8f * dt)
                {
                    var puff = new ParticleSystem.EmitParams { applyShapeToPosition = false };
                    puff.position = at + Vector3.up * Rnd(0.05f, 0.2f);
                    puff.velocity = waterV + hullV * 0.4f + (n + Vector3.up * Rnd(0.6f, 1.2f)).normalized * (vn * Rnd(0.6f, 1.2f));
                    puff.startLifetime = Rnd(0.4f, 0.9f) * _scale;
                    puff.startSize = 0.35f * _scale * Rnd(0.7f, 1.4f);
                    puff.startColor = Lit(Rnd(0.2f, 0.4f));
                    puff.rotation = Rnd(0f, 360f);
                    _mist.Emit(puff, 1);
                }
            }
        }
    }

    // its own generator: Unity's shared one also picks the sea's seed
    readonly System.Random _rnd = new System.Random(1);
    float Rnd(float lo, float hi) => lo + (hi - lo) * (float)_rnd.NextDouble();

    static float Station(HullWakeSource w, int i) { w.WaterlineStation(i, out float x, out _, out _); return x; }
}
