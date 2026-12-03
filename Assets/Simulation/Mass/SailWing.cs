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
/// - The two are blended over the stall. Below a few degrees the soft sail cannot hold its shape: it luffs.
///
/// Where the numbers come from (docs/sail-model.md): lift slope from lifting-line theory; maximum lift, its loss with
/// the boom eased, the stall range and the viscous drag fitted to the ORC mainsail table quoted by Day (2017); the plate
/// force fitted to the ILCA 7 wind tunnel (Magnander and Larsson 2023); camber effect, aspect ratio and luffing chosen.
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
    [Tooltip("Below this angle of attack (degrees) the sail is not fully filled; at 0 it luffs completely.")]
    [Range(2f, 25f)] public float fullAtDeg = 10f;

    [Header("Fitted to the ORC mainsail table (Day 2017)")]
    [Tooltip("Largest lift coefficient with the boom on the centreline.")]
    [Min(0.5f)] public float maxLift = 1.47f;
    [Tooltip("Maximum lift lost per degree the boom is eased (the sail twists open).")]
    [Min(0f)] public float maxLiftLossPerDeg = 0.0082f;
    [Tooltip("Angle of attack (degrees) where the flow starts to separate, and the width of the change to a plate.")]
    [Min(0f)] public float stallStartDeg = 14f;
    [Min(1f)] public float stallWidthDeg = 50f;
    [Tooltip("Drag coefficient of the attached sail without induced drag.")]
    [Min(0f)] public float viscousDrag = 0.042f;

    [Header("Fitted to the ILCA 7 wind tunnel")]
    [Tooltip("Force coefficient across the chord in separated flow.")]
    [Min(0f)] public float plateForce = 1.378f;
    [Tooltip("Pull along the chord towards the mast in separated flow, at 4 m/s and at 7 m/s apparent wind.")]
    public float mastPullAt4 = 0.094f;
    public float mastPullAt7 = 0.23f;

    [Header("Where the force acts")]
    [Tooltip("Height above the boom, as a share of the sail's height (ORC with foot-curve correction, Day 2017).")]
    [Range(0.2f, 0.6f)] public float centreHeight = 0.364f;
    [Tooltip("Distance aft of the mast, as a share of the foot length (Day 2017).")]
    [Range(0.1f, 0.6f)] public float centreAft = 0.33f;

    [Header("Read-only")]
    [SerializeField] float attackDeg;
    [SerializeField] float liftCoefficient, dragCoefficient;
    [SerializeField] float apparentSpeed;

    public float LiftSlope => 2f * Mathf.PI * aspectRatio / (aspectRatio + 2f);   // per radian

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
    /// <param name="filled">1 = full sail, 0 = luffing.</param>
    public Vector3 Coefficient(Vector3 wind, Vector3 chord, float boomDeg, float depth, float speed,
                               out float alphaDeg, out float cl, out float cd, out float filled)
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
        filled = Blend(0f, fullAtDeg, alphaDeg);
        float cap = Mathf.Max(0.5f, maxLift - maxLiftLossPerDeg * Mathf.Abs(boomDeg));
        float lift = Mathf.Min(LiftSlope * (alpha + camberEffect * 2f * depth), cap) * filled;
        float drag = viscousDrag + lift * lift * (1f / (Mathf.PI * aspectRatio) + 0.005f) + 0.08f * (1f - filled);
        Vector3 attached = liftDir * lift + wind * drag;

        // separated: a curved plate; fades out as the wind comes from the leech along the sail
        float pull = Mathf.Lerp(mastPullAt4, mastPullAt7, Mathf.InverseLerp(4f, 7f, speed));
        float along = alphaDeg <= 130f ? 1f : sinA / Mathf.Sin(130f * Mathf.Deg2Rad);
        Vector3 separated = (across * plateForce - chord * pull) * along;

        Vector3 f = Vector3.Lerp(attached, separated, Blend(stallStartDeg, stallStartDeg + stallWidthDeg, alphaDeg));
        cl = Vector3.Dot(f, liftDir);
        cd = Vector3.Dot(f, wind);
        return f;
    }

    internal void Show(float alpha, float cl, float cd, float speed)
    {
        attackDeg = alpha; liftCoefficient = cl; dragCoefficient = cd; apparentSpeed = speed;
    }
}
