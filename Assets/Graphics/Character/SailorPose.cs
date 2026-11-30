using UnityEngine;

/// <summary>
/// Drives the sailor's pose through the Sailor animator controller.
///
/// hike is signed, -1..1:
///    0        ducked / centred in the middle of the boat
///   +1 / -1   fully hiked on one side / on the other side
/// The animator only gets the size of the hike (0..1: 0 = centre pose ... 1 = SitLean). The side
/// is made by mirroring the model (negative X scale on this object) at the moment the smoothed
/// hike passes through 0, so only one set of poses is needed. + is the side the poses were
/// made for. This object's local X axis must run across the boat and its origin sit on the
/// boat's centreline, or the mirror is not a true mirror (SailorMassModel warns about it).
/// duck: crossfades to the Duck pose (e.g. while tacking under the boom) and back.
/// Set these from the simulation, or move the slider in the inspector during Play mode.
/// </summary>
[RequireComponent(typeof(Animator))]
public class SailorPose : MonoBehaviour
{
    [Tooltip("-1 .. 1.  0 = ducked in the middle, +1 = fully hiked on the + side, -1 = fully hiked on the other side (model mirrored).")]
    [Range(-1f, 1f)] public float hike;

    [Tooltip("Crossfade to the Duck pose")]
    public bool duck;

    [Tooltip("Seconds used to smooth changes in hike (0 = instant)")]
    [Min(0f)] public float hikeDamp = 0.3f;

    /// <summary>The smoothed, signed hike that is actually shown (and used for the sailor's mass).</summary>
    public float Smoothed => _smooth;
    /// <summary>Size of the smoothed hike, 0..1: what the animator sees.</summary>
    public float Magnitude => Mathf.Abs(_smooth);
    /// <summary>+1, or -1 when the model is mirrored to the other side.</summary>
    public int Side => _side;

    static readonly int HikeId = Animator.StringToHash("Hike");
    static readonly int DuckId = Animator.StringToHash("Duck");
    const float FlipEpsilon = 1e-3f;

    Animator anim;
    float _smooth, _vel;
    int _side = 1;
    Vector3 _baseScale = Vector3.one;

    void Awake()
    {
        anim = GetComponent<Animator>();
        _baseScale = transform.localScale;
        _baseScale.x = Mathf.Abs(_baseScale.x);
        _smooth = hike;
        _side = hike < 0f ? -1 : 1;
        ApplyScale();
    }

    void Update()
    {
        if (anim.runtimeAnimatorController == null) return;

        _smooth = hikeDamp > 0f ? Mathf.SmoothDamp(_smooth, hike, ref _vel, hikeDamp) : hike;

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
