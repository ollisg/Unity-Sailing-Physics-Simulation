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
/// A = the blade's wet area, so a rudder lifted partly out of the water gives less force. Area, mean chord and the
/// quarter-chord line are measured from the outline of the blade's mesh seen from the side (strip by strip), and the
/// centreboard counts only below the hull's bottom (the rest sits inside its case).
///
/// C_L: thin-wing slope 2π·AR/(AR+2) up to stall (where C_L reaches the section's highest lift, 1.1: about 17° for the
/// stubby blades, 14° for a long one; or a fixed Stall Angle), then blends into flat-plate
/// behaviour (C_L = sin 2α); C_D = C_D0 + C_L²/(π·e·AR) before stall, 2·sin²α after.
/// AR is the effective aspect ratio: the hull above a centreboard acts like a mirror and roughly
/// doubles it.
///
/// With the hull's Use Hydrodynamics on, three more things happen:
///   - AR follows the wet part of the span, so a rudder half out of the water is also a stubbier wing,
///   - the centreboard's wake (downwash) turns the water that reaches the rudder,
///   - each foil adds the water it would have to accelerate sideways (added mass, see AddedMass),
///   - the hull ahead of the centreboard carries some of its lift (Keuning and Verwerft, as Day 2017 uses it):
///     the board's lift, and the induced drag that goes with it, are those of a board with C_L × (1 + 1.8 T / b),
///     T = the hull's draft, b = the board's wet span (about 1.24 with the board down).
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
        // the outline, tip (0) to root (1): blade area from the tip up to each strip edge, and how far aft of the
        // leading-edge line the quarter chord lies (a straight line fitted to the strips: aftTip + s · aftRise)
        [System.NonSerialized] public float[] areaFromTip;
        [System.NonSerialized] public float aftTip, aftRise;
        // Lift Lag: the two lag states of the attack (radians) and the attack last step
        [System.NonSerialized] public float lagFast, lagSlow, lastAttack;
        [System.NonSerialized] public bool lagValid;
        // Dynamic Stall: how far the flow has separated (0 attached, 1 separated), lagging its steady value
        [System.NonSerialized] public float separation;
        [System.NonSerialized] public bool separationValid;

        /// <summary>Area of the lower part of the blade, from the tip up to the share s of its span (m²).</summary>
        public float AreaBelow(float s)
        {
            if (areaFromTip == null) return area * Mathf.Clamp01(s);
            float x = Mathf.Clamp01(s) * (areaFromTip.Length - 1);
            int i = Mathf.Min((int)x, areaFromTip.Length - 2);
            return Mathf.Lerp(areaFromTip[i], areaFromTip[i + 1], x - i);
        }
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
    [Tooltip("The main foil is a fixed keel: it cannot be raised (R / F and auto-trim leave it down).")]
    public bool fixedKeel;
    /// <summary>How far up the main foil can be pulled (share of its span).</summary>
    public float MaxRaise => fixedKeel ? 0f : MaxBoardUp;

    [Header("Section")]
    [Tooltip("Angle of attack where the foil stalls (degrees).")]
    [Range(5f, 25f)] public float stallAngle = 14f;
    [Tooltip("Stall where the section itself runs out of lift: a foil's sections meet the flow at its angle less the angle " +
             "its own trailing vortices turn the flow by, so a stubby foil stalls at a larger angle than a long one. The stall " +
             "starts where the 3-D lift reaches Section Max Lift: at 1.1 / (2π AR/(AR+2)), about 17° for aspect ratio 3, 14° for " +
             "4.8 (lifting-line theory; since 2026-12-09). Off: every foil stalls at Stall Angle (before 2026-12-09).")]
    public bool sectionStall = true;
    [Tooltip("Highest lift coefficient of the foils' section (assumed: about 1.0 to 1.2 for a NACA 0012-like section at the " +
             "blades' Reynolds number, 1 to 5 × 10⁵).")]
    [Range(0.6f, 1.6f)] public float sectionMaxLift = 1.1f;
    [Tooltip("Friction drag of the section at zero lift.")]
    [Min(0f)] public float zeroLiftDrag = 0.012f;
    [Tooltip("Span efficiency for induced drag.")]
    [Range(0.5f, 1f)] public float spanEfficiency = 0.85f;
    [Tooltip("Orbital water motion shrinks with depth; use it at the foil's depth (else surface value).")]
    public bool depthDecay = true;

    [Header("Interaction and added mass (hull's Use Hydrodynamics on)")]
    [Tooltip("Strength of the centreboard's downwash at the rudder, as a share of the far-wake value 2 C_L / (π e AR). 0 = off.")]
    [Range(0f, 1f)] public float downwash = 0.6f;
    [Tooltip("The board's wake trails along the flow, so at leeway it passes to one side of the rudder. Its trailing " +
             "vortices (the board's tip vortex and its mirror image in the hull) turn the flow less away from the wake: the " +
             "downwash is scaled by s² / (s² + z²), s = the board's wet span, z = how far the rudder sits from the wake in the " +
             "direction of the board's lift (theory, a vortex pair seen from far behind; since 2026-12-09). Off: the rudder " +
             "always meets the full downwash (before 2026-12-09).")]
    public bool downwashGeometry = true;
    public bool foilAddedMass = true;
    [Tooltip("The hull carries some of the centreboard's lift: C_L × (1 + 1.8 · hull draft / wet span), from tank tests of " +
             "yacht keels (Keuning and Verwerft), as Day (2017) uses it for the Laser. Off = the board alone (before 2026-12-05).")]
    public bool hullCarryOver = true;
    [Tooltip("The lift the hull carries over is made over the hull's draft too, so its induced drag uses a span that reaches " +
             "from the board's tip up to the waterline: the aspect ratio × ((wet span + hull draft) / wet span)² (theory, a " +
             "wing reaching to the free surface; since 2026-12-16). Off = all of it on the board's own span (before 2026-12-16; " +
             "on the Delft yacht, gain 2.05, that drag was 1.9 to 2.8 times the tank's).")]
    public bool carryOverSpan = true;
    // headless "-carryoverspan off" turns Carry Over Span off on every foil, to compare (2026-12-16)
    static readonly bool CarryOverSpanOff = ProjectPaths.Argument("-carryoverspan") == "off";
    [Tooltip("A heeled hull is lopsided under water, so its keel and rudder make no side force until the boat slides a little: " +
             "λ0 = (0.405 · waterline beam / hull draft · heel)² degrees, heel in radians (Keuning and Verwerft's yacht tank tests, " +
             "as Day (2017) gives it; the degrees are inferred). Heel is capped at 30°, the end of the tests. On for the SMS since " +
             "2026-12-22, off for the ILCA: on its wide hull the formula gives 2.5° at 20° of heel, unchecked.")]
    public bool zeroLiftLeeway;
    // headless "-zeroliftleeway on" turns it on for every foil, to compare
    static readonly bool ZeroLiftLeewayOn = ProjectPaths.Argument("-zeroliftleeway") == "on";
    [Tooltip("Water from behind (going astern): the centre of pressure moves to a quarter chord from the trailing edge, which " +
             "now leads, and a centreboard met from behind sends no wake to the rudder. Off = both as for forward flow (before 2026-12-07).")]
    public bool asternFlow = true;
    [Tooltip("Lift builds up as the foil moves (Wagner's lift lag): after the angle of attack changes, half the change acts " +
             "at once and the rest grows in over the chords the foil travels (Jones' two-term fit: 0.335 with e^-0.3s, 0.165 " +
             "with e^-0.0455s, s in half chords). Fast at speed, slow when the boat is nearly stopped. Lift and drag both " +
             "follow the lagged attack (assumed for drag and past stall). Added 2026-12-10, off: in the graded tack it raised the " +
             "lowest speed (0.41 -> 0.53 m/s) but the test sailor's roll after the tack then held the speed under 80 % of entry " +
             "(grade 84.6 -> 66.6 %). Off: quasi-steady, lift follows the attack at once.")]
    public bool liftLag;
    [Tooltip("Stall comes late on a foil whose angle grows fast and goes late when it falls (dynamic stall, Øye 1991, as wind " +
             "turbine codes use it): the share of separated flow, which blends the attached lift into the flat plate's, follows " +
             "its steady value with a time constant of Dynamic Stall Chords chord lengths travelled. Lift can then overshoot " +
             "the steady peak, up to Dynamic Max Lift. Steady flow is unchanged. Since 2026-12-10. Off: before.")]
    public bool dynamicStall = true;
    [Tooltip("Time constant of the separation, in chords travelled (4, Øye's value).")]
    [Range(1f, 10f)] public float dynamicStallChords = 4f;
    [Tooltip("Highest lift the attached flow can reach while the stall is delayed, as a multiple of Section Max Lift (2, " +
             "assumed: pitching wing sections reach about 1.5 to 2 times their steady peak).")]
    [Range(1f, 3f)] public float dynamicMaxLift = 2f;
    [Tooltip("Share of the boat's flow speed the rudder meets (1 = all of it; Day 2017 takes 0.9 for the hull's wake).")]
    [Range(0.7f, 1f)] public float rudderInflow = 1f;
    /// <summary>For tests: treat the whole rudder blade as under water, whatever the water's height.</summary>
    [System.NonSerialized] public bool rudderAllWet;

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
    Vector3 _boardCp, _boardLiftDir; // where the board's force acted this step and which way it lifted
    float _boardSpan;                // the board's wet span this step (m)
    float _wakeShare = 1f;           // share of the board's downwash the rudder met, last step

    public float SpeedKnots => speedKnots;
    public float LeewayDeg => leewayDeg;
    /// <summary>The centreboard's downwash velocity added to the rudder's inflow (world, m/s), last step.</summary>
    public Vector3 Wake => _wake;
    /// <summary>Share of the board's downwash that reached the rudder last step (1 = all; Downwash Geometry).</summary>
    public float WakeShare => _wakeShare;

    // the rudder's flow, last step, for the stall limit: angle of the flow to the blade at rudder 0 (degrees), whether the
    // attack grows (+1) or falls (-1) with the rudder angle, the blade's stall attack, and whether it is valid
    float _rudderFlowDeg, _rudderSign = 1f, _rudderBestAttack = 14f;
    bool _rudderFlowValid;
    /// <summary>Angle of attack at which the rudder stalls (degrees): the first peak of its own lift curve at its present
    /// wet aspect ratio (last step). Past it more angle mostly brakes the boat for little more turning.</summary>
    public float RudderBestAttackDeg => _rudderBestAttack;

    /// <summary>
    /// The rudder angles (degrees, + = trailing edge to starboard) that keep the blade's angle of attack within its stall
    /// (RudderBestAttackDeg), for the flow it met last step: the boat's speed, leeway and yaw rate and the centreboard's wake all
    /// change it. So at speed in a straight line the range is about ±16°, and in a fast turn the turning side opens
    /// up (the turn itself swings the flow at the stern) while the other side closes. Each side is kept between
    /// 'minReach' (so the helm can always start a correction) and 'stop' (the tiller's end). With almost no flow, or the
    /// flow from behind, it gives ±stop: the blade has nothing to stall in. Hand steering uses it (Boat Controls).
    /// </summary>
    public void RudderStallRange(float stop, float minReach, out float lo, out float hi)
    {
        lo = -stop; hi = stop;
        if (!_rudderFlowValid) return;
        float a = (_rudderBestAttack - _rudderFlowDeg) * _rudderSign, b = (-_rudderBestAttack - _rudderFlowDeg) * _rudderSign;
        hi = Mathf.Clamp(Mathf.Max(a, b), Mathf.Min(minReach, stop), stop);
        lo = -Mathf.Clamp(-Mathf.Min(a, b), Mathf.Min(minReach, stop), stop);
    }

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

    const int Strips = 64;

    void Setup(Foil f, Vector3 bowW)
    {
        if (f.part == null) return;
        var mf = f.part.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;
        Vector3[] v = mf.sharedMesh.vertices;
        int[] tri = mf.sharedMesh.triangles;
        Vector3 up = Vector3.up;
        var w = new Vector3[v.Length];
        Vector3 mean = Vector3.zero;
        for (int i = 0; i < v.Length; i++) { w[i] = f.part.TransformPoint(v[i]); mean += w[i]; }
        mean /= Mathf.Max(1, v.Length);
        var us = new float[v.Length]; var hs = new float[v.Length];
        float maxU = float.MinValue, minH = float.MaxValue, maxH = float.MinValue;
        for (int i = 0; i < v.Length; i++)
        {
            us[i] = Vector3.Dot(w[i] - mean, bowW); hs[i] = Vector3.Dot(w[i] - mean, up);
            maxU = Mathf.Max(maxU, us[i]);
            minH = Mathf.Min(minH, hs[i]); maxH = Mathf.Max(maxH, hs[i]);
        }
        // list elements added in the Inspector start at 0, not at the field defaults
        if (f.endPlate < 1f) f.endPlate = f.isRudder ? 1.3f : 1.6f;
        if (string.IsNullOrEmpty(f.name)) f.name = f.isRudder ? "Rudder" : "Centreboard";

        // the centreboard works only below the hull: cut it off where it enters the bottom
        float meshTop = maxH;
        if (!f.isRudder && HullBottomAt(mean, bowW, us, hs, tri, minH, maxH, out float root))
            maxH = Mathf.Clamp(root, minH + 0.02f, maxH);

        // the outline, strip by strip from the tip to the root
        var areaFromTip = new float[Strips + 1];
        float dh = (maxH - minH) / Strips;
        float sw = 0f, ss = 0f, sd = 0f, sss = 0f, ssd = 0f;
        var cuts = new System.Collections.Generic.List<Vector2>();
        for (int k = 0; k < Strips; k++)
        {
            float y = minH + (k + 0.5f) * dh;
            Slice(us, hs, tri, y, cuts, out float c, out float le);
            areaFromTip[k + 1] = areaFromTip[k] + c * dh;
            if (c <= 0f) continue;
            float s = (k + 0.5f) / Strips, d = maxU - (le - 0.25f * c);   // quarter chord, aft of the leading-edge line
            sw += c; ss += c * s; sd += c * d; sss += c * s * s; ssd += c * s * d;
        }
        f.span = maxH - minH;
        f.area = areaFromTip[Strips];
        f.chord = f.area / Mathf.Max(f.span, 1e-4f);
        f.aspectRatio = f.span * f.span / Mathf.Max(f.area, 1e-4f) * f.endPlate;
        if (f.span < 0.02f || f.chord < 0.02f || !IsFinite(f.aspectRatio))
        {
            Debug.LogWarning($"FoilForces: '{f.part.name}' doesn't look like a foil (span {f.span:F2} m, chord {f.chord:F2} m), skipped.", this);
            return;
        }
        f.areaFromTip = areaFromTip;
        float det = sw * sss - ss * ss;
        f.aftRise = det > 1e-9f ? (sw * ssd - ss * sd) / det : 0f;
        f.aftTip = (sd - f.aftRise * ss) / sw;
        Debug.Log($"FoilForces: {f.name} '{f.part.name}': span {f.span:F3} m, mean chord {f.chord:F3} m, area {f.area:F3} m², " +
                  $"effective aspect ratio {f.aspectRatio:F1}{(f.isRudder ? " (rudder)" : "")}" +
                  (maxH < meshTop - 0.001f ? $"; {(meshTop - maxH) * 100f:F1} cm of the mesh inside the hull left out" : ""), this);

        // leading-edge line = vertical through the most forward point (the rudder turns about it); store in the parent's space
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

    // The outline's chord at height y (the union of the cuts through all triangles) and its most forward point.
    internal static void Slice(float[] us, float[] hs, int[] tri, float y, System.Collections.Generic.List<Vector2> cuts, out float chord, out float le)
    {
        cuts.Clear();
        for (int t = 0; t < tri.Length; t += 3)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            for (int q = 0; q < 3; q++)
            {
                int a = tri[t + q], b = tri[t + (q + 1) % 3];
                if (hs[a] < y == hs[b] < y) continue;
                float u = us[a] + (us[b] - us[a]) * (y - hs[a]) / (hs[b] - hs[a]);
                lo = Mathf.Min(lo, u); hi = Mathf.Max(hi, u);
            }
            if (hi > lo) cuts.Add(new Vector2(lo, hi));
        }
        chord = 0f; le = 0f;
        if (cuts.Count == 0) return;
        cuts.Sort((p, q) => p.x.CompareTo(q.x));
        float from = cuts[0].x, to = cuts[0].y;
        for (int i = 1; i < cuts.Count; i++)
        {
            if (cuts[i].x > to + 1e-5f) { chord += to - from; from = cuts[i].x; to = cuts[i].y; }
            else to = Mathf.Max(to, cuts[i].y);
        }
        chord += to - from; le = to;
    }

    // Height (relative to 'mean') where the centreboard enters the hull: the lowest point of the hull's skin straight
    // above or below a few points along the blade's chord, averaged.
    bool HullBottomAt(Vector3 mean, Vector3 bowW, float[] us, float[] hs, int[] tri, float minH, float maxH, out float height)
    {
        height = 0f;
        if (_hull == null || _hull.hull == null || _hull.hull.sharedMesh == null) return false;
        var cuts = new System.Collections.Generic.List<Vector2>();
        Slice(us, hs, tri, Mathf.Lerp(minH, maxH, 0.75f), cuts, out float c, out float le);
        if (c <= 0f) return false;
        Mesh mesh = _hull.hull.sharedMesh;
        Vector3[] hv = mesh.vertices;
        int[] ht = mesh.triangles;
        var hw = new Vector3[hv.Length];
        for (int i = 0; i < hv.Length; i++) hw[i] = _hull.hull.transform.TransformPoint(hv[i]);
        float sum = 0f; int n = 0;
        for (int k = 1; k <= 5; k++)
        {
            Vector3 p = mean + bowW * (le - c * k / 6f);
            float low = float.MaxValue;
            for (int t = 0; t < ht.Length; t += 3)
            {
                Vector3 a = hw[ht[t]], b = hw[ht[t + 1]], d = hw[ht[t + 2]];
                float den = (b.z - d.z) * (a.x - d.x) + (d.x - b.x) * (a.z - d.z);
                if (Mathf.Abs(den) < 1e-10f) continue;
                float l1 = ((b.z - d.z) * (p.x - d.x) + (d.x - b.x) * (p.z - d.z)) / den;
                float l2 = ((d.z - a.z) * (p.x - d.x) + (a.x - d.x) * (p.z - d.z)) / den;
                float l3 = 1f - l1 - l2;
                if (l1 < -1e-5f || l2 < -1e-5f || l3 < -1e-5f) continue;
                low = Mathf.Min(low, l1 * a.y + l2 * b.y + l3 * d.y);
            }
            if (low < float.MaxValue) { sum += low - mean.y; n++; }
        }
        if (n == 0) return false;
        height = sum / n;
        return true;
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

        float down = f.isRudder ? 1f : 1f - Mathf.Clamp(boardUp, 0f, MaxRaise);   // share of the span left below the hull
        Vector3 top = parent.TransformPoint(f.leTop), bot = Vector3.Lerp(top, parent.TransformPoint(f.leBottom), down);
        float span = f.span * down;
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
        if (f.isRudder && rudderAllWet) f.wetFraction = 1f;
        if (f.isRudder) _rudderFlowValid = false;
        if (f.wetFraction <= 0f) { f.lift = f.drag = Vector3.zero; f.flowSpeed = 0f; return; }

        // the wet part of the blade, measured from its tip (a raised board is its lower part, moved up)
        float wetShare = down * f.wetFraction, wetSpan = f.span * wetShare;
        float wetArea = f.AreaBelow(wetShare), wetChord = wetArea / Mathf.Max(wetSpan, 1e-4f);

        // centre of pressure: quarter chord, middle of the wet part of the span
        Vector3 lowEnd = bot.y <= top.y ? bot : top, highEnd = bot.y <= top.y ? top : bot;
        Vector3 cp = Vector3.Lerp(lowEnd, highEnd, f.wetFraction * 0.5f) + chord * (f.aftTip + f.aftRise * 0.5f * wetShare);

        if (depthDecay && !flat && _waves != null)
        {
            // deep-water orbital velocity falls off as e^(-k·depth); use a typical k of the visible waves
            float depth = Mathf.Max(0f, h - cp.y);
            waterVel *= Mathf.Exp(-depth * 0.6f);
        }

        Vector3 flow = waterVel - _rb.GetPointVelocity(cp);           // water velocity past the foil
        if (f.isRudder) flow *= rudderInflow;
        if (Hydro && f.isRudder)
        {
            _wakeShare = 1f;
            if (downwashGeometry && _wake.sqrMagnitude > 0f && _boardSpan > 0.01f)
            {
                float z = Vector3.Dot(cp - _boardCp, _boardLiftDir), s2 = _boardSpan * _boardSpan;
                _wakeShare = s2 / (s2 + z * z);
            }
            flow += _wake * _wakeShare;
        }

        // the water the foil would have to push aside when accelerated across itself: a flat strip, ρπc²/4 per metre,
        // less for a short span
        if (Hydro && foilAddedMass)
        {
            if (_added == null) _added = GetComponent<AddedMass>();
            if (_added != null)
            {
                float ratio = wetChord / Mathf.Max(wetSpan, 0.05f);
                _added.AddAlong(cp, normal, Physical.WaterDensity * Mathf.PI * 0.25f * wetChord * wetChord * wetSpan / Mathf.Sqrt(1f + ratio * ratio));
            }
        }
        flow = Vector3.ProjectOnPlane(flow, spanDir);                  // spanwise flow makes no lift
        float U = flow.magnitude;
        f.flowSpeed = U;
        if (U < 1e-3f) { f.lift = f.drag = Vector3.zero; f.angleOfAttackDeg = 0f; return; }
        Vector3 fd = flow / U;

        float alpha = Mathf.Atan2(Vector3.Dot(fd, normal), Vector3.Dot(fd, chord)); // -π..π
        if (Hydro && (zeroLiftLeeway || ZeroLiftLeewayOn) && Mathf.Abs(alpha) < Mathf.PI * 0.5f) alpha += ZeroLiftShift(normal);
        f.angleOfAttackDeg = alpha * Mathf.Rad2Deg;
        bool astern = asternFlow && Mathf.Abs(alpha) > Mathf.PI * 0.5f;   // the trailing edge leads
        if (astern) cp += chord * (0.5f * wetChord);                       // quarter chord from the front -> from the back
        float arWet = wetSpan * wetSpan / Mathf.Max(wetArea, 1e-5f) * f.endPlate;
        float arDown = span * span / Mathf.Max(f.AreaBelow(down), 1e-5f) * f.endPlate;
        float ar = Hydro ? Mathf.Max(arWet, 0.5f) : Mathf.Max(arDown, 0.1f);
        float gain = Hydro && hullCarryOver && !f.isRudder ? 1f + 1.8f * _hull.FloatingDraft / Mathf.Max(wetSpan, 0.05f) : 1f;
        float spanUp = gain > 1f && carryOverSpan && !CarryOverSpanOff ? 1f + _hull.FloatingDraft / Mathf.Max(wetSpan, 0.05f) : 1f;
        float arInduced = ar * spanUp * spanUp;                          // the induced drag's aspect ratio
        float felt = liftLag && !astern ? LaggedAttack(f, alpha, U, wetChord) : alpha;
        if (!liftLag || astern) f.lagValid = false;
        float cl, cd;
        if (dynamicStall && !astern)
        {
            float steady = SeparationShare(felt, ar);
            if (!f.separationValid) { f.separation = steady; f.separationValid = true; }
            else f.separation += (steady - f.separation) * (1f - Mathf.Exp(-U * Time.fixedDeltaTime / (dynamicStallChords * Mathf.Max(wetChord, 0.02f))));
            Blend(felt, ar, gain, f.separation, out cl, out cd, arInduced);
        }
        else
        {
            f.separationValid = false;
            Coefficients(felt, ar, gain, out cl, out cd, arInduced);
        }
        if (f.isRudder) RudderFlow(f, parent, spanDir, fd, ar, U);

        float q = 0.5f * Physical.WaterDensity * U * U * wetArea;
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
        if (!f.isRudder) { _boardCp = cp; _boardLiftDir = liftDir; _boardSpan = wetSpan; }
        if (Hydro && !f.isRudder && !astern && f.lift.sqrMagnitude > 1e-6f)   // astern, the board's wake goes forward
            _wake = -f.lift.normalized * (U * downwash * 2f * Mathf.Abs(cl) / (Mathf.PI * spanEfficiency * ar));

        if (drawForces)
        {
            Debug.DrawRay(cp, f.lift * 0.002f, Color.green);
            Debug.DrawRay(cp, f.drag * 0.002f, Color.red);
        }
    }

    // The heeled hull's zero-lift leeway as a change of attack (radians) on a foil with this normal: a push towards the low side.
    // Leeway reaches the foil's own plane as leeway × cos(heel), so the shift does too.
    bool _zeroLiftLogged;
    float ZeroLiftShift(Vector3 normal)
    {
        if (_hull == null || _hull.FloatingDraft < 1e-3f) return 0f;
        Vector3 side = _hull.HullSide, low = -Vector3.ProjectOnPlane(side, Vector3.up) * Mathf.Sign(side.y);
        float heel = Mathf.Min(Mathf.Asin(Mathf.Clamp01(Mathf.Abs(side.y))), 30f * Mathf.Deg2Rad);
        float root = 0.405f * _hull.WaterlineBeam / _hull.FloatingDraft * heel;
        if (!_zeroLiftLogged)
        {
            _zeroLiftLogged = true;
            Debug.Log($"FoilForces: zero-lift leeway on, waterline beam {_hull.WaterlineBeam:F3} m, draft {_hull.FloatingDraft:F3} m: " +
                      $"{Mathf.Pow(0.405f * _hull.WaterlineBeam / _hull.FloatingDraft * 20f * Mathf.Deg2Rad, 2f):F2}° at 20° of heel.", this);
        }
        return root * root * Mathf.Deg2Rad * Mathf.Cos(heel) * Mathf.Sign(Vector3.Dot(normal, low));
    }

    // Wagner's lift lag (Jones' approximation, as in Beddoes and Leishman's indicial model): the attack the foil acts on
    // is the attack less two lag states, each set by the change of attack and decaying with the distance travelled in
    // half chords. A step change acts half at once; 90 % after about 13 half chords (2 m for the board).
    float LaggedAttack(Foil f, float alpha, float U, float chord)
    {
        if (!f.lagValid || Mathf.Abs(alpha - f.lastAttack) > 0.5f * Mathf.PI)
        {
            f.lagFast = f.lagSlow = 0f; f.lastAttack = alpha; f.lagValid = true;
            return alpha;
        }
        float ds = 2f * U * Time.fixedDeltaTime / Mathf.Max(chord, 0.02f);
        float change = alpha - f.lastAttack;
        f.lagFast = f.lagFast * Mathf.Exp(-0.3f * ds) + 0.335f * change;
        f.lagSlow = f.lagSlow * Mathf.Exp(-0.0455f * ds) + 0.165f * change;
        f.lastAttack = alpha;
        return alpha - f.lagFast - f.lagSlow;
    }

    // The rudder's flow angle at rudder 0 and its stall attack, for RudderStallRange.
    void RudderFlow(Foil f, Transform parent, Vector3 spanDir, Vector3 fd, float ar, float U)
    {
        Vector3 axis = (f.leTop - f.leBottom).normalized;
        float Attack(float deg)
        {
            Vector3 c = Vector3.ProjectOnPlane(parent.TransformDirection(Quaternion.AngleAxis(-deg, axis) * f.chordDir), spanDir).normalized;
            return Mathf.Atan2(Vector3.Dot(fd, Vector3.Cross(spanDir, c)), Vector3.Dot(fd, c)) * Mathf.Rad2Deg;
        }
        _rudderFlowDeg = Attack(0f);
        _rudderSign = Mathf.DeltaAngle(_rudderFlowDeg, Attack(1f)) >= 0f ? 1f : -1f;
        // the stall: the first peak of this blade's own lift curve (thin-wing slope, then the stall blend), 0.25° steps.
        // Not the curve's highest point: a stubby blade (the rudder half out of the water, aspect ratio about 3) reaches
        // a little more lift as a flat plate near 45°, but there it is mostly drag and brakes the boat.
        float best = stallAngle, most = 0f;
        for (float d = 1f; d <= 40f; d += 0.25f)
        {
            Coefficients(d * Mathf.Deg2Rad, ar, 1f, out float cl, out _);
            if (cl < most) break;
            most = cl; best = d;
        }
        _rudderBestAttack = best;
        // below about 0.3 m/s (0.6 kn) or with the flow from behind, the blade has nothing to stall in
        _rudderFlowValid = U > 0.3f && Mathf.Abs(_rudderFlowDeg) < 90f;
    }

    /// <summary>Angle of attack (degrees) where a foil of effective aspect ratio 'ar' starts to stall: Stall Angle, or with
    /// Section Stall where its attached lift reaches Section Max Lift.</summary>
    public float StallStartDeg(float ar) =>
        sectionStall ? sectionMaxLift / (2f * Mathf.PI * ar / (ar + 2f)) * Mathf.Rad2Deg : stallAngle;

    // Lift and drag coefficients of a symmetric foil, for any angle (flow from behind included).
    void Coefficients(float alpha, float ar, float gain, out float cl, out float cd, float arInduced = 0f) =>
        Blend(alpha, ar, gain, SeparationShare(alpha, ar), out cl, out cd, arInduced);

    // symmetric section: flow from behind behaves like flow from the front (period π)
    static float Fold(float alpha)
    {
        if (alpha > Mathf.PI * 0.5f) return alpha - Mathf.PI;
        if (alpha < -Mathf.PI * 0.5f) return alpha + Mathf.PI;
        return alpha;
    }

    // The steady share of separated flow at this attack: 0 below the stall, 1 from 8° past it.
    float SeparationShare(float alpha, float ar)
    {
        float stallDeg = StallStartDeg(ar);
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(stallDeg, stallDeg + 8f, Mathf.Abs(Fold(alpha)) * Mathf.Rad2Deg));
    }

    // Attached lift and drag blended into the flat plate's by the share of separated flow t.
    // arInduced: the aspect ratio for the induced drag (0 = ar)
    void Blend(float alpha, float ar, float gain, float t, out float cl, out float cd, float arInduced = 0f)
    {
        float a = Fold(alpha);
        float slope = 2f * Mathf.PI * ar / (ar + 2f);
        float most = dynamicMaxLift * sectionMaxLift * gain;   // reached only while the stall is delayed
        float clAtt = Mathf.Clamp(slope * a * gain, -most, most);   // gain: lift carried over by the hull; its induced drag follows
        float cdAtt = zeroLiftDrag + clAtt * clAtt / (Mathf.PI * spanEfficiency * (arInduced > 0f ? arInduced : ar));
        float s = Mathf.Sin(a);
        float clSt = Mathf.Sin(2f * a);
        float cdSt = zeroLiftDrag + 2f * s * s;
        cl = Mathf.Lerp(clAtt, clSt, t);
        cd = Mathf.Lerp(cdAtt, cdSt, t);
    }

    // ---------- rudder and centreboard visuals ----------

    void LateUpdate() { UpdateRudderPose(); UpdateBoardPose(); }

    void UpdateBoardPose()
    {
        foreach (var f in foils)
            if (f != null && f.ready && !f.isRudder)
                f.part.localPosition = f.basePos + (f.leTop - f.leBottom) * Mathf.Clamp(boardUp, 0f, MaxRaise);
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
