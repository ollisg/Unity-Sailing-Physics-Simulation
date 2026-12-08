using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gives the boat's single Rigidbody its real mass, centre of mass and inertia tensor every
/// physics step:
///     fixed parts (the hull as a shell over its mesh; mast and foils as boxes from their mesh bounds)
///   + the boat's fittings (lines, blocks, tiller, deck fittings: what the parts above leave out)
///   + moving parts (every MassSource under the boat: SailorMassModel, BoomRig)
/// All of it is added up in the boat's own frame, so moving the sailor or swinging the boom
/// moves the centre of mass and changes the inertia, e.g. a hiked sailor makes the boat slower
/// to roll.
///
/// The Rigidbody only sees a mass and an inertia that change when the sailor moves. Sailor
/// Reaction (off by default) puts the momentum of that movement back as a force and a torque.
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

    [Tooltip("Hollow parts get the inertia of a shell of even thickness over their mesh (geometry only; the centre of mass " +
             "stays where the box put it). Off = the box with Hollow Factor, as before.")]
    public bool hollowAsMeshShell = true;
    [Tooltip("Only used with Hollow As Mesh Shell off: spreads a hollow part's mass this much more than a solid box (rough shell factor).")]
    [Min(1f)] public float hollowFactor = 1.6f;

    [Header("Sailor's movement")]
    [Tooltip("When the sailor moves in the boat, push the boat the other way (force and torque that keep the momentum of " +
             "boat and sailor together). Off (default) = the mass just moves. Off until the sailors steering the tests, who move " +
             "instantly, can cope with it: with it on they roll the boat hard downwind and out of a tack.")]
    public bool sailorReaction;
    [Tooltip("The sailor's speed in the boat is smoothed over this time (s): the pose is updated once a frame, not every " +
             "physics step. The total push is the same.")]
    [Min(0f)] public float reactionSmoothing = 0.1f;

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
    [Tooltip("The force (N) and torque (N·m) of the sailor's movement on the boat, this step.")]
    [SerializeField] float reactionForceN;
    [SerializeField] float reactionTorqueNm;

    /// <summary>Force of the sailor's movement on the boat this step (N, world).</summary>
    public Vector3 SailorReactionForce { get; private set; }
    /// <summary>Torque of the sailor's movement on the boat this step, about the centre of mass (N·m, world).</summary>
    public Vector3 SailorReactionTorque { get; private set; }

    public float TotalMass => totalMass;
    /// <summary>Centre of the fittings' mass, boat-root local (set in Start).</summary>
    public Vector3 FittingsPositionLocal { get; private set; }
    public Vector3 CenterOfMassLocal => centerOfMassLocal;
    /// <summary>Whole boat's centre of mass from the hull centreline (m, along the hull's side axis).</summary>
    public float LateralCentreOfMass => lateralCentreOfMass;

    Rigidbody _rb;
    HullBuoyancy _hull;
    MassAccumulator _fixed, _all;
    SailorMassModel _sailor;

    // the sailor's movement at the last step: position and smoothed speed (boat frame), momenta, inertia
    bool _moving;
    Vector3 _sailorAt, _sailorSpeed, _recoil, _spin;
    Sym3 _sailorInertia;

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
        foreach (var src in movingParts) if (src is SailorMassModel sm) { _sailor = sm; break; }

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
            Sym3 spread = fp.hollow && hollowAsMeshShell && mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable
                ? MeshShell(fp, mf, inv)
                : MassAccumulator.BoxSpread(size, inv * rotW, fp.hollow ? hollowFactor : 1f);
            _fixed.Add(fp.mass, centre, spread);
        }
        AddFittings();
        Apply();
        Debug.Log($"BoatMassModel: {totalMass:F1} kg, principal inertia ({principalInertia.x:F1}, {principalInertia.y:F1}, " +
                  $"{principalInertia.z:F1}) kg·m², axes rotated {_rb.inertiaTensorRotation.eulerAngles}; hollow parts as " +
                  (hollowAsMeshShell ? "mesh shells" : $"boxes x {hollowFactor:F1}") +
                  $", sailor reaction {(sailorReaction ? "on" : "off")}.", this);
    }

    Sym3 MeshShell(FixedPart fp, MeshFilter mf, Quaternion toBoat)
    {
        Vector3[] v = mf.sharedMesh.vertices;
        for (int i = 0; i < v.Length; i++) v[i] = toBoat * (fp.part.TransformPoint(v[i]) - transform.position);
        Sym3 spread = MassAccumulator.ShellSpread(v, mf.sharedMesh.triangles, out Vector3 centroid, out float area);
        Vector3 box = toBoat * (fp.part.TransformPoint(mf.sharedMesh.bounds.center) - transform.position);
        Debug.Log($"BoatMassModel: {fp.part.name} as a shell: {area:F2} m², {fp.mass / Mathf.Max(area, 1e-3f):F1} kg/m², own inertia " +
                  $"about the boat's x, y, z ({fp.mass * (spread.yy + spread.zz):F1}, {fp.mass * (spread.xx + spread.zz):F1}, " +
                  $"{fp.mass * (spread.xx + spread.yy):F1}) kg·m², shell centroid {centroid - box} m from the box centre (not applied).", this);
        return spread;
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
        using (PerfMarkers.MassFixed.Auto()) { Apply(); ReactToSailor(); }
    }

    // The Rigidbody keeps its velocity and spin when the centre of mass and the inertia are changed under it, so a sailor
    // who moves would pull no weight against the boat. For boat and sailor together momentum can only be changed from
    // outside, which makes the boat's own velocity pick up -d(centre of mass in the boat)/dt, and its angular momentum
    // give up what the movement carries. The sailor is taken as one mass moving against the rest of the boat (limbs turning
    // about their own centre are left out). AddedMass runs after this, so the water the boat drags along is included.
    void ReactToSailor()
    {
        SailorReactionForce = SailorReactionTorque = Vector3.zero;
        reactionForceN = reactionTorqueNm = 0f;
        float dt = Time.fixedDeltaTime;
        if (!sailorReaction || _sailor == null || !_sailor.isActiveAndEnabled || _rb.isKinematic || dt <= 0f)
        {
            _moving = false;
            return;
        }
        MassAccumulator sailor = _sailor.LastInFrame;
        float m = sailor.mass, total = _all.mass, rest = total - m;
        if (m <= 0f || rest <= 0f) { _moving = false; return; }

        Vector3 at = sailor.CenterOfMass;
        Vector3 from = at - (_all.firstMoment - sailor.firstMoment) / rest;       // from the rest of the boat to the sailor
        float reduced = m * rest / total;
        Sym3 apart = Sym3.Identity(from.sqrMagnitude) - Sym3.Outer(from);
        Sym3 inertia = sailor.InertiaAboutCenter() + apart * reduced;             // the part of the boat's inertia the sailor moves

        // a jump of more than 5 m/s is the sailor being placed somewhere, not moving
        if (!_moving || (at - _sailorAt).magnitude > 5f * dt)
        {
            _moving = true;
            _sailorAt = at; _sailorSpeed = _recoil = _spin = Vector3.zero; _sailorInertia = inertia;
            return;
        }
        _sailorSpeed = Vector3.Lerp(_sailorSpeed, (at - _sailorAt) / dt, dt / (reactionSmoothing + dt));

        Quaternion rot = _rb.rotation;
        Vector3 recoil = rot * (_sailorSpeed * (m / total));                      // speed of the centre of mass in the boat, world
        Vector3 spin = Vector3.Cross(from, _sailorSpeed) * reduced;               // angular momentum of the movement, boat frame
        Vector3 w = Quaternion.Inverse(rot) * _rb.angularVelocity;
        Sym3 change = inertia - _sailorInertia;
        Vector3 changeW = new Vector3(change.xx * w.x + change.xy * w.y + change.xz * w.z,
                                      change.xy * w.x + change.yy * w.y + change.yz * w.z,
                                      change.xz * w.x + change.yz * w.y + change.zz * w.z);

        SailorReactionForce = (recoil - _recoil) * (-total / dt);
        SailorReactionTorque = rot * (changeW + spin - _spin + Vector3.Cross(w, spin) * dt) * (-1f / dt);
        _sailorAt = at; _recoil = recoil; _spin = spin; _sailorInertia = inertia;

        _rb.AddForce(SailorReactionForce);
        _rb.AddTorque(SailorReactionTorque);
        reactionForceN = SailorReactionForce.magnitude;
        reactionTorqueNm = SailorReactionTorque.magnitude;
    }

    void Apply()
    {
        var acc = _fixed;
        Vector3 pos = transform.position;
        Quaternion rot = transform.rotation;
        foreach (var src in movingParts)
            if (src != null && src.isActiveAndEnabled) src.Accumulate(ref acc, pos, rot);

        if (acc.mass <= 0f) return;
        _all = acc;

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
