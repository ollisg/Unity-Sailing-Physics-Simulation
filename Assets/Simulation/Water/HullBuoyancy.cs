using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Makes the boat float on the Gerstner ocean.
///
/// At start the hull mesh is cut into vertical columns (a grid seen from above, like a bed of
/// nails). For each column we find where the hull bottom and top are by shooting a vertical line
/// through the mesh. Every physics step each column is checked against the water height under
/// it: the submerged part of the column displaces water, and Archimedes' upthrust
/// (ρ·g·volume) pushes up at the middle of that part. Because the columns sit all over the hull,
/// heel and pitch come out by themselves: the low side is deeper, gets more upthrust and rights
/// the boat, and the sailor's weight (from BoatMassModel) heels it the other way.
///
/// Water drag acts on each submerged column relative to the moving water (the orbital motion of
/// the waves), with different strengths along, across and up/down the hull: a hull slides
/// forward easily, resists sideways motion (the centreboard), and is strongly damped vertically.
///
/// Needs the boat Rigidbody (made dynamic at start) and a GerstnerWaveController in the scene.
/// </summary>
[DefaultExecutionOrder(-50)] // after BoatMassModel (-100), so the mass is already set
[RequireComponent(typeof(Rigidbody))]
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Hull Buoyancy")]
public class HullBuoyancy : MonoBehaviour, GerstnerWaveController.IFoamEmitter, GerstnerWaveController.IWaveEmitter
{
    [Tooltip("The hull mesh (found by name 'Hull1' if empty).")]
    public MeshFilter hull;
    [Tooltip("Leave empty to use the GerstnerWaveController in the scene.")]
    public GerstnerWaveController waves;

    [Header("Columns")]
    [Tooltip("Columns along the hull.")]
    [Range(2, 24)] public int lengthColumns = 10;
    [Tooltip("Columns across the hull.")]
    [Range(2, 12)] public int widthColumns = 4;
    [Min(1f)] public float waterDensity = 1025f; // sea water

    [Header("Water drag (N per m/s, whole hull submerged)")]
    [Tooltip("Along the hull. Low: the hull glides.")]
    [Min(0f)] public float forwardDrag = 40f;
    [Tooltip("Across the hull. High: the centreboard and hull resist sliding sideways.")]
    [Min(0f)] public float sideDrag = 900f;
    [Tooltip("Up and down. Damps bobbing (heave), pitching and rolling.")]
    [Min(0f)] public float verticalDrag = 2500f;

    [Header("Waves")]
    [Tooltip("How hard the hull pushes the water up at the bow and down at the stern (the bow wave and the wake). 0 = off.")]
    [Min(0f)] public float waveAmount = 0.06f;
    [Tooltip("Size of each push (m).")]
    [Min(0.05f)] public float waveRadius = 0.6f;
    [Tooltip("Speed through the water (m/s) below which the hull makes no waves.")]
    [Min(0f)] public float waveMinSpeed = 0.3f;

    [Header("Foam")]
    [Tooltip("Foam the hull lays on the water where it cuts the surface (bow wave, wake, splashing). 0 = off.")]
    [Min(0f)] public float foamAmount = 1f;
    [Tooltip("Speed through the water (m/s) below which the hull makes no foam.")]
    [Min(0f)] public float foamMinSpeed = 0.5f;
    [Tooltip("Speed through the water (m/s) at which the foam reaches full strength.")]
    [Min(0.1f)] public float foamFullSpeed = 3.5f;
    [Tooltip("Size of the foam spot at each point on the waterline (m).")]
    [Min(0.05f)] public float foamRadius = 0.5f;

    [Header("Start")]
    [Tooltip("Turn the boat's Rigidbody dynamic (not kinematic) at start.")]
    public bool makeDynamic = true;
    [Tooltip("Place the boat at its floating depth at start, so it doesn't drop in.")]
    public bool placeAtWaterline = true;

    [Header("Debug")]
    public bool drawColumns = true;
    [Tooltip("Testing: ignore the waves and float on flat, still water at the calm sea level.")]
    public bool flatWater;

    [Header("Read-only")]
    [SerializeField] int columnCount;
    [SerializeField] float hullVolume;        // m³, all columns
    [SerializeField] float submergedVolume;   // m³, this step
    [SerializeField] float buoyancy;          // N
    [SerializeField] float floatingDraft;     // m, how deep the hull floats upright in flat water
    [SerializeField] float reserveBuoyancy;   // total hull buoyancy / weight

    /// <summary>Heel angle in degrees (rotation about the hull's length axis), 0 = upright.</summary>
    public float HeelDeg => _cols == null ? 0f :
        Vector3.SignedAngle(Vector3.ProjectOnPlane(Vector3.up, transform.TransformDirection(_fwdL)),
                            transform.TransformDirection(_upL), transform.TransformDirection(_fwdL));
    /// <summary>Pitch angle in degrees (bow up positive).</summary>
    public float PitchDeg => _cols == null ? 0f :
        Mathf.Asin(Mathf.Clamp(transform.TransformDirection(_fwdL).y, -1f, 1f)) * Mathf.Rad2Deg;

    struct Column
    {
        public Vector3 bottom, top; // root-local
        public float area;          // m², cross-section
        public float volume;        // m³
    }

    Rigidbody _rb;
    Column[] _cols;
    Vector3 _fwdL, _sideL, _upL;   // hull axes in root-local
    Vector3 _centreL;              // a point on the hull's centreline, root-local
    bool _axesReady;
    float _cellU, _cellS;          // column cell size (m)
    float _totalArea;
    float[] _frac;                 // debug: submerged fraction per column

    const int Sub = 3; // sub-rays per column side, to measure the hull outline inside each cell

    void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        if (waves == null) waves = FindAnyObjectByType<GerstnerWaveController>();
        if (hull == null)
            foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
                if (mf.name == "Hull1") { hull = mf; break; }
    }

    void Start()
    {
        if (hull == null || hull.sharedMesh == null)
        {
            Debug.LogError("HullBuoyancy: no hull mesh (set Hull, or name the hull object 'Hull1').", this);
            enabled = false; return;
        }
        if (GetComponent<RigWaterContact>() == null && GetComponentInChildren<BoomRig>(true) != null)
            gameObject.AddComponent<RigWaterContact>();   // sail and mast in the water (buoyancy + drag)
        BuildColumns();
        if (_cols.Length == 0)
        {
            Debug.LogError("HullBuoyancy: couldn't find the hull's bottom and deck. Is the hull mesh closed?", this);
            enabled = false; return;
        }

        float weight = _rb.mass * Physics.gravity.magnitude;
        floatingDraft = FindDraft(_rb.mass);
        reserveBuoyancy = waterDensity * Physics.gravity.magnitude * hullVolume / Mathf.Max(weight, 1e-3f);
        Debug.Log($"HullBuoyancy: {columnCount} columns, hull volume {hullVolume:F2} m³. With {_rb.mass:F0} kg " +
                  $"the boat floats {floatingDraft * 100f:F1} cm deep upright (reserve buoyancy {reserveBuoyancy:F1}×).", this);

        if (placeAtWaterline && waves != null)
        {
            // put the hull bottom 'draft' below the water surface under the boat
            float lowest = float.MaxValue;
            foreach (var c in _cols) lowest = Mathf.Min(lowest, Vector3.Dot(transform.TransformPoint(c.bottom), Vector3.up));
            float h = waves.GetHeight(transform.position);
            transform.position += Vector3.up * (h - floatingDraft - lowest);
            _rb.position = transform.position;
        }
        if (makeDynamic)
        {
            _rb.isKinematic = false;
            _rb.useGravity = true;
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
        }
    }

    // ---------- columns ----------

    void BuildColumns()
    {
        Mesh mesh = hull.sharedMesh;
        Vector3[] v = mesh.vertices;
        int[] tri = mesh.triangles;

        // hull vertices in world space; hull frame: up = world up, forward = long horizontal axis
        var w = new Vector3[v.Length];
        Matrix4x4 m = hull.transform.localToWorldMatrix;
        Vector3 mean = Vector3.zero;
        for (int i = 0; i < v.Length; i++) { w[i] = m.MultiplyPoint3x4(v[i]); mean += w[i]; }
        mean /= Mathf.Max(1, v.Length);
        float cxx = 0, czz = 0, cxz = 0;
        foreach (var p in w) { float dx = p.x - mean.x, dz = p.z - mean.z; cxx += dx * dx; czz += dz * dz; cxz += dx * dz; }
        float ang = 0.5f * Mathf.Atan2(2f * cxz, cxx - czz);
        Vector3 fwd = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
        Vector3 up = Vector3.up;
        if (_cols != null) { fwd = HullForward; up = HullUp; } // rebuilding: keep the hull's own frame, even if heeled
        Vector3 side = Vector3.Cross(up, fwd);

        // hull coordinates (u along, s across, h up)
        var hc = new Vector3[w.Length];
        Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
        for (int i = 0; i < w.Length; i++)
        {
            Vector3 d = w[i] - mean;
            hc[i] = new Vector3(Vector3.Dot(d, fwd), Vector3.Dot(d, side), Vector3.Dot(d, up));
            min = Vector3.Min(min, hc[i]); max = Vector3.Max(max, hc[i]);
        }

        float cu = (max.x - min.x) / lengthColumns, cs = (max.y - min.y) / widthColumns;
        _cellU = cu; _cellS = cs;
        var cols = new List<Column>();
        var hits = new List<float>();
        hullVolume = 0f; _totalArea = 0f;
        for (int iu = 0; iu < lengthColumns; iu++)
            for (int isd = 0; isd < widthColumns; isd++)
            {
                float sumB = 0f, sumT = 0f; int n = 0;
                for (int a = 0; a < Sub; a++)
                    for (int b = 0; b < Sub; b++)
                    {
                        float u = min.x + cu * (iu + (a + 0.5f) / Sub);
                        float s = min.y + cs * (isd + (b + 0.5f) / Sub);
                        hits.Clear();
                        VerticalHits(hc, tri, u, s, hits);
                        if (hits.Count < 2) continue;
                        float lo = float.MaxValue, hi = float.MinValue;
                        foreach (float h in hits) { lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); }
                        if (hi - lo < 0.01f) continue;
                        sumB += lo; sumT += hi; n++;
                    }
                if (n == 0) continue;
                float uc = min.x + cu * (iu + 0.5f), sc = min.y + cs * (isd + 0.5f);
                float bottomH = sumB / n, topH = sumT / n;
                Vector3 bW = mean + fwd * uc + side * sc + up * bottomH;
                Vector3 tW = mean + fwd * uc + side * sc + up * topH;
                float area = cu * cs * n / (Sub * Sub);
                var col = new Column
                {
                    bottom = transform.InverseTransformPoint(bW),
                    top = transform.InverseTransformPoint(tW),
                    area = area,
                    volume = area * (topH - bottomH)
                };
                cols.Add(col);
                hullVolume += col.volume; _totalArea += area;
            }
        _cols = cols.ToArray();
        _frac = new float[_cols.Length];
        columnCount = _cols.Length;
        _fwdL = transform.InverseTransformDirection(fwd);
        _sideL = transform.InverseTransformDirection(side);
        _upL = transform.InverseTransformDirection(up);
        // middle of the hull's width: the centreline (for a symmetric hull)
        _centreL = transform.InverseTransformPoint(mean + side * ((min.y + max.y) * 0.5f));
        _axesReady = true;
    }

    // Heights where a vertical line at (u, s) crosses the hull's triangles.
    static void VerticalHits(Vector3[] hc, int[] tri, float u, float s, List<float> hits)
    {
        for (int t = 0; t < tri.Length; t += 3)
        {
            Vector3 a = hc[tri[t]], b = hc[tri[t + 1]], c = hc[tri[t + 2]];
            float d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
            if (Mathf.Abs(d) < 1e-10f) continue;
            float l1 = ((b.y - c.y) * (u - c.x) + (c.x - b.x) * (s - c.y)) / d;
            float l2 = ((c.y - a.y) * (u - c.x) + (a.x - c.x) * (s - c.y)) / d;
            float l3 = 1f - l1 - l2;
            if (l1 < 0f || l2 < 0f || l3 < 0f) continue;
            hits.Add(l1 * a.z + l2 * b.z + l3 * c.z);
        }
    }

    // How deep the upright hull floats in flat water with this mass (bisection on the depth).
    float FindDraft(float mass)
    {
        float target = mass / waterDensity; // m³ to displace
        float lowest = float.MaxValue, highest = float.MinValue;
        foreach (var c in _cols)
        {
            lowest = Mathf.Min(lowest, Vector3.Dot(transform.TransformPoint(c.bottom), Vector3.up));
            highest = Mathf.Max(highest, Vector3.Dot(transform.TransformPoint(c.top), Vector3.up));
        }
        float lo = 0f, hi = highest - lowest;
        for (int it = 0; it < 40; it++)
        {
            float mid = 0.5f * (lo + hi);
            float vol = 0f;
            foreach (var c in _cols)
            {
                float yb = transform.TransformPoint(c.bottom).y, yt = transform.TransformPoint(c.top).y;
                float f = Mathf.Clamp01((lowest + mid - yb) / Mathf.Max(yt - yb, 1e-4f));
                vol += c.volume * f;
            }
            if (vol < target) lo = mid; else hi = mid;
        }
        return 0.5f * (lo + hi);
    }

    /// <summary>Rebuilds the columns (e.g. after changing Length/Width Columns in Play mode).</summary>
    public void Rebuild()
    {
        BuildColumns();
    }

    public Vector3 HullForward => transform.TransformDirection(_fwdL);
    public Vector3 HullSide => transform.TransformDirection(_sideL);
    public Vector3 HullUp => transform.TransformDirection(_upL);
    /// <summary>True once the hull axes and centreline have been measured (from Start on).</summary>
    public bool AxesReady => _axesReady;
    /// <summary>A point on the hull's centreline (middle of the hull's width), in world space.</summary>
    public Vector3 CentrelinePointWorld => transform.TransformPoint(_centreL);
    /// <summary>Sideways distance of a world point from the hull's centreline along HullSide (m). Not affected by heel.</summary>
    public float LateralOffsetOf(Vector3 worldPoint) => Vector3.Dot(worldPoint - CentrelinePointWorld, HullSide);
    public float WaterDensity => waterDensity;

    /// <summary>Hydrostatics of the hull in its current pose, in flat water at height waterY.</summary>
    public struct Hydro
    {
        public float volume;            // m³ under water
        public Vector3 centreOfBuoyancy; // world
        public float waterplaneArea;    // m²
        public float rollInertia;       // m⁴, waterplane second moment about its centreline (for roll)
        public float pitchInertia;      // m⁴, about its transverse axis (for pitch)
        public float lowestBottom;      // world Y of the deepest column bottom
    }

    public Hydro MeasureFlat(float waterY)
    {
        var r = new Hydro { lowestBottom = float.MaxValue };
        if (_cols == null) return r;
        Vector3 fwd = HullForward, side = HullSide;
        Vector3 cbSum = Vector3.zero;
        float a = 0f, sA = 0f, uA = 0f, s2 = 0f, u2 = 0f;
        foreach (var c in _cols)
        {
            Vector3 b = transform.TransformPoint(c.bottom), t = transform.TransformPoint(c.top);
            Vector3 lowP = b.y <= t.y ? b : t, highP = b.y <= t.y ? t : b;
            r.lowestBottom = Mathf.Min(r.lowestBottom, lowP.y);
            float span = highP.y - lowP.y;
            float f = span > 1e-4f ? Mathf.Clamp01((waterY - lowP.y) / span) : 0f;
            if (f <= 0f) continue;
            float vol = c.volume * f;
            r.volume += vol;
            cbSum += Vector3.Lerp(lowP, highP, 0.5f * f) * vol;
            if (f < 1f) // this column cuts the water surface: part of the waterplane
            {
                Vector3 m = 0.5f * (b + t);
                float sc = Vector3.Dot(m, side), uc = Vector3.Dot(m, fwd);
                a += c.area; sA += c.area * sc; uA += c.area * uc;
                s2 += c.area * (sc * sc + _cellS * _cellS / 12f);
                u2 += c.area * (uc * uc + _cellU * _cellU / 12f);
            }
        }
        if (r.volume > 0f) r.centreOfBuoyancy = cbSum / r.volume;
        r.waterplaneArea = a;
        if (a > 0f)
        {
            float sm = sA / a, um = uA / a;
            r.rollInertia = s2 - a * sm * sm;
            r.pitchInertia = u2 - a * um * um;
        }
        return r;
    }

    // ---------- forces ----------

    void FixedUpdate()
    {
        if (_cols == null || waves == null || _rb.isKinematic) return;
        float g = Physics.gravity.magnitude;
        Vector3 fwd = transform.TransformDirection(_fwdL);
        Vector3 side = transform.TransformDirection(_sideL);
        Vector3 up = transform.TransformDirection(_upL);
        float sub = 0f, lift = 0f;
        _foamCount = 0;
        _waveCount = 0;
        if (_alongHalf <= 0f)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var cc in _cols) { float d = Vector3.Dot(cc.bottom, _fwdL); lo = Mathf.Min(lo, d); hi = Mathf.Max(hi, d); }
            _alongMid = 0.5f * (lo + hi); _alongHalf = Mathf.Max(0.5f * (hi - lo), 0.1f);
        }
        int wetCols = 0;
        for (int i = 0; i < _cols.Length; i++) if (_frac != null && _frac[i] > 0f) wetCols++;
        int waveStride = Mathf.Max(1, Mathf.CeilToInt(wetCols / (float)_wave.Length));
        int waveIdx = 0;

        for (int i = 0; i < _cols.Length; i++)
        {
            var c = _cols[i];
            Vector3 b = transform.TransformPoint(c.bottom), t = transform.TransformPoint(c.top);
            Vector3 lowP = b.y <= t.y ? b : t, highP = b.y <= t.y ? t : b;
            Vector3 waterVel = Vector3.zero;
            float h = flatWater ? waves.BaseHeight : waves.SampleWater(lowP, out waterVel);
            float span = highP.y - lowP.y;
            float f = span > 1e-4f ? Mathf.Clamp01((h - lowP.y) / span) : (h > lowP.y ? 1f : 0f);
            _frac[i] = f;
            if (f <= 0f) continue;

            // Archimedes, at the middle of the submerged part
            float vol = c.volume * f;
            Vector3 p = Vector3.Lerp(lowP, highP, 0.5f * f);
            float fb = waterDensity * g * vol;
            _rb.AddForceAtPosition(Vector3.up * fb, p);

            // drag against the moving water, per hull axis
            Vector3 rel = waterVel - _rb.GetPointVelocity(p);
            float share = f * c.area / _totalArea;
            Vector3 drag = fwd * (Vector3.Dot(rel, fwd) * forwardDrag)
                         + side * (Vector3.Dot(rel, side) * sideDrag)
                         + up * (Vector3.Dot(rel, up) * verticalDrag);
            _rb.AddForceAtPosition(drag * share, p);

            // foam where the column cuts the surface (the waterline): from speed through the water, and from splashing
            if (f < 1f && foamAmount > 0f && _foamCount < _foam.Length)
            {
                float flat = new Vector2(rel.x, rel.z).magnitude;
                float run = Mathf.Clamp01((flat - foamMinSpeed) / Mathf.Max(foamFullSpeed - foamMinSpeed, 0.1f));
                float slap = Mathf.Clamp01(Mathf.Abs(rel.y) / 1.5f);
                float strength = foamAmount * (6f * run * run + 3f * slap);
                if (strength > 0.05f) _foam[_foamCount++] = new Vector4(p.x, p.z, foamRadius, strength);
            }

            // waves: push the water up at the bow and down at the stern, in proportion to the speed through it
            if (waveAmount > 0f && _waveCount < _wave.Length && (waveIdx++ % waveStride) == 0)
            {
                float flatW = new Vector2(rel.x, rel.z).magnitude;
                if (flatW > waveMinSpeed)
                {
                    float along = Mathf.Clamp((Vector3.Dot(c.bottom, _fwdL) - _alongMid) / _alongHalf, -1f, 1f);
                    float push = waveAmount * f * flatW * along * waveStride;
                    if (Mathf.Abs(push) > 0.01f) _wave[_waveCount++] = new Vector4(p.x, p.z, waveRadius, push);
                }
            }

            sub += vol; lift += fb;
        }
        submergedVolume = sub;
        buoyancy = lift;
    }

    readonly Vector4[] _wave = new Vector4[128];
    int _waveCount;
    float _alongMid, _alongHalf;

    public int CollectWaves(Vector4[] dst, int count)
    {
        for (int i = 0; i < _waveCount && count < dst.Length; i++) dst[count++] = _wave[i];
        return count;
    }

    readonly Vector4[] _foam = new Vector4[128];
    int _foamCount;

    void OnEnable() { GerstnerWaveController.FoamEmitters.Add(this); GerstnerWaveController.WaveEmitters.Add(this); }
    void OnDisable() { GerstnerWaveController.FoamEmitters.Remove(this); GerstnerWaveController.WaveEmitters.Remove(this); }

    public int CollectFoam(Vector4[] dst, int count)
    {
        for (int i = 0; i < _foamCount && count < dst.Length; i++) dst[count++] = _foam[i];
        return count;
    }

    void OnDrawGizmosSelected()
    {
        if (!drawColumns || _cols == null) return;
        for (int i = 0; i < _cols.Length; i++)
        {
            Vector3 b = transform.TransformPoint(_cols[i].bottom), t = transform.TransformPoint(_cols[i].top);
            Gizmos.color = new Color(0.3f, 0.6f, 1f, 0.6f);
            Gizmos.DrawLine(b, t);
            float f = _frac != null ? _frac[i] : 0f;
            if (f > 0f) { Gizmos.color = Color.cyan; Gizmos.DrawLine(b, Vector3.Lerp(b, t, f)); }
        }
    }
}
