using UnityEngine;

/// <summary>
/// The wind force on the sail, treating the whole sail as one cambered wing. Switch: Use Wing Sail in Resources/SimulationSettings
/// (off = the force comes from the pressure on each cloth triangle, as before). The cloth is still simulated for looks.
///
/// Angle of attack α = angle between the apparent wind and the chord (the boom), both seen in the plane across the mast.
/// - Attached flow (small α): a wing. Lift = slope · (α − zero-lift angle), capped at a maximum; the camber of the sail
///   moves the zero-lift angle to −camberEffect · 2 · depth (thin-wing theory for a circular arc, reduced for the mast).
///   Drag = viscous + induced, CL² (1/(π AR) + 0.005).
/// - Separated flow (large α): a curved plate. A force across the chord, plus a smaller pull towards the mast.
/// - The two are blended over the stall. At small angles the soft sail cannot hold its shape: it luffs (luffEmptyDeg to
///   luffFullDeg), and after luffing it takes a moment to fill again (refillTime).
/// - Depowering (Day 2017): Flat keeps only that share of the attached lift; Twist lets the top of the sail fall off,
///   which lowers the centre of effort by that share and raises the induced drag by 1 + 8 t².
/// - The unstayed mast bends under sheet load: close-hauled the force acts further aft than on the straight mast of the
///   model, by more the larger the sail force (BoomRig applies it).
///
/// Where the numbers come from (docs/sail-model.md): lift slope from lifting-line theory; maximum lift, its loss with
/// the boom eased, the stall range and the viscous drag fitted to the ORC mainsail table quoted by Day (2017); the plate
/// force fitted to the ILCA 7 wind tunnel (Magnander and Larsson 2023); camber effect, aspect ratio and luffing range chosen, refill time assumed.
/// Area: ORC's coefficients are on the sail's cloth area with its roach, the tunnel's on the 7.06 m² triangle; BoomRig
/// multiplies by its Sail Area (the cloth area since 2026-12-10) and the plate is rescaled to keep the tunnel's newtons.
/// The mast axis, boat motion, boom swing and heel enter through the apparent wind. BoomRig drives it.
/// </summary>
[System.Serializable]
public class SailWing
{
    [Tooltip("On: the sail force comes from this wing model. Off: from the wind pressure on the cloth (the earlier model, " +
             "much too weak upwind).")]
    public bool useWingModel = true;

    [Header("Chosen from wing theory")]
    [Tooltip("Effective aspect ratio of the rig. Sets the lift slope 2π AR / (AR + 2) and the induced drag.")]
    [Range(2f, 8f)] public float aspectRatio = 4.5f;
    [Tooltip("How much of the thin-wing effect of the camber is kept (1 = ideal wing; the mast spoils some of it). " +
             "The available data cannot determine this.")]
    [Range(0f, 1f)] public float camberEffect = 0.65f;
    [Header("Luffing (chosen)")]
    [Tooltip("At this angle of attack (degrees) and below, the sail luffs completely: no lift, only drag.")]
    [Range(0f, 15f)] public float luffEmptyDeg = 0f;
    [Tooltip("From this angle of attack (degrees) the sail is full. In between it fills smoothly. 15 and 20 were tried on 2026-12-05: " +
             "the tack comparison's sailor, sheeted at 20°, then stalls.")]
    [Range(2f, 40f)] public float luffFullDeg = 10f;
    [Tooltip("Time constant (s) with which a sail that has luffed fills again; it empties at once. 0 = fills at once (the " +
             "behaviour before 2026-12-05). Assumed, not measured.")]
    [Range(0f, 2f)] public float refillTime = 0.3f;

    [Tooltip("How gradually lift bends over to its maximum: lift = linear·max / (linear^n + max^n)^(1/n). 2 = a rounded " +
             "curve, so easing the sheet takes power off step by step, as on a twisted soft sail (chosen 2026-12-05). " +
             "0 = the hard cap used before, where lift stayed at its maximum down to the luff (then refit to maxLift 1.47, " +
             "loss 0.0082, stall 14 / 50, viscous 0.042).")]
    [Range(0f, 8f)] public float liftKnee = 2f;

    [Header("Fitted to the ORC mainsail table (Day 2017)")]
    [Tooltip("Largest lift coefficient with the boom on the centreline.")]
    [Min(0.5f)] public float maxLift = 1.67f;
    [Tooltip("Maximum lift lost per degree the boom is eased (the sail twists open).")]
    [Min(0f)] public float maxLiftLossPerDeg = 0.0105f;
    [Tooltip("Angle of attack (degrees) where the flow starts to separate, and the width of the change to a plate.")]
    [Min(0f)] public float stallStartDeg = 20f;
    [Min(1f)] public float stallWidthDeg = 45f;
    [Tooltip("Drag coefficient of the attached sail without induced drag.")]
    [Min(0f)] public float viscousDrag = 0.032f;

    [Header("Fitted to the ILCA 7 wind tunnel")]
    [Tooltip("Force coefficient across the chord in separated flow, on the tunnel's area.")]
    [Min(0f)] public float plateForce = 1.378f;
    [Tooltip("Area the tunnel's coefficients are based on (m²): the triangle luff × foot / 2 (Magnander and Larsson 2023). " +
             "The separated-flow force is scaled by this over the area the force is worked out on (Boom Rig > Sail Area), " +
             "so it stays the tunnel's force in newtons whichever area that is.")]
    [Min(0.1f)] public float tunnelArea = 7.06f;
    [Tooltip("Pull along the chord towards the mast in separated flow, at 4 m/s and at 7 m/s apparent wind.")]
    public float mastPullAt4 = 0.094f;
    public float mastPullAt7 = 0.23f;

    [Header("Where the force acts")]
    [Tooltip("Height above the boom, as a share of the sail's height (ORC with foot-curve correction, Day 2017).")]
    [Range(0.2f, 0.6f)] public float centreHeight = 0.364f;
    [Tooltip("Distance aft of the mast, as a share of the foot length (Day 2017).")]
    [Range(0.1f, 0.6f)] public float centreAft = 0.33f;
    [Tooltip("As the flow separates (the force blends from the wing into the plate, Stall Start to Stall Start + Stall Width), " +
             "the force moves aft to where a flat plate's acts: 0.25 + 0.25 sin α of the chord before 90° of attack, " +
             "0.75 - 0.25 sin α beyond (a fit to Fage and Johansen's 1927 flat-plate measurements: about 0.40 at 45°, " +
             "0.5 at 90°), never ahead of Centre Aft. Since 2026-12-10. Off: it stays at Centre Aft (before).")]
    public bool centreMovesAft = true;

    [Header("Depowering (Day 2017)")]
    [Tooltip("Share of the attached-flow lift the sail makes: 1 = full, 0.6 = as flat as it goes (outhaul, cunningham). " +
             "Does not act on the separated flow downwind.")]
    [Range(MinFlat, 1f)] public float flat = 1f;
    [Tooltip("How far the top of the sail is let twist off (vang): lowers the centre of effort by this share of its height " +
             "above the boom, and costs induced drag.")]
    [Range(0f, MaxTwist)] public float twist = 0f;
    [Tooltip("Extra induced drag from twist: factor 1 + this x twist² (Jackson 2001, as used by Day).")]
    [Min(0f)] public float twistDrag = 8f;
    public const float MinFlat = 0.6f, MaxTwist = 0.3f;

    [Header("Mast bend upwind")]
    [Tooltip("Rake of the line from the mast at deck level to the mast at the height of the centre of effort, close-hauled " +
             "(degrees from the boat's up). Day (2017) reads 11° from photographs of Lasers; less the 0.4° the boat floats " +
             "bow up. The model's mast is straighter, and the difference moves the sail's force aft. 0 = no bend.")]
    [Range(0f, 15f)] public float bentRakeDeg = 10.6f;
    [Tooltip("The deck at the mast, below the boom (m, from the model).")]
    [Min(0f)] public float deckBelowBoom = 0.64f;
    [Tooltip("Boom angles over which the bend comes out of the mast as the sheet is eased: full up to the first, gone at " +
             "the second (assumed).")]
    public Vector2 bendFade = new Vector2(25f, 70f);
    [Tooltip("Sail force (N) at which the mast is bent as far as Day's photographs show. A beam bends in proportion to its " +
             "load, so below this the bend, and the shift of the force aft, are that share of it; above it they stay full. " +
             "About the force close-hauled with the sailor fully hiked (assumed; the photographs give no wind or load).")]
    [Min(1f)] public float bendFullForce = 300f;

    [Header("Read-only")]
    [SerializeField] float attackDeg;
    [SerializeField] float liftCoefficient, dragCoefficient;
    [SerializeField] float apparentSpeed;

    /// <summary>Angle of attack between the apparent wind and the boom (degrees), last step.</summary>
    public float AttackDeg => attackDeg;

    public float LiftSlope => 2f * Mathf.PI * aspectRatio / (aspectRatio + 2f);   // per radian

    /// <summary>Share of the remaining way to full that a refilling sail covers in dt seconds.</summary>
    public float RefillShare(float dt) => refillTime > 0f ? 1f - Mathf.Exp(-dt / refillTime) : 1f;

    static float Blend(float from, float to, float x)
    {
        float t = Mathf.Clamp01((x - from) / (to - from));
        return t * t * (3f - 2f * t);
    }

    /// <summary>
    /// Force on the sail divided by (½ ρ V² area).
    /// </summary>
    /// <param name="wind">Unit vector: where the apparent wind blows to, across the mast.</param>
    /// <param name="chord">Unit vector from the mast to the leech along the boom, across the mast.</param>
    /// <param name="boomDeg">How far the boom is out from the centreline (degrees).</param>
    /// <param name="depth">Camber of the sail, depth / chord.</param>
    /// <param name="speed">Apparent wind speed (m/s).</param>
    /// <param name="area">The area the result is a coefficient on (m², BoomRig.sailArea). The wing's numbers are per this
    /// area (ORC coefficients are on the cloth area); the separated-flow plate is rescaled from the tunnel's area to it.</param>
    /// <param name="filled">1 = full sail, 0 = luffing.</param>
    /// <param name="before">How full the sail was a step earlier. A sail filling up goes only refillShare of the way
    /// from there to what this angle gives; one emptying follows at once. Leave both at 1 for the settled sail.</param>
    public Vector3 Coefficient(Vector3 wind, Vector3 chord, float boomDeg, float depth, float speed, float area,
                               out float alphaDeg, out float cl, out float cd, out float filled,
                               float before = 1f, float refillShare = 1f)
    {
        float cosA = Mathf.Clamp(Vector3.Dot(wind, chord), -1f, 1f);
        float alpha = Mathf.Acos(cosA);
        alphaDeg = alpha * Mathf.Rad2Deg;
        float sinA = Mathf.Sin(alpha);

        // across the chord towards the side the wind goes (the pressure side's push), and across the wind on that side
        Vector3 across = wind - chord * cosA;
        across = across.sqrMagnitude > 1e-10f ? across.normalized : Vector3.zero;
        Vector3 liftDir = across - wind * Vector3.Dot(across, wind);
        liftDir = liftDir.sqrMagnitude > 1e-10f ? liftDir.normalized : Vector3.zero;

        // attached: a cambered wing
        filled = Blend(luffEmptyDeg, Mathf.Max(luffFullDeg, luffEmptyDeg + 0.5f), alphaDeg);
        if (filled > before) filled = Mathf.Lerp(before, filled, refillShare);
        float cap = Mathf.Max(0.5f, maxLift - maxLiftLossPerDeg * Mathf.Abs(boomDeg));
        float linear = Mathf.Max(0f, LiftSlope * (alpha + camberEffect * 2f * depth));
        float shaped = liftKnee > 0f
            ? linear * cap / Mathf.Pow(Mathf.Pow(linear, liftKnee) + Mathf.Pow(cap, liftKnee), 1f / liftKnee)
            : Mathf.Min(linear, cap);
        float lift = shaped * filled * flat;
        float induced = (1f + twistDrag * twist * twist) / (Mathf.PI * aspectRatio) + 0.005f;
        float drag = viscousDrag + lift * lift * induced + 0.08f * (1f - filled);
        Vector3 attached = liftDir * lift + wind * drag;

        // separated: a curved plate; fades out as the wind comes from the leech along the sail. Its coefficients are on the
        // tunnel's area: rescaled to 'area' so the force in newtons stays the tunnel's
        float pull = Mathf.Lerp(mastPullAt4, mastPullAt7, Mathf.InverseLerp(4f, 7f, speed));
        float along = alphaDeg <= 130f ? 1f : sinA / Mathf.Sin(130f * Mathf.Deg2Rad);
        float toArea = area > 0f ? tunnelArea / area : 1f;
        Vector3 separated = (across * plateForce - chord * pull) * (along * toArea);

        Vector3 f = Vector3.Lerp(attached, separated, Blend(stallStartDeg, stallStartDeg + stallWidthDeg, alphaDeg));
        cl = Vector3.Dot(f, liftDir);
        cd = Vector3.Dot(f, wind);
        return f;
    }

    /// <summary>Distance of the force aft of the mast as a share of the foot, at this angle of attack (degrees).</summary>
    public float CentreAftAt(float alphaDeg)
    {
        if (!centreMovesAft) return centreAft;
        float a = Mathf.Clamp(alphaDeg, 0f, 180f);
        float s = Mathf.Sin(a * Mathf.Deg2Rad);
        float plate = a <= 90f ? 0.25f + 0.25f * s : 0.75f - 0.25f * s;
        return Mathf.Lerp(centreAft, Mathf.Max(centreAft, plate), Blend(stallStartDeg, stallStartDeg + stallWidthDeg, a));
    }

    internal void Show(float alpha, float cl, float cd, float speed)
    {
        attackDeg = alpha; liftCoefficient = cl; dragCoefficient = cd; apparentSpeed = speed;
    }
}
