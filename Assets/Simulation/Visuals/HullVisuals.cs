using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Everything a floating hull shows on the water: spray, splashes, wake foam and the waves it makes in the picture. Picture
/// only: nothing here pushes on the boat, and the physics does not know of it.
///
/// It puts itself on every hull that starts to float (HullBuoyancy.Floated), except in a run without graphics, and adds
/// HullSpray, HullSplash and HullWake. To give one boat other values, add this component to its prefab: then that one is used.
///
/// It also holds what those pictures share, the hull's cut (WakeSource) and its waterline as it lies now (Waterline), and
/// gives the hull wave map its input. Taken out of HullBuoyancy 2026-12-24.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(HullBuoyancy))]
[AddComponentMenu("Sailing/Hull Visuals")]
public class HullVisuals : MonoBehaviour, GerstnerWaveController.IWaveEmitter, GerstnerWaveController.IWakeEmitter
{
    [Header("Spray and foam")]
    [Tooltip("Spray thrown off the hull where its side meets the water fast (HullSpray) and bursts where it hits the water (HullSplash). Read at start.")]
    public bool spray = true;
    [Tooltip("Foam, wake and small waves the hull leaves on the water (HullWake). 0 = off.")]
    [Min(0f)] public float foamAmount = 1f;

    [Header("Hull waves, Hull Wave Model = Linear")]
    [Tooltip("Scale of the hull's pressure head (1 = theory, HullWakeSource). 0 = off.")]
    [Min(0f)] public float wakeScale = 1f;

    [Header("Hull waves, Hull Wave Model = Simple")]
    [Tooltip("How hard the hull pushes the water up at the bow and down at the stern (the bow wave and the wake). 0 = off.")]
    [Min(0f)] public float waveAmount = 1f;
    [Tooltip("Size of each push (m).")]
    [Min(0.05f)] public float waveRadius = 0.6f;
    [Tooltip("Speed through the water (m/s) below which the hull makes no waves.")]
    [Min(0f)] public float waveMinSpeed = 0.3f;

    const int MaxPushes = 128;

    HullBuoyancy _hull;
    Rigidbody _rb;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Listen()
    {
        HullBuoyancy.Floated -= Attach;
        HullBuoyancy.Floated += Attach;
    }

    static void Attach(HullBuoyancy hull)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;   // a headless test run
        if (!hull.TryGetComponent(out HullVisuals v)) v = hull.gameObject.AddComponent<HullVisuals>();
        if (v.spray)
        {
            Add<HullSpray>(hull);
            Add<HullSplash>(hull);
        }
        Add<HullWake>(hull);
    }

    static void Add<T>(HullBuoyancy hull) where T : Component
    {
        if (!hull.TryGetComponent(out T _)) hull.gameObject.AddComponent<T>();
    }

    void Awake()
    {
        _hull = GetComponent<HullBuoyancy>();
        _rb = GetComponent<Rigidbody>();
    }

    void OnEnable()
    {
        GerstnerWaveController.WaveEmitters.Add(this);
        GerstnerWaveController.WakeEmitters.Add(this);
    }

    void OnDisable()
    {
        GerstnerWaveController.WaveEmitters.Remove(this);
        GerstnerWaveController.WakeEmitters.Remove(this);
    }

    bool Moving => _hull != null && _hull.isActiveAndEnabled && _rb != null && !_rb.isKinematic;

    // ---------- the hull's shape, shared by the pictures ----------

    HullWakeSource _cut;
    bool _cutTried;

    /// <summary>The hull cut the wake and the spray use (built on first use from the physics hull at its resting waterline;
    /// null without a hull mesh).</summary>
    public HullWakeSource WakeSource
    {
        get
        {
            if (!_cutTried && _hull != null && _hull.LocalVertices != null && _hull.Triangles != null && _hull.FloatingDraft > 0f)
            {
                _cutTried = true;
                Vector3 up = _hull.LocalUp;
                float bottom = float.MaxValue;
                foreach (var v in _hull.LocalVertices) bottom = Mathf.Min(bottom, Vector3.Dot(v, up));
                var w = new HullWakeSource(_hull.LocalVertices, _hull.Triangles, _hull.LocalForward, _hull.LocalSide, up,
                                           bottom + _hull.FloatingDraft);
                _cut = w.Valid ? w : null;
            }
            return _cut;
        }
    }

    HullWaterline _line;

    /// <summary>Where the water meets the hull as it lies now, for the spray, splash and foam pictures (built on first use; null
    /// without a hull mesh).</summary>
    public HullWaterline Waterline
    {
        get
        {
            if (_line == null && _rb != null && WakeSource != null) _line = new HullWaterline(_hull, WakeSource, _rb);
            return _line != null && _line.Valid ? _line : null;
        }
    }

    // ---------- the hull wave map's input ----------

    /// <summary>Linear model: the hull's pressure head.</summary>
    public int CollectWake(Vector4[] dst, int count, float ahead)
    {
        if (wakeScale <= 0f || !Moving) return count;
        var w = WakeSource;
        if (w == null) return count;
        Vector3 v = _rb.linearVelocity;
        float speed = new Vector2(v.x, v.z).magnitude;
        // out of the water (a jump, a capsized hull lifted clear): the head goes with the displaced water
        float wet = Mathf.Clamp01(_hull.SubmergedVolume / Mathf.Max(w.RestVolume, 1e-4f));
        if (wet <= 0f) return count;
        Vector3 shift = new Vector3(v.x, 0f, v.z) * ahead;
        return w.Collect(dst, count, transform.localToWorldMatrix, _hull.LocalForward, _hull.LocalUp, shift, speed,
                         Physics.gravity.magnitude, wakeScale * wet);
    }

    float _alongMid, _alongHalf;

    /// <summary>Simple model: each wet column of the hull pushes the water up at the bow and down at the stern, in proportion
    /// to the speed through it.</summary>
    public int CollectWaves(Vector4[] dst, int count)
    {
        if (waveAmount <= 0f || !Moving || _hull.waves == null || _hull.ColumnCount == 0) return count;
        Vector3 fwd = _hull.LocalForward;
        int wetColumns = 0;
        float lo = float.MaxValue, hi = float.MinValue;
        for (int i = 0; i < _hull.ColumnCount; i++)
        {
            if (_hull.ColumnAt(i, out Vector3 bottom, out _) > 0f) wetColumns++;
            float along = Vector3.Dot(bottom, fwd);
            lo = Mathf.Min(lo, along); hi = Mathf.Max(hi, along);
        }
        if (_alongHalf <= 0f) { _alongMid = 0.5f * (lo + hi); _alongHalf = Mathf.Max(0.5f * (hi - lo), 0.1f); }

        int stride = Mathf.Max(1, Mathf.CeilToInt(wetColumns / (float)MaxPushes)), turn = 0;
        for (int i = 0; i < _hull.ColumnCount && count < dst.Length; i++)
        {
            float wet = _hull.ColumnAt(i, out Vector3 bottom, out Vector3 top);
            if (wet <= 0f || turn++ % stride != 0) continue;
            Vector3 b = transform.TransformPoint(bottom), t = transform.TransformPoint(top);
            Vector3 low = b.y <= t.y ? b : t, high = b.y <= t.y ? t : b;
            Vector3 p = Vector3.Lerp(low, high, 0.5f * wet), water = Vector3.zero;
            if (!_hull.flatWater) _hull.waves.SampleWater(low, out water);
            Vector3 rel = water - _rb.GetPointVelocity(p);
            float speed = new Vector2(rel.x, rel.z).magnitude;
            if (speed <= waveMinSpeed) continue;
            float along = Mathf.Clamp((Vector3.Dot(bottom, fwd) - _alongMid) / _alongHalf, -1f, 1f);
            float push = waveAmount * wet * speed * along * stride;
            if (Mathf.Abs(push) > 0.01f) dst[count++] = new Vector4(p.x, p.z, waveRadius, push);
        }
        return count;
    }
}
