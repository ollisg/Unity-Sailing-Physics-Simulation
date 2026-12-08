using UnityEngine;

/// <summary>
/// For a wind speed stored in metres per second that the Inspector shows and edits in knots. The code and the physics
/// keep metres per second. Drawn by Utility/Editor/KnotsDrawer.
/// </summary>
public class KnotsAttribute : PropertyAttribute
{
    /// <summary>Metres per second in one knot.</summary>
    public const float MsPerKnot = Physical.Knot;

    /// <summary>Smallest allowed value (m/s).</summary>
    public readonly float min;

    public KnotsAttribute(float min = 0f) { this.min = min; }
}
