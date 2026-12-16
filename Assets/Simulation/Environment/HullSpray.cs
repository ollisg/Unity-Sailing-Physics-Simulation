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
/// Left out: wind on the drops, spray landing as foam. The burst of a hull hitting the water is HullSplash.
/// </summary>
public class HullSpray : MonoBehaviour
{
    [Tooltip("Closing speed of the hull's side on the water (m/s) above which a sheet leaves the hull (chosen).")]
    [Min(0f)] public float minClosingSpeed = 0.8f;
    [Tooltip("Jet speed / closing speed (assumed).")]
    [Min(0f)] public float jetFactor = 2f;
    [Tooltip("Angle of the sheet above the water (degrees, assumed).")]
    [Range(0f, 80f)] public float launchAngle = 35f;
    [Tooltip("Drops per metre of waterline per second, per m/s of closing speed above the threshold (chosen).")]
    [Min(0f)] public float dropsPerMetre = 250f;
    [Tooltip("Drag on the drops (Unity's particle drag, scaled by speed; chosen).")]
    [Min(0f)] public float drag = 0.5f;
    [Tooltip("Size of one drop as drawn (m).")]
    [Min(0.001f)] public float dropSize = 0.035f;
    [Tooltip("Most drops in the air at once.")]
    [Min(10)] public int maxDrops = 3000;

    HullBuoyancy _hull;
    Rigidbody _rb;
    GerstnerWaveController _waves;
    ParticleSystem _ps;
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
        r.material = MakeMaterial(sh, Dot());
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        _ps.Play();

        float maxUp = float.MinValue;
        foreach (var v in _hull.LocalVertices) maxUp = Mathf.Max(maxUp, Vector3.Dot(v, _hull.LocalUp));
        var w = _hull.WakeSource;
        if (w == null) { enabled = false; return; }
        _freeboard = maxUp - w.Waterline;
        _carry = new float[2 * w.Stations];
        _ready = true;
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
    }

    void LateUpdate()
    {
        if (!_ready || _rb.isKinematic) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        var w = _hull.WakeSource;
        var lim = _ps.limitVelocityOverLifetime; lim.drag = drag;
        Vector3 fwdL = _hull.LocalForward, sideL = _hull.LocalSide, upL = _hull.LocalUp;
        Vector3 up = transform.TransformDirection(upL);
        float g = Physics.gravity.magnitude;
        float spacing = w.Stations > 1 ? Mathf.Abs(Station(w, 1) - Station(w, 0)) : 0.1f;
        float a = launchAngle * Mathf.Deg2Rad;
        var ep = new ParticleSystem.EmitParams();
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
                if (Vector3.Dot(hullV, n) + 1.5f < minClosingSpeed) { _carry[k] = 0f; continue; }   // no wave orbit can make up the rest
                float h = _waves.SampleWater(p, out Vector3 waterV);
                float rise = h - p.y;                                       // where the water meets the side, above the resting waterline
                if (rise < keel) { _carry[k] = 0f; continue; }
                rise = Mathf.Min(rise, _freeboard);                          // the side buried: the sheet leaves the deck's edge
                float vn = Vector3.Dot(hullV - waterV, n);
                float excess = vn - minClosingSpeed;
                if (excess <= 0f) { _carry[k] = 0f; continue; }
                _carry[k] += dropsPerMetre * excess * spacing * dt;
                int count = Mathf.Min((int)_carry[k], 64);
                _carry[k] -= count;
                Vector3 at = p + up * rise, along = transform.TransformDirection(fwdL);
                for (int c = 0; c < count; c++)
                {
                    float vj = jetFactor * vn * Rnd(0.6f, 1.1f);
                    float aj = a + Rnd(-0.2f, 0.2f);
                    Vector3 dir = n * Mathf.Cos(aj) + Vector3.up * Mathf.Sin(aj);
                    ep.position = at + along * (Rnd(-0.5f, 0.5f) * spacing);
                    ep.velocity = waterV + dir * vj;
                    ep.startLifetime = 2f * vj * Mathf.Sin(Mathf.Max(aj, 0.1f)) / g + 0.15f;   // up and back down, without drag
                    ep.startSize = dropSize * Rnd(0.6f, 1.4f);
                    ep.applyShapeToPosition = false;
                    _ps.Emit(ep, 1);
                }
            }
        }
    }

    // its own generator: Unity's shared one also picks the sea's seed
    readonly System.Random _rnd = new System.Random(1);
    float Rnd(float lo, float hi) => lo + (hi - lo) * (float)_rnd.NextDouble();

    static float Station(HullWakeSource w, int i) { w.WaterlineStation(i, out float x, out _, out _); return x; }
}
