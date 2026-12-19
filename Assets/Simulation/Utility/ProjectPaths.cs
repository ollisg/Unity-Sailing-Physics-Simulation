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
        var a = CommandLine();
        for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
        return null;
    }

    /// <summary>The command line. In the Unity editor (play mode runs from the Tools > Boat > Tests menu) the words in
    /// Logs/editor_args.txt, if the file exists, are added, so a diagnostic run such as "-speedopt strong -hullopt dragsq" can be set
    /// without a built player (2026-12-19). A built player is unchanged.</summary>
    public static string[] CommandLine()
    {
        var a = System.Environment.GetCommandLineArgs();
#if UNITY_EDITOR
        string f = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "Logs", "editor_args.txt");
        if (File.Exists(f))
        {
            var extra = File.ReadAllText(f).Split(new[] { ' ', '\n', '\r', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
            var all = new string[a.Length + extra.Length];
            a.CopyTo(all, 0); extra.CopyTo(all, a.Length);
            return all;
        }
#endif
        return a;
    }
    /// <summary>Test and probe outputs, and the run_*.flag files that start them (BuoyancyTests/ until 2026-12-08).</summary>
    public static string Results => Path.Combine(Root, "TestResults");
    /// <summary>Measured and published reference data, as CSV with sources (BuoyancyTests/reference/ until 2026-12-08).</summary>
    public static string Reference => Path.Combine(Root, "ReferenceData");
}
