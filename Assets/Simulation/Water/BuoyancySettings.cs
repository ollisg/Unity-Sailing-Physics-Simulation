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

/// <summary>
/// The buoyancy settings in one file. Put a copy at Assets/Resources/BuoyancySettings.asset (this project has one)
/// and HullBuoyancy picks it up when Play starts, or drag one into HullBuoyancy's Settings slot.
/// Change Mode here to switch the whole simulation (and the test suite) between columns and plane.
/// Create another with Assets > Create > Sailing > Buoyancy Settings.
/// </summary>
[CreateAssetMenu(menuName = "Sailing/Buoyancy Settings", fileName = "BuoyancySettings")]
public class BuoyancySettings : ScriptableObject
{
    [Tooltip("Columns or Plane (see BuoyancyMode).")]
    public BuoyancyMode mode = BuoyancyMode.Columns;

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

    /// <summary>Copies these settings into the hull buoyancy component.</summary>
    public void ApplyTo(HullBuoyancy h)
    {
        if (h == null) return;
        h.mode = mode;
        h.lengthColumns = Mathf.Clamp(lengthColumns, 2, 24);
        h.widthColumns = Mathf.Clamp(widthColumns, 2, 12);
        h.planeSamplesAlong = Mathf.Clamp(planeSamplesAlong, 2, 6);
        h.planeSamplesAcross = Mathf.Clamp(planeSamplesAcross, 2, 5);
        h.stationCount = Mathf.Clamp(stationCount, 10, 120);
    }
}
