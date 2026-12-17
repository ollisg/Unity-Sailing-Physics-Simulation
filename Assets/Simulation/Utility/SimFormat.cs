using System.Globalization;
using UnityEngine;

/// <summary>
/// Number formatting and one vector helper shared by the tests, probes and loggers. Each of them used to carry its own copy
/// (2026-12-17 cleanup); a script that needs them says <c>using static SimFormat;</c>.
/// </summary>
public static class SimFormat
{
    /// <summary>Invariant culture: reports and CSV files must not change with the machine's language.</summary>
    public static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>A value for a report column: "-" when it is not a number.</summary>
    public static string D(float v, string fmt = "F1") => float.IsNaN(v) ? "-" : v.ToString(fmt, Inv);

    /// <summary>The horizontal part of a vector (the sea is the XZ plane).</summary>
    public static Vector3 Flat(Vector3 v) => Vector3.ProjectOnPlane(v, Vector3.up);
}
