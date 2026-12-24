using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.ParticleSystemJobs;
using UnityEngine.Rendering;

/// <summary>
/// The white water in the air round a hull, thrown by HullSpray and HullSplash. Picture only. Two particle systems for both:
/// "drops" (torn strings of drops, drawn along their flight) and "froth" (loose clouds that swell as they thin). One particle is
/// a small cluster, drawn from four patterns, so a few hundred look like many thousand drops.
///
/// Each frame a Burst job on Unity's worker threads moves them on:
///  - air drag, a = k |v − wind| (wind − v): k falls with a drop's size, so froth is blown to leeward and heavy strings carry on;
///  - the hull: water does not pass through it. What has got under the hull's skin is put back outside and takes the hull's own
///    sideways speed; what falls on the deck ends there.
/// The drag factors are chosen for clusters some millimetres thick, not measured.
/// </summary>
public class SprayDrops : MonoBehaviour
{
    ParticleSystem _drops, _froth;
    HullWaterline _line;
    HullBuoyancy _hull;
    Rigidbody _rb;
    NativeArray<float> _half, _top;
    GameObject _frothObject;
    Unity.Mathematics.Random _rnd = new Unity.Mathematics.Random(7);   // its own: Unity's shared one also picks the sea's seed
    public int Alive => _drops == null ? 0 : _drops.particleCount + _froth.particleCount;

    static readonly System.Collections.Generic.Dictionary<HullBuoyancy, SprayDrops> ByHull = new System.Collections.Generic.Dictionary<HullBuoyancy, SprayDrops>();

    /// <summary>This hull's white water, made on first use; null without a hull shape or the particle shader.</summary>
    public static SprayDrops For(HullBuoyancy hull, Rigidbody rb, int maxDrops = 3000)
    {
        if (ByHull.TryGetValue(hull, out var d) && d != null) return d;
        var line = hull.TryGetComponent(out HullVisuals visuals) ? visuals.Waterline : null;
        d = line != null ? Make(hull, rb, line, maxDrops) : null;
        if (d != null) ByHull[hull] = d;
        return d;
    }

    static SprayDrops Make(HullBuoyancy hull, Rigidbody rb, HullWaterline line, int maxDrops)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) { Debug.LogWarning("SprayDrops: no URP particle shader in this build; no spray.", hull); return null; }
        var go = new GameObject("Hull Spray") { hideFlags = HideFlags.DontSave };
        var d = go.AddComponent<SprayDrops>();
        d._hull = hull; d._rb = rb; d._line = line;
        d._half = new NativeArray<float>(line.half, Allocator.Persistent);
        d._top = new NativeArray<float>(line.top, Allocator.Persistent);
        Texture2D strings = Clusters(true), clouds = Clusters(false);
        d._drops = d.System(go, sh, strings, maxDrops, 1f, 0.5f, 1.15f);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.035f; r.lengthScale = 1.2f;
        d._frothObject = new GameObject("Hull Spray Froth") { hideFlags = HideFlags.DontSave };
        d._frothObject.AddComponent<Froth>().owner = d;
        d._froth = d.System(d._frothObject, sh, clouds, maxDrops / 3, 0.75f, 0.55f, 1.7f);
        return d;
    }

    /// <summary>The job must be started from a script on the particle system's own object, and there are two of them.</summary>
    class Froth : MonoBehaviour
    {
        public SprayDrops owner;
        void OnParticleUpdateJobScheduled() { if (owner != null) owner._frothJob = owner.Fly(owner._froth, 0.16f, owner._frothJob); }
    }
    void OnParticleUpdateJobScheduled() => _dropsJob = Fly(_drops, 0.045f, _dropsJob);
    JobHandle _dropsJob, _frothJob;

    void OnDestroy()
    {
        _dropsJob.Complete(); _frothJob.Complete();
        if (_hull is object) ByHull.Remove(_hull);
        if (_frothObject != null) Destroy(_frothObject);
        if (_half.IsCreated) _half.Dispose();
        if (_top.IsCreated) _top.Dispose();
    }

    public void Clear() { if (_drops != null) _drops.Clear(); if (_froth != null) _froth.Clear(); }

    public float Rnd(float lo, float hi) => _rnd.NextFloat(lo, hi);

    public void Drop(Vector3 at, Vector3 v, float life, float size, float alpha) => Emit(_drops, at, v, life, size, alpha);
    public void Cloud(Vector3 at, Vector3 v, float life, float size, float alpha) => Emit(_froth, at, v, life, size, alpha);

    static Color _light; static int _litFrame = -1;
    void Emit(ParticleSystem ps, Vector3 at, Vector3 v, float life, float size, float alpha)
    {
        if (_litFrame != Time.frameCount)
        {
            // the particle shader is unlit, so the colour carries the sun and the sky
            _litFrame = Time.frameCount;
            var sun = RenderSettings.sun;
            Color c = (sun != null ? sun.color * sun.intensity : Color.white) * 0.7f + RenderSettings.ambientSkyColor * 0.45f;
            _light = new Color(Mathf.Clamp(c.r, 0.35f, 1f), Mathf.Clamp(c.g, 0.38f, 1f), Mathf.Clamp(c.b, 0.42f, 1f), 1f);
        }
        var tint = _light * _rnd.NextFloat(0.86f, 1f); tint.a = alpha;
        ps.Emit(new ParticleSystem.EmitParams
        {
            position = at, velocity = v, startLifetime = life, startSize = size, startColor = tint,
            rotation = _rnd.NextFloat(0f, 360f), applyShapeToPosition = false
        }, 1);
    }

    ParticleSystem System(GameObject go, Shader sh, Texture2D tex, int max, float gravity, float sizeStart, float sizeEnd)
    {
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = gravity; main.maxParticles = Mathf.Max(max, 10); main.playOnAwake = false;
        var em = ps.emission; em.enabled = false;
        var shape = ps.shape; shape.enabled = false;
        var col = ps.colorOverLifetime; col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(0.6f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.75f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;
        var grow = ps.sizeOverLifetime; grow.enabled = true;      // a sheet opens out as it breaks up
        grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, sizeStart, 1f, sizeEnd));
        var sheet = ps.textureSheetAnimation; sheet.enabled = true;
        sheet.numTilesX = sheet.numTilesY = 2;
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0.999f);   // one of the four patterns each
        var r = go.GetComponent<ParticleSystemRenderer>();
        var m = new Material(sh) { hideFlags = HideFlags.DontSave, renderQueue = (int)RenderQueue.Transparent };
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white);
        r.material = m;
        r.maxParticleSize = 0.3f;
        r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        ps.Play();
        return ps;
    }

    /// <summary>Four patterns of drops in one picture: strings along the flight (sideways is up in the picture), or loose clouds.</summary>
    static Texture2D Clusters(bool strings)
    {
        const int N = 256, T = N / 2;
        var a = new float[N * N];
        var rnd = new System.Random(strings ? 11 : 23);
        float R(float lo, float hi) => lo + (hi - lo) * (float)rnd.NextDouble();
        for (int tile = 0; tile < 4; tile++)
        {
            int ox = (tile & 1) * T, oy = (tile >> 1) * T;
            int dots = strings ? 34 : 150;
            for (int d = 0; d < dots; d++)
            {
                float ang = R(0f, 6.283f), rad = (strings ? 0.40f : 0.44f) * Mathf.Pow(R(0f, 1f), strings ? 0.8f : 0.6f);
                float cx = 0.5f + rad * Mathf.Cos(ang), cy = 0.5f + rad * Mathf.Sin(ang) * (strings ? 0.6f : 1f);
                float big = R(0f, 1f); big *= big * big;
                float r = (strings ? 0.016f + 0.05f * big : 0.010f + 0.030f * big) * (1.15f - rad);
                float strength = strings ? R(0.7f, 1f) : R(0.35f, 0.9f), stretch = strings ? R(1.2f, 3.2f) : 1f;
                int x0 = Mathf.Max((int)((cx - r * stretch) * T) - 1, 1), x1 = Mathf.Min((int)((cx + r * stretch) * T) + 2, T - 1);
                int y0 = Mathf.Max((int)((cy - r) * T) - 1, 1), y1 = Mathf.Min((int)((cy + r) * T) + 2, T - 1);
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        float dx = ((x + 0.5f) / T - cx) / (r * stretch), dy = ((y + 0.5f) / T - cy) / r;
                        float v = Mathf.Clamp01((1f - Mathf.Sqrt(dx * dx + dy * dy)) * 2.2f) * strength;
                        int at = ox + x + N * (oy + y);
                        a[at] = 1f - (1f - a[at]) * (1f - v);
                    }
            }
            // a thin veil behind the drops, thickest in the middle, so a cluster reads as one body of water
            for (int y = 1; y < T - 1; y++)
                for (int x = 1; x < T - 1; x++)
                {
                    float dx = (x + 0.5f) / T * 2f - 1f, dy = (y + 0.5f) / T * 2f - 1f;
                    float noise = Mathf.PerlinNoise(x * 0.07f + 31f * tile, y * 0.07f + 5f);
                    float veil = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)) * Mathf.Clamp01(noise * 1.8f - 0.35f) * (strings ? 0.45f : 0.5f);
                    int at = ox + x + N * (oy + y);
                    a[at] = 1f - (1f - a[at]) * (1f - veil);
                }
        }
        var px = new Color32[N * N];
        for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, (byte)(255f * a[i]));
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = strings ? "Spray strings" : "Spray clouds", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        tex.SetPixels32(px); tex.Apply(true);
        return tex;
    }

    JobHandle Fly(ParticleSystem ps, float drag, JobHandle before)
    {
        if (ps == null || _hull == null || !_half.IsCreated || ps.particleCount == 0) return before;
        Transform tr = _hull.transform;
        var weather = WeatherController.Instance;
        return new FlyJob
        {
            half = _half, top = _top, origin = tr.position,
            fwd = tr.TransformDirection(_hull.LocalForward), side = tr.TransformDirection(_hull.LocalSide), up = tr.TransformDirection(_hull.LocalUp),
            x0 = _line.X0, dx = _line.Spacing, z0 = _line.Z0, dz = (_line.Z1 - _line.Z0) / HullWaterline.Rows, mid = _line.MidSide,
            hullV = _rb.linearVelocity, wind = weather != null ? weather.WindVector * 0.6f : Vector3.zero,   // slower near the water (chosen)
            drag = drag, dt = Time.deltaTime,
        }.Schedule(ps);
    }

    [BurstCompile]
    struct FlyJob : IJobParticleSystem
    {
        [ReadOnly] public NativeArray<float> half, top;
        public float3 origin, fwd, side, up, hullV, wind;
        public float x0, dx, z0, dz, mid, drag, dt;

        public void Execute(ParticleSystemJobData p)
        {
            var px = p.positions.x; var py = p.positions.y; var pz = p.positions.z;
            var vx = p.velocities.x; var vy = p.velocities.y; var vz = p.velocities.z;
            var age = p.aliveTimePercent;
            const int S = HullWaterline.Stations, R = HullWaterline.Rows;
            for (int i = 0; i < p.count; i++)
            {
                float3 v = new float3(vx[i], vy[i], vz[i]);
                float3 rel = wind - v;
                v += rel * math.min(drag * math.length(rel) * dt, 0.5f);

                float3 q = new float3(px[i], py[i], pz[i]) - origin;
                float x = (math.dot(q, fwd) - x0) / dx - 0.5f, z = math.dot(q, up), s = math.dot(q, side) - mid;
                if (x > -0.5f && x < S - 0.5f)
                {
                    int a = math.clamp((int)math.floor(x), 0, S - 1), b = math.min(a + 1, S - 1);
                    float t = math.saturate(x - a), deck = math.lerp(top[a], top[b], t);
                    float r = (z - z0) / dz - 0.5f;
                    if (z < deck + 0.03f && r > -0.5f)
                    {
                        int lo = math.clamp((int)math.floor(r), 0, R - 1), hi = math.min(lo + 1, R - 1);
                        // near the deck the row above is empty: use the widest of the two rows
                        float ha = math.max(half[a * R + lo], half[a * R + hi]), hb = math.max(half[b * R + lo], half[b * R + hi]);
                        float skin = math.lerp(ha, hb, t) + 0.03f, under = skin - math.abs(s);
                        if (skin > 0.031f && under > 0f)
                        {
                            if (under > 0.15f) age[i] = 100f;               // on the deck, or run over: gone
                            else
                            {
                                float3 outward = side * math.sign(s);
                                px[i] += outward.x * under; py[i] += outward.y * under; pz[i] += outward.z * under;
                                float slow = math.dot(hullV, outward) + 0.4f - math.dot(v, outward);
                                if (slow > 0f) v += outward * slow;
                            }
                        }
                    }
                }
                vx[i] = v.x; vy[i] = v.y; vz[i] = v.z;
            }
        }
    }
}
