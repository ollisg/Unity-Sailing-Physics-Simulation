using UnityEngine;

/// <summary>
/// Drives the sailor's pose through the Sailor animator controller, and moves the sailor along the boat.
///
/// hike is signed, -1..1:
///    0        ducked / centred in the middle of the boat
///   +1 / -1   fully hiked on one side / on the other side
/// The animator only gets the size of the hike (0..1: 0 = centre pose ... 1 = SitLean). The side
/// is made by mirroring the model (negative X scale on this object) at the moment the smoothed
/// hike passes through 0, so only one set of poses is needed. + is the side the poses were
/// made for. This object's local X axis must run across the boat and its origin sit on the
/// boat's centreline, or the mirror is not a true mirror (SailorMassModel warns about it).
/// foreAft is how far the sailor has moved along the boat from the spot they have in the scene, in metres,
/// + towards the bow (the sail), - towards the stern (the rudder). It moves this object, so the mass moves with it
/// (SailorMassModel follows the bones) and the boat trims.
/// duck: crossfades to the Duck pose (e.g. while tacking under the boom) and back.
/// Set these from the simulation, or move the slider in the inspector during Play mode.
/// </summary>
[RequireComponent(typeof(Animator))]
public class SailorPose : MonoBehaviour
{
    [Tooltip("-1 .. 1.  0 = ducked in the middle, +1 = fully hiked on the + side, -1 = fully hiked on the other side (model mirrored).")]
    [Range(-1f, 1f)] public float hike;

    [Tooltip("Metres moved along the boat from the starting spot: + towards the bow (sail), - towards the stern (rudder).")]
    public float foreAft;
    [Tooltip("How far the sailor can move aft (x, negative) and forward (y) of the starting spot, in metres. " +
             "An estimate of the room in the cockpit.")]
    public Vector2 foreAftRange = new Vector2(-0.55f, 0.35f);

    [Tooltip("Crossfade to the Duck pose")]
    public bool duck;

    [Tooltip("Seconds used to smooth changes in hike (0 = instant)")]
    [Min(0f)] public float hikeDamp = 0.3f;

    [Tooltip("Fastest the sailor's body moves, in hike per second (2 = a full crossing from one side to the other in 1 s; assumed: no measured crossing time found). 0 = no limit.")]
    [Min(0f)] public float hikeMaxSpeed = 2.5f;

    /// <summary>The smoothed, signed hike that is actually shown (and used for the sailor's mass).</summary>
    public float Smoothed => _smooth;
    /// <summary>Size of the smoothed hike, 0..1: what the animator sees.</summary>
    public float Magnitude => Mathf.Abs(_smooth);
    /// <summary>+1, or -1 when the model is mirrored to the other side.</summary>
    public int Side => _side;
    /// <summary>The smoothed fore-aft offset (m, + towards the bow) the sailor is actually at.</summary>
    public float ForeAftShown => _foreAft;

    static readonly int HikeId = Animator.StringToHash("Hike");
    static readonly int DuckId = Animator.StringToHash("Duck");
    const float FlipEpsilon = 1e-3f;

    Animator anim;
    float _smooth, _vel;
    int _side = 1;
    Vector3 _baseScale = Vector3.one;
    HullBuoyancy _hull;
    Vector3 _home;
    float _foreAft, _foreAftVel;

    void Awake()
    {
        anim = GetComponent<Animator>();
        _baseScale = transform.localScale;
        _baseScale.x = Mathf.Abs(_baseScale.x);
        _smooth = hike;
        _side = hike < 0f ? -1 : 1;
        ApplyScale();
        _hull = GetComponentInParent<HullBuoyancy>();
        _home = transform.localPosition;
    }

    // along the hull's own forward axis, from where the sailor was placed in the scene
    void MoveAlongBoat()
    {
        float want = Mathf.Clamp(foreAft, foreAftRange.x, foreAftRange.y);
        _foreAft = hikeDamp > 0f ? Mathf.SmoothDamp(_foreAft, want, ref _foreAftVel, hikeDamp) : want;
        if (want == 0f && Mathf.Abs(_foreAft) < 1e-4f) _foreAft = 0f;
        Vector3 forward = Vector3.forward;
        if (_hull != null && _hull.AxesReady)
            forward = transform.parent != null ? transform.parent.InverseTransformDirection(_hull.HullForward) : _hull.HullForward;
        transform.localPosition = _home + forward.normalized * _foreAft;
    }

    // In the physics step, not once per drawn frame: the sailor's mass follows the bones, and bones that only moved when a
    // frame was drawn moved the mass in jumps whose size depended on the frame rate.
    void FixedUpdate()
    {
        MoveAlongBoat();
        if (anim.runtimeAnimatorController == null) return;

        _smooth = hikeDamp > 0f ? Mathf.SmoothDamp(_smooth, hike, ref _vel, hikeDamp, hikeMaxSpeed > 0f ? hikeMaxSpeed : Mathf.Infinity, Time.fixedDeltaTime) : hike;

        // mirror the model while the smoothed hike is passing through 0 (a ducked pose)
        if (_smooth > FlipEpsilon) SetSide(1);
        else if (_smooth < -FlipEpsilon) SetSide(-1);

        anim.SetFloat(HikeId, Magnitude);
        anim.SetBool(DuckId, duck);
    }

    /// <summary>
    /// Shows a pose immediately: hike size 0..1 on the given side (+1 / -1). Used by
    /// SailorMassModel to measure the pose at hike 0 on both sides; restore afterwards with the
    /// previous Magnitude and Side.
    /// </summary>
    public void ApplyPoseNow(float magnitude, int side)
    {
        if (anim == null) anim = GetComponent<Animator>();
        if (anim.runtimeAnimatorController == null) return;
        SetSide(side >= 0 ? 1 : -1);
        anim.SetFloat(HikeId, Mathf.Clamp01(magnitude));
        anim.Update(0f);
    }

    void SetSide(int side)
    {
        if (side == _side) return;
        _side = side;
        ApplyScale();
    }

    void ApplyScale()
    {
        transform.localScale = new Vector3(_baseScale.x * _side, _baseScale.y, _baseScale.z);
    }
}
