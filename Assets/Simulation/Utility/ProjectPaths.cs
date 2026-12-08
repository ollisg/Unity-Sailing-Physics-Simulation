using System.IO;
using UnityEngine;

/// <summary>Where the tests write their results and read measured reference data (folders beside Assets/).</summary>
public static class ProjectPaths
{
    /// <summary>The project folder (holds Assets/).</summary>
    public static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    /// <summary>Test and probe outputs, and the run_*.flag files that start them (BuoyancyTests/ until 2026-12-08).</summary>
    public static string Results => Path.Combine(Root, "TestResults");
    /// <summary>Measured and published reference data, as CSV with sources (BuoyancyTests/reference/ until 2026-12-08).</summary>
    public static string Reference => Path.Combine(Root, "ReferenceData");
}
