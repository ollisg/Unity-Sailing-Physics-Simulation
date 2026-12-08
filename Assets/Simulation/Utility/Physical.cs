/// <summary>
/// Physical constants used by more than one model, in SI units. One place, so two scripts cannot disagree.
/// Values are standard (not fitted): sea water at about 15 °C, standard sea-level air.
/// </summary>
public static class Physical
{
    /// <summary>Sea water density, kg/m³.</summary>
    public const float WaterDensity = 1025f;
    /// <summary>Kinematic viscosity of sea water at 15 °C, m²/s.</summary>
    public const float WaterViscosity = 1.19e-6f;
    /// <summary>Air density at sea level, 15 °C, kg/m³.</summary>
    public const float AirDensity = 1.225f;
    /// <summary>Gravity, m/s² (Unity's Physics.gravity is set to the same in the project).</summary>
    public const float Gravity = 9.81f;
    /// <summary>One knot in m/s. Wind and boat speeds are stored in m/s and shown in knots.</summary>
    public const float Knot = 0.514444f;
}
