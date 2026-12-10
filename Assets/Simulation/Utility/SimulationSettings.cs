using UnityEngine;

/// <summary>How the hull's buoyancy is calculated.</summary>
public enum BuoyancyMode
{
    /// <summary>The hull is cut into vertical columns; each column is checked against the water height under it.
    /// Sees the small waves along and across the hull, but the result depends on the grid.</summary>
    Columns = 0,
    /// <summary>A plane is fitted to the water height at a few points under the hull and the real hull mesh is cut by it.
    /// Exact volume and centre of buoyancy for that plane (no grid), but waves smaller than the hull are averaged out.</summary>
    Plane = 1,
}

/// <summary>Which model gives the hull's forces from moving through the water (buoyancy is the same in both).</summary>
public enum HullModel
{
    /// <summary>Laser towing-tank data (Day and Nixon 2014) and regressions: HullHydrodynamics. Accurate for the Laser only.</summary>
    Tank = 0,
    /// <summary>From the hull mesh alone: forces on every wet face, wave-making from Michell's integral and slender-body
    /// lift (HullFaceForces). Works for any hull; the Laser's tank data become its test. Since 2026-12-08.</summary>
    General = 1,
}

/// <summary>Which area the sail's force coefficients multiply (BoomRig.sailArea).</summary>
public enum SailAreaBasis
{
    /// <summary>The 7.06 m² triangle, luff × foot / 2: the class's nominal area. Used before 2026-12-10; with it the
    /// ORC-fitted upwind force is about 15 % too small, as ORC's coefficients are on the cloth area.</summary>
    Triangle = 0,
    /// <summary>The cloth area with its roach from the class sail plan, 8.35 m² (BoomRig.ClothArea). Since 2026-12-10.</summary>
    Cloth = 1,
}

/// <summary>
/// The choices between simulation models, in one file. Put a copy at Assets/Resources/SimulationSettings.asset (this
/// project has one) and HullBuoyancy picks it up when Play starts, or drag one into HullBuoyancy's Settings slot.
/// Its values replace the ones on the boat's components, so a change here switches the whole simulation and the test suite.
/// Create another with Assets > Create > Sailing > Simulation Settings.
/// </summary>
[CreateAssetMenu(menuName = "Sailing/Simulation Settings", fileName = "SimulationSettings")]
public class SimulationSettings : ScriptableObject
{
    [Header("Sail")]
    [Tooltip("On: the sail force comes from the wing model (docs/sail-model.md). Off: from the wind pressure on the cloth " +
             "(the earlier model, much too weak upwind). Replaces Boom Rig > Wing > Use Wing Model when Play starts.")]
    public bool useWingSail = true;
    [Tooltip("Area the wing model's force coefficients multiply: Cloth (the sail plan's area with its roach, on which ORC's " +
             "coefficients are given; the tunnel-fitted downwind force is kept in newtons) or Triangle (7.06 m², before " +
             "2026-12-10). Replaces Boom Rig > Sail Area when Play starts.")]
    public SailAreaBasis sailArea = SailAreaBasis.Cloth;

    [Header("Buoyancy")]
    [Tooltip("Columns or Plane (see BuoyancyMode).")]
    public BuoyancyMode mode = BuoyancyMode.Columns;

    [Header("Hull")]
    [Tooltip("Tank: the Laser's towing-tank data. General: forces from the hull mesh's faces (works for any hull; plane " +
             "buoyancy mode only). See HullModel.")]
    public HullModel hullModel = HullModel.General;

    [Header("Columns mode")]
    [Range(2, 24)] public int lengthColumns = 20;
    [Range(2, 12)] public int widthColumns = 8;

    [Header("Plane mode")]
    [Tooltip("Water sampling points along the hull for the plane fit.")]
    [Range(2, 6)] public int planeSamplesAlong = 3;
    [Tooltip("Water sampling points across the hull for the plane fit.")]
    [Range(2, 5)] public int planeSamplesAcross = 3;
    [Tooltip("Cross-sections used for the station report and the midship section (plane mode).")]
    [Range(10, 120)] public int stationCount = 40;

    /// <summary>Copies these settings into the boat's components.</summary>
    public void ApplyTo(HullBuoyancy h)
    {
        if (h == null) return;
        h.mode = mode;
        h.hullModel = hullModel;
        h.lengthColumns = Mathf.Clamp(lengthColumns, 2, 24);
        h.widthColumns = Mathf.Clamp(widthColumns, 2, 12);
        h.planeSamplesAlong = Mathf.Clamp(planeSamplesAlong, 2, 6);
        h.planeSamplesAcross = Mathf.Clamp(planeSamplesAcross, 2, 5);
        h.stationCount = Mathf.Clamp(stationCount, 10, 120);
        var rig = h.GetComponentInChildren<BoomRig>(true);
        if (rig != null)
        {
            rig.wing.useWingModel = useWingSail;
            rig.sailArea = sailArea == SailAreaBasis.Cloth ? BoomRig.ClothArea : BoomRig.TriangleArea;
        }
    }
}
