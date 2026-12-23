using Unity.Profiling;

/// <summary>
/// Named Profiler markers around the simulation's per-frame work. They cost next to nothing when the
/// Profiler is not recording, show up by name in Unity's Profiler, and PerfProbe reads them to report
/// where the CPU time of a frame goes.
/// </summary>
public static class PerfMarkers
{
    static ProfilerMarker M(string name) => new ProfilerMarker(ProfilerCategory.Scripts, name);

    public static readonly string[] Names =
    {
        "Sailing.Hull.Fixed", "Sailing.Cloth.Fixed", "Sailing.Cloth.Late", "Sailing.RigWater.Fixed",
        "Sailing.Foils.Fixed", "Sailing.Boom.Fixed", "Sailing.Boom.Update", "Sailing.Mass.Fixed",
        "Sailing.Waves.Update", "Sailing.Clipmap.Late", "Sailing.Controls.OnGUI", "Sailing.Polar.OnGUI",
        "Sailing.Spray.Late", "Sailing.Splash.Fixed", "Sailing.Wake.Fixed", "Sailing.Wake.FoamMap",
    };

    public static readonly ProfilerMarker HullFixed = M(Names[0]);
    public static readonly ProfilerMarker ClothFixed = M(Names[1]);
    public static readonly ProfilerMarker ClothLate = M(Names[2]);
    public static readonly ProfilerMarker RigWaterFixed = M(Names[3]);
    public static readonly ProfilerMarker FoilsFixed = M(Names[4]);
    public static readonly ProfilerMarker BoomFixed = M(Names[5]);
    public static readonly ProfilerMarker BoomUpdate = M(Names[6]);
    public static readonly ProfilerMarker MassFixed = M(Names[7]);
    public static readonly ProfilerMarker WavesUpdate = M(Names[8]);
    public static readonly ProfilerMarker ClipmapLate = M(Names[9]);
    public static readonly ProfilerMarker ControlsGui = M(Names[10]);
    public static readonly ProfilerMarker PolarGui = M(Names[11]);
    public static readonly ProfilerMarker SprayLate = M(Names[12]);
    public static readonly ProfilerMarker SplashFixed = M(Names[13]);
    public static readonly ProfilerMarker WakeFixed = M(Names[14]);
    public static readonly ProfilerMarker WakeFoam = M(Names[15]);
}
