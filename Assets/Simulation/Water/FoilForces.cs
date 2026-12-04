using UnityEngine;

/// <summary>
/// Hydrodynamic forces on the centreboard and rudder, treated as small wings in the water.
///
/// For each foil, every physics step:
///   - the water velocity past the foil = water velocity (wave orbital motion) - foil velocity
///     (boat speed + rotation, so rolling and yawing count too),
///   - angle of attack α = angle between that flow and the foil's chord, in the plane across the span,
///   - lift  L = ½ ρ U² A C_L(α), perpendicular to the flow,
///     drag  D = ½ ρ U² A C_D(α), along the flow,
///   - applied at the centre of pressure (¼ chord from the leading edge, middle of the wet span).
/// A = chord × wet span, so a rudder lifted partly out of the water gives less force.
///
/// C_L: thin-wing slope 2π·AR/(AR+2) up to stall (~14°), then blends into flat-plate
/// behaviour (C_L = sin 2α); C_D = C_D0 + C_L²/(π·e·AR) before stall, 2·sin²α after.
/// AR is the effective aspect ratio: the hull above a centreboard acts like a mirror and roughly
/// doubles it.
///
/// With the hull's Use Hydrodynamics on, three more things happen:
///   - AR follows the wet part of the span, so a rudder half out of the water is also a stubbier wing,
///   - the centreboard's wake (downwash) turns the water that reaches the rudder,
///   - each foil adds the water it would have to accelerate sideways (added mass, see AddedMass).
///
/// The centreboard can be pulled partly up (boardUp), as sailors do off the wind: the immersed span, area and aspect
/// ratio shrink with it, so there is less drag and also less side force and roll damping.
///
/// This is what lets a boat sail upwind (the centreboard turns the sail's sideways push into
/// forward motion), steers it (rudder) and damps rolling (the board's tip swings sideways
/// through the water when the boat rolls).
/// </summary>
[DefaultExecutionOrder(-40)]
[RequireComponent(typeof(Rigidbody))]
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Foil Forces")]
public class FoilForces : MonoBehaviour
{
    [System.Serializable]
    public class Foil
    {
        public string name = "Foil";
        public Transform part;
        [Tooltip("Turns with the rudder angle.")]
        public bool isRudder;
        [Tooltip("Effective aspect ratio multiplier for the hull acting as an end plate (1 = none, 2 = ideal mirror).")]
        [Range(1f, 2f)] public float endPlate = 1.6f;

        [Header("Read-only")]
        public float span, chord, area, aspectRatio;
        public float angleOfAttackDeg, flowSpeed, wetFraction;
        public Vector3 lift, drag;
        [System.NonSerialized] public Vector3 centreOfPressure; // world, where lift and drag act (last step)

        // geometry in the part's parent space (so the rudder can turn about its stock)
        [System.NonSerialized] public Vector3 leTop, leBottom; // leading edge ends
        [System.NonSerialized] public Vector3 chordDir;         // leading -> trailing edge, at rudder 0
        [System.NonSerialized] public Vector3 basePos;
        [System.NonSerialized] public Quaternion baseRot;
        [System.NonSerialized] public bool ready, warned;
    }

    [Tooltip("Centreboard and rudder blade (found by name 'Cube' and 'Cube.001' if empty).")]
    public Foil[] foils;

    [Header("Steering")]
    [Tooltip("Rudder angle in degrees, positive = trailing edge to starboard (turns the boat to starboard).")]
    [Range(-35f, 35f)] public float rudderAngle;

    [Header("Centreboard")]
    [Tooltip("Share of the centreboard pulled up (0 = fully down). Real sailors raise it about half way downwind.")]
    [Range(0f, MaxBoardUp)] public float boardUp;
    public const float MaxBoardUp = 0.75f;

    [Header("Section")]
    [Min(1f)] public float waterDensity = 1025f;
    [Tooltip("Angle of attack where the foil stalls (degrees).")]
    [Range(5f, 25f)] public float stallAngle = 14f;
    [Tooltip("Friction drag of the section at zero lift.")]
    [Min(0f)] public float zeroLiftDrag = 0.012f;
    [Tooltip("Span efficiency for induced drag.")]
    [Range(0.5f, 1f)] public float spanEfficiency = 0.85f;
    [Tooltip("Orbital water motion shrinks with depth; use it at the foil's depth (else surface value).")]
    public bool depthDecay = true;

    [Header("Interaction and added mass (hull's Use Hydrodynamics on)")]
    [Tooltip("Strength of the centreboard's downwash at the rudder, as a share of the far-wake value 2 C_L / (π e AR). 0 = off.")]
    [Range(0f, 1f)] public float downwash = 0.6f;
    public bool foilAddedMass = true;

    [Header("Debug")]
    public bool drawForces = true;

    [Header("Read-only")]
    [SerializeField] float leewayDeg;
    [SerializeField] float speedKnots;

    Rigidbody _rb;
    HullBuoyancy _hull;
    GerstnerWaveController _waves;
    Vector3 _bowL; // bow direction, boat-root local
    AddedMass _added;
    Vector3 _wake;  // change of the water velocity behind the centreboard this step

    public float SpeedKnots => speedKnots;
    public float LeewayDeg => leewayDeg;

    void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _hull = GetComponent<HullBuoyancy>();
        _waves = FindAnyObjectByType<GerstnerWaveController>();
        bool any = false;
        if (foils != null) foreach (var f in foils) if (f != null && f.part != null) any = true;
        if (!any) DefaultFoils();
    }

    // Fills in the centreboard ('Cube') and rudder ('Cube.001') when the component is added.
    void Reset() { DefaultFoils(); }

    void DefaultFoils()
    {
        var cb = FindDeep(transform, "Cube");
        var ru = FindDeep(transform, "Cube.001");
        foils = new[]
        {
            new Foil { name = "Centreboard", part = cb, isRudder = false, endPlate = 1.6f },
            new Foil { name = "Rudder", part = ru, isRudder = true, endPlate = 1.3f },
        };
    }

    void Start()
    {
        // bow direction: from the rudder towards the centreboard (both lie on the centreline)
        Transform cb = null, ru = null;
        // a foil named 'Rudder' counts as the rudder even if the Inspector's isRudder box was left unticked
        bool anyRudder = false;
        foreach (var f in foils) if (f != null && f.isRudder) anyRudder = true;
        if (!anyRudder)
            foreach (var f in foils)
                if (f != null && !string.IsNullOrEmpty(f.name) && f.name.ToLowerInvariant().Contains("rudder")) { f.isRudder = true; break; }
        foreach (var f in foils) { if (f == null || f.part == null) continue; if (f.isRudder) ru = f.part; else cb = f.part; }
        Vector3 bow = transform.forward;
        if (cb != null && ru != null && cb != ru)
        {
            Vector3 d = Vector3.ProjectOnPlane(MeshCentre(cb) - MeshCentre(ru), Vector3.up);
            if (d.sqrMagnitude > 1e-4f) bow = d.normalized;
        }
        _bowL = transform.InverseTransformDirection(bow);

        foreach (var f in foils) if (f != null) Setup(f, bow);
    }

    void Setup(Foil f, Vector3 bowW)
    {
        if (f.part == null) return;
        var mf = f.part.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;
        Vector3[] v = mf.sharedMesh.vertices;
        Vector3 up = Vector3.up, side = Vector3.Cross(up, bowW);
        float minU = float.MaxValue, maxU = float.MinValue, minH = float.MaxValue, maxH = float.MinValue;
        Vector3 mean = Vector3.zero;
        var w = new Vector3[v.Length];
        for (int i = 0; i < v.Length; i++) { w[i] = f.part.TransformPoint(v[i]); mean += w[i]; }
        mean /= Mathf.Max(1, v.Length);
        foreach (var p in w)
        {
            float u = Vector3.Dot(p - mean, bowW), h = Vector3.Dot(p - mean, up);
            minU = Mathf.Min(minU, u); maxU = Mathf.Max(maxU, u);
            minH = Mathf.Min(minH, h); maxH = Mathf.Max(maxH, h);
        }
        // list elements added in the Inspector start at 0, not at the field defaults
        if (f.endPlate < 1f) f.endPlate = f.isRudder ? 1.3f : 1.6f;
        if (string.IsNullOrEmpty(f.name)) f.name = f.isRudder ? "Rudder" : "Centreboard";
        f.span = maxH - minH;
        f.chord = maxU - minU;
        f.area = f.span * f.chord * 0.92f; // slightly rounded outline
        f.aspectRatio = f.span * f.span / Mathf.Max(f.area, 1e-4f) * f.endPlate;
        if (f.span < 0.02f || f.chord < 0.02f || !IsFinite(f.aspectRatio))
        {
            Debug.LogWarning($"FoilForces: '{f.part.name}' doesn't look like a foil (span {f.span:F2} m, chord {f.chord:F2} m), skipped.", this);
            return;
        }
        Debug.Log($"FoilForces: {f.name} '{f.part.name}': span {f.span:F2} m, chord {f.chord:F2} m, area {f.area:F3} m², " +
                  $"effective aspect ratio {f.aspectRatio:F1}{(f.isRudder ? " (rudder)" : "")}", this);

        // leading edge = most forward edge; store in the parent's space
        Vector3 leTopW = mean + bowW * maxU + up * maxH;
        Vector3 leBotW = mean + bowW * maxU + up * minH;
        Transform parent = f.part.parent != null ? f.part.parent : transform;
        f.leTop = parent.InverseTransformPoint(leTopW);
        f.leBottom = parent.InverseTransformPoint(leBotW);
        f.chordDir = parent.InverseTransformDirection(-bowW);
        f.basePos = f.part.localPosition;
        f.baseRot = f.part.localRotation;
        f.ready = true;
    }

    // ---------- forces ----------

    void FixedUpdate() { using (PerfMarkers.FoilsFixed.Auto()) FixedStep(); }

    void FixedStep()
    {
        if (_rb.isKinematic) return;
        UpdateRudderPose();

        Vector3 bow = transform.TransformDirection(_bowL);
        Vector3 vBoat = _rb.linearVelocity;
        Vector3 vFlat = Vector3.ProjectOnPlane(vBoat, Vector3.up);
        speedKnots = vFlat.magnitude * 1.943844f;
        leewayDeg = vFlat.sqrMagnitude > 0.01f ? Vector3.SignedAngle(Vector3.ProjectOnPlane(bow, Vector3.up), vFlat, Vector3.up) : 0f;

        _wake = Vector3.zero;
        foreach (var f in foils) if (f != null && !f.isRudder) ApplyFoil(f);     // the centreboard first: its wake reaches the rudder
        foreach (var f in foils) if (f != null && f.isRudder) ApplyFoil(f);
    }

    bool Hydro => _hull != null && _hull.useHydrodynamics;

    void ApplyFoil(Foil f)
    {
        if (!f.ready) return;
        Transform parent = f.part.parent != null ? f.part.parent : transform;
        Quaternion turn = f.isRudder ? Quaternion.AngleAxis(-rudderAngle, (f.leTop - f.leBottom).normalized) : Quaternion.identity;

        float down = f.isRudder ? 1f : 1f - Mathf.Clamp(boardUp, 0f, MaxBoardUp);   // share of the span left below the hull
        Vector3 top = parent.TransformPoint(f.leTop), bot = Vector3.Lerp(top, parent.TransformPoint(f.leBottom), down);
        float span = f.span * down, area = f.area * down;
        Vector3 spanDir = (top - bot).normalized;                       // pointing up the foil
        Vector3 chord = parent.TransformDirection(turn * f.chordDir).normalized; // leading -> trailing
        chord = Vector3.ProjectOnPlane(chord, spanDir).normalized;
        Vector3 normal = Vector3.Cross(spanDir, chord);                 // sideways

        // how much of the foil is in the water (sampled at the leading edge, mid span)
        Vector3 midLE = 0.5f * (top + bot);
        Vector3 waterVel = Vector3.zero;
        bool flat = _hull != null && _hull.flatWater;
        float h = _waves == null ? 0f : flat ? _waves.BaseHeight : _waves.SampleWater(midLE, out waterVel);
        float lo = Mathf.Min(top.y, bot.y), hi = Mathf.Max(top.y, bot.y);
        f.wetFraction = hi > lo ? Mathf.Clamp01((h - lo) / (hi - lo)) : 0f;
        if (f.wetFraction <= 0f) { f.lift = f.drag = Vector3.zero; f.flowSpeed = 0f; return; }

        // centre of pressure: quarter chord, middle of the wet part of the span
        Vector3 lowEnd = bot.y <= top.y ? bot : top, highEnd = bot.y <= top.y ? top : bot;
        Vector3 cp = Vector3.Lerp(lowEnd, highEnd, f.wetFraction * 0.5f) + chord * (0.25f * f.chord);

        if (depthDecay && !flat && _waves != null)
        {
            // deep-water orbital velocity falls off as e^(-k·depth); use a typical k of the visible waves
            float depth = Mathf.Max(0f, h - cp.y);
            waterVel *= Mathf.Exp(-depth * 0.6f);
        }

        Vector3 flow = waterVel - _rb.GetPointVelocity(cp);           // water velocity past the foil
        if (Hydro && f.isRudder) flow += _wake;

        // the water the foil would have to push aside when accelerated across itself: a flat strip, ρπc²/4 per metre,
        // less for a short span
        if (Hydro && foilAddedMass)
        {
            if (_added == null) _added = GetComponent<AddedMass>();
            if (_added != null)
            {
                float wetSpan = span * f.wetFraction, ratio = f.chord / Mathf.Max(wetSpan, 0.05f);
                _added.AddAlong(cp, normal, waterDensity * Mathf.PI * 0.25f * f.chord * f.chord * wetSpan / Mathf.Sqrt(1f + ratio * ratio));
            }
        }
        flow = Vector3.ProjectOnPlane(flow, spanDir);                  // spanwise flow makes no lift
        float U = flow.magnitude;
        f.flowSpeed = U;
        if (U < 1e-3f) { f.lift = f.drag = Vector3.zero; f.angleOfAttackDeg = 0f; return; }
        Vector3 fd = flow / U;

        float alpha = Mathf.Atan2(Vector3.Dot(fd, normal), Vector3.Dot(fd, chord)); // -π..π
        f.angleOfAttackDeg = alpha * Mathf.Rad2Deg;
        float ar = Hydro ? Mathf.Max(f.aspectRatio * down * f.wetFraction, 0.5f) : Mathf.Max(f.aspectRatio * down, 0.1f);
        Coefficients(alpha, ar, out float cl, out float cd);

        float q = 0.5f * waterDensity * U * U * area * f.wetFraction;
        Vector3 liftDir = Vector3.Cross(spanDir, fd).normalized;         // ⟂ flow, ≈ +normal at small α
        f.lift = liftDir * (q * cl);
        f.drag = fd * (q * cd);
        Vector3 force = f.lift + f.drag;
        if (!IsFinite(force) || !IsFinite(cp))
        {
            if (!f.warned)
            {
                f.warned = true;
                Debug.LogWarning($"FoilForces: invalid force on '{f.name}' (U {U}, α {f.angleOfAttackDeg}, AR {f.aspectRatio}, " +
                                 $"span dir {spanDir}, chord {chord}); skipped. Check the foil's Part.", this);
            }
            f.lift = f.drag = Vector3.zero;
            return;
        }
        f.centreOfPressure = cp;
        _rb.AddForceAtPosition(force, cp);
        if (Hydro && !f.isRudder && f.lift.sqrMagnitude > 1e-6f)
            _wake = -f.lift.normalized * (U * downwash * 2f * Mathf.Abs(cl) / (Mathf.PI * spanEfficiency * ar));

        if (drawForces)
        {
            Debug.DrawRay(cp, f.lift * 0.002f, Color.green);
            Debug.DrawRay(cp, f.drag * 0.002f, Color.red);
        }
    }

    // Lift and drag coefficients of a symmetric foil, for any angle (flow from behind included).
    void Coefficients(float alpha, float ar, out float cl, out float cd)
    {
        // symmetric section: flow from behind behaves like flow from the front (period π)
        float a = alpha;
        if (a > Mathf.PI * 0.5f) a -= Mathf.PI;
        else if (a < -Mathf.PI * 0.5f) a += Mathf.PI;
        float absDeg = Mathf.Abs(a) * Mathf.Rad2Deg;

        float slope = 2f * Mathf.PI * ar / (ar + 2f);
        float clAtt = slope * a;
        float cdAtt = zeroLiftDrag + clAtt * clAtt / (Mathf.PI * spanEfficiency * ar);
        float s = Mathf.Sin(a);
        float clSt = Mathf.Sin(2f * a);
        float cdSt = zeroLiftDrag + 2f * s * s;

        float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(stallAngle, stallAngle + 8f, absDeg));
        cl = Mathf.Lerp(clAtt, clSt, t);
        cd = Mathf.Lerp(cdAtt, cdSt, t);
    }

    // ---------- rudder and centreboard visuals ----------

    void LateUpdate() { UpdateRudderPose(); UpdateBoardPose(); }

    void UpdateBoardPose()
    {
        foreach (var f in foils)
            if (f != null && f.ready && !f.isRudder)
                f.part.localPosition = f.basePos + (f.leTop - f.leBottom) * Mathf.Clamp(boardUp, 0f, MaxBoardUp);
    }

    void UpdateRudderPose()
    {
        foreach (var f in foils)
        {
            if (f == null || !f.ready || !f.isRudder) continue;
            Transform parent = f.part.parent != null ? f.part.parent : transform;
            Vector3 axis = (f.leTop - f.leBottom).normalized;          // rudder stock, parent space
            Quaternion q = Quaternion.AngleAxis(-rudderAngle, axis); // + = trailing edge to starboard
            Vector3 pivot = f.leTop;
            f.part.localPosition = pivot + q * (f.basePos - pivot);
            f.part.localRotation = q * f.baseRot;
        }
    }

    // ---------- helpers ----------

    static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    static bool IsFinite(Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);

    static Vector3 MeshCentre(Transform t)
    {
        var mf = t.GetComponent<MeshFilter>();
        return mf != null && mf.sharedMesh != null ? t.TransformPoint(mf.sharedMesh.bounds.center) : t.position;
    }

    static Transform FindDeep(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        return null;
    }
}
