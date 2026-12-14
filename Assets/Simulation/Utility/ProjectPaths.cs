using System.IO;
using UnityEngine;

/// <summary>Where the tests write their results and read measured reference data (folders beside Assets/).</summary>
public static class ProjectPaths
{
    static string _root;
    /// <summary>The project folder (holds Assets/). A built player is not inside it: it is told with "-project (folder)"
    /// (Menu/HeadlessRun.cs).</summary>
    public static string Root => _root ??= Path.GetFullPath((!Application.isEditor ? Argument("-project") : null)
                                                            ?? Path.Combine(Application.dataPath, ".."));

    /// <summary>The value after this name on the command line, or null.</summary>
    public static string Argument(string name)
    {
        var a = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
        return null;
    }
    /// <summary>Test and probe outputs, and the run_*.flag files that start them (BuoyancyTests/ until 2026-12-08).</summary>
    public static string Results => Path.Combine(Root, "TestResults");
    /// <summary>Measured and published reference data, as CSV with sources (BuoyancyTests/reference/ until 2026-12-08).</summary>
    public static string Reference => Path.Combine(Root, "ReferenceData");
}
