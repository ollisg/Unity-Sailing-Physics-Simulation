using UnityEngine;

/// <summary>
/// Swings the boom and sail around the mast with their own dynamics, and reports their mass
/// to BoatMassModel.
///
/// The boom angle θ is one degree of freedom, integrated here every physics step:
///     I θ̈ = τ_inertial + τ_wind + τ_aero + τ_push − c θ̇ − k θ̇|θ̇|
/// - I            boom + sail inertia about the mast axis (from their mass and geometry)
/// - τ_inertial   what the boat's motion does to the boom in the boat's frame: gravity when
///                heeled, the boat's acceleration, turning (centrifugal) and Coriolis forces.
/// - τ_wind       the wind on the sail: from the wing model (SailWing, switch Use Wing Sail in Simulation Settings; it also gives
///                the force on the boat, which SailCloth applies), else an optional flat-plate placeholder
/// - τ_aero       set from outside by the future sail script (aeroTorque)
/// - τ_push       the sailor's hand holding the boom out (Push To, backing the sail), at most Push Max Torque
/// - damping      friction at the gooseneck (c) and air resistance of the swinging sail (k)
/// The mainsheet limits |θ| to sheetMaxAngle; hitting it bounces with stopRestitution.
/// The boat takes minus the change of the boom's swing momentum (Reaction With Wing), so a freely swinging boom does not
/// turn the boat and a boom hitting the sheet kicks it.
///
/// θ = 0 is the boom as modelled (on the centreline); positive θ swings it to the boat's +X side.
/// At start the boom and sail are moved under a new "BoomPivot" object at the gooseneck,
/// which is the transform that rotates.
/// </summary>
[DefaultExecutionOrder(-200)]
[DisallowMultipleComponent]
public class BoomRig : MassSource
{
    [Header("Parts (found by name under the boat if empty)")]
    public Rigidbody boat;
    public Transform boom;
    public Transform sail;
    public Transform mast;
    [Tooltip("Optional. Leave empty to use the boom end closest to the mast.")]
    public Transform gooseneck;
    [Tooltip("Simulate the sail as cloth (SailCloth) instead of turning it as one rigid piece.")]
    public bool useSailCloth = true;
    [Tooltip("Turn the mast with the boom and sail, around the lower mast's axis. The ILCA mast is " +
             "unstayed and round, so it rotates freely in its step and its bend always follows the sail.")]
    public bool rotateMast = true;
    [Tooltip("Other parts that turn with the mast (found by name: MastCurve).")]
    public Transform[] rotateWithMast;

    [Header("Mass (estimates: check against class data)")]
    [Min(0f)] public float boomMass = 3f;
    [Min(0f)] public float sailMass = 2.5f;

    [Header("Mainsheet")]
    [Tooltip("How far the boom may swing out from the centreline, either side (degrees).")]
    [Range(0f, 90f)] public float sheetMaxAngle = 30f;
    [Tooltip("Bounce when the boom hits the sheet limit (0 = stops dead, 1 = full bounce).")]
    [Range(0f, 1f)] public float stopRestitution = 0.15f;
    [Tooltip("Hits slower than this (degrees per second) don't bounce: the boom just rests on the sheet.")]
    [Min(0f)] public float minBounceSpeed = 30f;

    [Header("Display")]
    [Tooltip("Draw the boom between the last two physics steps (like Rigidbody interpolation), " +
             "so it moves smoothly when the frame rate and physics rate differ.")]
    public bool interpolate = true;

    [Header("Damping")]
    [Tooltip("Gooseneck friction, N·m per rad/s.")]
    [Min(0f)] public float pivotFriction = 1f;
    [Tooltip("Air resistance of the sail swinging, N·m per (rad/s)².")]
    [Min(0f)] public float airDamping = 4f;

    [Header("Simple wind (placeholder until the sail force model)")]
    public bool simpleWindTorque = true;
    [Tooltip("Area the sail force coefficients multiply (m²). Simulation Settings > Sail Area sets it when Play starts: the " +
             "cloth area from the class sail plan (8.35) or the 7.06 m² triangle used before 2026-12-10.")]
    [Min(0f)] public float sailArea = ClothArea;
    /// <summary>The class's nominal sail area: the triangle luff 5.12 m × foot 2.75 m / 2 (m²). The wind tunnel's reference area.</summary>
    public const float TriangleArea = 7.06f;
    /// <summary>The sail's cloth area with its roach (m²), by Simpson's rule over the class sail plan's widths at a quarter,
    /// half and three quarters of the leech (2.345, 1.76, 0.99 m; ILCA class rules). Measured from the plan; the sim's sail
    /// mesh is 8.08 m², Day (2017) uses 7.06 / 0.85 = 8.31.</summary>
    public const float ClothArea = 8.35f;
    [Tooltip("Normal force coefficient of the sail when side-on to the wind (flat plate ≈ 1.2).")]
    [Min(0f)] public float maxNormalCoefficient = 1.2f;

    [Header("Sail force")]
    [Tooltip("The sail as one cambered wing: its force on the boat and its torque on the boom.")]
    public SailWing wing = new SailWing();

    [Header("Coupling")]
    [Tooltip("Push the boat back when the boom's swing speeds up or slows down (Newton's third law). " +
             "Without the wing model, only used when simple wind is off; with it, see Reaction With Wing.")]
    public bool applyReactionTorque = true;
    [Tooltip("With the wing model, SailCloth puts the whole sail force on the boat at the centre of effort. On: the boom also " +
             "pushes the boat back by the change of its own swing (angular and linear momentum relative to the boat), so " +
             "while it swings freely the sail's turn goes into the boom, and hitting the sheet kicks the boat. " +
             "Off: no push back (the behaviour before 2026-12-05).")]
    public bool reactionWithWing = true;

    /// <summary>Torque about the mast from the sail model, N·m, positive = increases θ.</summary>
    [System.NonSerialized] public float aeroTorque;

    [Header("Sailor pushing the boom (backing the sail)")]
    [Tooltip("Boom angle the sailor's hand is holding the boom at, degrees, + = towards the boat's +X side. NaN = hands off. " +
             "Set by Boat Controls while a push key is held. Pushed out on the side the wind comes from, the sail is backed: " +
             "the wind pushes on its other face, the boat goes backwards and its bow turns towards the boom's side, which " +
             "gets a boat out of irons. The sheet still limits the angle (Boat Controls eases it).")]
    [System.NonSerialized] public float pushToDeg = float.NaN;
    [Tooltip("Largest torque the sailor's arm puts on the boom about the mast (N·m). Assumed: about 200 N pushed by one hand " +
             "about 1 m behind the gooseneck. The push is a force between boat and boom, so the boat takes it back (through " +
             "the change of the boom's swing, Reaction With Wing).")]
    [Min(0f)] public float pushMaxTorque = 200f;
    [Tooltip("How stiffly the hand holds the boom at Push To (N·m per radian) and its damping (N·m·s per radian). Chosen, " +
             "so the boom gets there in about half a second without bouncing.")]
    [Min(0f)] public float pushStiffness = 800f;
    [Min(0f)] public float pushDamping = 150f;
    /// <summary>Torque the sailor's hand put on the boom this step (N·m, + = increases the signed boom angle).</summary>
    public float PushTorque { get; private set; }

    [Header("State (read-only)")]
    [SerializeField] float angleDeg;
    [SerializeField] float angularSpeedDeg;
    [SerializeField] float inertiaAboutMast;
    [SerializeField] float windTorque;
    [Tooltip("Push back on the boat from the boom's swing this step (wing model, Reaction With Wing): torque N·m, force N.")]
    [SerializeField] float hullReactionTorque;
    [SerializeField] float hullReactionForce;
    /// <summary>Size of the boom's push back on the boat this step (N·m), wing model.</summary>
    public float HullReactionTorque => hullReactionTorque;

    public float Angle => _theta;                 // rad
    /// <summary>Boom rotation about the mast axis in degrees, as applied to the pivot.</summary>
    public float SignedAngleDeg => _sign * _theta * Mathf.Rad2Deg;
    public float AngularVelocity => _omega;       // rad/s
    public float InertiaAboutMast => _iAxis;      // kg·m²
    public Transform Pivot => _pivot;
    public Vector3 SailCentreWorld => _pivot != null ? _pivot.TransformPoint(_sailCom) : Vector3.zero;

    /// <summary>True when the sail force comes from the wing model.</summary>
    public bool WingActive => _ready && wing.useWingModel;
    /// <summary>Wind force on the sail (world, N) and where it acts, from the wing model's last step.</summary>
    public Vector3 WingForce { get; private set; }
    public Vector3 WingPoint { get; private set; }
    /// <summary>How far aft of its place on the straight mast the wing model's force acts this step (mast bend, m).</summary>
    public float BendAft { get; private set; }
    /// <summary>1 = the sail is full, 0 = luffing (wing model).</summary>
    public float WingFill { get; private set; }
    /// <summary>Camber of the sail (depth / chord) used by the wing model.</summary>
    public float CamberDepth => _cloth != null ? _cloth.draftDepth : 0.1f;

    Transform _pivot;
    Quaternion _baseLocalRot;
    float _sign = 1f;
    float _theta, _omega;
    float _thetaStepPrev;   // angle at the previous physics step (for drawing)
    float _iAxis;

    // geometry in pivot space (pivot up = mast axis, forward = boom direction at θ = 0)
    Vector3 _boomCom, _sailCom;
    float _boomLength, _sailHeight, _sailFoot;
    Vector3 _windCentre;    // where the wing model's force acts (untwisted, straight mast), pivot space
    float _sailBottom;              // foot of the sail (pivot space)
    float _luff, _ceFoot;           // luff at the force's height and the foot its share is measured on (pivot space)
    float _mastRake, _mastReach;    // the model's mast, deck to force height: distance aft and height (0 = not measured)
    float _bendLoad;               // sail force the mast is bent by (N, last steps, smoothed)
    bool _sailSettled = true;      // the sail has just been placed: no refill delay on the next step
    SailCloth _cloth;

    Vector3 _prevV, _prevW;
    bool _hasPrev, _ready, _nanReported;

    void Awake()
    {
        FindParts();
        if (boat == null || boom == null)
        {
            Debug.LogError("BoomRig: needs the boat Rigidbody and the Boom transform.", this);
            enabled = false;
            return;
        }
        BuildPivot();
    }

    void FindParts()
    {
        if (boat == null) boat = GetComponentInParent<Rigidbody>();
        if (boat == null) return;
        Transform root = boat.transform;
        if (boom == null) boom = FindDeep(root, "Boom");
        if (sail == null) sail = FindDeep(root, "Sail");
        if (sail == null) sail = FindDeep(root, "Plane");
        if (mast == null) mast = FindDeep(root, "Mast");
        if (rotateWithMast == null || rotateWithMast.Length == 0)
        {
            var mc = FindDeep(root, "MastCurve");
            rotateWithMast = mc != null ? new[] { mc } : new Transform[0];
        }
    }

    static Transform FindDeep(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    static bool MeshAxis(Transform t, out Vector3 centreWorld, out Vector3 axisWorld, out float lengthWorld)
    {
        centreWorld = axisWorld = Vector3.zero; lengthWorld = 0f;
        var mf = t != null ? t.GetComponent<MeshFilter>() : null;
        if (mf == null || mf.sharedMesh == null) return false;
        Bounds b = mf.sharedMesh.bounds;
        Vector3 s = b.size;
        Vector3 local = s.x >= s.y && s.x >= s.z ? Vector3.right : (s.y >= s.z ? Vector3.up : Vector3.forward);
        float half = Vector3.Dot(b.extents, local);
        Vector3 a = t.TransformPoint(b.center + local * half);
        Vector3 c = t.TransformPoint(b.center - local * half);
        centreWorld = (a + c) * 0.5f;
        axisWorld = (a - c).normalized;
        lengthWorld = (a - c).magnitude;
        return true;
    }

    void BuildPivot()
    {
        Transform root = boat.transform;

        // mast axis
        Vector3 mastPoint = root.position, axis = root.up;
        if (MeshAxis(mast, out Vector3 mc, out Vector3 ma, out _)) { mastPoint = mc; axis = ma; }
        if (Vector3.Dot(axis, root.up) < 0f) axis = -axis;

        // boom ends
        if (!MeshAxis(boom, out Vector3 bc, out Vector3 bAxis, out _boomLength))
        {
            bc = boom.position; bAxis = -root.forward; _boomLength = 2.7f;
        }
        Vector3 endA = bc + bAxis * (_boomLength * 0.5f), endB = bc - bAxis * (_boomLength * 0.5f);
        float dA = Vector3.Cross(endA - mastPoint, axis).sqrMagnitude;
        float dB = Vector3.Cross(endB - mastPoint, axis).sqrMagnitude;
        Vector3 near = dA < dB ? endA : endB, far = dA < dB ? endB : endA;

        Vector3 pivotPos = gooseneck != null ? gooseneck.position : near;

        // Cloth sail: its luff follows the mast by itself, so the boom hinges like a real gooseneck:
        // around the mast's direction there, made perpendicular to the boom so the boom sweeps a
        // flat plane and keeps its height (the vang holds it down).
        // Rigid sail: it turns with the boom as one piece, so the axis must run from the gooseneck
        // to the head of the sail, or the head would swing off the masthead on a raked mast.
        SailCloth cloth = null;
        if (sail != null && useSailCloth && sail.GetComponent<Cloth>() == null && sail.GetComponent<MeshFilter>() != null)
        {
            cloth = sail.GetComponent<SailCloth>();
            if (cloth == null) cloth = sail.gameObject.AddComponent<SailCloth>();
            if (!cloth.enabled) cloth = null;
        }
        bool mastTurns = false;
        if (rotateMast && mast != null && MastAxisAt(pivotPos, root.up, out Vector3 mc2, out Vector3 mt))
        {
            // the whole rig (mast, boom, sail) turns around the lower mast's own axis
            pivotPos = mc2; axis = mt; mastTurns = true;
            Debug.Log($"BoomRig: mast turns with the rig, axis tilted {Vector3.Angle(mt, root.up):F1}° from the boat's up.", this);
        }
        else if (cloth != null)
        {
            if (MastTangentAt(pivotPos, root.up, out Vector3 t)) axis = t;
            Vector3 boomAlong = (far - pivotPos).normalized;
            Vector3 perp = axis - boomAlong * Vector3.Dot(axis, boomAlong);
            if (perp.sqrMagnitude > 1e-6f) axis = perp.normalized;
        }
        else if (SailHead(root.up, out Vector3 head) && (head - pivotPos).sqrMagnitude > 0.25f)
            axis = (head - pivotPos).normalized;
        if (Vector3.Dot(axis, root.up) < 0f) axis = -axis;

        Vector3 boomDir = Vector3.ProjectOnPlane(far - pivotPos, axis).normalized;
        if (boomDir.sqrMagnitude < 1e-6f) boomDir = Vector3.ProjectOnPlane(-root.forward, axis).normalized;

        _pivot = new GameObject("BoomPivot").transform;
        _pivot.SetParent(root, false);
        _pivot.SetPositionAndRotation(pivotPos, Quaternion.LookRotation(boomDir, axis));
        _baseLocalRot = _pivot.localRotation;

        boom.SetParent(_pivot, true);
        if (sail != null && cloth == null) sail.SetParent(_pivot, true);
        if (mastTurns)
        {
            mast.SetParent(_pivot, true);
            foreach (var t in rotateWithMast) if (t != null) t.SetParent(_pivot, true);
        }

        // positive θ = boom tip towards the boat's +X
        Vector3 turned = Quaternion.AngleAxis(1f, axis) * boomDir;
        _sign = Vector3.Dot(turned - boomDir, root.right) >= 0f ? 1f : -1f;

        // geometry in pivot space
        _boomCom = _pivot.InverseTransformPoint(bc);
        SailGeometry();
        _cloth = cloth;

        _iAxis = AxisInertia();
        inertiaAboutMast = _iAxis;
        _ready = true;

        if (cloth != null && !cloth.Init(this, root, _pivot, mast, sailMass, mastTurns))
        {
            Debug.LogWarning("BoomRig: sail cloth couldn't start; the sail turns rigidly with the boom instead.", this);
            sail.SetParent(_pivot, true);
        }
    }

    // Centre of the mast at the height of 'point' and its direction there (world space).
    bool MastAxisAt(Vector3 point, Vector3 up, out Vector3 centre, out Vector3 tangent)
    {
        centre = point; tangent = up;
        if (!MastTangentAt(point, up, out tangent)) return false;
        var mesh = mast.GetComponent<MeshFilter>().sharedMesh;
        float h = Vector3.Dot(point, up);
        Vector3 sum = Vector3.zero; int n = 0;
        foreach (var v in mesh.vertices)
        {
            Vector3 w = mast.TransformPoint(v);
            if (Mathf.Abs(Vector3.Dot(w, up) - h) < 0.1f) { sum += w; n++; }
        }
        if (n == 0) return false;
        centre = sum / n;
        return true;
    }

    // Direction of the mast's centre line around the height of 'point' (world space), from the
    // average of the mast mesh's vertices just below and just above that height.
    bool MastTangentAt(Vector3 point, Vector3 up, out Vector3 tangent)
    {
        tangent = up;
        var mf = mast != null ? mast.GetComponent<MeshFilter>() : null;
        var mesh = mf != null ? mf.sharedMesh : null;
        if (mesh == null || !(mesh.isReadable || Application.isEditor)) return false;

        float h = Vector3.Dot(point, up);
        Vector3 below = Vector3.zero, above = Vector3.zero;
        int nb = 0, na = 0;
        foreach (var v in mesh.vertices)
        {
            Vector3 w = mast.TransformPoint(v);
            float d = Vector3.Dot(w, up) - h;
            if (d > -0.6f && d < -0.1f) { below += w; nb++; }
            else if (d > 0.1f && d < 0.6f) { above += w; na++; }
        }
        if (nb == 0 || na == 0) return false;
        Vector3 dir = above / na - below / nb;
        if (dir.sqrMagnitude < 1e-6f) return false;
        tangent = dir.normalized;
        return true;
    }

    // The sail's mesh from a MeshFilter or a SkinnedMeshRenderer.
    static Mesh SharedMesh(Transform t)
    {
        if (t == null) return null;
        var mf = t.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null) return mf.sharedMesh;
        var smr = t.GetComponent<SkinnedMeshRenderer>();
        return smr != null ? smr.sharedMesh : null;
    }

    // Highest point of the sail mesh (the head), in world space.
    bool SailHead(Vector3 up, out Vector3 head)
    {
        head = Vector3.zero;
        var mesh = SharedMesh(sail);
        if (mesh == null || !(mesh.isReadable || Application.isEditor)) return false;
        float best = float.MinValue;
        foreach (var v in mesh.vertices)
        {
            Vector3 w = sail.TransformPoint(v);
            float h = Vector3.Dot(w, up);
            if (h > best) { best = h; head = w; }
        }
        return best > float.MinValue;
    }

    void SailGeometry()
    {
        _sailCom = _boomCom + Vector3.up * 2.5f;
        _sailHeight = 5f; _sailFoot = _boomLength;
        _windCentre = new Vector3(0f, 5f * wing.centreHeight, wing.centreAft * _boomLength);
            _luff = 0f; _ceFoot = _boomLength;
        if (sail == null) return;

        var mesh = SharedMesh(sail);
        if (mesh == null) return;

        if (mesh.isReadable || Application.isEditor)
        {
            // area-weighted centroid of the sail triangles, and its extent along / away from the mast
            var v = mesh.vertices;
            var tri = mesh.triangles;
            Vector3 sum = Vector3.zero;
            float area = 0f, minUp = float.MaxValue, maxUp = float.MinValue, maxOut = 0f;
            for (int i = 0; i < tri.Length; i += 3)
            {
                Vector3 a = _pivot.InverseTransformPoint(sail.TransformPoint(v[tri[i]]));
                Vector3 b = _pivot.InverseTransformPoint(sail.TransformPoint(v[tri[i + 1]]));
                Vector3 c = _pivot.InverseTransformPoint(sail.TransformPoint(v[tri[i + 2]]));
                float ar = 0.5f * Vector3.Cross(b - a, c - a).magnitude;
                sum += (a + b + c) / 3f * ar;
                area += ar;
            }
            foreach (var p in v)
            {
                Vector3 q = _pivot.InverseTransformPoint(sail.TransformPoint(p));
                minUp = Mathf.Min(minUp, q.y); maxUp = Mathf.Max(maxUp, q.y);
                maxOut = Mathf.Max(maxOut, new Vector2(q.x, q.z).magnitude);
            }
            if (area > 1e-4f)
            {
                _sailCom = sum / area;
                _sailHeight = maxUp - minUp;
                _sailFoot = maxOut;

                // the wing model's centre of effort: a set share of the height above the boom, and of the foot aft of
                // the luff at that height (the luff found where the sail's triangles cross that height)
                float y = minUp + wing.centreHeight * _sailHeight, luff = float.MaxValue;
                for (int i = 0; i < tri.Length; i += 3)
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 a = _pivot.InverseTransformPoint(sail.TransformPoint(v[tri[i + k]]));
                        Vector3 b = _pivot.InverseTransformPoint(sail.TransformPoint(v[tri[i + (k + 1) % 3]]));
                        if ((a.y - y) * (b.y - y) > 0f || Mathf.Abs(b.y - a.y) < 1e-5f) continue;
                        luff = Mathf.Min(luff, Mathf.Lerp(a.z, b.z, (y - a.y) / (b.y - a.y)));
                    }
                if (luff == float.MaxValue) luff = 0f;
                _windCentre = new Vector3(0f, y, luff + wing.centreAft * _sailFoot);
                _sailBottom = minUp;
                _luff = luff; _ceFoot = _sailFoot;
                MeasureMast(_windCentre);
            }
        }
        else
        {
            var b = mesh.bounds;
            _sailCom = _pivot.InverseTransformPoint(sail.TransformPoint(b.center));
        }
    }

    // The rake of the model's mast from the deck to the height of the centre of effort, measured with the boom on the
    // centreline. How much further aft the bent mast carries the force is that against SailWing.bentRakeDeg (MastBend).
    void MeasureMast(Vector3 centre)
    {
        MeshFilter mf = mast != null ? mast.GetComponent<MeshFilter>() : null;
        Mesh mesh = mf != null ? mf.sharedMesh : null;
        if (mesh == null || !(mesh.isReadable || Application.isEditor)) return;
        Vector3 up = boat.transform.up, aft = Vector3.ProjectOnPlane(_pivot.forward, up).normalized, at = _pivot.position;
        var rings = new System.Collections.Generic.List<Vector2>();   // (height, distance aft) of every vertex
        foreach (var v in mesh.vertices)
        {
            Vector3 r = mast.TransformPoint(v) - at;
            rings.Add(new Vector2(Vector3.Dot(r, up), Vector3.Dot(r, aft)));
        }
        rings.Sort((p, q) => p.x.CompareTo(q.x));
        // the mast's centre line: one point per ring of vertices
        var line = new System.Collections.Generic.List<Vector2>();
        for (int i = 0; i < rings.Count;)
        {
            int j = i; float h = 0f, a0 = float.MaxValue, a1 = float.MinValue;
            while (j < rings.Count && rings[j].x - rings[i].x < 0.08f)
            {
                h += rings[j].x; a0 = Mathf.Min(a0, rings[j].y); a1 = Mathf.Max(a1, rings[j].y); j++;
            }
            if (j - i >= 4) line.Add(new Vector2(h / (j - i), 0.5f * (a0 + a1)));
            i = j;
        }
        if (line.Count < 2) return;
        float AftAt(float height)
        {
            int k = 0;
            while (k < line.Count - 2 && line[k + 1].x < height) k++;
            return line[k].y + (line[k + 1].y - line[k].y) * (height - line[k].x) / Mathf.Max(line[k + 1].x - line[k].x, 1e-4f);
        }
        float deck = -wing.deckBelowBoom, ce = Vector3.Dot(_pivot.TransformPoint(centre) - at, up);
        float modelled = AftAt(ce) - AftAt(deck);
        _mastRake = modelled; _mastReach = ce - deck;
        float extra = MastBend();
        Debug.Log($"BoomRig: mast rake from the deck to the centre of effort ({ce - deck:F2} m up) is {Mathf.Atan2(modelled, ce - deck) * Mathf.Rad2Deg:F1}° " +
                  $"in the model; close-hauled the bent mast ({wing.bentRakeDeg:F1}°) carries the sail's force {extra * 100f:F0} cm further aft.", this);
    }

    // How much further aft (m) the bent mast carries the centre of effort than the model's mast does, fully loaded.
    float MastBend() => _mastReach > 0f ? Mathf.Max(0f, Mathf.Tan(wing.bentRakeDeg * Mathf.Deg2Rad) * _mastReach - _mastRake) : 0f;

    // Where the wing model's force acts now, in the pivot's frame: lowered by twist, carried aft by the bent mast.
    Vector3 CentreNow(float boomDeg)
    {
        Vector3 c = _windCentre;
        c.z = _luff + wing.CentreAftAt(wing.AttackDeg) * _ceFoot;   // the attack of the step before
        float full = c.y - _sailBottom;
        c.y = _sailBottom + full * (1f - Mathf.Clamp(wing.twist, 0f, SailWing.MaxTwist));
        float aboveDeck = full + _sailBottom + wing.deckBelowBoom, now = c.y + wing.deckBelowBoom;
        float height = aboveDeck > 0.1f ? Mathf.Clamp01(now / aboveDeck) : 1f;   // a bent beam: the offset grows as height²
        float sheeted = 1f - Mathf.Clamp01(Mathf.InverseLerp(wing.bendFade.x, wing.bendFade.y, boomDeg));
        // the mast bends with the load on it: the last steps' sail force, smoothed over 0.3 s (the mast does not follow
        // every flutter), as a share of the force that bends it as far as the photographs show
        _bendLoad += (WingForce.magnitude - _bendLoad) * (1f - Mathf.Exp(-Time.fixedDeltaTime / 0.3f));
        float loaded = Mathf.Clamp01(_bendLoad / Mathf.Max(wing.bendFullForce, 1f));
        BendAft = wing.bentRakeDeg > 0f ? MastBend() * sheeted * loaded * height * height : 0f;
        c.z += BendAft;
        return c;
    }

    // Momentum of the boom and sail swinging at omega relative to the boat (world): angular momentum about the gooseneck
    // and linear momentum. Along the mast it is the inertia about the mast times the swing. Across it, mass swinging high
    // up the mast also carries angular momentum about a horizontal axis: −ω Σ m h r⊥, h the height above the gooseneck and
    // r⊥ the distance out from the mast. The sail is a triangle with its luff on the mast and its foot on the boom, for which
    // the mean of h·r⊥ is smaller than at its centre of mass by foot · height / 36.
    void SwingMomentum(float omega, out Vector3 angular, out Vector3 linear)
    {
        Vector3 axis = _pivot.up, p = _pivot.position;
        float w = _sign * omega;
        Vector3 wv = axis * w;
        Vector3 rb = _pivot.TransformPoint(_boomCom) - p, rs = _pivot.TransformPoint(_sailCom) - p;
        Vector3 chord = Vector3.ProjectOnPlane(_pivot.forward, axis).normalized;
        Vector3 across = -w * (boomMass * Vector3.Dot(rb, axis) * Vector3.ProjectOnPlane(rb, axis)
                             + sailMass * Vector3.Dot(rs, axis) * Vector3.ProjectOnPlane(rs, axis))
                         + w * sailMass * _sailFoot * _sailHeight / 36f * chord;
        angular = wv * _iAxis + across;
        linear = Vector3.Cross(wv, rb) * boomMass + Vector3.Cross(wv, rs) * sailMass;
    }

    float AxisInertia()
    {
        // boom: rod perpendicular to the axis; sail: triangle with its luff on the axis (E[r²] = b²/6)
        float dBoom = new Vector2(_boomCom.x, _boomCom.z).magnitude;
        float iBoom = boomMass * (_boomLength * _boomLength / 12f + dBoom * dBoom);
        float iSail = sailMass * _sailFoot * _sailFoot / 6f;
        return Mathf.Max(1e-3f, iBoom + iSail);
    }

    void OnValidate()
    {
        if (_ready) { _iAxis = AxisInertia(); inertiaAboutMast = _iAxis; }
    }

    void FixedUpdate() { using (PerfMarkers.BoomFixed.Auto()) FixedStep(); }

    void FixedStep()
    {
        if (!_ready) return;
        float dt = Time.fixedDeltaTime;
        if (dt <= 0f) return;

        // physics works on the exact angle, not the interpolated one shown last frame
        _thetaStepPrev = _theta;
        ApplyAngle(_theta);

        Vector3 axis = _pivot.up;
        Vector3 p = _pivot.position;

        // boat motion (accelerations from the change in velocity since the last step)
        Vector3 v = boat.linearVelocity, w = boat.angularVelocity;
        Vector3 acc = Vector3.zero, alpha = Vector3.zero;
        if (_hasPrev && !boat.isKinematic) { acc = (v - _prevV) / dt; alpha = (w - _prevW) / dt; }
        _prevV = v; _prevW = w; _hasPrev = true;
        if (boat.isKinematic) w = Vector3.zero;

        Vector3 com = boat.worldCenterOfMass;
        Vector3 boomW = axis * (_sign * _omega);

        float tau = InertialTorque(_pivot.TransformPoint(_boomCom), boomMass, p, axis, com, acc, alpha, w, boomW)
                  + InertialTorque(_pivot.TransformPoint(_sailCom), sailMass, p, axis, com, acc, alpha, w, boomW);

        float airDampingImplicit = 0f;   // how fast the wing torque falls with swing speed, taken implicitly below
        bool onWing = wing.useWingModel;
        if (onWing) windTorque = WingTorque(p, axis, out airDampingImplicit);
        else windTorque = simpleWindTorque ? SimpleWindTorque(p, axis) : 0f;
        tau += windTorque;

        float tauTheta = _sign * tau + aeroTorque
                       - pivotFriction * _omega - airDamping * _omega * Mathf.Abs(_omega);

        // the sailor's hand on the boom (internal, like the sheet: no external torque to add back below)
        float push = 0f;
        if (!float.IsNaN(pushToDeg))
            push = Mathf.Clamp(pushStiffness * (_sign * pushToDeg * Mathf.Deg2Rad - _theta) - pushDamping * _omega,
                               -pushMaxTorque, pushMaxTorque);
        tauTheta += push;
        PushTorque = _sign * push;

        if (!_nanReported && (float.IsNaN(tauTheta) || float.IsNaN(_iAxis) || float.IsNaN(_omega) || float.IsNaN(_theta)))
        {
            _nanReported = true;
            Debug.LogError($"BoomRig NaN (first step diagnostic): tauTheta {tauTheta}, windTorque {windTorque}, aeroTorque {aeroTorque}, iAxis {_iAxis}, omega {_omega}, theta {_theta}, " +
                           $"boat v {v} w {w} com {com} mass {boat.mass} inertia {boat.inertiaTensor} kinematic {boat.isKinematic}, acc {acc} alpha {alpha}, sign {_sign}, " +
                           $"boomCom {_boomCom} sailCom {_sailCom} boomLen {_boomLength} sailFoot {_sailFoot} ready {_ready} time {Time.time}", this);
        }
        float omegaOld = _omega;
        bool wingReaction = applyReactionTorque && onWing && reactionWithWing && !boat.isKinematic;
        Vector3 lOld = Vector3.zero, pOld = Vector3.zero;
        if (wingReaction) SwingMomentum(omegaOld, out lOld, out pOld);
        _omega += tauTheta / (_iAxis + airDampingImplicit * dt) * dt;
        _theta += _omega * dt;

        // sheet limit: hard hits bounce a little, slow ones (e.g. wind holding the boom out) rest
        float limit = sheetMaxAngle * Mathf.Deg2Rad;
        float minBounce = minBounceSpeed * Mathf.Deg2Rad;
        if (_theta > limit)
        {
            _theta = limit;
            if (_omega > 0f) _omega = _omega > minBounce ? -_omega * stopRestitution : 0f;
        }
        else if (_theta < -limit)
        {
            _theta = -limit;
            if (_omega < 0f) _omega = -_omega > minBounce ? -_omega * stopRestitution : 0f;
        }

        ApplyAngle(_theta);

        // Skipped while the placeholder wind is on: its force is not applied to the hull, so
        // passing only the sheet's share of it to the hull would leave a lopsided torque.
        if (applyReactionTorque && !simpleWindTorque && !onWing && !boat.isKinematic)
        {
            // The boom's angular momentum about the mast changed by I Δω. Whatever caused that
            // inside the boat (sheet, gooseneck, inertial effects) pushes the boat the other way.
            // External torques (wind on the sail) are not reactions, so they are taken out again.
            float internalTau = _iAxis * (_omega - omegaOld) / dt - _sign * windTorque - aeroTorque;
            boat.AddTorque(-axis * (_sign * internalTau), ForceMode.Force);
        }
        hullReactionTorque = hullReactionForce = 0f;
        if (wingReaction)
        {
            // The Rigidbody carries the boom's mass as if it were fixed to the boat, and SailCloth gives the boat the whole
            // wind force on the sail. What the rigid body leaves out is the boom's swing relative to the boat: boat and boom
            // together can only change their momentum from outside, so the boat takes minus the change of that swing's
            // momentum. Torques on the boom from outside that the boat is not given elsewhere (air on the swinging sail,
            // aeroTorque) are added back. Resting on the sheet the swing does not change and nothing is added.
            SwingMomentum(_omega, out Vector3 lNew, out Vector3 pNew);
            Vector3 torque = -(lNew - lOld) / dt + axis * (_sign * (aeroTorque - airDamping * _omega * Mathf.Abs(_omega)));
            Vector3 force = -(pNew - pOld) / dt;
            boat.AddTorque(torque, ForceMode.Force);
            boat.AddForceAtPosition(force, p, ForceMode.Force);
            hullReactionTorque = torque.magnitude;
            hullReactionForce = force.magnitude;
        }

        angleDeg = _theta * Mathf.Rad2Deg;
        angularSpeedDeg = _omega * Mathf.Rad2Deg;
    }

    /// <summary>Puts the boom at angle theta (rad, clamped to the sheet limit) with no swing speed, as if it had just been placed there.
    /// Tests use it so a case does not inherit the boom's state from the case before.</summary>
    public void ResetState(float theta = 0f)
    {
        if (!_ready) return;
        float limit = sheetMaxAngle * Mathf.Deg2Rad;
        _theta = Mathf.Clamp(theta, -limit, limit);
        _omega = 0f;
        _thetaStepPrev = _theta;
        _sailSettled = true;
        ApplyAngle(_theta);
        angleDeg = _theta * Mathf.Rad2Deg;
        angularSpeedDeg = 0f;
    }

    void ApplyAngle(float theta)
    {
        _pivot.localRotation = _baseLocalRot * Quaternion.AngleAxis(_sign * theta * Mathf.Rad2Deg, Vector3.up);
    }

    // Drawing: between the last two physics steps
    void Update() { using (PerfMarkers.BoomUpdate.Auto()) DrawStep(); }

    void DrawStep()
    {
        if (!_ready || !interpolate) return;
        float dt = Time.fixedDeltaTime;
        float a = dt > 0f ? Mathf.Clamp01((Time.time - Time.fixedTime) / dt) : 1f;
        ApplyAngle(Mathf.Lerp(_thetaStepPrev, _theta, a));
    }

    // Torque about the mast axis on a point mass, seen from the moving boat:
    // gravity minus the frame's acceleration at that point, minus the Coriolis force.
    static float InertialTorque(Vector3 x, float m, Vector3 pivot, Vector3 axis, Vector3 com,
                                Vector3 acc, Vector3 alpha, Vector3 w, Vector3 boomW)
    {
        if (m <= 0f) return 0f;
        Vector3 r = x - com;
        Vector3 aFrame = acc + Vector3.Cross(alpha, r) + Vector3.Cross(w, Vector3.Cross(w, r));
        Vector3 vRel = Vector3.Cross(boomW, x - pivot);
        Vector3 f = m * (Physics.gravity - aFrame - 2f * Vector3.Cross(w, vRel));
        return Vector3.Dot(Vector3.Cross(x - pivot, f), axis);
    }

    // Flat-plate normal force on the sail from the apparent wind, as torque about the mast.
    // The apparent wind includes the sail's own swinging speed, which gives the real aerodynamic
    // damping of a swinging sail; without it the boom sways around the luffing angle almost undamped.
    HullBuoyancy _hull;

    float WaterUnder
    {
        get
        {
            if (_hull == null) _hull = boat.GetComponent<HullBuoyancy>();
            return _hull != null ? _hull.WaterLevel : 0f;
        }
    }

    // The wing model for this step: stores the force and where it acts (SailCloth applies it to the boat) and returns
    // its torque about the mast. 'damping' is how much that torque drops per rad/s of boom swing.
    float WingTorque(Vector3 pivot, Vector3 axis, out float damping)
    {
        damping = 0f;
        Vector3 centre = _pivot.TransformPoint(CentreNow(Mathf.Abs(_theta) * Mathf.Rad2Deg));
        // how full the sail was a step earlier, for the refill delay
        float before = _sailSettled ? 1f : WingFill;
        float share = _sailSettled ? 1f : wing.RefillShare(Time.fixedDeltaTime);
        WingPoint = centre; WingForce = Vector3.zero; WingFill = 0f;
        var weather = WeatherController.Instance;
        if (weather == null || sailArea <= 0f) return 0f;

        float height = centre.y - WaterUnder;
        Vector3 wind = weather.WindVector - boat.GetPointVelocity(centre);
        float dry = Mathf.Clamp01((height - 0.3f) / 1.2f);       // a sail lying on the water (capsize) catches no wind
        Vector3 arm = centre - pivot;
        Vector3 chord = Vector3.ProjectOnPlane(_pivot.forward, axis).normalized;
        float boomDeg = Mathf.Abs(_theta) * Mathf.Rad2Deg;

        Vector3 force = WingForceAt(_omega, wind, arm, axis, chord, boomDeg, dry, true, before, share, out float fill);
        float torque = Vector3.Dot(Vector3.Cross(arm, force), axis);
        const float step = 0.1f;   // rad/s
        Vector3 faster = WingForceAt(_omega + step, wind, arm, axis, chord, boomDeg, dry, false, before, share, out _);
        damping = Mathf.Max(0f, -_sign * (Vector3.Dot(Vector3.Cross(arm, faster), axis) - torque) / step);

        WingForce = force; WingFill = fill;
        _sailSettled = false;
        return torque;
    }

    Vector3 WingForceAt(float omega, Vector3 wind, Vector3 arm, Vector3 axis, Vector3 chord, float boomDeg, float dry,
                        bool show, float before, float share, out float fill)
    {
        // the wind met by the swinging sail, in the plane across the mast (this is where heel takes effect)
        Vector3 app = Vector3.ProjectOnPlane(wind - Vector3.Cross(axis * (_sign * omega), arm), axis);
        float speed = app.magnitude;
        fill = 0f;
        if (speed < 0.05f) return Vector3.zero;
        Vector3 c = wing.Coefficient(app / speed, chord, boomDeg, CamberDepth, speed, sailArea, out float alpha, out float cl, out float cd, out fill, before, share);
        if (show) wing.Show(alpha, cl, cd, speed);
        return c * (0.5f * Physical.AirDensity * sailArea * speed * speed * dry);
    }

    float SimpleWindTorque(Vector3 pivot, Vector3 axis)
    {
        var weather = WeatherController.Instance;
        if (weather == null || sailArea <= 0f) return 0f;

        Vector3 ce = _pivot.TransformPoint(_sailCom);
        Vector3 boomSwing = Vector3.Cross(axis * (_sign * _omega), ce - pivot);
        float height = ce.y - WaterUnder;
        Vector3 app = weather.WindVector - boat.GetPointVelocity(ce) - boomSwing;
        app = Vector3.ProjectOnPlane(app, axis);
        float speed = app.magnitude;
        if (speed < 0.05f) return 0f;

        Vector3 chord = Vector3.ProjectOnPlane(_pivot.forward, axis).normalized;
        Vector3 normal = Vector3.Cross(axis, chord).normalized;
        float sinAttack = Vector3.Dot(app / speed, normal);       // signed
        float cn = maxNormalCoefficient * sinAttack;
        Vector3 force = normal * (0.5f * Physical.AirDensity * sailArea * speed * speed * cn);
        return Vector3.Dot(Vector3.Cross(ce - pivot, force), axis);
    }

    public override void Accumulate(ref MassAccumulator acc, Vector3 framePos, Quaternion frameRot)
    {
        if (!_ready) return;
        Vector3 axisF = DirToFrame(_pivot.up, frameRot);
        Vector3 chordF = DirToFrame(_pivot.forward, frameRot);

        acc.Add(boomMass, ToFrame(_pivot.TransformPoint(_boomCom), framePos, frameRot),
                MassAccumulator.RodSpread(chordF, _boomLength, 0.03f));
        acc.Add(sailMass, ToFrame(_pivot.TransformPoint(_sailCom), framePos, frameRot),
                MassAccumulator.TriangleSpread(axisF, _sailHeight, chordF, _sailFoot));
    }

    void OnDrawGizmosSelected()
    {
        if (!_ready) return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(_pivot.position, _pivot.position + _pivot.up * 2f);
        Gizmos.DrawWireSphere(_pivot.TransformPoint(_boomCom), 0.05f);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(_pivot.TransformPoint(_sailCom), 0.08f);
    }
}
