using UnityEngine;

/// <summary>
/// Wind drag on everything that is not the sail: the hull above the water, the mast and the sailor. Each is a drag area
/// (drag coefficient x projected area) in the apparent wind at its own height:
///     F = ½ ρ V² · CdA,   along the apparent wind
/// and between wind from ahead (or astern) and from abeam   CdA = front + (side − front)·|sin β|   (Day 2017 section 2.5,
/// stated there for the hull; using it for the sailor too is assumed).
///
/// - Hull topsides: front area = beam x freeboard, side area = length x (freeboard + ½ beam · C_WP · sin heel), centre
///   of effort 0.66 of that height above the water (Day 2017 section 2.5, after ORC). Cd 0.816 (ORC VPP 2023, table
///   5.10). Freeboard, length and beam are measured from the hull mesh.
/// - Mast: the bare part below the boom (Cd 0.8) and the sleeved part above it (Cd 0.15), each acting at its middle
///   (Day 2017). Only upwind: off the wind the sail's wind tunnel data already contain the mast, so it fades out between
///   60 and 120° of apparent wind (the fade is assumed).
/// - Sailor: body surface after DuBois, frontal and side areas and drag coefficients after Penwarden et al. (1978), less
///   10 % for clothing and 20 % for sitting in the cockpit (Day 2017). Day does not say which way the sailor faces; with
///   Sailor Faces Across (default since 2026-12-07; assumed) the sailor sits on the side deck facing across the boat, so
///   wind from ahead meets the side of the body and wind from abeam the front or back. Off: the front faces the bow.
///   Ducking (2026-12-18): while the sailor crouches under the boom in a tack, the area times Duck Factor (assumed 0.5).
/// The sheet, boom, rigging lines and the wind shadows between the parts are left out.
/// Hull Cross Flow (off; diagnostic): the topsides instead as a long body, each wind component on its own area,
///     F_along = ½ ρ Cd A_front u|u|,   F_across = ½ ρ Cd A_side w|w|,   u, w = apparent wind along and across the hull,
/// so at small angles the side area counts with sin² β and pushes mostly sideways (cross-flow principle; not measured).
/// Wind Slows Near Water (on since 2026-12-23, author's choice): the true wind at each part's own height on the logarithmic profile of the wind over the sea,
///     W(h) = W · ln(h / z0) / ln(h_ref / z0),   z0 = 0.0002 m (open sea, textbook), h_ref = the sail's centre of effort (2.8 m, ILCA),
/// so the sail keeps the stated wind and only hull, mast and sailor meet less. The boat's own speed is not scaled.
/// </summary>
[DefaultExecutionOrder(-35)]
[RequireComponent(typeof(Rigidbody))]
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Windage")]
public class Windage : MonoBehaviour
{
    [Tooltip("Off: no wind drag on hull, mast and sailor (the earlier model).")]
    public bool apply = true;

    [Header("Hull topsides")]
    [Min(0f)] public float hullCd = 0.816f;
    [Tooltip("Waterplane area / (waterline length x beam), used for the extra side area when heeled.")]
    [Range(0.5f, 1f)] public float waterplaneCoefficient = 0.73f;
    [Tooltip("Off (default): Day's blend of front and side area by |sin β|, all along the apparent wind. On: the wind along " +
             "the hull meets the front area and the wind across it the side area, each pushing its own way (cross-flow; " +
             "a diagnostic to bracket the hull's share, not measured).")]
    public bool hullCrossFlow;

    [Header("Wind near the water")]
    [Tooltip("On (default since 2026-12-23): hull, mast and sailor meet the slower wind of their own height (logarithmic profile over " +
             "the sea); the sail keeps the stated wind. Off: the same wind at every height, as in Day (2017).")]
    public bool windSlowsNearWater = true;
    [Tooltip("Height the stated wind belongs to (m). 0 = the sail's centre of effort, worked out from this boat's boom height and mast.")]
    [Min(0f)] public float windReferenceHeight;
    [Tooltip("Roughness length of the sea surface (m): 0.0002 open sea (textbook); ORC's VPP uses 0.005 since 2022, 0.001 before.")]
    [Min(1e-5f)] public float seaRoughness = 0.0002f;

    [Header("Mast")]
    [Min(0f)] public float bareCd = 0.8f;
    [Min(0f)] public float sleeveCd = 0.15f;
    [Tooltip("Bare mast between the deck and the boom (m, from the model).")]
    [Min(0f)] public float bareLength = 0.64f;
    [Min(0f)] public float bareDiameter = 0.0635f;
    [Min(0f)] public float sleeveDiameter = 0.057f;
    [Tooltip("Apparent wind angles over which the mast's own drag fades out (degrees).")]
    public Vector2 mastFade = new Vector2(60f, 120f);

    [Header("Sailor")]
    [Min(1f)] public float sailorHeight = 1.829f;
    [Min(0f)] public float frontalCd = 1.075f;
    [Min(0f)] public float sideCd = 0.954f;
    [Tooltip("Share of the drag left after allowing for clothing and for sitting in the cockpit.")]
    [Range(0f, 1f)] public float clothingFactor = 0.9f;
    [Range(0f, 1f)] public float shelterFactor = 0.8f;
    [Tooltip("On: the sailor sits facing across the boat (hiking), so wind from ahead meets the side of the body. " +
             "Off: the sailor faces the bow (the model before 2026-12-07).")]
    public bool sailorFacesAcross = true;
    [Tooltip("Share of the sailor's drag area left when ducking under the boom in a tack (0.5, assumed 2026-12-18: a crouched " +
             "body shows about half the area of one sitting up; not measured for a sailor). Used only while Duck is set.")]
    [Range(0f, 1f)] public float duckFactor = 0.5f;
    /// <summary>How far the sailor is ducked under the boom, 0 (sitting or hiking) to 1 (crouched), set each step by
    /// whoever sails the boat (the tack test's sailor in the turn); 0 if nobody sets it.</summary>
    [System.NonSerialized] public float duck;

    [Header("Read-only")]
    [SerializeField] float hullFreeboard;
    [SerializeField] float hullLength, hullBeam;
    [SerializeField] float hullDrag, mastDrag, sailorDrag;
    [SerializeField] float driveForce, sideForce;

    /// <summary>Total windage force this physics step (N, world).</summary>
    public Vector3 Force { get; private set; }
    /// <summary>Its part along the boat's heading (negative = holding the boat back) and across it (N).</summary>
    public float DriveForce => driveForce;
    public float SideForce => sideForce;

    Rigidbody _rb;
    HullBuoyancy _hull;
    BoomRig _rig;
    SailorMassModel _sailor;
    Vector3 _midshipL;    // middle of the hull, boat-root local
    float _mastAbove;     // mast length above the boom
    float _waterlineY, _refHeight = 2.8f;   // the floating waterline at the start (world y); height above it where the stated wind blows
    bool _ready;

    void Start()
    {
        _rb = GetComponent<Rigidbody>();
        _hull = GetComponent<HullBuoyancy>();
        _rig = GetComponentInChildren<BoomRig>(true);
        _sailor = GetComponentInChildren<SailorMassModel>(true);
        if (_hull == null || _hull.hull == null || _hull.hull.sharedMesh == null || !_hull.AxesReady) return;
        MeasureHull();
        MeasureMast();
        if (windReferenceHeight > 0f) _refHeight = windReferenceHeight;
        else if (_rig != null && _rig.Pivot != null) _refHeight = Mathf.Max(_rig.Pivot.position.y - _waterlineY + _rig.wing.centreHeight * _mastAbove, 0.5f);
        _ready = true;
        Debug.Log($"Windage: hull freeboard {hullFreeboard * 100f:F1} cm average, length {hullLength:F2} m, beam {hullBeam:F2} m; " +
                  $"mast {_mastAbove:F2} m above the boom; sailor drag area {SailorArea(0f):F2} m² from ahead, {SailorArea(90f):F2} m² from abeam; " +
                  $"the stated wind blows {_refHeight:F2} m above the water.", this);
    }

    // Average freeboard = side-view area of the hull above its floating waterline / its length.
    void MeasureHull()
    {
        Transform t = _hull.hull.transform;
        Mesh mesh = _hull.hull.sharedMesh;
        Vector3[] v = mesh.vertices;
        Vector3 fwd = _hull.HullForward, side = _hull.HullSide;
        var w = new Vector3[v.Length];
        float u0 = float.MaxValue, u1 = float.MinValue, s0 = float.MaxValue, s1 = float.MinValue, low = float.MaxValue, high = float.MinValue;
        for (int i = 0; i < v.Length; i++)
        {
            w[i] = t.TransformPoint(v[i]);
            float u = Vector3.Dot(w[i], fwd), s = Vector3.Dot(w[i], side);
            u0 = Mathf.Min(u0, u); u1 = Mathf.Max(u1, u); s0 = Mathf.Min(s0, s); s1 = Mathf.Max(s1, s);
            low = Mathf.Min(low, w[i].y); high = Mathf.Max(high, w[i].y);
        }
        float waterline = low + _hull.FloatingDraft;
        _waterlineY = waterline;
        var us = new float[v.Length]; var hs = new float[v.Length];
        for (int i = 0; i < v.Length; i++) { us[i] = Vector3.Dot(w[i], fwd); hs[i] = Mathf.Max(w[i].y, waterline); }
        const int N = 80;
        var cuts = new System.Collections.Generic.List<Vector2>();
        float du = (u1 - u0) / N, area = 0f;
        for (int k = 0; k < N; k++)
        {
            FoilForces.Slice(hs, us, mesh.triangles, u0 + (k + 0.5f) * du, cuts, out float covered, out _);
            area += covered * du;
        }
        hullLength = u1 - u0; hullBeam = s1 - s0;
        hullFreeboard = area / Mathf.Max(hullLength, 0.1f);
        Vector3 mid = _hull.CentrelinePointWorld;
        mid += fwd * (0.5f * (u0 + u1) - Vector3.Dot(mid, fwd));
        _midshipL = transform.InverseTransformPoint(mid);
    }

    void MeasureMast()
    {
        _mastAbove = 5.2f;
        if (_rig == null || _rig.Pivot == null || _rig.mast == null) return;
        var mf = _rig.mast.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;
        float top = 0f;
        foreach (var p in mf.sharedMesh.vertices)
            top = Mathf.Max(top, Vector3.Dot(_rig.mast.TransformPoint(p) - _rig.Pivot.position, _rig.Pivot.up));
        if (top > 1f) _mastAbove = top;
    }

    /// <summary>The sailor's drag area (m²) with the wind β degrees off the bow.</summary>
    public float SailorArea(float betaDeg)
    {
        float weight = (_sailor != null ? _sailor.bodyMass : 80f) * Physical.Gravity;
        float skin = 0.0769f * Mathf.Pow(weight, 0.425f) * Mathf.Pow(sailorHeight, 0.725f);   // DuBois & DuBois
        float front = 0.326f * skin * frontalCd, abeam = 0.219f * skin * sideCd;
        float area = sailorFacesAcross ? Blend(abeam, front, betaDeg) : Blend(front, abeam, betaDeg);
        return area * clothingFactor * shelterFactor * Mathf.Lerp(1f, duckFactor, Mathf.Clamp01(duck));
    }

    static float Blend(float front, float abeam, float betaDeg)
    {
        float b = betaDeg * Mathf.Deg2Rad;
        return front + (abeam - front) * Mathf.Abs(Mathf.Sin(b));
    }

    void FixedUpdate()
    {
        Force = Vector3.zero;
        hullDrag = mastDrag = sailorDrag = driveForce = sideForce = 0f;
        var weather = WeatherController.Instance;
        if (!apply || !_ready || _rb.isKinematic || weather == null) return;
        float water = _hull.WaterLevel;
        Vector3 bow = Vector3.ProjectOnPlane(_hull.HullForward, Vector3.up).normalized;

        // hull
        float lift = 0.5f * hullBeam * waterplaneCoefficient * Mathf.Abs(Mathf.Sin(_hull.HeelDeg * Mathf.Deg2Rad));
        Vector3 at = transform.TransformPoint(_midshipL);
        at.y = water + 0.66f * (hullFreeboard + lift);
        Apparent(weather, water, at, bow, out Vector3 v, out float beta, out float dry);
        if (hullCrossFlow)
        {
            Vector3 side = Vector3.Cross(Vector3.up, bow);
            float u = Vector3.Dot(v, bow), w = Vector3.Dot(v, side), q = 0.5f * Physical.AirDensity * hullCd * dry;
            hullDrag = PushForce(at, bow * (q * hullBeam * hullFreeboard * u * Mathf.Abs(u))
                                   + side * (q * hullLength * (hullFreeboard + lift) * w * Mathf.Abs(w)));
        }
        else hullDrag = Push(at, v, dry, hullCd * Blend(hullBeam * hullFreeboard, hullLength * (hullFreeboard + lift), beta));

        // sailor
        if (_sailor != null)
        {
            at = _sailor.WorldCenterOfMass;
            Apparent(weather, water, at, bow, out v, out beta, out dry);
            sailorDrag = Push(at, v, dry, SailorArea(beta));
        }

        // mast: the wind across it, below and above the boom
        if (_rig != null && _rig.Pivot != null)
        {
            Vector3 axis = _rig.Pivot.up;
            for (int part = 0; part < 2; part++)
            {
                float length = part == 0 ? bareLength : _mastAbove;
                at = _rig.Pivot.position + axis * (part == 0 ? -0.5f * length : 0.5f * length);
                Apparent(weather, water, at, bow, out v, out beta, out dry);
                float upwind = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(mastFade.x, mastFade.y, beta));
                float cda = part == 0 ? bareCd * bareDiameter * length : sleeveCd * sleeveDiameter * length;
                mastDrag += Push(at, Vector3.ProjectOnPlane(v, axis), dry * upwind, cda);
            }
        }

        driveForce = Vector3.Dot(Force, bow);
        sideForce = Vector3.Dot(Force, Vector3.Cross(Vector3.up, bow));
    }

    // The apparent wind at a point, its angle off the bow (0 = from ahead, 180 = from astern) and how far out of the water.
    void Apparent(WeatherController weather, float water, Vector3 at, Vector3 bow, out Vector3 v, out float beta, out float dry)
    {
        float height = at.y - water;
        dry = Mathf.Clamp01(height / 0.15f);
        float share = windSlowsNearWater ? Mathf.Log(Mathf.Max(height, 0.05f) / seaRoughness) / Mathf.Log(_refHeight / seaRoughness) : 1f;
        v = share * weather.WindVector - _rb.GetPointVelocity(at);
        v.y = 0f;
        beta = v.sqrMagnitude > 1e-4f ? Vector3.Angle(-v, bow) : 0f;
    }

    float Push(Vector3 at, Vector3 v, float share, float dragArea)
        => PushForce(at, v * (0.5f * Physical.AirDensity * v.magnitude * dragArea * share));

    float PushForce(Vector3 at, Vector3 f)
    {
        if (float.IsNaN(f.x + f.y + f.z) || float.IsInfinity(f.sqrMagnitude) || f == Vector3.zero) return 0f;
        _rb.AddForceAtPosition(f, at);
        Force += f;
        return f.magnitude;
    }
}
