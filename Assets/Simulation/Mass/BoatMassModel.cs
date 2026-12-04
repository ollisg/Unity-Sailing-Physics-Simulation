using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gives the boat's single Rigidbody its real mass, centre of mass and inertia tensor every
/// physics step:
///     fixed parts (hull, mast, foils; boxes from their mesh bounds)
///   + the boat's fittings (lines, blocks, tiller, deck fittings: what the parts above leave out)
///   + moving parts (every MassSource under the boat: SailorMassModel, BoomRig)
/// All of it is added up in the boat's own frame, so moving the sailor or swinging the boom
/// moves the centre of mass and changes the inertia, e.g. a hiked sailor makes the boat slower
/// to roll.
///
/// The boat root must have scale (1,1,1): the Rigidbody frame has no scale.
/// </summary>
[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(Rigidbody))]
[DisallowMultipleComponent]
public class BoatMassModel : MonoBehaviour
{
    [Serializable]
    public class FixedPart
    {
        public Transform part;
        [Min(0f)] public float mass;
        [Tooltip("Hollow shell (like the hull): mass sits towards the surface, so more inertia than a solid box.")]
        public bool hollow;
        [Tooltip("Shift of this part's centre of mass from its mesh-bounds centre, in boat axes (m).")]
        public Vector3 comOffset;
    }

    [Tooltip("Hull, mast, centreboard, rudder... Masses are estimates: check them against class data.")]
    public List<FixedPart> fixedParts = new List<FixedPart>();

    [Tooltip("Moving masses. Leave empty to use every MassSource under the boat.")]
    public List<MassSource> movingParts = new List<MassSource>();

    [Tooltip("Spreads a hollow part's mass this much more than a solid box (rough shell factor).")]
    [Min(1f)] public float hollowFactor = 1.6f;

    [Header("Fittings")]
    [Tooltip("Mass the parts above leave out. Day (2017) weighs a Laser without its sail at 79.5 kg; hull, mast, " +
             "foils and boom add up to 73 kg here. 0 = leave out.")]
    [Min(0f)] public float fittingsMass = 6.5f;
    [Tooltip("Where that mass sits, from the middle of the hull mesh: metres aft and metres down. The default is the " +
             "cockpit floor under the centre of buoyancy, so the floating trim stays as it was (assumed).")]
    public Vector2 fittingsAftDown = new Vector2(0.47f, 0.10f);
    [Tooltip("Size of the box the fittings are spread over: across, up, along (m).")]
    public Vector3 fittingsSize = new Vector3(0.6f, 0.1f, 2f);

    [Header("Result (read-only)")]
    [SerializeField] float totalMass;
    [Tooltip("Multiplies the rotational inertia of the whole boat (1 = as computed from the parts). For experiments.")]
    [Min(0.1f)] public float inertiaScale = 1f;
    [SerializeField] Vector3 centerOfMassLocal;
    [SerializeField] Vector3 principalInertia;
    [Tooltip("Whole boat (sailor included): sideways distance of the centre of mass from the hull centreline, m. ≈ 0 at hike 0 with the boom centred; 1 cm ≈ 0.3° of heel.")]
    [SerializeField] float lateralCentreOfMass;

    public float TotalMass => totalMass;
    /// <summary>Centre of the fittings' mass, boat-root local (set in Start).</summary>
    public Vector3 FittingsPositionLocal { get; private set; }
    public Vector3 CenterOfMassLocal => centerOfMassLocal;
    /// <summary>Whole boat's centre of mass from the hull centreline (m, along the hull's side axis).</summary>
    public float LateralCentreOfMass => lateralCentreOfMass;

    Rigidbody _rb;
    HullBuoyancy _hull;
    MassAccumulator _fixed;

    void Reset()
    {
        fixedParts = DefaultFixedParts(transform);
    }

    static List<FixedPart> DefaultFixedParts(Transform root)
    {
        var list = new List<FixedPart>();
        void Add(string name, float mass, bool hollow)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) { list.Add(new FixedPart { part = t, mass = mass, hollow = hollow }); return; }
        }
        Add("Hull1", 59f, true);   // hull
        Add("Mast", 6f, false);    // mast (both sections)
        Add("Cube", 3f, false);    // centreboard
        Add("Cube.001", 2f, false); // rudder blade
        return list;
    }

    void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _hull = GetComponent<HullBuoyancy>();
        if ((transform.lossyScale - Vector3.one).sqrMagnitude > 1e-4f)
            Debug.LogWarning("BoatMassModel: the boat root should have scale (1,1,1).", this);

        if (fixedParts.Count == 0) fixedParts = DefaultFixedParts(transform);
        if (movingParts.Count == 0) movingParts.AddRange(GetComponentsInChildren<MassSource>(true));

        _rb.automaticCenterOfMass = false;
        _rb.automaticInertiaTensor = false;
    }

    void Start()
    {
        // Fixed parts never move relative to the boat, so add them up once.
        // (Start, so BoomRig has already moved the boom and sail out of the way.)
        _fixed = new MassAccumulator();
        foreach (var fp in fixedParts)
        {
            if (fp.part == null || fp.mass <= 0f) continue;
            var mf = fp.part.GetComponent<MeshFilter>();
            Vector3 centreW, size;
            Quaternion rotW = fp.part.rotation;
            if (mf != null && mf.sharedMesh != null)
            {
                Bounds b = mf.sharedMesh.bounds;
                centreW = fp.part.TransformPoint(b.center);
                size = Vector3.Scale(b.size, fp.part.lossyScale);
                size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            }
            else
            {
                centreW = fp.part.position;
                size = Vector3.one * 0.1f;
            }

            Quaternion inv = Quaternion.Inverse(transform.rotation);
            Vector3 centre = inv * (centreW - transform.position) + fp.comOffset;
            Sym3 spread = MassAccumulator.BoxSpread(size, inv * rotW, fp.hollow ? hollowFactor : 1f);
            _fixed.Add(fp.mass, centre, spread);
        }
        AddFittings();
        Apply();
    }

    void AddFittings()
    {
        Transform hull = null, board = null, rudder = null;
        foreach (var fp in fixedParts)
        {
            if (fp.part == null) continue;
            if (fp.hollow && hull == null) hull = fp.part;
            if (fp.part.name == "Cube") board = fp.part;
            if (fp.part.name == "Cube.001") rudder = fp.part;
        }
        if (fittingsMass <= 0f || hull == null) return;
        var mf = hull.GetComponent<MeshFilter>();
        Vector3 centreW = mf != null && mf.sharedMesh != null ? hull.TransformPoint(mf.sharedMesh.bounds.center) : hull.position;
        // aft = from the centreboard towards the rudder (both on the centreline)
        Vector3 aft = -transform.forward;
        if (board != null && rudder != null)
        {
            Vector3 d = Vector3.ProjectOnPlane(Centre(rudder) - Centre(board), transform.up);
            if (d.sqrMagnitude > 1e-4f) aft = d.normalized;
        }
        Quaternion inv = Quaternion.Inverse(transform.rotation);
        Vector3 at = inv * (centreW + aft * fittingsAftDown.x - transform.up * fittingsAftDown.y - transform.position);
        FittingsPositionLocal = at;
        Quaternion along = Quaternion.LookRotation(inv * -aft, Vector3.up);
        _fixed.Add(fittingsMass, at, MassAccumulator.BoxSpread(fittingsSize, along, 1f));
    }

    static Vector3 Centre(Transform t)
    {
        var mf = t.GetComponent<MeshFilter>();
        return mf != null && mf.sharedMesh != null ? t.TransformPoint(mf.sharedMesh.bounds.center) : t.position;
    }

    void FixedUpdate()
    {
        using (PerfMarkers.MassFixed.Auto()) Apply();
    }

    void Apply()
    {
        var acc = _fixed;
        Vector3 pos = transform.position;
        Quaternion rot = transform.rotation;
        foreach (var src in movingParts)
            if (src != null && src.isActiveAndEnabled) src.Accumulate(ref acc, pos, rot);

        if (acc.mass <= 0f) return;

        acc.InertiaAboutCenter().Eigen(out Vector3 values, out Quaternion axes);
        values = new Vector3(Mathf.Max(values.x, 1e-3f), Mathf.Max(values.y, 1e-3f), Mathf.Max(values.z, 1e-3f));

        _rb.mass = acc.mass;
        _rb.centerOfMass = acc.CenterOfMass;
        _rb.inertiaTensor = values * Mathf.Max(inertiaScale, 0.1f);
        _rb.inertiaTensorRotation = axes;

        totalMass = acc.mass;
        centerOfMassLocal = acc.CenterOfMass;
        principalInertia = values;
        if (_hull != null && _hull.AxesReady)
            lateralCentreOfMass = _hull.LateralOffsetOf(transform.TransformPoint(acc.CenterOfMass));
    }

    void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying || _rb == null) return;
        Vector3 c = _rb.worldCenterOfMass;
        Gizmos.color = Color.magenta;
        Gizmos.DrawSphere(c, 0.06f);
        Quaternion r = transform.rotation * _rb.inertiaTensorRotation;
        Gizmos.color = Color.red;   Gizmos.DrawLine(c, c + r * Vector3.right * 0.5f);
        Gizmos.color = Color.green; Gizmos.DrawLine(c, c + r * Vector3.up * 0.5f);
        Gizmos.color = Color.blue;  Gizmos.DrawLine(c, c + r * Vector3.forward * 0.5f);
    }
}
