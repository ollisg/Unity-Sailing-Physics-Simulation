using System;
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
public class HullBuoyancy : MonoBehaviour, GerstnerWaveController.IWaveEmitter,
                            GerstnerWaveController.IWakeEmitter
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

    [Header("Buoyancy model")]
    [Tooltip("Columns: the hull is cut into vertical columns, each checked against the water under it (depends on the grid). " +
             "Plane: a plane is fitted to the water height at a few points under the hull and the real hull mesh is cut by it " +
             "(exact volume and centre of buoyancy, no grid; waves smaller than the hull are averaged out). " +
             "Drag, foam and the bow wave use the columns in both modes.")]
    public BuoyancyMode mode = BuoyancyMode.Columns;
    [Tooltip("Tank: HullHydrodynamics from the Laser's tank data. General: HullFaceForces from the hull mesh (plane mode). " +
             "Set from SimulationSettings at Play.")]
    public HullModel hullModel = HullModel.General;
    [Tooltip("Optional CSV of pressure drag against speed for the General hull model, in place of Michell's wave drag " +
             "(HullFaceForces > Force Table). Boat Identity sets it from the boat's settings asset.")]
    public TextAsset hullForceTable;
    /// <summary>The general hull model is in charge of the moving-water forces (needs plane mode and hydrodynamics).</summary>
    public bool GeneralHull => hullModel == HullModel.General && useHydrodynamics && mode == BuoyancyMode.Plane;
    [Tooltip("Optional. If empty, Resources/SimulationSettings is used when it exists. Its values (sail model, buoyancy mode and grid) replace the ones on the boat when Play starts.")]
    public SimulationSettings settings;
    [Tooltip("Plane mode: water sampling points along the hull.")]
    [Range(2, 6)] public int planeSamplesAlong = 3;
    [Tooltip("Plane mode: water sampling points across the hull.")]
    [Range(2, 5)] public int planeSamplesAcross = 3;
    [Tooltip("Plane mode: cross-sections for the station report and the midship section.")]
    [Range(10, 120)] public int stationCount = 40;

    [Header("Hydrodynamics")]
    [Tooltip("On: tank-data resistance, added mass, wave radiation damping, planing lift and the wave-slope force " +
             "(HullHydrodynamics, added at Play). Off: the earlier model with plain linear drag, kept for comparison.")]
    public bool useHydrodynamics = true;
    [Tooltip("Hydrodynamics on: drag coefficient of water crossing the hull sideways (the underwater side area is measured).")]
    [Min(0f)] public float crossFlowDrag = 1f;

    [Header("Water drag of the earlier model (N per m/s, whole hull submerged; used with Hydrodynamics off)")]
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

    [Tooltip("Hull Wave Model = Linear: scale of the hull's pressure head (1 = theory, HullWakeSource). Visual only. 0 = off.")]
    [Min(0f)] public float wakeScale = 1f;
    [Tooltip("Spray thrown off the hull where its side meets the water fast (HullSpray, added at start). Visual only.")]
    public bool spray = true;

    [Header("Foam")]
    [Tooltip("Foam, wake and small waves the hull leaves on the water (HullWake, added at start). Visual only. 0 = off.")]
    [Min(0f)] public float foamAmount = 1f;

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
        if (settings == null) settings = Resources.Load<SimulationSettings>("SimulationSettings");
        if (settings != null) settings.ApplyTo(this);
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
        if (GetComponent<Windage>() == null && GetComponentInChildren<BoomRig>(true) != null)
            gameObject.AddComponent<Windage>();           // wind drag on hull, mast and sailor
        if (GetComponent<SeabedContact>() == null)
            gameObject.AddComponent<SeabedContact>();     // hull and foils touching the bottom (only near a Seabed)
        BuildColumns();
        if (_cols.Length == 0)
        {
            Debug.LogError("HullBuoyancy: couldn't find the hull's bottom and deck. Is the hull mesh closed?", this);
            enabled = false; return;
        }

        BuildPlaneGeometry();
        if (useHydrodynamics && GetComponent<HullHydrodynamics>() == null) gameObject.AddComponent<HullHydrodynamics>();
        if (GeneralHull && GetComponent<HullFaceForces>() == null) gameObject.AddComponent<HullFaceForces>().forceTable = hullForceTable;
        if (hullModel == HullModel.General && !GeneralHull)
            Debug.LogWarning("HullBuoyancy: the General hull model needs plane buoyancy mode and Use Hydrodynamics; using the tank model.", this);
        float weight = _rb.mass * Physics.gravity.magnitude;
        floatingDraft = FindDraft(_rb.mass);
        reserveBuoyancy = Physical.WaterDensity * Physics.gravity.magnitude * hullVolume / Mathf.Max(weight, 1e-3f);
        Debug.Log($"HullBuoyancy ({mode} mode): {columnCount} columns, hull volume {hullVolume:F2} m³. With {_rb.mass:F0} kg " +
                  $"the boat floats {floatingDraft * 100f:F1} cm deep upright (reserve buoyancy {reserveBuoyancy:F1}×).", this);

        if (spray && GetComponent<HullSpray>() == null &&
            SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            gameObject.AddComponent<HullSpray>();          // visual only; not in a headless test run
        if (spray && GetComponent<HullSplash>() == null &&
            SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            gameObject.AddComponent<HullSplash>();         // bursts where the hull hits the water; visual only
        if (GetComponent<HullWake>() == null &&
            SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            gameObject.AddComponent<HullWake>();           // wake foam and small waves; visual only

        if (placeAtWaterline && waves != null) PlaceAtWaterline();
        if (makeDynamic)
        {
            _rb.isKinematic = false;
            _rb.useGravity = true;
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
        }
    }

    /// <summary>Moves the boat straight up or down (heading, tilt and x/z stay) so the hull bottom sits the floating draft below the
    /// water surface under it. Used at start and by the tests to put the boat back on the water.</summary>
    public void PlaceAtWaterline()
    {
        if (waves == null || _cols == null) return;
        Physics.SyncTransforms();   // the transform must show the rigidbody's pose before the hull is measured
        float lowest = LowestWorldY();
        float h = flatWater ? waves.BaseHeight : waves.GetHeight(transform.position);   // the water the forces see (2026-12-22)
        transform.position += Vector3.up * (h - floatingDraft - lowest);
        _rb.position = transform.position;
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
        // The long axis has no direction of its own (which end the formula picks depends on the mesh's vertices). The bow is
        // the boat object's own forward (+z), as the boat is modelled (2026-12-08: a simplified hull came out stern first).
        Vector3 boatFwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (boatFwd.sqrMagnitude > 1e-6f && Vector3.Dot(fwd, boatFwd) < 0f) fwd = -fwd;
        if (boatFwd.sqrMagnitude > 1e-6f && Mathf.Abs(Vector3.Dot(fwd, boatFwd.normalized)) < 0.7f)
            Debug.LogWarning("HullBuoyancy: the hull's long axis is far from the boat's forward (+z); check which end is the bow.", this);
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
        if (mode == BuoyancyMode.Plane && _hv != null) return FindDraftPlane(mass);
        float target = mass / Physical.WaterDensity; // m³ to displace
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
    public float WaterDensity => Physical.WaterDensity;

    /// <summary>Hydrostatics of the hull in its current pose, in flat water at height waterY.</summary>
    public struct Hydro
    {
        public float volume;            // m³ under water
        public Vector3 centreOfBuoyancy; // world
        public float waterplaneArea;    // m²
        public float rollInertia;       // m⁴, waterplane second moment about its centreline (for roll)
        public float pitchInertia;      // m⁴, about its transverse axis (for pitch)
        public float lowestBottom;      // world Y of the deepest column bottom
        public float lcfAlong;          // centre of flotation, coordinate along HullForward (world)
        public float maxSectionArea;    // m², largest immersed cross-section (midship section)
        public float wettedArea;        // m², hull skin below the water (plane mode only: the exact mesh area; 0 in columns mode)
    }


    public struct Station { public float u, area, beam, depth; }

    /// <summary>Immersed cross-sections along the hull at this still-water level, stern to bow order of increasing u
    /// (u = coordinate along HullForward). area m², beam = width of the waterline there, depth = deepest wet point below the water.</summary>
    public System.Collections.Generic.List<Station> Stations(float waterY)
    {
        if (mode == BuoyancyMode.Plane && _hv != null) return StationsPlane(waterY);
        var map = new System.Collections.Generic.SortedDictionary<int, Station>();
        if (_cols == null) return new System.Collections.Generic.List<Station>();
        Vector3 fwd = HullForward;
        foreach (var c in _cols)
        {
            Vector3 b = transform.TransformPoint(c.bottom), t = transform.TransformPoint(c.top);
            Vector3 lowP = b.y <= t.y ? b : t, highP = b.y <= t.y ? t : b;
            float span = highP.y - lowP.y;
            float f = span > 1e-4f ? Mathf.Clamp01((waterY - lowP.y) / span) : 0f;
            if (f <= 0f) continue;
            float u = Vector3.Dot(0.5f * (b + t), fwd);
            int key = Mathf.RoundToInt(u / Mathf.Max(_cellU, 1e-4f));
            map.TryGetValue(key, out Station st);
            st.u = key * _cellU;
            st.area += c.volume * f / Mathf.Max(_cellU, 1e-4f);
            st.beam += _cellS;
            st.depth = Mathf.Max(st.depth, waterY - lowP.y);
            map[key] = st;
        }
        return new System.Collections.Generic.List<Station>(map.Values);
    }

    public Hydro MeasureFlat(float waterY, bool sections = true)
    {
        if (mode == BuoyancyMode.Plane && _hv != null) return MeasureFlatPlane(waterY, sections);
        var r = new Hydro { lowestBottom = float.MaxValue };
        if (_cols == null) return r;
        Vector3 fwd = HullForward, side = HullSide;
        Vector3 cbSum = Vector3.zero;
        float a = 0f, sA = 0f, uA = 0f, s2 = 0f, u2 = 0f;
        var stationVol = new System.Collections.Generic.Dictionary<int, float>();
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
            {
                int key = Mathf.RoundToInt(Vector3.Dot(0.5f * (b + t), fwd) / Mathf.Max(_cellU, 1e-4f));
                stationVol.TryGetValue(key, out float sv); stationVol[key] = sv + vol;
            }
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
        foreach (var kv in stationVol) r.maxSectionArea = Mathf.Max(r.maxSectionArea, kv.Value / Mathf.Max(_cellU, 1e-4f));
        if (a > 0f)
        {
            float sm = sA / a, um = uA / a;
            r.lcfAlong = um;
            r.rollInertia = s2 - a * sm * sm;
            r.pitchInertia = u2 - a * um * um;
        }
        return r;
    }

    // ---------- forces ----------

    void FixedUpdate() { using (PerfMarkers.HullFixed.Auto()) FixedStep(); }

    void FixedStep()
    {
        if (_cols == null || waves == null || _rb.isKinematic) return;
        float g = Physics.gravity.magnitude;
        Vector3 fwd = transform.TransformDirection(_fwdL);
        Vector3 side = transform.TransformDirection(_sideL);
        Vector3 up = transform.TransformDirection(_upL);
        float sub = 0f, lift = 0f;
        Vector3 cbSum = Vector3.zero;
        _waveCount = 0;
        LeanForce = Vector3.zero;
        bool plane = mode == BuoyancyMode.Plane && _hv != null;
        bool hydro = useHydrodynamics;
        if (hydro) UpdateFootprint();
        Vector3 pc = default; float pbx = 0f, pbz = 0f;
        if (plane && hydro) { pc = _footCentre; pc.y = _water.height; pbx = _water.slopeX; pbz = _water.slopeZ; }
        else if (plane) FitWaterPlane(out pc, out pbx, out pbz);
        _planePoint = pc; _planeNormal = new Vector3(-pbx, 1f, -pbz).normalized; _planeValid = plane;
        float shareSum = 0f;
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
            // plane mode: the fitted plane replaces the local water height, so the wave lookup (only its water velocity is
            // used then) waits until the column is known to be wet and something below needs that velocity
            float h = plane ? pc.y + pbx * (lowP.x - pc.x) + pbz * (lowP.z - pc.z)
                    : flatWater ? waves.BaseHeight : waves.SampleWater(lowP, out waterVel);
            float span = highP.y - lowP.y;
            float f = span > 1e-4f ? Mathf.Clamp01((h - lowP.y) / span) : (h > lowP.y ? 1f : 0f);
            _frac[i] = f;
            if (f <= 0f) continue;

            bool columnDrag = !GeneralHull;   // the general hull model does all the drag on the mesh's faces
            bool waveTurn = waveAmount > 0f && _waveCount < _wave.Length && (waveIdx++ % waveStride) == 0;
            bool needRel = columnDrag || waveTurn;
            if (plane && !flatWater && needRel) waves.SampleWater(lowP, out waterVel);

            // Archimedes, at the middle of the submerged part
            float vol = c.volume * f;
            Vector3 p = Vector3.Lerp(lowP, highP, 0.5f * f);
            float fb = Physical.WaterDensity * g * vol;
            if (!plane) _rb.AddForceAtPosition(Vector3.up * fb, p);

            // drag against the moving water, per hull axis
            Vector3 rel = needRel ? waterVel - _rb.GetPointVelocity(p) : Vector3.zero;
            float share = f * c.area / _totalArea;
            shareSum += share;
            if (columnDrag)
            {
                Vector3 drag;
                if (hydro)
                {
                    // only water crossing the hull sideways is left to the columns; along and up/down are HullHydrodynamics' job
                    float vs = Vector3.Dot(rel, side);
                    drag = side * (0.5f * Physical.WaterDensity * crossFlowDrag * LateralArea * Mathf.Abs(vs) * vs / Mathf.Max(_shareSum, 0.03f));
                }
                else
                    drag = fwd * (Vector3.Dot(rel, fwd) * forwardDrag)
                         + side * (Vector3.Dot(rel, side) * sideDrag)
                         + up * (Vector3.Dot(rel, up) * verticalDrag);
                _rb.AddForceAtPosition(drag * share, p);
            }

            // waves: push the water up at the bow and down at the stern, in proportion to the speed through it
            if (waveTurn)
            {
                float flatW = new Vector2(rel.x, rel.z).magnitude;
                if (flatW > waveMinSpeed)
                {
                    float along = Mathf.Clamp((Vector3.Dot(c.bottom, _fwdL) - _alongMid) / _alongHalf, -1f, 1f);
                    float push = waveAmount * f * flatW * along * waveStride;
                    if (Mathf.Abs(push) > 0.01f) _wave[_waveCount++] = new Vector4(p.x, p.z, waveRadius, push);
                }
            }

            if (!plane) { sub += vol; lift += fb; cbSum += p * vol; }
        }
        if (plane)
        {
            // Archimedes on the hull mesh cut by the fitted water plane: upthrust = weight of the displaced water, at its centre
            Vector3 pn = new Vector3(-pbx, 1f, -pbz).normalized;
            var cl = ClipHull(pc, pn, false, Vector3.forward, Vector3.right);
            if (cl.volume > 1e-6f)
            {
                float fbp = Physical.WaterDensity * g * cl.volume;
                // hydrodynamics on: the upthrust leans with the water surface, which is what lets a wave push the boat
                // downhill (surfing). Its vertical part stays the weight of the displaced water.
                Vector3 push = hydro ? new Vector3(-pbx, 1f, -pbz) : Vector3.up;
                _rb.AddForceAtPosition(push * fbp, cl.cb);
                LeanForce = new Vector3(push.x, 0f, push.z) * fbp;
                sub = cl.volume; lift = fbp; cbSum = cl.cb * cl.volume;
            }
        }
        _shareSum = shareSum;
        if (sub > 1e-6f) CentreOfBuoyancy = cbSum / sub;
        submergedVolume = sub;
        buoyancy = lift;
    }

    // ---------- the water under the hull, averaged over its footprint ----------

    GerstnerWaveController.Footprint _water;
    Vector3 _footCentre;
    float _shareSum;

    /// <summary>The wave surface averaged over the hull's footprint this physics step (Hydrodynamics on).</summary>
    public GerstnerWaveController.Footprint Water => _water;
    /// <summary>Underwater side area of the hull at rest (m²), measured by HullHydrodynamics.</summary>
    public float LateralArea { get; set; } = 0.25f;
    public float SubmergedVolume => submergedVolume;
    /// <summary>Centre of the displaced water this physics step (world; the last wet step's while the hull is clear of the
    /// water). Heeled, it lies to leeward of the hull's centre plane; with the sailor hiked, well to leeward of the centre
    /// of mass.</summary>
    public Vector3 CentreOfBuoyancy { get; private set; }
    /// <summary>Horizontal part of the upthrust this step (N): the push of a sloping water surface (plane mode, Hydrodynamics on).</summary>
    public Vector3 LeanForce { get; private set; }
    public float FloatingDraft => floatingDraft;
    /// <summary>Beam of the waterline, floating upright (m).</summary>
    public float WaterlineBeam { get { if (_restBeam < 0f) _restBeam = MeasureRestBeam(); return _restBeam; } }
    float _restBeam = -1f;

    // widest cut of the hull mesh at its floating draught, upright
    float MeasureRestBeam()
    {
        Vector3[] v = LocalVertices; int[] t = Triangles;
        if (v == null || t == null) return 0f;
        float level = float.MaxValue, lo = float.MaxValue, hi = float.MinValue;
        foreach (var p in v) level = Mathf.Min(level, Vector3.Dot(p, LocalUp));
        level += FloatingDraft;
        for (int i = 0; i < t.Length; i++)
        {
            Vector3 p = v[t[i]], q = v[t[i % 3 == 2 ? i - 2 : i + 1]];
            float a = Vector3.Dot(p, LocalUp) - level, c = Vector3.Dot(q, LocalUp) - level;
            if (a * c > 0f || Mathf.Abs(a - c) < 1e-7f) continue;
            float s = Vector3.Dot(Vector3.Lerp(p, q, a / (a - c)), LocalSide);
            lo = Mathf.Min(lo, s); hi = Mathf.Max(hi, s);
        }
        return hi > lo ? hi - lo : 0f;
    }

    /// <summary>World height of the water the boat is on (averaged under the hull with Hydrodynamics on, else at the
    /// boat's position). Heights in the wind profile are measured from here.</summary>
    public float WaterLevel
    {
        get
        {
            if (waves == null) return 0f;
            if (flatWater) return waves.BaseHeight;
            return useHydrodynamics && _cols != null && !_rb.isKinematic ? _water.height : waves.GetHeight(transform.position);
        }
    }

    void UpdateFootprint()
    {
        Vector3 f = _fwdL.normalized, s = _sideL.normalized;
        Vector3 o = transform.TransformPoint(f * (0.5f * (_pu0 + _pu1)) + s * (0.5f * (_ps0 + _ps1)));
        _footCentre = o;
        if (flatWater) { _water = new GerstnerWaveController.Footprint { height = waves.BaseHeight }; return; }
        _water = waves.SampleFootprint(o, HullForward, 0.5f * PlaneSpanAlong * (_pu1 - _pu0), 0.5f * PlaneSpanAcross * (_ps1 - _ps0),
                                       Vector3.ProjectOnPlane(_rb.GetPointVelocity(o), Vector3.up));
    }

    // ---------- plane mode: the real hull mesh cut by a plane fitted to the water ----------

    Vector3[] _hv;        // hull mesh vertices, root-local
    int[] _htri;
    Vector3[] _wv;        // scratch: the same vertices in world space
    float[] _sd;          // scratch: signed distance of each vertex above the cut plane
    readonly Vector3[] _poly = new Vector3[4];
    readonly Vector3[] _tp = new Vector3[3];
    readonly float[] _tu = new float[3];
    readonly float[] _fx = new float[40], _fz = new float[40], _fh = new float[40];
    float _hullSign = 1f; // +1 if the mesh triangles wind outwards, -1 if inside out
    float _pu0, _pu1, _ps0, _ps1;   // hull extent along and across (root-local hull axes)
    float _meshVolume;
    const float PlaneSpanAlong = 0.9f, PlaneSpanAcross = 0.8f;   // share of the hull length / beam covered by the water sampling points

    /// <summary>Volume enclosed by the hull mesh (m³), measured when plane mode was prepared.</summary>
    public float MeshVolume => _meshVolume;

    void BuildPlaneGeometry()
    {
        Mesh mesh = hull.sharedMesh;
        Vector3[] v = mesh.vertices;
        _htri = mesh.triangles;
        _hv = new Vector3[v.Length]; _wv = new Vector3[v.Length]; _sd = new float[v.Length];
        Matrix4x4 m = hull.transform.localToWorldMatrix;
        for (int i = 0; i < v.Length; i++) _hv[i] = transform.InverseTransformPoint(m.MultiplyPoint3x4(v[i]));
        Vector3 f = _fwdL.normalized, s = _sideL.normalized;
        _pu0 = _ps0 = float.MaxValue; _pu1 = _ps1 = float.MinValue;
        foreach (var p in _hv)
        {
            float u = Vector3.Dot(p, f), sd = Vector3.Dot(p, s);
            _pu0 = Mathf.Min(_pu0, u); _pu1 = Mathf.Max(_pu1, u);
            _ps0 = Mathf.Min(_ps0, sd); _ps1 = Mathf.Max(_ps1, sd);
        }
        // volume of the whole mesh (cut plane well above the hull); a negative value means the triangles face inwards
        UpdateWorldVerts(Vector3.zero, Vector3.up);
        float top = float.MinValue;
        foreach (var p in _wv) top = Mathf.Max(top, p.y);
        _hullSign = 1f;
        float vol = ClipHull(new Vector3(0f, top + 1f, 0f), Vector3.up, false, Vector3.forward, Vector3.right).volume;
        if (vol < 0f) { _hullSign = -1f; vol = -vol; }
        _meshVolume = vol;
        int open = CountOpenEdges(v, _htri);
        Debug.Log($"HullBuoyancy plane geometry: {v.Length} vertices, {_htri.Length / 3} triangles, mesh volume {vol:F3} m³ " +
                  $"(column estimate {hullVolume:F3} m³), open edges {open}" +
                  (open > 0 ? " (the mesh is not closed: plane-mode volumes may be off)." : "."), this);
    }

    // Edges used by only one triangle (vertices closer than 0.1 mm count as the same point).
    static int CountOpenEdges(Vector3[] v, int[] tri)
    {
        var ids = new Dictionary<Vector3Int, int>();
        var map = new int[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var key = Vector3Int.RoundToInt(v[i] * 10000f);
            if (!ids.TryGetValue(key, out int id)) { id = ids.Count; ids[key] = id; }
            map[i] = id;
        }
        var edges = new Dictionary<long, int>();
        for (int t = 0; t < tri.Length; t += 3)
            for (int k = 0; k < 3; k++)
            {
                int a = map[tri[t + k]], b = map[tri[t + (k + 1) % 3]];
                if (a == b) continue;
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                edges.TryGetValue(key, out int cnt); edges[key] = cnt + 1;
            }
        int open = 0;
        foreach (var kv in edges) if (kv.Value == 1) open++;
        return open;
    }

    void UpdateWorldVerts(Vector3 r, Vector3 n)
    {
        Matrix4x4 m = transform.localToWorldMatrix;
        for (int i = 0; i < _hv.Length; i++)
        {
            Vector3 p = m.MultiplyPoint3x4(_hv[i]);
            _wv[i] = p;
            _sd[i] = Vector3.Dot(p - r, n);
        }
    }

    float LowestWorldY()
    {
        float lowest = float.MaxValue;
        if (mode == BuoyancyMode.Plane && _hv != null)
        {
            UpdateWorldVerts(Vector3.zero, Vector3.up);
            foreach (var p in _wv) lowest = Mathf.Min(lowest, p.y);
        }
        else
            foreach (var c in _cols) lowest = Mathf.Min(lowest, Vector3.Dot(transform.TransformPoint(c.bottom), Vector3.up));
        return lowest;
    }

    struct ClipResult { public float volume, capArea, capU, rollI, pitchI, wetArea; public Vector3 cb; }

    // ---------- the wet faces, for the general hull model ----------

    Vector3 _planePoint, _planeNormal = Vector3.up;
    bool _planeValid;

    /// <summary>The part of one hull-mesh triangle below the water plane (world): centre, outward normal, area (m²) and
    /// depth of the centre below the plane (m).</summary>
    public struct WetFace { public Vector3 centre, normal; public float area, depth; }

    /// <summary>The water plane used for buoyancy this physics step (world point and upward normal).</summary>
    public Vector3 WaterPlanePoint => _planePoint;
    public Vector3 WaterPlaneNormal => _planeNormal;

    /// <summary>Every hull-mesh triangle cut by this step's water plane: its wet part, as for the buoyancy (plane mode).</summary>
    public void WetFaces(List<WetFace> dst)
    {
        dst.Clear();
        if (_hv == null || !_planeValid) return;
        Vector3 r = _planePoint, n = _planeNormal;
        UpdateWorldVerts(r, n);
        for (int t = 0; t < _htri.Length; t += 3)
        {
            int i0 = _htri[t], i1 = _htri[t + 1], i2 = _htri[t + 2];
            float d0 = _sd[i0], d1 = _sd[i1], d2 = _sd[i2];
            if (d0 > 0f && d1 > 0f && d2 > 0f) continue;
            Vector3 a = _wv[i0], b = _wv[i1], c = _wv[i2];
            int np;
            if (d0 <= 0f && d1 <= 0f && d2 <= 0f) { _poly[0] = a; _poly[1] = b; _poly[2] = c; np = 3; }
            else
            {
                _tp[0] = a; _tp[1] = b; _tp[2] = c; np = 0;
                for (int k = 0; k < 3; k++)
                {
                    Vector3 cur = _tp[k], nxt = _tp[(k + 1) % 3];
                    float dc = k == 0 ? d0 : (k == 1 ? d1 : d2);
                    float dn = k == 0 ? d1 : (k == 1 ? d2 : d0);
                    bool cin = dc <= 0f, nin = dn <= 0f;
                    if (cin) _poly[np++] = cur;
                    if (cin != nin) _poly[np++] = cur + (nxt - cur) * (dc / (dc - dn));
                }
            }
            Vector3 av = Vector3.zero, cs = Vector3.zero; float wsum = 0f;
            for (int k = 1; k + 1 < np; k++)
            {
                Vector3 cr = 0.5f * Vector3.Cross(_poly[k] - _poly[0], _poly[k + 1] - _poly[0]);
                float w = cr.magnitude;
                av += cr; cs += w * (_poly[0] + _poly[k] + _poly[k + 1]) / 3f; wsum += w;
            }
            float area = av.magnitude;
            if (area < 1e-9f || wsum < 1e-9f) continue;
            Vector3 centre = cs / wsum;
            dst.Add(new WetFace { centre = centre, normal = av * (_hullSign / area), area = area, depth = -Vector3.Dot(centre - r, n) });
        }
    }

    /// <summary>Hull-mesh vertices (root-local) and triangles, for set-up calculations on the shape (read only).</summary>
    public Vector3[] LocalVertices => _hv;
    public int[] Triangles => _htri;
    /// <summary>Root-local hull axes: forward, side, up.</summary>
    public Vector3 LocalForward => _fwdL.normalized;
    public Vector3 LocalSide => _sideL.normalized;
    public Vector3 LocalUp => _upL.normalized;

    static double TriArea(Vector3 a, Vector3 b, Vector3 c) => 0.5 * Vector3.Cross(b - a, c - a).magnitude;

    static void Tet(Vector3 r, Vector3 a, Vector3 b, Vector3 c, ref double vol, ref double cx, ref double cy, ref double cz)
    {
        double v = Vector3.Dot(a - r, Vector3.Cross(b - r, c - r)) / 6.0;
        vol += v;
        cx += v * 0.25 * (a.x + b.x + c.x + r.x);
        cy += v * 0.25 * (a.y + b.y + c.y + r.y);
        cz += v * 0.25 * (a.z + b.z + c.z + r.z);
    }

    // The part of the hull mesh below the plane through r with upward normal n: volume, centre of the volume and
    // (cap = true) the cut outline's area and second moments, measured along fwd and side. Exact for the mesh.
    // The volume is the sum of tetrahedra from a point r on the plane to the submerged triangles; the cut outline
    // lies in the plane, so it adds nothing to the volume.
    ClipResult ClipHull(Vector3 r, Vector3 n, bool cap, Vector3 fwd, Vector3 side)
    {
        UpdateWorldVerts(r, n);
        double vol = 0, cx = 0, cy = 0, cz = 0, A = 0, Su = 0, Ss = 0, Suu = 0, Sss = 0, wet = 0;
        for (int t = 0; t < _htri.Length; t += 3)
        {
            int i0 = _htri[t], i1 = _htri[t + 1], i2 = _htri[t + 2];
            float d0 = _sd[i0], d1 = _sd[i1], d2 = _sd[i2];
            if (d0 > 0f && d1 > 0f && d2 > 0f) continue;
            Vector3 a = _wv[i0], b = _wv[i1], c = _wv[i2];
            if (d0 <= 0f && d1 <= 0f && d2 <= 0f) { Tet(r, a, b, c, ref vol, ref cx, ref cy, ref cz); wet += TriArea(a, b, c); continue; }
            _tp[0] = a; _tp[1] = b; _tp[2] = c;
            int np = 0; Vector3 e = default, nn = default;
            for (int k = 0; k < 3; k++)
            {
                Vector3 cur = _tp[k], nxt = _tp[(k + 1) % 3];
                float dc = k == 0 ? d0 : (k == 1 ? d1 : d2);
                float dn = k == 0 ? d1 : (k == 1 ? d2 : d0);
                bool cin = dc <= 0f, nin = dn <= 0f;
                if (cin) _poly[np++] = cur;
                if (cin != nin)
                {
                    Vector3 x = cur + (nxt - cur) * (dc / (dc - dn));
                    _poly[np++] = x;
                    if (cin) e = x; else nn = x;
                }
            }
            for (int k = 1; k + 1 < np; k++) { Tet(r, _poly[0], _poly[k], _poly[k + 1], ref vol, ref cx, ref cy, ref cz); wet += TriArea(_poly[0], _poly[k], _poly[k + 1]); }
            if (cap)
            {
                double u1 = Vector3.Dot(e, fwd), s1 = Vector3.Dot(e, side), u2 = Vector3.Dot(nn, fwd), s2 = Vector3.Dot(nn, side);
                double cr = u1 * s2 - u2 * s1;
                A += 0.5 * cr;
                Su += cr * (u1 + u2) / 6.0;
                Ss += cr * (s1 + s2) / 6.0;
                Suu += cr * (u1 * u1 + u1 * u2 + u2 * u2) / 12.0;
                Sss += cr * (s1 * s1 + s1 * s2 + s2 * s2) / 12.0;
            }
        }
        var res = new ClipResult { volume = (float)(vol * _hullSign), wetArea = (float)wet };
        if (Math.Abs(vol) > 1e-12) res.cb = new Vector3((float)(cx / vol), (float)(cy / vol), (float)(cz / vol));
        if (cap && Math.Abs(A) > 1e-9)
        {
            double q = A < 0 ? -1.0 : 1.0;      // the outline's direction depends on the mesh winding; area is positive
            A *= q; Su *= q; Ss *= q; Suu *= q; Sss *= q;
            double um = Su / A, sm = Ss / A;
            res.capArea = (float)A;
            res.capU = (float)um;
            res.rollI = (float)(Sss - A * sm * sm);
            res.pitchI = (float)(Suu - A * um * um);
        }
        return res;
    }

    Hydro MeasureFlatPlane(float waterY, bool sections)
    {
        var r = new Hydro { lowestBottom = float.MaxValue };
        var cr = ClipHull(new Vector3(0f, waterY, 0f), Vector3.up, true, HullForward, HullSide);   // leaves the world vertices in _wv
        foreach (var p in _wv) r.lowestBottom = Mathf.Min(r.lowestBottom, p.y);
        r.volume = cr.volume; r.centreOfBuoyancy = cr.cb;
        r.waterplaneArea = cr.capArea; r.rollInertia = cr.rollI; r.pitchInertia = cr.pitchI; r.lcfAlong = cr.capU; r.wettedArea = cr.wetArea;
        if (sections && r.volume > 0f)
            foreach (var s in StationsPlane(waterY)) r.maxSectionArea = Mathf.Max(r.maxSectionArea, s.area);
        return r;
    }

    // Immersed cross-sections at stationCount evenly spaced stations along the hull (plane mode, flat water at waterY).
    // Each section is the hull mesh cut by a plane across the hull, then the part below the water line.
    List<Station> StationsPlane(float waterY)
    {
        var res = new List<Station>();
        if (_hv == null) return res;
        UpdateWorldVerts(Vector3.zero, Vector3.up);
        Vector3 fwd = HullForward, side = HullSide;
        float u0 = float.MaxValue, u1 = float.MinValue;
        foreach (var p in _wv) { float u = Vector3.Dot(p, fwd); u0 = Mathf.Min(u0, u); u1 = Mathf.Max(u1, u); }
        int N = Mathf.Max(2, stationCount);
        float du = (u1 - u0) / N;
        var area = new double[N]; var bMin = new float[N]; var bMax = new float[N]; var dep = new float[N];
        for (int k = 0; k < N; k++) { bMin[k] = float.MaxValue; bMax[k] = float.MinValue; }
        for (int t = 0; t < _htri.Length; t += 3)
        {
            _tp[0] = _wv[_htri[t]]; _tp[1] = _wv[_htri[t + 1]]; _tp[2] = _wv[_htri[t + 2]];
            _tu[0] = Vector3.Dot(_tp[0], fwd); _tu[1] = Vector3.Dot(_tp[1], fwd); _tu[2] = Vector3.Dot(_tp[2], fwd);
            float tmin = Mathf.Min(_tu[0], Mathf.Min(_tu[1], _tu[2])), tmax = Mathf.Max(_tu[0], Mathf.Max(_tu[1], _tu[2]));
            int k0 = Mathf.Max(0, Mathf.CeilToInt((tmin - u0) / du - 0.5f));
            int k1 = Mathf.Min(N - 1, Mathf.FloorToInt((tmax - u0) / du - 0.5f));
            for (int k = k0; k <= k1; k++)
            {
                float us = u0 + (k + 0.5f) * du;
                Vector3 x1 = default, x2 = default; bool h1 = false, h2 = false;
                for (int q = 0; q < 3; q++)
                {
                    int q2 = (q + 1) % 3;
                    float dc = _tu[q] - us, dn = _tu[q2] - us;
                    bool cin = dc < 0f, nin = dn < 0f;
                    if (cin == nin) continue;
                    Vector3 x = _tp[q] + (_tp[q2] - _tp[q]) * (dc / (dc - dn));
                    if (cin) { x1 = x; h1 = true; } else { x2 = x; h2 = true; }
                }
                if (!h1 || !h2) continue;
                float s1 = Vector3.Dot(x1, side), y1 = x1.y, s2 = Vector3.Dot(x2, side), y2 = x2.y;
                bool wl1 = false, wl2 = false;
                if (y1 > waterY && y2 > waterY) continue;
                if (y1 > waterY) { float f = (waterY - y1) / (y2 - y1); s1 += (s2 - s1) * f; y1 = waterY; wl1 = true; }
                else if (y2 > waterY) { float f = (waterY - y2) / (y1 - y2); s2 += (s1 - s2) * f; y2 = waterY; wl2 = true; }
                area[k] += (waterY - 0.5 * (y1 + y2)) * (s2 - s1);
                dep[k] = Mathf.Max(dep[k], waterY - Mathf.Min(y1, y2));
                if (wl1) { bMin[k] = Mathf.Min(bMin[k], s1); bMax[k] = Mathf.Max(bMax[k], s1); }
                if (wl2) { bMin[k] = Mathf.Min(bMin[k], s2); bMax[k] = Mathf.Max(bMax[k], s2); }
            }
        }
        for (int k = 0; k < N; k++)
        {
            double a = Math.Abs(area[k]);
            if (a < 1e-7) continue;
            res.Add(new Station { u = u0 + (k + 0.5f) * du, area = (float)a, beam = bMax[k] > bMin[k] ? bMax[k] - bMin[k] : 0f, depth = dep[k] });
        }
        return res;
    }

    float FindDraftPlane(float mass)
    {
        float target = mass / Physical.WaterDensity;
        UpdateWorldVerts(Vector3.zero, Vector3.up);
        float lowest = float.MaxValue, highest = float.MinValue;
        foreach (var p in _wv) { lowest = Mathf.Min(lowest, p.y); highest = Mathf.Max(highest, p.y); }
        float lo = 0f, hi = highest - lowest;
        for (int it = 0; it < 30; it++)
        {
            float mid = 0.5f * (lo + hi);
            float vol = ClipHull(new Vector3(0f, lowest + mid, 0f), Vector3.up, false, Vector3.forward, Vector3.right).volume;
            if (vol < target) lo = mid; else hi = mid;
        }
        return 0.5f * (lo + hi);
    }

    // Least-squares plane through the water height at a grid of points under the hull:
    // height = c.y + bx (x - c.x) + bz (z - c.z).
    void FitWaterPlane(out Vector3 c, out float bx, out float bz)
    {
        Vector3 f = _fwdL.normalized, s = _sideL.normalized;
        int na = Mathf.Clamp(planeSamplesAlong, 2, 6), ns = Mathf.Clamp(planeSamplesAcross, 2, 5);
        if (flatWater)
        {
            Vector3 o = transform.TransformPoint(f * (0.5f * (_pu0 + _pu1)) + s * (0.5f * (_ps0 + _ps1)));
            c = new Vector3(o.x, waves.BaseHeight, o.z); bx = 0f; bz = 0f;
            return;
        }
        int n = 0;
        double mx = 0, mz = 0, mh = 0;
        for (int i = 0; i < na; i++)
        {
            float fu = i / (float)(na - 1);
            float u = Mathf.Lerp(_pu0, _pu1, 0.5f + (fu - 0.5f) * PlaneSpanAlong);
            for (int j = 0; j < ns; j++)
            {
                float fs = j / (float)(ns - 1);
                float sd = Mathf.Lerp(_ps0, _ps1, 0.5f + (fs - 0.5f) * PlaneSpanAcross);
                Vector3 w = transform.TransformPoint(f * u + s * sd);
                _fx[n] = w.x; _fz[n] = w.z; _fh[n] = waves.GetHeight(w);
                mx += _fx[n]; mz += _fz[n]; mh += _fh[n]; n++;
            }
        }
        mx /= n; mz /= n; mh /= n;
        double sxx = 0, szz = 0, sxz = 0, sxh = 0, szh = 0;
        for (int i = 0; i < n; i++)
        {
            double dx = _fx[i] - mx, dz = _fz[i] - mz, dh = _fh[i] - mh;
            sxx += dx * dx; szz += dz * dz; sxz += dx * dz; sxh += dx * dh; szh += dz * dh;
        }
        double det = sxx * szz - sxz * sxz;
        if (Math.Abs(det) > 1e-9) { bx = (float)((sxh * szz - szh * sxz) / det); bz = (float)((szh * sxx - sxh * sxz) / det); }
        else { bx = 0f; bz = 0f; }
        c = new Vector3((float)mx, (float)mh, (float)mz);
    }

    readonly Vector4[] _wave = new Vector4[128];
    int _waveCount;
    float _alongMid, _alongHalf;

    public int CollectWaves(Vector4[] dst, int count)
    {
        for (int i = 0; i < _waveCount && count < dst.Length; i++) dst[count++] = _wave[i];
        return count;
    }


    // ---------- the wake (visual only: the hull wave map's Linear model) ----------
    HullWakeSource _wakeSrc;
    bool _wakeTried;

    /// <summary>The hull cut the wake and the spray use (built on first use from the physics hull at its resting waterline;
    /// null without a hull mesh).</summary>
    public HullWakeSource WakeSource
    {
        get
        {
            if (!_wakeTried && _hv != null && _htri != null && floatingDraft > 0f)
            {
                _wakeTried = true;
                float bottom = float.MaxValue;
                foreach (var v in _hv) bottom = Mathf.Min(bottom, Vector3.Dot(v, LocalUp));
                var w = new HullWakeSource(_hv, _htri, LocalForward, LocalSide, LocalUp, bottom + floatingDraft);
                _wakeSrc = w.Valid ? w : null;
            }
            return _wakeSrc;
        }
    }

    HullWaterline _line;
    /// <summary>Where the water meets the hull as it lies now, for the spray, splash and foam pictures (built on first use; null
    /// without a hull mesh).</summary>
    public HullWaterline Waterline
    {
        get
        {
            if (_line == null && _rb != null && WakeSource != null) _line = new HullWaterline(this, _rb);
            return _line != null && _line.Valid ? _line : null;
        }
    }

    public int CollectWake(Vector4[] dst, int count, float ahead)
    {
        if (wakeScale <= 0f || _rb == null || _rb.isKinematic) return count;
        var w = WakeSource;
        if (w == null) return count;
        Vector3 v = _rb.linearVelocity;
        float speed = new Vector2(v.x, v.z).magnitude;
        // out of the water (a jump, a capsized hull lifted clear): the head goes with the displaced water
        float wet = Mathf.Clamp01(submergedVolume / Mathf.Max(w.RestVolume, 1e-4f));
        if (wet <= 0f) return count;
        Vector3 shift = new Vector3(v.x, 0f, v.z) * ahead;
        return w.Collect(dst, count, transform.localToWorldMatrix, LocalForward, LocalUp, shift, speed,
                         Physics.gravity.magnitude, wakeScale * wet);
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
