using UnityEngine;

/// <summary>
/// The forces on the hull that come from moving through the water (HullBuoyancy does the ones from floating in it).
/// Explained for learning in docs/hydrodynamics.md.
///
///   Resistance        friction (ITTC-57 line on the wetted area) + residuary resistance (waves and pressure) from the
///                     towing tank tests of a Laser hull by Day &amp; Nixon (2014).
///   Crew trim         moving the sailor fore or aft raises or lowers that resistance by the ratios the same tests
///                     measured for the hull trimmed bow down and stern down.
///   Heel              the friction part goes with the wetted area of the heeled hull, measured on the hull mesh at
///                     start (Day 2017 does the same). A heeled hull's change of wave-making resistance is left out.
///                     The resistance acts at the centre of the displaced water, which lies to leeward of the centre of
///                     mass when the sailor hikes or the boat heels, so it turns the bow away from the wind.
///   Added mass        the water that has to accelerate with the hull, from the hull's cross-sections; given to AddedMass.
///   Radiation damping a bobbing hull sends waves away and loses energy: damping in heave, pitch and roll, set as damping
///                     ratios, acting on the motion relative to the water surface.
///   Wave excitation   the added-mass part of the push a moving water surface gives the hull (added mass x water acceleration).
///   Planing lift      steady rise and bow-up trim against speed from the same tank tests, plus the change of lift with
///                     trim and sinking speed of a planing surface (after Savitsky 1964), which grows with speed and
///                     damps heave and pitch.
///   Hull as a wing    the small side force of a slender hull moving at a leeway angle, and the turning moment that
///                     comes with the leeway (the Munk moment, sized after Day 2017, larger when heeled).
///
/// Needs HullBuoyancy with Use Hydrodynamics on (it adds this component at Play).
/// </summary>
[DefaultExecutionOrder(-30)] // after HullBuoyancy (-50) has measured the water and the displaced volume
[RequireComponent(typeof(Rigidbody), typeof(HullBuoyancy))]
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Hull Hydrodynamics")]
public class HullHydrodynamics : MonoBehaviour
{
    [Header("Resistance (Day & Nixon 2014)")]
    public bool resistance = true;
    [Tooltip("1 = the tank data.")]
    [Min(0f)] public float resistanceScale = 1f;
    [Tooltip("Waterline length used for the Reynolds number (m).")]
    [Min(0.5f)] public float waterlineLength = 3.79f;

    [Tooltip("Resistance changes when the sailor moves fore or aft (the trim tests of the same tank data).")]
    public bool trimResistance = true;
    [Tooltip("Friction follows the wetted area of the heeled hull (plane buoyancy mode only).")]
    public bool heelResistance = true;
    [Tooltip("On: the resistance acts across the hull at the centre of the displaced water, where the water drags on the " +
             "hull. With the sailor hiked out that is about half a metre to leeward of the centre of mass, so the drag turns " +
             "the bow away from the wind. Off: straight below the centre of mass (before 2026-12-04), which leaves that turn out.")]
    public bool dragAtHull = true;

    [Header("Added mass")]
    public bool addedMass = true;
    [Tooltip("Heave, pitch and roll added mass as a share of the flat-plate strip theory value (finite length and frequency lower it).")]
    [Range(0f, 1.2f)] public float verticalAddedMassFactor = 0.6f;
    [Tooltip("Surge added mass as a share of the boat's mass.")]
    [Range(0f, 0.3f)] public float surgeAddedMassFraction = 0.05f;
    [Tooltip("Angle between the deck and the water surface (degrees) over which the heave added mass moves from the water's " +
             "normal to the deck's: below the first it is normal to the water, above the second to the deck.")]
    public Vector2 heaveAxisTiltDeg = new Vector2(40f, 70f);

    [Header("Wave radiation damping (share of critical damping at rest)")]
    [Range(0f, 1f)] public float heaveDampingRatio = 0.3f;
    [Range(0f, 1f)] public float pitchDampingRatio = 0.3f;
    [Range(0f, 1f)] public float rollDampingRatio = 0.08f;

    [Header("Planing")]
    public bool planing = true;
    [Tooltip("Steady rise and bow-up trim from the tank data (1 = as measured).")]
    [Range(0f, 2f)] public float steadyLiftScale = 1f;
    [Tooltip("Change of lift with trim and sinking speed, as a share of Savitsky's flat planing plate (the hull is rounded).")]
    [Range(0f, 1.5f)] public float dynamicLiftScale = 0.6f;
    [Tooltip("Planing surface beam (m).")]
    [Min(0.3f)] public float planingBeam = 1.07f;
    [Tooltip("Wetted length / beam of the planing surface.")]
    [Range(1f, 4f)] public float planingLengthRatio = 3f;
    [Tooltip("Centre of the changing part of the lift, ahead of the centre of flotation (m). Further forward makes the bow " +
             "livelier at speed (the hull's wetted length shortening as it trims, which would move it aft, is not modelled).")]
    public float planingCentreAhead = 0.15f;
    [Tooltip("Speed (m/s) where the changing lift starts and where it is fully there.")]
    public Vector2 planingOnset = new Vector2(2f, 4.5f);

    [Tooltip("Degrees of trim above the measured planing attitude over which the steady bow-up couple dies away (its centre " +
             "of pressure moving aft); below it the couple grows the same way. Doesn't change the flat-water attitude.")]
    [Range(2f, 30f)] public float centreShiftDeg = 6f;

    [Header("Hull side force")]
    [Tooltip("Slender-body lift of the bare hull at a leeway angle (1 = theory).")]
    [Range(0f, 2f)] public float hullLiftScale = 1f;
    [Tooltip("Size the hull's turning moment at leeway after Day (2017) eq. 13-14, which grows with heel. Off: only what the " +
             "side force's lever gives (about half as much upright).")]
    public bool dayYawMoment = true;
    [Tooltip("The hull resists turning: as it turns, the bow and stern slide sideways through the water in opposite " +
             "directions. Moment = -N_r × yaw rate, N_r after Clarke, Gedling and Hine (1983), a fit to ships' hulls " +
             "(assumed to carry over to this much shallower hull), from the floating draft, waterline beam and length, " +
             "growing with speed through the water. Off: the hull's only resistance to turning is its cross-flow drag " +
             "(before 2026-12-07).")]
    public bool hullYawDamping = true;
    [Range(0f, 3f)] public float hullYawDampingScale = 1f;

    [Header("Read-only")]
    [SerializeField] float speedThroughWater;   // m/s along the hull
    [SerializeField] float froudeNumber;
    [SerializeField] float frictionN, residuaryN;
    [Tooltip("Static trim the sailor's fore-aft move gives (degrees, + bow up).")]
    [SerializeField] float crewTrimDeg;
    [SerializeField] float trimDrag = 1f;
    [SerializeField] float planingLiftN;
    [Tooltip("Wetted area of the hull at this heel over upright, and the hull's turning moment at leeway.")]
    [SerializeField] float heelWettedRatio = 1f;
    [SerializeField] float hullYawNm;
    [Tooltip("The hull's resistance to turning this step (N·m) and its coefficient N_r (N·m·s per rad).")]
    [SerializeField] float hullYawDampingNm, hullYawDampingCoeff;
    float _waterlineBeam;
    [SerializeField] float resistanceYawNm;
    [SerializeField] float heaveAddedKg, pitchAddedKgm2, rollAddedKgm2, swayAddedKg, yawAddedKgm2;
    [SerializeField] float heaveDamping, pitchDamping, rollDamping;

    // With the general hull model (SimulationSettings > Hull Model) the tank terms are off and these report HullFaceForces.
    HullFaceForces _faces;
    bool General => _hull != null && _hull.GeneralHull && _faces != null;
    public float ResistanceN => General ? _faces.ResistanceN : frictionN + residuaryN;
    /// <summary>Wetted area of the hull at the present heel as a share of upright (1 = upright, or not measured).</summary>
    public float HeelWettedRatio => heelWettedRatio;
    public float HullYawMoment => General ? _faces.SideLiftYawMoment : hullYawNm;
    /// <summary>The hull's resistance to turning this step (N·m about the vertical).</summary>
    public float HullYawDamping => hullYawDampingNm;
    /// <summary>Turning moment of the resistance about the centre of mass (N·m, about world up).</summary>
    public float ResistanceYawMoment => General ? _faces.ResistanceYawMoment : resistanceYawNm;
    /// <summary>Resistance multiplier from where the sailor sits along the boat (1 = the starting spot).</summary>
    public float TrimDragFactor => trimDrag;
    public float PlaningLiftN => General ? _faces.VerticalLiftN : planingLiftN;
    /// <summary>Bow-up trim from the floating pose (degrees), against the horizon.</summary>
    public float TrimFromRestDeg => _hull == null ? 0f : (Mathf.Asin(Mathf.Clamp(_hull.HullForward.y, -1f, 1f)) - _restPitch) * Mathf.Rad2Deg;
    /// <summary>Speed through the water / √(g · waterline length), last step.</summary>
    public float FroudeNumber => froudeNumber;
    public float HeaveAddedMass => addedMass ? heaveAddedKg : 0f;
    public float PitchAddedInertia => addedMass ? pitchAddedKgm2 : 0f;
    public float RollAddedInertia => addedMass ? rollAddedKgm2 : 0f;
    public float YawAddedInertia => addedMass ? yawAddedKgm2 : 0f;
    /// <summary>Restoring force per metre of heave and moments per radian of pitch and roll at the floating pose.</summary>
    public float HeaveStiffness => _heaveStiffness;
    public float PitchStiffness => _pitchStiffness;
    public float RollStiffness => _rollStiffness;
    /// <summary>Centre of flotation (centre of the waterplane at rest), world.</summary>
    public Vector3 FlotationWorld => transform.TransformPoint(_flotationL);
    public bool Ready { get; private set; }

    Rigidbody _rb;
    HullBuoyancy _hull;
    AddedMass _solver;
    SailorPose _sailor;
    SailorMassModel _sailorMass;
    Vector3 _flotationL;     // centre of flotation, boat-local
    float _designVolume, _waterplane, _heaveStiffness, _pitchStiffness, _rollStiffness, _restPitch;

    // ---------- tank data (Day & Nixon 2014, level trim; see ReferenceData/day_nixon_2014_reference.csv) ----------

    const float Knot = Physical.Knot;
    const float TankDensity = 999.1f;
    static readonly float[] Kn = { 2f, 2.5f, 3f, 3.5f, 4f, 4.5f, 5f, 5.5f, 6f, 6.5f, 7f, 7.5f, 8f, 8.5f, 9f };
    static readonly float[] Volumes = { 0.15f, 0.16f, 0.17f };            // m³ displaced
    static readonly float[] Wetted = { 2.904f, 2.959f, 3.012f };          // m²
    static readonly float[][] Residuary =                                  // N, total minus ITTC-57 friction
    {
        new[] { 0.82f, 1.7f, 3.5f, 7.02f, 12.04f, 20.77f, 35.02f, 50.93f, 66.29f, 81.59f, 95.65f, 102.96f, 107.08f, 113.09f, 120.66f },
        new[] { 0.92f, 1.91f, 3.84f, 7.64f, 13.07f, 22.62f, 38.27f, 55.75f, 72.51f, 88.46f, 101.88f, 109.67f, 115.49f, 123.46f, 132.52f },
        new[] { 1.06f, 2.16f, 4.13f, 8.06f, 13.98f, 24.42f, 41.23f, 60.26f, 78.84f, 95.96f, 109.48f, 116.7f, 121.65f, 128.61f, 136.8f },
    };
    // dynamic trim (bow up, degrees) and rise of the hull (share of the waterline length), against speed in knots
    static readonly float[] TrimKn = { 0f, 2f, 3f, 3.5f, 4f, 4.5f, 5f, 5.5f, 6f, 6.5f, 7f, 8f, 9f };
    static readonly float[] TrimDeg = { 0f, 0f, 0f, 0.01f, 0.1f, 0.29f, 0.74f, 1.31f, 1.86f, 2.32f, 2.7f, 2.93f, 3.17f };
    static readonly float[] RiseKn = { 0f, 2f, 2.5f, 3f, 3.5f, 4f, 4.5f, 5f, 5.5f, 6f, 6.5f, 7f, 8f, 9f };
    static readonly float[] RiseShare = { 0f, -0.00143f, -0.00161f, -0.00222f, -0.00254f, -0.00301f, -0.00366f, -0.00371f,
                                          -0.00286f, -0.00143f, 0.00038f, 0.00273f, 0.00561f, 0.00788f }; // negative = sinks

    // Drag area of the hull trimmed by the crew, as a share of level trim, at 160 kg displacement (Day & Nixon Figs 4, 8, 9).
    // The trim angles are the ones that give their waterline lengths on this hull model (test suite, Laser hull form).
    const float BowTrimDeg = 2.1f, SternTrimDeg = 1.1f;
    static readonly float[] BowKn = { 2f, 2.5f, 3f, 3.5f, 4f, 4.5f, 5f };
    static readonly float[] BowDrag = { 0.976f, 1.012f, 1.042f, 1.043f, 1.062f, 1.113f, 1.096f };
    // stern trim was tested from 4 knots; 1 at 2 knots is an assumption
    static readonly float[] SternKn = { 2f, 4f, 4.5f, 5f, 5.5f, 6f, 6.5f, 7f, 7.5f, 8f, 8.5f, 9f };
    static readonly float[] SternDrag = { 1f, 1.243f, 1.317f, 1.25f, 1.203f, 1.156f, 1.099f, 1.037f, 0.991f, 0.973f, 0.968f, 0.97f };

    /// <summary>Resistance at this speed (m/s) and crew trim (degrees, + bow up) over resistance at level trim: linear in
    /// the angle between level and the tested trims, held beyond them.</summary>
    public static float TrimDragAt(float speed, float trimDeg)
    {
        float kn = Mathf.Abs(speed) / Knot;
        return trimDeg >= 0f ? Mathf.Lerp(1f, Lookup(SternKn, SternDrag, kn), trimDeg / SternTrimDeg)
                             : Mathf.Lerp(1f, Lookup(BowKn, BowDrag, kn), -trimDeg / BowTrimDeg);
    }

    /// <summary>Static trim (degrees, + bow up) from the sailor sitting this far (m, + forward) from the starting spot.</summary>
    public float CrewTrimDegAt(float foreAft) => _sailorMass != null && _pitchStiffness > 0f
        ? -_sailorMass.TotalMass * Physics.gravity.magnitude * foreAft / _pitchStiffness * Mathf.Rad2Deg : 0f;

    // The calibrated steady force at a speed. Below the first tank speed (2 kn) the hull's squat grows with the square of the
    // speed (Bernoulli's pressure drop under the hull) instead of the straight line from zero (2026-12-07): a boat drifting at
    // 0.5 kn gets 10 N of it, not 40.
    static float Steady(float[] y, float kn)
        => kn >= TrimKn[1] ? Lookup(TrimKn, y, kn) : y[0] + (y[1] - y[0]) * (kn / TrimKn[1]) * (kn / TrimKn[1]);

    static float Lookup(float[] x, float[] y, float at)
    {
        if (at <= x[0]) return y[0];
        for (int i = 1; i < x.Length; i++)
            if (at <= x[i]) return Mathf.Lerp(y[i - 1], y[i], (at - x[i - 1]) / (x[i] - x[i - 1]));
        return y[y.Length - 1];
    }

    /// <summary>Dynamic bow-up trim (degrees) the tank measured at this speed (m/s).</summary>
    public static float TankTrimDeg(float speed) => Lookup(TrimKn, TrimDeg, speed / Knot);
    /// <summary>Dynamic rise (m) of the hull at this speed (m/s), for the given waterline length.</summary>
    public static float TankRise(float speed, float lwl) => Lookup(RiseKn, RiseShare, speed / Knot) * lwl;

    /// <summary>Friction and residuary resistance (N) of the upright hull at this speed (m/s) and displaced volume (m³).</summary>
    public void Resistance(float speed, float volume, float density, out float friction, out float residuary)
    {
        friction = residuary = 0f;
        float u = Mathf.Abs(speed);
        if (u < 1e-3f) return;
        float v = Mathf.Clamp(volume, 0.08f, 0.25f);
        int i = v < Volumes[1] ? 0 : 1;
        float t = (v - Volumes[i]) / (Volumes[i + 1] - Volumes[i]);
        float inside = Mathf.Clamp01(t), outside = v / Mathf.Clamp(v, Volumes[0], Volumes[2]); // beyond the tests: in proportion to volume
        float wetted = Mathf.Lerp(Wetted[i], Wetted[i + 1], inside) * Mathf.Pow(outside, 0.667f);

        float re = Mathf.Max(u * waterlineLength / Physical.WaterViscosity, 1e5f);
        float lg = Mathf.Log10(re) - 2f;
        friction = 0.5f * density * u * u * wetted * 0.075f / (lg * lg);

        float kn = u / Knot, r0, r1;
        if (kn < Kn[0])
        {
            float s = Mathf.Pow(kn / Kn[0], 4f);       // wave making dies away quickly at low speed
            r0 = Residuary[i][0] * s; r1 = Residuary[i + 1][0] * s;
        }
        else if (kn > Kn[Kn.Length - 1])
        {
            int n = Kn.Length - 1;                      // beyond the tests: carry on with the last slope
            float e = (kn - Kn[n]) / (Kn[n] - Kn[n - 1]);
            r0 = Residuary[i][n] + (Residuary[i][n] - Residuary[i][n - 1]) * e;
            r1 = Residuary[i + 1][n] + (Residuary[i + 1][n] - Residuary[i + 1][n - 1]) * e;
        }
        else { r0 = Lookup(Kn, Residuary[i], kn); r1 = Lookup(Kn, Residuary[i + 1], kn); }
        residuary = Mathf.Lerp(r0, r1, inside) * outside * density / TankDensity;
    }

    // ---------- set-up ----------

    void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _hull = GetComponent<HullBuoyancy>();
        _sailor = GetComponentInChildren<SailorPose>(true);
        _sailorMass = GetComponentInChildren<SailorMassModel>(true);
    }

    void Start()
    {
        _solver = GetComponent<AddedMass>();
        if (_solver == null) _solver = gameObject.AddComponent<AddedMass>();
        Measure();
    }

    /// <summary>Reads the hull's shape at its floating depth: stiffnesses, added masses and damping follow from it.</summary>
    public void Measure()
    {
        if (!_hull.AxesReady) return;
        Physics.SyncTransforms();
        float rho = _hull.WaterDensity, g = Physics.gravity.magnitude, mass = _rb.mass;
        float lowest = _hull.MeasureFlat(-10000f, false).lowestBottom;
        float waterY = lowest + _hull.FloatingDraft;
        var h = _hull.MeasureFlat(waterY, false);
        if (h.volume < 1e-3f || h.waterplaneArea < 0.1f) { Debug.LogError("HullHydrodynamics: couldn't measure the floating hull.", this); return; }
        _designVolume = h.volume; _waterplane = h.waterplaneArea;

        float gb = _rb.worldCenterOfMass.y - h.centreOfBuoyancy.y;
        _heaveStiffness = rho * g * h.waterplaneArea;
        _pitchStiffness = Mathf.Max(mass * g * (h.pitchInertia / h.volume - gb), 1000f);
        _rollStiffness = Mathf.Max(mass * g * (h.rollInertia / h.volume - gb), 200f);

        Vector3 fwd = _hull.HullForward, c = _hull.CentrelinePointWorld;
        Vector3 flotation = c + fwd * (h.lcfAlong - Vector3.Dot(c, fwd));
        flotation.y = waterY;
        _flotationL = transform.InverseTransformPoint(flotation);

        // strip theory: add up a two-dimensional result for each cross-section
        var st = _hull.Stations(waterY);
        float b2 = 0f, b2x2 = 0f, b4 = 0f, t2 = 0f, t2x2 = 0f, side = 0f;
        _waterlineBeam = 0f;
        for (int i = 0; i < st.Count; i++) _waterlineBeam = Mathf.Max(_waterlineBeam, st[i].beam);
        for (int i = 0; i < st.Count; i++)
        {
            float du = st.Count < 2 ? 0f : i == 0 ? st[1].u - st[0].u : i == st.Count - 1 ? st[i].u - st[i - 1].u : 0.5f * (st[i + 1].u - st[i - 1].u);
            float b = 0.5f * st[i].beam, d = st[i].depth, x = st[i].u - h.lcfAlong;
            b2 += b * b * du; b2x2 += b * b * x * x * du; b4 += b * b * b * b * du;
            t2 += d * d * du; t2x2 += d * d * x * x * du; side += d * du;
        }
        float half = 0.5f * rho * Mathf.PI;
        heaveAddedKg = verticalAddedMassFactor * half * b2;            // flat plate on the surface: ρπb²/2 per metre
        pitchAddedKgm2 = verticalAddedMassFactor * half * b2x2;
        rollAddedKgm2 = verticalAddedMassFactor * half * b4 / 8f;      // ρπb⁴/16 per metre
        swayAddedKg = half * t2;                                       // half-ellipse section moving sideways: ρπT²/2 per metre
        yawAddedKgm2 = half * t2x2;
        _hull.LateralArea = side;

        Quaternion q = _rb.rotation * _rb.inertiaTensorRotation;
        float Ipitch = InertiaAbout(q, Vector3.Cross(fwd, Vector3.up)), Iroll = InertiaAbout(q, fwd);
        heaveDamping = 2f * heaveDampingRatio * Mathf.Sqrt(_heaveStiffness * (mass + HeaveAddedMass));
        pitchDamping = 2f * pitchDampingRatio * Mathf.Sqrt(_pitchStiffness * (Ipitch + PitchAddedInertia));
        rollDamping = 2f * rollDampingRatio * Mathf.Sqrt(_rollStiffness * (Iroll + (addedMass ? rollAddedKgm2 : 0f)));
        CalibrateAttitude(mass, rho, g, waterY);
        CalibrateHeel(mass, rho);
        Ready = true;
        Debug.Log($"HullHydrodynamics: waterplane {_waterplane:F2} m², added mass heave {heaveAddedKg:F0} kg, sway {swayAddedKg:F0} kg, " +
                  $"pitch {pitchAddedKgm2:F0} kg·m², roll {rollAddedKgm2:F0} kg·m², yaw {yawAddedKgm2:F0} kg·m²; damping heave {heaveDamping:F0} N·s/m, " +
                  $"pitch {pitchDamping:F0}, roll {rollDamping:F0} N·m·s; side area {side:F2} m².", this);
    }

    // ---------- attitude at speed ----------

    float[] _steadyForce, _steadyMoment;   // hydrodynamic lift (N) and bow-up couple (N·m) at the speeds of TrimKn

    /// <summary>The tank measured the attitude the hull takes at each speed, not the forces behind it. They are worked out here
    /// from the real hull shape: put the hull at the measured trim and rise, see what its buoyancy does there, and take the
    /// hydrodynamic lift and moment to be whatever is missing for balance. (Hydrostatic stiffness times angle would not do:
    /// at a few degrees the ends of a 4 m hull move as far as its whole draft.)</summary>
    void CalibrateAttitude(float mass, float rho, float g, float startWaterY)
    {
        Vector3 p0 = transform.position; Quaternion r0 = transform.rotation;
        Vector3 com = _rb.worldCenterOfMass, comL = transform.InverseTransformPoint(com);
        Vector3 fwd = Vector3.ProjectOnPlane(_hull.HullForward, Vector3.up).normalized, axis = Vector3.Cross(fwd, Vector3.up);
        float pitch0 = Mathf.Asin(Mathf.Clamp(_hull.HullForward.y, -1f, 1f));

        void Pose(float pitch)
        {
            Quaternion q = Quaternion.AngleAxis((pitch - pitch0) * Mathf.Rad2Deg, axis);
            transform.SetPositionAndRotation(com + q * (p0 - com), q * r0);
        }
        float FloatingWaterY(float volume)
        {
            float lo = _hull.MeasureFlat(-10000f, false).lowestBottom, hi = lo + 1f;
            for (int i = 0; i < 30; i++)
            {
                float mid = 0.5f * (lo + hi);
                if (_hull.MeasureFlat(mid, false).volume < volume) lo = mid; else hi = mid;
            }
            return 0.5f * (lo + hi);
        }
        float Lever(HullBuoyancy.Hydro hy) => Vector3.Dot(hy.centreOfBuoyancy - transform.TransformPoint(comL), fwd);

        // the floating attitude: trim until the upthrust is under the weight
        float eq = pitch0, waterY = startWaterY;
        for (int i = 0; i < 6; i++)
        {
            Pose(eq);
            waterY = FloatingWaterY(mass / rho);
            eq += Lever(_hull.MeasureFlat(waterY, false)) * mass * g / _pitchStiffness;
        }
        _restPitch = eq;
        Pose(eq);
        waterY = FloatingWaterY(mass / rho);
        float comHeight = com.y - waterY;

        _steadyForce = new float[TrimKn.Length]; _steadyMoment = new float[TrimKn.Length];
        var log = new System.Text.StringBuilder($"HullHydrodynamics attitude calibration: floats {eq * Mathf.Rad2Deg:F2}° bow up\n   kn  trim°  rise cm  volume L  lift N  couple N·m\n");
        for (int i = 0; i < TrimKn.Length; i++)
        {
            float speed = TrimKn[i] * Knot, rise = TankRise(speed, waterlineLength);
            Pose(eq + TrimDeg[i] * Mathf.Deg2Rad);
            var hy = _hull.MeasureFlat(com.y - comHeight - rise, false);
            float upthrust = rho * g * hy.volume;
            Vector3 f = transform.TransformPoint(_flotationL), g_ = transform.TransformPoint(comL), tilted = _hull.HullUp;
            float arm = Vector3.Dot(f + tilted * Vector3.Dot(g_ - f, tilted) - g_, fwd);     // where FixedUpdate applies the lift
            _steadyForce[i] = mass * g - upthrust;
            _steadyMoment[i] = -upthrust * Lever(hy) - _steadyForce[i] * arm;
            log.Append($"   {TrimKn[i],3:F1}  {TrimDeg[i],5:F2}  {rise * 100f,6:F2}  {hy.volume * 1000f,8:F1}  {_steadyForce[i],6:F0}  {_steadyMoment[i],8:F0}\n");
        }
        log.Append("   pitch sweep at the boat's displacement: trim° (from floating), restoring moment N·m, linear estimate N·m, volume L\n");
        for (int d = -6; d <= 8; d++)
        {
            Pose(eq + d * Mathf.Deg2Rad);
            var hy = _hull.MeasureFlat(FloatingWaterY(mass / rho), false);
            log.Append($"   {d,3}  {-mass * g * Lever(hy),8:F0}  {_pitchStiffness * d * Mathf.Deg2Rad,8:F0}  {hy.volume * 1000f,7:F1}\n");
        }
        transform.SetPositionAndRotation(p0, r0);
        Physics.SyncTransforms();
        Debug.Log(log.ToString(), this);
    }

    // ---------- heel ----------

    const float HeelStep = 5f, HeelMax = 45f;
    float[] _heelDeg, _heelWet;     // wetted area over upright, at the floating displacement and trim

    // Heel the hull mesh to each angle, either way, sink it until it displaces the boat's mass and read the wetted area.
    void CalibrateHeel(float mass, float rho)
    {
        Vector3 p0 = transform.position; Quaternion r0 = transform.rotation;
        Vector3 com = _rb.worldCenterOfMass;
        Vector3 fwd = Vector3.ProjectOnPlane(_hull.HullForward, Vector3.up).normalized;
        float heel0 = _hull.HeelDeg;
        float AreaAt(float heel)
        {
            transform.SetPositionAndRotation(p0, r0);
            // HeelDeg is the angle about the hull's forward axis
            transform.RotateAround(com, fwd, heel - heel0);
            float lo = _hull.MeasureFlat(-10000f, false).lowestBottom, hi = lo + 1f;
            for (int i = 0; i < 30; i++)
            {
                float mid = 0.5f * (lo + hi);
                if (_hull.MeasureFlat(mid, false).volume < mass / rho) lo = mid; else hi = mid;
            }
            return _hull.MeasureFlat(0.5f * (lo + hi), false).wettedArea;
        }
        int n = Mathf.RoundToInt(HeelMax / HeelStep) + 1;
        _heelDeg = new float[n]; _heelWet = new float[n];
        float upright = AreaAt(0f);
        var log = new System.Text.StringBuilder($"HullHydrodynamics heel calibration: wetted area upright {upright:F3} m²; against upright at heel");
        for (int i = 0; i < n; i++)
        {
            _heelDeg[i] = i * HeelStep;
            _heelWet[i] = upright > 0.5f ? (i == 0 ? 1f : 0.5f * (AreaAt(_heelDeg[i]) + AreaAt(-_heelDeg[i])) / upright) : 1f;
            log.Append($"  {_heelDeg[i]:F0}° {_heelWet[i] * 100f:F1} %");
        }
        transform.SetPositionAndRotation(p0, r0);
        Physics.SyncTransforms();
        Debug.Log(upright > 0.5f ? log.ToString() : "HullHydrodynamics: no wetted area in this buoyancy mode; heel leaves the friction as it is.", this);
    }

    /// <summary>Wetted area at this heel (degrees, either way) as a share of upright; 1 beyond what was measured.</summary>
    public float WettedRatioAt(float heelDeg) => _heelDeg == null ? 1f : Lookup(_heelDeg, _heelWet, Mathf.Abs(heelDeg));

    /// <summary>The hull's turning moment at leeway after Day (2017) eq. 13-14, per (½ π ρ U v), in m³:
    /// the integral of local draught² times a section coefficient along the hull.</summary>
    public static float DayYawVolume(float mass, float heelDeg)
    {
        float phi = Mathf.Min(Mathf.Abs(heelDeg), 35f);     // his fit covers moderate heel
        float upright = Mathf.Max(0f, 0.0002164f * mass - 0.014572f);
        return upright * (1f + 0.00966f * phi + 0.00134f * phi * phi);
    }

    float InertiaAbout(Quaternion principal, Vector3 axis)
    {
        Vector3 a = Quaternion.Inverse(principal) * axis.normalized, I = _rb.inertiaTensor;
        return I.x * a.x * a.x + I.y * a.y * a.y + I.z * a.z * a.z;
    }

    // ---------- forces ----------

    void FixedUpdate()
    {
        if (!Ready || !_hull.useHydrodynamics || _rb.isKinematic || !_hull.enabled) return;
        float rho = _hull.WaterDensity;
        var water = _hull.Water;
        // full effect while a good part of the hull is in the water (also when planing lifts it), none in the air
        float wet = Mathf.Clamp01(_hull.SubmergedVolume / (0.35f * _designVolume));
        if (wet <= 0f) { speedThroughWater = frictionN = residuaryN = planingLiftN = 0f; return; }

        if (_faces == null) _faces = GetComponent<HullFaceForces>();
        bool tank = !General;   // the general hull model replaces resistance, planing, the hull as a wing and turning resistance

        Vector3 up = Vector3.up;
        Vector3 fwd = Vector3.ProjectOnPlane(_hull.HullForward, up);
        if (fwd.sqrMagnitude < 1e-4f) return;           // standing on its end
        fwd.Normalize();
        Vector3 side = Vector3.Cross(up, fwd);
        Vector3 pitchAxis = Vector3.Cross(fwd, up);     // turning about this lifts the bow
        Vector3 rollAxis = Vector3.Cross(side, up);     // turning about this lifts the 'side' side
        Vector3 flotation = transform.TransformPoint(_flotationL);
        Vector3 omega = _rb.angularVelocity;

        float slopeF = water.slopeX * fwd.x + water.slopeZ * fwd.z, slopeS = water.slopeX * side.x + water.slopeZ * side.z;
        float slopeFRate = water.slopeXRate * fwd.x + water.slopeZRate * fwd.z, slopeSRate = water.slopeXRate * side.x + water.slopeZRate * side.z;
        float slopeFAcc = water.slopeXAccel * fwd.x + water.slopeZAccel * fwd.z, slopeSAcc = water.slopeXAccel * side.x + water.slopeZAccel * side.z;

        // Vertical forces act on the hull's centre plane. The point used is the centre of flotation moved along the hull's own
        // 'up' to the height of the centre of mass: upright this changes nothing, and with the boat on its side the forces
        // don't get a false sideways lever from the point's depth.
        Vector3 hullUp = _hull.HullUp, hullFwd = _hull.HullForward, hullSide = Vector3.Cross(hullUp, hullFwd).normalized;
        Vector3 lift = flotation + hullUp * Vector3.Dot(_rb.worldCenterOfMass - flotation, hullUp);

        // Heaving is motion towards and away from the water surface, so on a wave face the heave forces lean with the face,
        // as the upthrust does: one vertical newton comes with 'slope' newtons down the face. The heave added mass below acts
        // along the same normal. (Both must share a direction: a heavy-to-heave boat whose added mass is tilted differently
        // from the force on it gets pushed forward or back by forces that have no such part.)
        Vector3 leaned = new Vector3(-water.slopeX, 1f, -water.slopeZ);
        Vector3 surfaceNormal = leaned.normalized;

        // ---- radiation damping against the moving surface, and the water's acceleration pushing on the added mass
        float heaveSpeed = _rb.GetPointVelocity(lift).y;
        float fz = heaveDamping * (water.rise - heaveSpeed) + HeaveAddedMass * water.riseAccel;
        _rb.AddForceAtPosition(leaned * (fz * wet), lift);
        float mp = pitchDamping * (slopeFRate - Vector3.Dot(omega, pitchAxis)) + PitchAddedInertia * slopeFAcc;
        float mr = rollDamping * (slopeSRate - Vector3.Dot(omega, rollAxis)) + (addedMass ? rollAddedKgm2 : 0f) * slopeSAcc;
        _rb.AddTorque((pitchAxis * mp + rollAxis * mr) * wet);

        // ---- speed through the water
        Vector3 atWaterline = _rb.worldCenterOfMass; atWaterline.y = flotation.y;
        Vector3 through = _rb.GetPointVelocity(atWaterline) - water.velocity;
        float u = Vector3.Dot(through, fwd), v = Vector3.Dot(through, side);
        speedThroughWater = u;
        froudeNumber = Mathf.Abs(u) / Mathf.Sqrt(Physics.gravity.magnitude * waterlineLength);

        // ---- resistance, along the hull at the waterline
        frictionN = residuaryN = resistanceYawNm = 0f;
        // The sailor's starting spot counts as the tank's level trim; only moving away from it changes the drag.
        // The sail's own bow-down push is not included here.
        crewTrimDeg = _sailor != null ? CrewTrimDegAt(_sailor.ForeAftShown) : 0f;
        trimDrag = trimResistance ? TrimDragAt(u, crewTrimDeg) : 1f;
        if (resistance && tank)
        {
            Resistance(u, _rb.mass / rho, rho, out float rf, out float rr);
            heelWettedRatio = heelResistance ? WettedRatioAt(_hull.HeelDeg) : 1f;
            frictionN = rf * resistanceScale * trimDrag * heelWettedRatio * wet; residuaryN = rr * resistanceScale * trimDrag * wet;
            // The water drags on the hull, so the force acts across the hull at the centre of the displaced water. Its height
            // stays at the waterline (the bow-down moment of the drag is unchanged), and along the hull it does not matter.
            Vector3 dragPoint = dragAtHull ? atWaterline + side * Vector3.Dot(_hull.CentreOfBuoyancy - atWaterline, side) : atWaterline;
            Vector3 dragForce = fwd * (-Mathf.Sign(u) * (frictionN + residuaryN));
            _rb.AddForceAtPosition(dragForce, dragPoint);
            resistanceYawNm = Vector3.Cross(dragPoint - _rb.worldCenterOfMass, dragForce).y;
        }

        // ---- planing
        planingLiftN = 0f;
        if (planing && tank && u > 0.1f)
        {
            // steady: the force and moment that hold the hull at the rise and trim the tank measured (CalibrateAttitude)
            float steady = Steady(_steadyForce, u / Knot) * steadyLiftScale * wet;
            float moment = Steady(_steadyMoment, u / Knot) * steadyLiftScale * wet;
            // trim away from the measured one, relative to the water surface (rad, + bow up)
            float trim = Mathf.Asin(Mathf.Clamp(_hull.HullForward.y, -1f, 1f)) - _restPitch;
            float excess = trim - Mathf.Atan(slopeF) - TankTrimDeg(u) * Mathf.Deg2Rad;
            // bow higher than that: the water meets the hull further aft and the couple fades; lower: further forward
            moment *= Mathf.Clamp(1f - excess / (centreShiftDeg * Mathf.Deg2Rad), 0f, 2f);
            _rb.AddForceAtPosition(leaned * steady, lift);
            _rb.AddTorque(pitchAxis * moment);

            // changing: a planing surface meets the water at an angle made of its trim and its sinking speed
            float share = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(planingOnset.x, planingOnset.y, u));
            float change = 0f;
            if (share > 0f && dynamicLiftScale > 0f)
            {
                Vector3 cp = lift + fwd * planingCentreAhead;
                float surfaceRise = water.rise + slopeFRate * planingCentreAhead;
                float angle = excess - (_rb.GetPointVelocity(cp).y - surfaceRise) / u;
                angle = Mathf.Clamp(angle, -0.087f, 0.087f);
                // Savitsky's flat plate, speed part: C_L = 0.012 √λ τ^1.1 (τ in degrees); its slope near τ = 3°
                float slope = 0.012f * Mathf.Sqrt(planingLengthRatio) * 1.1f * Mathf.Pow(3f, 0.1f) * Mathf.Rad2Deg;
                float perRadian = 0.5f * rho * u * u * planingBeam * planingBeam * slope * share * dynamicLiftScale * wet;
                change = perRadian * angle;
                _rb.AddForceAtPosition(leaned * change, cp);
                // that lift is spread over the wetted length, so rotating also meets it: damping in pitch
                float length = planingBeam * planingLengthRatio;
                _rb.AddTorque(pitchAxis * (perRadian / u * length * length / 12f * (slopeFRate - Vector3.Dot(omega, pitchAxis))));
            }
            planingLiftN = steady + change;
        }

        // ---- the bare hull as a very short wing
        hullYawNm = 0f;
        if (hullLiftScale > 0f && tank)
        {
            float t = _hull.FloatingDraft;
            float y = -0.5f * Mathf.PI * rho * t * t * Mathf.Abs(u) * v * hullLiftScale * wet;
            Vector3 lever = fwd * (0.35f * waterlineLength * Mathf.Sign(u));
            _rb.AddForceAtPosition(side * y, atWaterline + lever);
            Vector3 moment = Vector3.Cross(lever, side * y);
            if (dayYawMoment)
            {
                // top the side force's own moment up to Day's: a pure couple, the same way round
                float own = t * t * 0.35f * waterlineLength;
                float more = own > 1e-6f ? Mathf.Max(0f, DayYawVolume(_rb.mass, _hull.HeelDeg) / own - 1f) : 0f;
                _rb.AddTorque(moment * more);
                moment *= 1f + more;
            }
            hullYawNm = Vector3.Dot(moment, up);
        }

        // ---- the hull resisting a turn (Clarke et al. 1983): N_r' = -π (T/L)² (1/4 + 0.039 B/T - 0.56 B/L), N_r = N_r' ½ρ L⁴ U
        hullYawDampingNm = hullYawDampingCoeff = 0f;
        if (hullYawDamping && tank && hullYawDampingScale > 0f && _waterlineBeam > 0.05f)
        {
            float T = Mathf.Max(_hull.FloatingDraft, 0.02f), L = waterlineLength, B = _waterlineBeam;
            float nr = Mathf.PI * (T / L) * (T / L) * Mathf.Max(0f, 0.25f + 0.039f * B / T - 0.56f * B / L);
            hullYawDampingCoeff = nr * 0.5f * rho * L * L * L * L * Mathf.Abs(u) * hullYawDampingScale * wet;
            hullYawDampingNm = -hullYawDampingCoeff * Vector3.Dot(omega, up);
            _rb.AddTorque(up * hullYawDampingNm);
        }

        // ---- added mass
        if (addedMass)
        {
            _solver.AddAlong(flotation, hullFwd, surgeAddedMassFraction * _rb.mass * wet);
            _solver.AddAlong(flotation, hullSide, swayAddedKg * wet);
            // heave: normal to the water surface while the boat is more or less upright; knocked far over, the broad bottom
            // drags water with it perpendicular to the deck instead
            float over = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(heaveAxisTiltDeg.x, heaveAxisTiltDeg.y, Vector3.Angle(hullUp, surfaceNormal)));
            _solver.AddAlong(lift, surfaceNormal, heaveAddedKg * wet * (1f - over), false);
            _solver.AddAlong(lift, hullUp, heaveAddedKg * wet * over);
            _solver.AddAbout(hullSide, pitchAddedKgm2 * wet);
            _solver.AddAbout(hullFwd, rollAddedKgm2 * wet);
            _solver.AddAbout(hullUp, yawAddedKgm2 * wet);
        }
    }
}
