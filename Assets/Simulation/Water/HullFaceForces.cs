using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>
/// The general hull model: the forces from moving through the water, worked out from the hull mesh alone, so that any hull
/// can be sailed without towing-tank data (switch: SimulationSettings > Hull Model = General; HullBuoyancy adds this).
/// The Laser's tank data (Day and Nixon 2014) are then a test of it, not an input. Buoyancy, added mass and the wave
/// radiation damping stay as they are (HullBuoyancy, HullHydrodynamics). Every term below has its own switch.
///
///   Friction       every wet face is dragged along by the water sliding over it: ½ ρ C_f A |v_t| v_t, with C_f from the
///                  ITTC 1957 line at the hull's Reynolds number (theory) and the face's own sliding velocity v_t.
///   Cross-flow     water crossing the hull's long axis pushes on the faces it meets and sucks on the faces it leaves:
///                  ½ ρ C (v_c·n)² A, push C = 1 (stagnation pressure), suction C = 0.5 (chosen). Only the flow across the
///                  hull counts here (the cross-flow principle of slender bodies): flow along it is the friction's and the
///                  wave-making's. This is the hull's resistance to sliding sideways, turning, rolling, heaving and pitching
///                  at low speed and large angles, and it is where a heeled, lopsided hull gets its own turning moment.
///   Wave-making    Michell's thin-ship integral over the hull shape (ThinShipHull), along the hull at the centre of
///                  the wet faces. Upright hull at its resting waterline; heel, trim and sinkage do not change it.
///   Sinkage, trim  the same thin-ship flow's pressure on the wet hull (ThinShipHull): the suction that sinks a hull at
///                  displacement speed and its own wave system, which puts the stern in a trough at speed. A vertical force
///                  and a bow-up moment, tabled against speed at start, scaled by the wet area against rest.
///   Slender-body   water near the hull moves with it (added mass). A slice of water passing from bow to stern meets a
///   lift           hull section whose added mass and motion change, and the change of its momentum pushes on the hull:
///                  f(x) = U d/dx (m(x) w(x)), m = ρπb²/8 up-down (b = wetted beam), ρπd²/2 sideways (d = draught), w the
///                  section's velocity across the flow (theory: slender-body / momentum theory). Where the flow leaves at
///                  a transom the momentum goes with it: that is planing lift (bow-up trim) and the hull's side force at
///                  leeway. Along the hull it also gives the Munk moment, and damping of pitch and yaw at speed.
///
/// What it does not have yet: the vertical force and pitch moment of the hull's own wave system (sinkage, and the bow-up
/// trim the tank shows at speed), a working planing lift (the vertical slender-body term is off, see its tooltip), spray,
/// and wave-making when heeled or sliding. Slamming (a face hitting the water fast) is only what the cross-flow push gives.
/// </summary>
[DefaultExecutionOrder(-28)] // after HullBuoyancy (-50) and HullHydrodynamics (-30), before AddedMass (10000)
[RequireComponent(typeof(Rigidbody), typeof(HullBuoyancy))]
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Hull Face Forces")]
public class HullFaceForces : MonoBehaviour
{
    [Header("Friction (ITTC 1957 line, per face; theory)")]
    public bool friction = true;
    [Tooltip("Form factor k: friction × (1 + k), the pressure drag a hull's thickness adds. 0 = none (chosen; ships 0.1 to 0.4).")]
    [Range(0f, 0.6f)] public float formFactor = 0f;

    [Header("Cross-flow push and suction (per face)")]
    public bool crossFlow = true;
    [Tooltip("Pressure on a face moving into the water, per ½ρv² of the flow across the hull (1 = stagnation pressure; theory).")]
    [Range(0f, 2f)] public float pushCoefficient = 1f;
    [Tooltip("Suction on a face moving away from the water, per ½ρv² (chosen: the base pressure behind bluff sections is " +
             "about -0.5 to -1.1 of it).")]
    [Range(0f, 2f)] public float suctionCoefficient = 0.5f;

    [Header("Wave-making (Michell's integral over the hull; theory)")]
    public bool waveMaking = true;
    [Range(0f, 2f)] public float waveMakingScale = 1f;
    [Tooltip("Sinkage and trim from the same thin-ship flow: the suction under the hull at displacement speed and the hull's " +
             "own wave system (stern in its trough at speed), as a vertical force and a pitch moment (theory; since 2026-12-08).")]
    public bool waveTrim = true;
    [Tooltip("Heel does not tip the sinkage force and trim moment; trim still does. A pressure that varies along the hull " +
             "pushes each cross-section along the water surface's normal (its wet girth projects onto its waterline beam), " +
             "whatever the heel; trimming the hull changes its section areas, which adds lift × tan(trim) along the hull, so " +
             "there the hull's own up is right (theory; since 2026-12-09). Off: both tilt with the hull, and heeled the bow-up " +
             "moment gets a part about the vertical, M sin(heel), that turns the bow away from the wind (-230 N·m at 12° of " +
             "heel and 5.5 kn; before 2026-12-09).")]
    public bool waveTrimLevel = true;
    [Tooltip("Work the thin-ship flow out for the hull at several trims (-1 to 4.5° bow up) and read it at the boat's own " +
             "trim. Off (2026-12-08): tried with the transom closed and with Dry Transom, 69 to 70 % against 85 %: at 4 to " +
             "5 kn the bow-up moment grows with trim, the hull trims itself up and the trimmed hull's wave-making is far too " +
             "high. Off: the hull as it floats level.")]
    public bool trimFeedback = false;
    [Tooltip("The transom: at speed the flow leaves its bottom edge and the stern runs dry, leaving a hollow behind it that " +
             "the waves see as part of the hull; slowly, the water fills in behind a wet transom (theory; the speed at which " +
             "it runs dry, a depth Froude number of 2.5 to 4.5, chosen; 2026-12-08). Off: the hull simply ends there. Off by " +
             "default: on its own it changes the level Laser hull little (84.5 against 84.8 %) and, with Trim Feedback, did " +
             "not stop the trimmed tables running away (69.6 %).")]
    public bool dryTransom = false;

    [Header("Offline table in place of Michell (CFD, corrected to tank data)")]
    [Tooltip("Optional CSV of the hull's water forces against speed (columns: speed in m/s, pressure drag along the hull in N, " +
             "then optionally dynamic lift in N (+ up) and bow-up pitch moment in N·m about the waterline at the hull's origin; " +
             "lines starting with # or a letter are skipped), from tools/openfoam and docs/openfoam-method.md. The drag replaces " +
             "the Michell wave-making table, so it holds what Michell stands for: wave making and viscous pressure together; " +
             "friction stays per face. Lift and moment replace the thin-ship vertical force and trim moment. Below the first " +
             "speed they fall with the square of the speed; above the last, the drag scales the Michell table to meet it and " +
             "lift and moment are held. Empty: Michell and thin-ship, as before (2026-12-12). Set by Hull Buoyancy, which Boat " +
             "Identity feeds from the Boat Settings asset.")]
    public TextAsset forceTable;

    [Header("Hull side force from CFD (a boat's own table sets these)")]
    [Tooltip("Scales the slender-body side force and its Munk couple (Side Lift below). 1 = the theory as it was. OpenFOAM drift runs of the " +
             "bare Delft hull gave 0.54 of the theory's couple (docs/results-log.md, 2026-12-12). A Force Table can set it with a line " +
             "'# hull_side_lift_scale=0.54'.")]
    [Min(0f)] public float sideLiftScale = 1f;
    [Tooltip("Net side force of the hull sliding sideways, as a lift coefficient: F = C ½ρ U v A against the sideways velocity v, A = wet length x " +
             "draught. The slender-body theory leaves almost none; the CFD drift runs gave about 0.14 for the Delft hull. 0 = off. A Force " +
             "Table can set it with '# hull_side_force_coeff=0.14'. Acts at the centre of the wet faces, so it also gives the hull's drag " +
             "from sliding (the force is square to the hull, the drag is its part along the flow).")]
    [Min(0f)] public float sideForceCoeff;

    [Tooltip("A heeled hull turns its bow towards the high side with no slant at all, and pushes to the high side (CFD, bare Delft hull: " +
             "789 N·m and 295 N at 20°, 1365 N·m and 196 N at 30°, Froude 0.3). Heel angle -> yaw moment (N·m, + = bow to the high side) and " +
             "side force (N, + = to the high side) at the reference speed, scaled with the speed squared. A Force Table sets them with " +
             "'# hull_heel_yaw_moment_nm=0:0,20:789,30:1365', '# hull_heel_side_force_n=0:0,20:295,30:196' and '# hull_heel_ref_speed_ms=2.973'.")]
    public float[] heelAnglesDeg = new float[0];
    public float[] heelYawMomentNm = new float[0];
    public float[] heelSideForceN = new float[0];
    [Min(0.1f)] public float heelRefSpeed = 3f;

    // ---- heel and leeway from the table's "attitude" rows (tools/openfoam/make_ilca_table.py)
    // value = (pressure drag added N, side force N to port, yaw moment N·m bow to port); heel + = starboard down,
    // leeway + = sliding to starboard. Port and starboard mirror each other (the hull is symmetric).
    struct Attitude { public float speed, heel, leeway; public Vector3 value; }
    readonly List<Attitude> _attitude = new List<Attitude>();
    float[] _atSpeeds;
    Vector3 _momentPointL;
    float _refFromBow, _sideFactor = 1f, _yawFactor = 1f;

    [Header("Slender-body lift (theory)")]
    [Tooltip("Up and down: planing lift, and pitch and heave damping at speed. Off (2026-12-08): with the free surface " +
             "taken as a rigid wall this term's pitch moment is destabilising, and at 15 to 18 kn the boat dived 4 to 5° bow " +
             "down and slowed to 6 kn (docs/hydrodynamics.md, section 7). Planing needs a free-surface version.")]
    public bool verticalLift = false;
    [Tooltip("Sideways: the hull's side force at leeway, the Munk moment, and yaw damping at speed.")]
    public bool sideLift = true;
    [Range(6, 60)] public int strips = 24;

    [Header("Read-only")]
    [SerializeField] int wetFaces;
    [SerializeField] float wettedArea, wetLength, speedAlong, frictionCoeff;
    [SerializeField] float frictionN, waveN, crossFlowN, verticalLiftN, sideLiftN, sideLiftYawNm, resistanceYawNm;
    [Tooltip("Trim of the hull's long axis against the water, bow up (degrees), at which the tables are read this step.")]
    [SerializeField] float trimDeg;
    [Tooltip("Thin-ship vertical force (N, + up) and bow-up moment (N·m) this step.")]
    [SerializeField] float waveLiftN, waveTrimNm;
    [Tooltip("From the table's heel and leeway rows this step: share of them in use (0 = the theory alone), side force to " +
             "port (N), added drag (N) and yaw moment bow to port (N·m).")]
    [SerializeField] float tableShare, tableSideN, tableDragN, tableYawNm;

    /// <summary>Resistance along the hull (N): friction + wave-making + cross-flow, positive against the motion.</summary>
    public float ResistanceN => frictionN + waveN + crossFlowN;
    public float FrictionN => frictionN;
    public float WaveMakingN => waveN;
    /// <summary>Turning moment of the resistance about the centre of mass (N·m, about world up).</summary>
    public float ResistanceYawMoment => resistanceYawNm;
    /// <summary>Slender-body lift along the hull's up axis (N): planing lift.</summary>
    public float VerticalLiftN => verticalLiftN + waveLiftN;
    /// <summary>Turning moment of the slender-body side force (N·m, about world up): the hull at leeway.</summary>
    public float SideLiftYawMoment => sideLiftYawNm;
    public bool Ready { get; private set; }
    /// <summary>The hull's net side force from Side Force Coefficient this step (N, along the hull's side axis).</summary>
    public float SideForceN { get; private set; }
    /// <summary>The hull's own yaw moment from heel this step (N·m about up, + = bow towards the high side).</summary>
    public float HeelYawNm { get; private set; }

    Rigidbody _rb;
    HullBuoyancy _hull;
    readonly List<HullBuoyancy.WetFace> _faces = new List<HullBuoyancy.WetFace>(4096);
    float[] _speeds;
    float[][] _wave, _lift, _pitch;     // [trim][speed]
    int _trimIndex0;
    /// <summary>Trims of the hull's long axis against the water (degrees, bow up) at which the thin-ship tables are worked
    /// out. At rest the Laser hull floats about 0.7° bow up.</summary>
    static readonly float[] TrimsDeg = { -1f, 0f, 1f, 2f, 3f, 4.5f };
    float _waterline, _restWetted;
    bool _dragFromTable;
    float[] _sMin, _sMax, _dMax, _aSum;
    Vector3[] _cSum;

    bool _noSideCoeff;      // diagnostic (-hullopt nosidecoeff): the table's hull net side force coefficient set to 0 after the table is read
    bool _noHeelSide;       // diagnostic (-hullopt noheelside, 2026-12-22): the table's side force of the heeled hull left out, its yaw moment kept
    // diagnostics for the strong-wind runaway (2026-12-18, -hullopt): above the force table's last speed the drag held at its
    // last value (draghold) or grown with the speed squared (dragsq) instead of following Michell's curve; the thin-ship
    // vertical force (nowavelift) or bow-up moment (nowavepitch) left out, the other kept
    // Default since 2026-12-19: speed squared (2). The tank table ends at 9 kn; Michell's curve above it is nearly flat and let the boat
    // run away at 18 to 20 kn (docs/open-questions.md item 3). -hullopt dragmichell restores the old behaviour.
    int _dragAbove = 2;     // 0 Michell's shape, 1 held, 2 speed squared
    bool _noWaveLift, _noWavePitch;
    void Awake() { _rb = GetComponent<Rigidbody>(); _hull = GetComponent<HullBuoyancy>(); }

    void Start()
    {
        if (_hull.LocalVertices == null) { enabled = false; return; }
        // Player argument for comparing switches in headless runs: -hullopt trimfeedback,drytransom,notrim,nosidecoeff,noheelside,
        // nosidelift,draghold,dragsq,nowavelift,nowavepitch (diagnostic)
        var cl = ProjectPaths.CommandLine();
        for (int i = 0; i + 1 < cl.Length; i++)
            if (cl[i] == "-hullopt")
            {
                string o = "," + cl[i + 1].ToLowerInvariant() + ",";
                if (o.Contains(",trimfeedback,")) trimFeedback = true;
                if (o.Contains(",drytransom,")) dryTransom = true;
                if (o.Contains(",notrim,")) waveTrim = false;
                if (o.Contains(",nosidecoeff,")) _noSideCoeff = true;
                if (o.Contains(",noheelside,")) _noHeelSide = true;
                if (o.Contains(",nosidelift,")) sideLift = false;
                if (o.Contains(",draghold,")) _dragAbove = 1;
                if (o.Contains(",dragsq,")) _dragAbove = 2;
                if (o.Contains(",dragmichell,")) _dragAbove = 0;
                if (o.Contains(",nowavelift,")) _noWaveLift = true;
                if (o.Contains(",nowavepitch,")) _noWavePitch = true;
            }
        // the resting waterline: the hull's lowest point plus the floating draught, upright
        Vector3 up = _hull.LocalUp;
        float bottom = float.MaxValue;
        foreach (var v in _hull.LocalVertices) bottom = Mathf.Min(bottom, Vector3.Dot(v, up));
        float waterline = bottom + _hull.FloatingDraft;
        _waterline = waterline;
        _speeds = new float[49];
        for (int i = 0; i < _speeds.Length; i++) _speeds[i] = 0.25f * i;
        var t0 = System.Diagnostics.Stopwatch.StartNew();
        float g = Physics.gravity.magnitude;
        Vector3[] verts = _hull.LocalVertices; int[] tris = _hull.Triangles;
        Vector3 fwd = _hull.LocalForward, side = _hull.LocalSide;
        float volume = ThinShipHull.VolumeBelow(verts, tris, up, waterline);
        // The flow is worked out for the hull at several trims against the water (turned about the resting waterline at
        // the hull's origin, then sunk or lifted to the same displacement), so that a bow-up hull meets the water with its
        // stern deeper. At run time the tables are read at the boat's own trim (Trim Feedback).
        int nTrim = trimFeedback ? TrimsDeg.Length : 1;
        _wave = new float[nTrim][]; _lift = new float[nTrim][]; _pitch = new float[nTrim][];
        var along = new float[nTrim][]; var rigidLift = new float[nTrim][]; var rigidPitch = new float[nTrim][];
        var summary = new string[nTrim]; var wet = new float[nTrim];
        System.Threading.Tasks.Parallel.For(0, nTrim, k =>
        {
            float deg = trimFeedback ? TrimsDeg[k] : 0f;
            var v = deg == 0f ? verts : ThinShipHull.Trimmed(verts, fwd, side, up, waterline, deg);
            float wl = deg == 0f ? waterline : ThinShipHull.WaterlineFor(v, tris, up, volume);
            var thin = new ThinShipHull(v, tris, fwd, side, up, wl, closeEnds: trimFeedback && !dryTransom) { DryTransom = dryTransom };
            _wave[k] = thin.Michell(_speeds, Physical.WaterDensity, g);
            // moments about the hull's origin at its resting waterline, which sits at (0, waterline − wl) in this cut
            thin.Pressure(_speeds, Physical.WaterDensity, g, out _lift[k], out _pitch[k], out along[k], out rigidLift[k], out rigidPitch[k],
                          0f, waterline - wl);
            summary[k] = thin.Summary + $", transom {thin.TransomDepth * 100f:F1} cm deep"; wet[k] = thin.WetArea;
        });
        if (forceTable != null) ApplyForceTable();
        _trimIndex0 = trimFeedback ? System.Array.IndexOf(TrimsDeg, 0f) : 0;
        int k0 = _trimIndex0;
        var log = new StringBuilder($"HullFaceForces (general hull model): thin-ship flow from the hull mesh, {summary[k0]}; " +
                                    $"{nTrim} trim(s), {t0.ElapsedMilliseconds} ms.\n");
        var tank = GetComponent<HullHydrodynamics>();
        log.Append("   at rest trim:   kn   Michell N   pressure drag N (check)   lift N   bow-up moment N·m   (rigid wall: lift, moment)" +
                   (tank != null ? "   tank residuary N, trim °" : ""));
        foreach (float kn in new[] { 2f, 3f, 4f, 5f, 6f, 7f, 8f, 9f, 12f })
        {
            float u = kn * Physical.Knot;
            log.Append($"\n   {kn,3:F0}   {Table(_wave[k0], u),8:F1}   {-Table(along[k0], u),8:F1}   {Table(_lift[k0], u),8:F1}   {Table(_pitch[k0], u),8:F1}   " +
                       $"({Table(rigidLift[k0], u):F1}, {Table(rigidPitch[k0], u):F1})");
            if (tank != null)
            {
                tank.Resistance(u, _rb.mass / Physical.WaterDensity, Physical.WaterDensity, out _, out float rr);
                log.Append($"   {rr,8:F1}   {HullHydrodynamics.TankTrimDeg(u):F2}");
            }
        }
        if (trimFeedback)
        {
            log.Append("\n   against trim (hull axis, bow up), at 5 / 7 / 9 kn:   wave-making N   lift N   bow-up moment N·m");
            for (int k = 0; k < nTrim; k++)
            {
                log.Append($"\n   {TrimsDeg[k],5:F1}°");
                foreach (float kn in new[] { 5f, 7f, 9f })
                {
                    float u = kn * Physical.Knot;
                    log.Append($"   {Table(_wave[k], u),6:F1} {Table(_lift[k], u),7:F1} {Table(_pitch[k], u),7:F1}");
                }
            }
        }
        Debug.Log(log.ToString(), this);
        _restWetted = wet[k0];
        SetUpAttitudeTable();
        if (_noSideCoeff) sideForceCoeff = 0f;
        Ready = true;
    }

    /// <summary>Reads 'key=a:b,c:d,...' into the two arrays (angle, value); a line without the key leaves them alone.</summary>
    static void ReadTablePairs(string line, string key, ref float[] xs, ref float[] ys)
    {
        int i = line.IndexOf(key, System.StringComparison.Ordinal);
        if (i < 0) return;
        string rest = line.Substring(i + key.Length).Trim();
        int sp = rest.IndexOf(' '); if (sp > 0) rest = rest.Substring(0, sp);
        var a = new List<float>(); var b = new List<float>();
        foreach (string pair in rest.Split(','))
        {
            string[] ab = pair.Split(':');
            if (ab.Length == 2 && float.TryParse(ab[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) &&
                float.TryParse(ab[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)) { a.Add(x); b.Add(y); }
        }
        if (a.Count >= 2) { xs = a.ToArray(); ys = b.ToArray(); }
    }

    void SetUpAttitudeTable()
    {
        if (_attitude.Count == 0) return;
        var speeds = new SortedSet<float>();
        foreach (var a in _attitude) speeds.Add(a.speed);
        _atSpeeds = new float[speeds.Count]; speeds.CopyTo(_atSpeeds);
        var id = GetComponent<BoatIdentity>();
        if (id != null && id.settings != null) { _sideFactor = id.settings.hullTableSideFactor; _yawFactor = id.settings.hullTableYawFactor; }
        // the runs' moment point: on the centreline, this far aft of the bow
        Vector3 fwd = _hull.HullForward, origin = transform.position, centre = _hull.CentrelinePointWorld;
        float bow = float.MinValue;
        foreach (var v in _hull.LocalVertices) bow = Mathf.Max(bow, Vector3.Dot(transform.TransformPoint(v) - origin, fwd));
        _momentPointL = transform.InverseTransformPoint(centre + fwd * (bow - _refFromBow - Vector3.Dot(centre - origin, fwd)));
        Debug.Log($"HullFaceForces: heel and leeway forces from {forceTable.name} ({_attitude.Count} runs at {_atSpeeds.Length} speeds; " +
                  $"side x{_sideFactor:F2}, yaw x{_yawFactor:F2}).", this);
    }

    /// <summary>The table's value at one of its speeds for heel and leeway angles (degrees, signed).</summary>
    Vector3 AttitudeAt(float speed, float heel, float leeway)
    {
        Vector3 h1 = Vector3.zero, l1 = Vector3.zero, l2 = Vector3.zero, both = Vector3.zero;
        float hd = 0f, ld1 = 0f, ld2 = 0f, hc = 0f, lc = 0f;
        foreach (var a in _attitude)
        {
            if (a.speed != speed) continue;
            if (a.heel > 0f && a.leeway > 0f) { both = a.value; hc = a.heel; lc = a.leeway; }
            else if (a.heel > 0f) { h1 = a.value; hd = a.heel; }
            else if (ld1 == 0f) { l1 = a.value; ld1 = a.leeway; }
            else if (a.leeway > ld1) { l2 = a.value; ld2 = a.leeway; }
            else { l2 = l1; ld2 = ld1; l1 = a.value; ld1 = a.leeway; }
        }
        float ah = Mathf.Abs(heel), al = Mathf.Abs(leeway), sh = Mathf.Sign(heel), sl = Mathf.Sign(leeway);
        // heel: in proportion, held beyond twice the run's angle
        Vector3 h = hd > 0f ? h1 * (Mathf.Min(ah, 2f * hd) / hd) : Vector3.zero;
        // leeway: straight lines through 0 and the two runs, the last one carried on
        Vector3 l = Vector3.zero;
        if (ld1 > 0f) l = al <= ld1 || ld2 <= ld1 ? l1 * (al / ld1) : Vector3.LerpUnclamped(l1, l2, (al - ld1) / (ld2 - ld1));
        // the two together differ from their sum (measured with both to the same side only)
        Vector3 extra = Vector3.zero;
        if (hc > 0f && ld1 > 0f && hd > 0f && sh == sl)
            extra = (both - h1 * (hc / hd) - l1 * (lc / ld1)) * (Mathf.Min(ah / hc, 1f) * Mathf.Min(al / lc, 1f));
        return new Vector3(h.x + l.x + extra.x,                       // drag: the same either way
                           sh * h.y + sl * (l.y + extra.y), sh * h.z + sl * (l.z + extra.z));
    }

    /// <summary>Between the table's speeds in a straight line, below them with the speed squared, above them held.</summary>
    Vector3 AttitudeValue(float v, float heel, float leeway)
    {
        float first = _atSpeeds[0], last = _atSpeeds[_atSpeeds.Length - 1];
        if (v <= first) return AttitudeAt(first, heel, leeway) * (v * v / (first * first));
        if (v >= last) return AttitudeAt(last, heel, leeway);
        int i = 0; while (i < _atSpeeds.Length - 2 && v > _atSpeeds[i + 1]) i++;
        return Vector3.Lerp(AttitudeAt(_atSpeeds[i], heel, leeway), AttitudeAt(_atSpeeds[i + 1], heel, leeway),
                            (v - _atSpeeds[i]) / (_atSpeeds[i + 1] - _atSpeeds[i]));
    }

    static float Pairs(float[] xs, float[] ys, float x)
    {
        if (xs == null || ys == null || xs.Length < 2 || ys.Length != xs.Length) return 0f;
        if (x <= xs[0]) return ys[0];
        for (int i = 1; i < xs.Length; i++)
            if (x <= xs[i]) return Mathf.Lerp(ys[i - 1], ys[i], (x - xs[i - 1]) / Mathf.Max(xs[i] - xs[i - 1], 1e-6f));
        return ys[ys.Length - 1];
    }

    static void ReadTableSetting(string line, string key, ref float value)
    {
        int i = line.IndexOf(key, System.StringComparison.Ordinal);
        if (i < 0) return;
        string rest = line.Substring(i + key.Length).Trim();
        int j = 0; while (j < rest.Length && (char.IsDigit(rest[j]) || rest[j] == '.' || rest[j] == '-')) j++;
        if (j > 0 && float.TryParse(rest.Substring(0, j), NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) value = v;
    }

    /// <summary>Replaces the Michell wave-making table with the CSV's pressure drag against speed (see Force Table).</summary>
    void ApplyForceTable()
    {
        var us = new List<float>(); var rs = new List<float>(); var ls = new List<float>(); var ms = new List<float>();
        foreach (string line in forceTable.text.Split('\n'))
        {
            string s = line.Trim();
            if (s.Length > 0 && s[0] == '#')
            {
                ReadTableSetting(s, "hull_side_lift_scale=", ref sideLiftScale); ReadTableSetting(s, "hull_side_force_coeff=", ref sideForceCoeff);
                ReadTableSetting(s, "hull_heel_ref_speed_ms=", ref heelRefSpeed);
                ReadTableSetting(s, "hull_moment_ref_from_bow_m=", ref _refFromBow);
                ReadTablePairs(s, "hull_heel_yaw_moment_nm=", ref heelAnglesDeg, ref heelYawMomentNm);
                ReadTablePairs(s, "hull_heel_side_force_n=", ref heelAnglesDeg, ref heelSideForceN);
                continue;
            }
            if (s.StartsWith("attitude,", System.StringComparison.Ordinal)) { ReadAttitude(s); continue; }
            if (s.Length == 0 || char.IsLetter(s[0])) continue;
            string[] p = s.Split(',');
            if (p.Length >= 2 && float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float u) &&
                float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float r) && (us.Count == 0 || u > us[us.Count - 1]))
            {
                us.Add(u); rs.Add(Mathf.Max(0f, r));
                float lf = 0f, mo = 0f;
                if (p.Length >= 4 && float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out lf) &&
                    float.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out mo)) { ls.Add(lf); ms.Add(mo); }
            }
        }
        if (us.Count < 2) { Debug.LogWarning($"HullFaceForces: {forceTable.name} has fewer than two usable lines; Michell is kept.", this); return; }
        float uFirst = us[0], uLast = us[us.Count - 1];
        bool hasLift = ls.Count == us.Count;
        _dragFromTable = true;
        for (int k = 0; k < _wave.Length; k++)
        {
            float michellLast = Mathf.Max(Table(_wave[k], uLast), 1f);
            for (int i = 0; i < _speeds.Length; i++)
            {
                float u = _speeds[i], r;
                if (u <= 0f) r = 0f;
                else if (u < uFirst) r = rs[0] * (u / uFirst) * (u / uFirst);
                else if (u > uLast) r = _dragAbove == 1 ? rs[rs.Count - 1] : _dragAbove == 2 ? rs[rs.Count - 1] * (u / uLast) * (u / uLast)
                                         : rs[rs.Count - 1] * _wave[k][i] / michellLast;
                else
                {
                    int j = 0; while (j < us.Count - 2 && u > us[j + 1]) j++;
                    r = Mathf.Lerp(rs[j], rs[j + 1], (u - us[j]) / (us[j + 1] - us[j]));
                }
                _wave[k][i] = r;
            }
            if (!hasLift) continue;
            for (int i = 0; i < _speeds.Length; i++)
            {
                float u = _speeds[i];
                if (u <= 0f) { _lift[k][i] = 0f; _pitch[k][i] = 0f; continue; }
                if (u < uFirst) { float q = (u / uFirst) * (u / uFirst); _lift[k][i] = ls[0] * q; _pitch[k][i] = ms[0] * q; continue; }
                if (u >= uLast) { _lift[k][i] = ls[ls.Count - 1]; _pitch[k][i] = ms[ms.Count - 1]; continue; }
                int j = 0; while (j < us.Count - 2 && u > us[j + 1]) j++;
                float t = (u - us[j]) / (us[j + 1] - us[j]);
                _lift[k][i] = Mathf.Lerp(ls[j], ls[j + 1], t); _pitch[k][i] = Mathf.Lerp(ms[j], ms[j + 1], t);
            }
        }
        Debug.Log($"HullFaceForces: wave drag{(hasLift ? ", lift and pitch moment" : "")} from {forceTable.name} ({us.Count} speeds, {uFirst:F2} to {uLast:F2} m/s) in place of Michell{(hasLift ? " and the thin-ship tables" : "")}" +
                  $"; above it ({(_dragAbove == 1 ? "held" : _dragAbove == 2 ? "speed squared" : "Michell's shape")}), N at 5, 6, 7, 8 m/s: " +
                  $"{Table(_wave[_trimIndex0], 5f):F0}, {Table(_wave[_trimIndex0], 6f):F0}, {Table(_wave[_trimIndex0], 7f):F0}, {Table(_wave[_trimIndex0], 8f):F0}.", this);
    }

    void ReadAttitude(string line)
    {
        string[] p = line.Split(',');
        if (p.Length < 7) return;
        var n = new float[6];
        for (int i = 0; i < 6; i++)
            if (!float.TryParse(p[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out n[i])) return;
        _attitude.Add(new Attitude { speed = n[0], heel = n[1], leeway = n[2], value = new Vector3(n[3], n[4], n[5]) });
    }

    // a table read at this speed and trim (degrees bow up from rest; clamped to the trims worked out)
    float At(float[][] t, float speed, float trimDeg)
    {
        if (t.Length == 1) return Table(t[0], speed);
        float x = Mathf.Clamp(trimDeg, TrimsDeg[0], TrimsDeg[TrimsDeg.Length - 1]);
        int i = 0; while (i < TrimsDeg.Length - 2 && x > TrimsDeg[i + 1]) i++;
        float f = (x - TrimsDeg[i]) / (TrimsDeg[i + 1] - TrimsDeg[i]);
        return Mathf.Lerp(Table(t[i], speed), Table(t[i + 1], speed), f);
    }

    // a table over _speeds (0 to 12 m/s in steps of 0.25); beyond it, its last value
    static float Table(float[] t, float speed)
    {
        float u = Mathf.Abs(speed) / 0.25f;
        int i = Mathf.Min((int)u, t.Length - 2);
        return Mathf.Lerp(t[i], t[i + 1], Mathf.Clamp01(u - i));
    }

    void FixedUpdate()
    {
        frictionN = waveN = crossFlowN = verticalLiftN = sideLiftN = sideLiftYawNm = resistanceYawNm = 0f;
        wetFaces = 0; wettedArea = 0f;
        if (!Ready || !_hull.enabled || _rb.isKinematic || !_hull.GeneralHull) return;
        _hull.WetFaces(_faces);
        wetFaces = _faces.Count;
        if (wetFaces == 0) return;

        float rho = Physical.WaterDensity, half = 0.5f * rho;
        Vector3 com = _rb.worldCenterOfMass, omega = _rb.angularVelocity;
        Vector3 vRel = _rb.linearVelocity - _hull.Water.velocity;        // the water's own motion (waves) taken away
        Vector3 xa = _hull.HullForward, ya = _hull.HullSide, za = _hull.HullUp;

        // length of the wet hull and the speed along it
        float x0 = float.MaxValue, x1 = float.MinValue, deepest = 0f; Vector3 cw = Vector3.zero;
        foreach (var f in _faces)
        {
            float x = Vector3.Dot(f.centre - com, xa);
            x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); deepest = Mathf.Max(deepest, f.depth);
            cw += f.centre * f.area; wettedArea += f.area;
        }
        cw /= Mathf.Max(wettedArea, 1e-6f);
        wetLength = Mathf.Max(x1 - x0, 0.3f);
        float U = Vector3.Dot(vRel, xa);
        speedAlong = U;
        float re = Mathf.Max(Mathf.Abs(U) * wetLength / Physical.WaterViscosity, 1e5f), lg = Mathf.Log10(re) - 2f;
        frictionCoeff = 0.075f / (lg * lg) * (1f + formFactor);
        float sgn = U >= 0f ? 1f : -1f;
        // trim of the hull's own long axis against the water surface, bow up (degrees): the tables' trim
        float trimDeg = Mathf.Asin(Mathf.Clamp(Vector3.Dot(xa, _hull.WaterPlaneNormal), -1f, 1f)) * Mathf.Rad2Deg;
        this.trimDeg = trimDeg;

        Vector3 F = Vector3.zero, T = Vector3.zero;
        Vector3 fFric = Vector3.zero, fCross = Vector3.zero;

        // ---- heel and leeway from the table, where it applies: going ahead, leeway to 10°, fading out by 20° (beyond
        // the runs: irons, sideways drift). It then takes the place of the theory's share of the sideways velocity.
        tableShare = tableSideN = tableDragN = tableYawNm = 0f;
        Vector3 vTheory = vRel;
        Vector3 across = Vector3.ProjectOnPlane(ya, Vector3.up), flat = Vector3.ProjectOnPlane(vRel, Vector3.up);
        float leewayDeg = 0f;
        if (_atSpeeds != null && U > 0f && across.sqrMagnitude > 1e-6f)
        {
            across.Normalize();
            float vSideways = Vector3.Dot(vRel, across);
            leewayDeg = Mathf.Atan2(vSideways, U) * Mathf.Rad2Deg;
            tableShare = Mathf.InverseLerp(20f, 10f, Mathf.Abs(leewayDeg)) * Mathf.InverseLerp(0.3f, 1f, U);
            vTheory = vRel - tableShare * vSideways * across;
        }

        // ---- per face: friction and cross-flow
        if (friction || crossFlow)
            foreach (var f in _faces)
            {
                Vector3 r = f.centre - com;
                Vector3 u = vRel + Vector3.Cross(omega, r);
                Vector3 n = f.normal;
                Vector3 force = Vector3.zero;
                if (friction)
                {
                    Vector3 ut = u - Vector3.Dot(u, n) * n;
                    Vector3 ff = -half * frictionCoeff * f.area * ut.magnitude * ut;
                    fFric += ff; force += ff;
                }
                if (crossFlow)
                {
                    Vector3 ut2 = vTheory + Vector3.Cross(omega, r);
                    Vector3 uc = ut2 - Vector3.Dot(ut2, xa) * xa;
                    float un = Vector3.Dot(uc, n);
                    Vector3 fc = un > 0f ? -half * pushCoefficient * un * un * f.area * n
                                         : half * suctionCoefficient * un * un * f.area * n;
                    fCross += fc; force += fc;
                }
                F += force; T += Vector3.Cross(r, force);
            }
        frictionN = -Vector3.Dot(fFric, xa) * sgn;
        crossFlowN = -Vector3.Dot(fCross, xa) * sgn;

        // ---- wave-making, along the hull at the centre of the wet faces
        if (waveMaking && Mathf.Abs(U) > 0.05f)
        {
            waveN = At(_wave, U, trimDeg) * waveMakingScale;
            Vector3 fw = -xa * (sgn * waveN);
            F += fw; T += Vector3.Cross(cw - com, fw);
        }
        // ---- sinkage and trim from the same flow (going ahead only), about the hull's origin at its resting waterline
        waveLiftN = waveTrimNm = 0f;
        if (waveTrim && U > 0.1f)
        {
            float share = Mathf.Clamp01(wettedArea / Mathf.Max(_restWetted, 1e-3f));
            waveLiftN = _noWaveLift ? 0f : At(_lift, U, trimDeg) * share; waveTrimNm = _noWavePitch ? 0f : At(_pitch, U, trimDeg) * share;
            Vector3 at = transform.TransformPoint(_hull.LocalUp * _waterline);
            Vector3 zl = za;   // the hull's up with its heel taken out (trim kept): across the hull, in the upright plane
            if (waveTrimLevel)
            {
                Vector3 z = Vector3.ProjectOnPlane(_hull.WaterPlaneNormal, xa);
                if (z.sqrMagnitude > 1e-6f) zl = z.normalized;
            }
            // a table's lift is the vertical force of the flow (CFD, pressure on the hull held in the water's frame): along the
            // water's normal, not square to the hull's axis, or a downward lift at 3° of trim would push the hull forward.
            // The same with only a drag table: its drag is all the horizontal pressure force (the tank's), so the thin-ship
            // lift may add none (tilted it pushed the ILCA 20 to 30 N forward at 5 to 7 kn, 2026-12-14)
            if (_dragFromTable) zl = _hull.WaterPlaneNormal;
            Vector3 fl = zl * waveLiftN;
            F += fl; T += Vector3.Cross(at - com, fl) + Vector3.Cross(xa, zl) * waveTrimNm;
        }
        Vector3 resistanceForce = -xa * (sgn * (frictionN + waveN));
        resistanceYawNm = Vector3.Dot(Vector3.Cross(cw - com, resistanceForce), Vector3.up);

        // ---- slender-body lift, strip by strip from the upstream end
        if ((verticalLift || sideLift) && Mathf.Abs(U) > 0.1f)
        {
            int n = Mathf.Clamp(strips, 6, 60);
            if (_aSum == null || _aSum.Length != n)
            { _sMin = new float[n]; _sMax = new float[n]; _dMax = new float[n]; _aSum = new float[n]; _cSum = new Vector3[n]; }
            for (int k = 0; k < n; k++) { _sMin[k] = float.MaxValue; _sMax[k] = float.MinValue; _dMax[k] = 0f; _aSum[k] = 0f; _cSum[k] = Vector3.zero; }
            float dx = (x1 - x0) / n;
            if (dx > 1e-4f)
            {
                foreach (var f in _faces)
                {
                    Vector3 r = f.centre - com;
                    int k = Mathf.Clamp((int)((Vector3.Dot(r, xa) - x0) / dx), 0, n - 1);
                    float s = Vector3.Dot(r, ya);
                    _sMin[k] = Mathf.Min(_sMin[k], s); _sMax[k] = Mathf.Max(_sMax[k], s);
                    _dMax[k] = Mathf.Max(_dMax[k], f.depth);
                    _aSum[k] += f.area; _cSum[k] += f.centre * f.area;
                }
                float speed = Mathf.Abs(U);
                // upstream end first: the bow going ahead, the stern going astern
                int first = sgn > 0f ? n - 1 : 0, step = sgn > 0f ? -1 : 1;
                float qz = 0f, qy = 0f;
                for (int k = first; k >= 0 && k < n; k += step)
                {
                    if (_aSum[k] <= 0f) continue;                  // a gap (or past the wet end): the last section's momentum leaves
                    Vector3 c = _cSum[k] / _aSum[k];
                    Vector3 vel = vTheory + Vector3.Cross(omega, c - com);
                    float b = Mathf.Max(0f, _sMax[k] - _sMin[k]), d = _dMax[k];
                    float mz = rho * Mathf.PI * b * b / 8f, my = rho * Mathf.PI * d * d / 2f;
                    if (verticalLift)
                    {
                        float q = mz * Vector3.Dot(vel, za), fz = speed * (qz - q);
                        qz = q;
                        Vector3 fv = za * fz;
                        F += fv; T += Vector3.Cross(c - com, fv);
                        verticalLiftN += fz;
                    }
                    if (sideLift)
                    {
                        float q = my * Vector3.Dot(vel, ya), fy = sideLiftScale * speed * (qy - q);
                        qy = q;
                        Vector3 fs = ya * fy;
                        F += fs; T += Vector3.Cross(c - com, fs);
                        sideLiftN += fy;
                        sideLiftYawNm += Vector3.Dot(Vector3.Cross(c - com, fs), Vector3.up);
                    }
                }
            }
        }

        // ---- the hull's net side force sliding sideways (from CFD drift runs; off with a coefficient of 0)
        SideForceN = 0f;
        if (sideForceCoeff > 0f && Mathf.Abs(U) > 0.1f)
        {
            float vSide = Vector3.Dot(vTheory, ya);
            float fy = -sideForceCoeff * half * Mathf.Abs(U) * vSide * wetLength * deepest;
            Vector3 fs = ya * fy;
            F += fs; T += Vector3.Cross(cw - com, fs);
            SideForceN = fy;
        }

        // ---- a heeled hull's own yaw moment and side force, with no slant (CFD, bare Delft hull; empty tables: none)
        HeelYawNm = 0f;
        if (heelAnglesDeg.Length >= 2 && Mathf.Abs(U) > 0.1f)
        {
            float sinHeel = Vector3.Dot(Vector3.up, ya);                   // + when the starboard side is the high one
            float heelDeg = Mathf.Asin(Mathf.Clamp(Mathf.Abs(sinHeel), 0f, 1f)) * Mathf.Rad2Deg;
            Vector3 high = Vector3.ProjectOnPlane(ya, Vector3.up) * Mathf.Sign(sinHeel);
            if (heelDeg > 0.05f && high.sqrMagnitude > 1e-6f)
            {
                high.Normalize();
                float k = (U * U) / (heelRefSpeed * heelRefSpeed);
                float m = Pairs(heelAnglesDeg, heelYawMomentNm, heelDeg) * k, fh = _noHeelSide ? 0f : Pairs(heelAnglesDeg, heelSideForceN, heelDeg) * k;
                // the yaw that swings the bow (xa, forward) towards the high side
                float turn = Mathf.Sign(Vector3.Dot(Vector3.Cross(Vector3.up, xa) * sgn, high));
                T += Vector3.up * (turn * m);
                Vector3 fs = high * fh;
                F += fs; T += Vector3.Cross(cw - com, fs);
                HeelYawNm = turn * m;
            }
        }

        if (tableShare > 0f)
        {
            float heelDeg = -Mathf.Asin(Mathf.Clamp(Vector3.Dot(Vector3.up, ya), -1f, 1f)) * Mathf.Rad2Deg;   // + starboard down
            Vector3 value = AttitudeValue(flat.magnitude, heelDeg, leewayDeg) * tableShare;
            tableDragN = Mathf.Max(0f, value.x); tableSideN = value.y * _sideFactor; tableYawNm = value.z * _yawFactor;
            Vector3 port = -across;
            // side force and yaw moment about the runs' moment point, at the height of the wet hull's centre
            Vector3 p = transform.TransformPoint(_momentPointL);
            p += Vector3.up * Vector3.Dot(cw - p, Vector3.up);
            Vector3 fs = port * tableSideN, fd = -flat.normalized * tableDragN;
            float turn = Mathf.Sign(Vector3.Dot(Vector3.Cross(Vector3.up, xa), port));
            F += fs + fd;
            T += Vector3.Cross(p - com, fs) + Vector3.Cross(cw - com, fd) + Vector3.up * (turn * tableYawNm);
        }

        _rb.AddForce(F);
        _rb.AddTorque(T);
    }
}
