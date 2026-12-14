using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Runs the GPU water experiment in the Editor, outside Play. A file TestResults/gpu_flow/run.flag starts a run (or
/// "refresh" to import changed files), so it can be driven from a shell: one case per line, key=value pairs, e.g.
/// name=tow6 stl=/path/hull.stl kn=6 dx=0.05 seconds=15. Writes NAME.csv, NAME_report.txt, NAME_top.png, NAME_side.png
/// and status.txt beside the flag.
/// </summary>
[InitializeOnLoad]
public static class GpuFlowRunner
{
    const string ShaderPath = "Assets/Experiments/GpuFlow/GpuFlow.compute";
    static readonly string Root = Directory.GetParent(Application.dataPath).FullName;
    static readonly string Dir = Path.Combine(Root, "TestResults/gpu_flow");
    const string Ilca = "Assets/Experiments/GpuFlow/Hulls/ilca_6kn_pose.stl";     // may not hold spaces
    const string Spheroid = "Assets/Experiments/GpuFlow/Hulls/spheroid_4m.stl";  // 4 x 1.2 x 0.3 m test body

    static readonly Queue<Dictionary<string, string>> Cases = new Queue<Dictionary<string, string>>();
    static GpuFlowSim _sim;
    static Dictionary<string, string> _case;
    static List<float[]> _rows;
    static System.Diagnostics.Stopwatch _clock;
    static int _total, _every, _nextRead;
    static float _expected;
    static double _startMass, _poll;

    static GpuFlowRunner() => EditorApplication.update += Update;

    const string Menu = "Tools/Boat/GPU Flow (experiment)/";

    [MenuItem(Menu + "Still water, ILCA at rest (about 1 min)")]
    static void Rest() => Add($"name=rest5 stl={Ilca} kn=0 dx=0.05 seconds=8");

    [MenuItem(Menu + "Tow ILCA 6 kn, coarse 10 cm (about half a minute)")]
    static void TowCoarse() => Add($"name=tow6_10cm stl={Ilca} kn=6 dx=0.1 seconds=20 waveScale=0.15");

    [MenuItem(Menu + "Tow ILCA 6 kn, 5 cm (about 8 min)")]
    static void TowFine() => Add($"name=tow6_5cm stl={Ilca} kn=6 dx=0.05 seconds=20 waveScale=0.15");

    [MenuItem(Menu + "Check: smooth body far under water, drag should be 0 (about 2 min)")]
    static void Sunk() => Add($"name=sunk_body stl={Spheroid} kn=6 lower=2.5 depth=5 dx=0.05 seconds=8");

    [MenuItem(Menu + "Stop")]
    static void Stop() { Cases.Clear(); Finish("stopped"); }

    static void Add(string line)
    {
        var c = new Dictionary<string, string>();
        foreach (string part in line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            if (eq > 0) c[part.Substring(0, eq)] = part.Substring(eq + 1);
        }
        if (!c.ContainsKey("name")) return;
        Cases.Enqueue(c);
        GpuFlowView.Open();
    }

    static void Status(string text)
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(Path.Combine(Dir, "status.txt"), text + "\n");
    }

    static void Update()
    {
        try
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            if (_sim != null) { Advance(); return; }
            if (Cases.Count > 0) { Begin(Cases.Dequeue()); return; }
            if (EditorApplication.timeSinceStartup < _poll) return;
            _poll = EditorApplication.timeSinceStartup + 1.0;
            string flag = Path.Combine(Dir, "run.flag");
            if (!File.Exists(flag)) return;
            string[] lines = File.ReadAllLines(flag);
            File.Delete(flag);
            foreach (string line in lines)
            {
                if (line.Trim() == "refresh") { Status("refreshing"); AssetDatabase.Refresh(); continue; }
                Add(line);
            }
        }
        catch (Exception e)
        {
            Status("error: " + e);
            Cases.Clear();
            _sim?.Dispose();
            _sim = null;
        }
    }

    static float Number(string key, float otherwise) =>
        _case.TryGetValue(key, out string s) ? float.Parse(s, CultureInfo.InvariantCulture) : otherwise;

    static void Begin(Dictionary<string, string> c)
    {
        _case = c;
        var shader = AssetDatabase.LoadAssetAtPath<ComputeShader>(ShaderPath);
        var bad = new StringBuilder();
        foreach (var m in ShaderUtil.GetComputeShaderMessages(shader)) bad.AppendLine($"{m.severity} line {m.line}: {m.message}");
        if (bad.ToString().Contains("Error")) throw new Exception("shader: " + bad);

        // a relative path is taken from the project folder
        Vector3[][] hull = c.TryGetValue("stl", out string stl) ? GpuFlowSim.ReadStl(Path.Combine(Root, stl)) : new Vector3[0][];
        float lower = Number("lower", 0f);        // sink the hull (m): deep under, it should have no pressure drag
        foreach (var t in hull) for (int i = 0; i < 3; i++) t[i].z -= lower;
        var setup = new GpuFlowSim.Setup
        {
            dx = Number("dx", 0.05f), speed = Number("kn", 0f) * 0.514444f, latticeSpeed = Number("ulat", 0.05f),
            xMin = Number("xmin", -6f), xMax = Number("xmax", 12f), width = Number("width", 6f),
            depth = Number("depth", 2.5f), air = Number("air", 0.5f), smagorinsky = Number("cs", 0.25f),
            spongeMetres = new Vector3(Number("sin", 2f), Number("sout", 4f), Number("sside", 2f)),
            spongeStrength = Number("sponge", 0.1f), slip = Number("slip", 1f)
        };
        _sim = new GpuFlowSim(shader, setup, hull);
        _total = Mathf.CeilToInt(Number("seconds", 10f) / _sim.Dt);
        _every = Mathf.Max(1, Mathf.RoundToInt(Number("every", 0.25f) / _sim.Dt));
        _nextRead = 0;
        _rows = new List<float[]>();
        _expected = hull.Length > 0 ? _sim.ExpectedBuoyancy() : 0f;
        _sim.Read();
        _startMass = _sim.Measure().waterMass;
        _clock = System.Diagnostics.Stopwatch.StartNew();
        Status($"running {c["name"]}: {_sim.Nx}x{_sim.Ny}x{_sim.Nz} = {_sim.N / 1e6:F2} M cells, {_total} steps of {_sim.Dt * 1000:F3} ms, " +
               $"{_sim.SolidCells} hull cells, {_sim.BoundaryCells} wall cells");
    }

    static void Advance()
    {
        // a few steps at a time, so the Editor stays responsive; then wait for the chip by reading one number
        int chunk = Mathf.Min(Mathf.Clamp(30_000_000 / _sim.N, 4, 200), _total - _sim.Steps, _nextRead + _every - _sim.Steps);
        _sim.Step(Mathf.Max(chunk, 1));
        if (_sim.Steps < _nextRead + _every && _sim.Steps < _total) { _sim.Sync(); return; }
        _nextRead = _sim.Steps;
        _sim.Read();
        var st = _sim.Measure();
        Draw();
        GpuFlowView.Show(_top, _side, $"{_case["name"]}: {_sim.Time:F1} s   drag {st.force.x:F0} N   up {st.force.z:F0} N");
        _rows.Add(new[] { _sim.Time, st.force.x, st.force.z, (float)(st.waterMass - _startMass), st.maxSpeed, st.surfaceCells,
                          st.near.x, st.near.z, Ripple() });
        var sb = new StringBuilder("time_s,drag_n,vertical_n,water_mass_change_kg,max_speed_ms,surface_cells,near_drag_n,near_vertical_n,surface_rms_mm\n");
        foreach (var r in _rows) sb.AppendLine(string.Join(",", Array.ConvertAll(r, v => v.ToString("G6", CultureInfo.InvariantCulture))));
        File.WriteAllText(Path.Combine(Dir, _case["name"] + ".csv"), sb.ToString());
        Status($"running {_case["name"]}: t {_sim.Time:F2} s ({100f * _sim.Steps / _total:F0} %), drag {st.force.x:F1} N, vertical {st.force.z:F0} N, " +
               $"mass {st.waterMass - _startMass:F1} kg, max speed {st.maxSpeed:F2} m/s at {st.fastest}");
        if (float.IsNaN(st.maxSpeed) || float.IsNaN(st.force.z)) { Finish("blew up (NaN)"); return; }
        if (_sim.Steps >= _total) Finish("done");
    }

    // root mean square of the surface height over the tank (mm): the waves, or in an empty tank the noise
    static float Ripple()
    {
        double sum = 0; int count = 0;
        foreach (float z in _sim.SurfaceHeights()) if (!float.IsNaN(z)) { sum += z * z; count++; }
        return count > 0 ? (float)(1000 * Math.Sqrt(sum / count)) : 0f;
    }

    static void Finish(string how)
    {
        if (_sim == null) return;
        _clock.Stop();
        int from = _rows.Count * 2 / 3;
        const int Columns = 9;
        var mean = new float[Columns]; var sd = new float[Columns]; int n = 0;
        for (int i = from; i < _rows.Count; i++) { n++; for (int k = 0; k < Columns; k++) mean[k] += _rows[i][k]; }
        for (int k = 0; k < Columns; k++) mean[k] /= Mathf.Max(n, 1);
        for (int i = from; i < _rows.Count; i++) for (int k = 0; k < Columns; k++) sd[k] += Mathf.Pow(_rows[i][k] - mean[k], 2);
        for (int k = 0; k < Columns; k++) sd[k] = Mathf.Sqrt(sd[k] / Mathf.Max(n, 1));
        double wall = _clock.Elapsed.TotalSeconds, mlups = (double)_sim.N * _sim.Steps / wall / 1e6;
        var report = new StringBuilder();
        report.AppendLine($"GPU FLOW {_case["name"]} ({how})  {DateTime.Now:yyyy-MM-dd HH:mm}");
        foreach (var kv in _case) if (kv.Key != "stl" && kv.Key != "name") report.Append($"{kv.Key}={kv.Value}  ");
        report.AppendLine();
        report.AppendLine($"{_sim.Nx}x{_sim.Ny}x{_sim.Nz} = {_sim.N / 1e6:F2} M cells of {_sim.Dx * 100:F1} cm; {_sim.Steps} steps, {_sim.Time:F1} s of water in {wall:F0} s " +
                          $"({mlups:F0} million cell updates a second, {wall / Math.Max(_sim.Time, 1e-6f):F1}x slower than real time)");
        report.AppendLine($"drag {mean[1]:F1} ± {sd[1]:F1} N   vertical {mean[2]:F0} ± {sd[2]:F0} N" +
                          (_expected > 0f ? $"   buoyancy of the mesh at rest {_expected:F0} N" : ""));
        if (_expected > 0f)
        {
            report.AppendLine($"pressure as read 1.2 cells out: drag {mean[6]:F1} ± {sd[6]:F1} N   vertical {mean[7]:F0} ± {sd[7]:F0} N");
        }
        report.AppendLine($"water mass change {mean[3]:F1} kg   max speed {mean[4]:F2} m/s   surface rms {mean[8]:F1} mm   (means over the last third)");
        _sim.Read();
        report.AppendLine($"fastest cell at the end: {_sim.Measure().fastest}");
        if (_expected > 0f)
        {
            _sim.Read();
            var last = _sim.Measure();
            report.AppendLine($"hull below the still level with no water found beside it {last.drySharePercent:F1} %; " +
                              $"pressure read minus still water's {last.pressureErrorPa:F0} Pa (mean)");
        }
        File.WriteAllText(Path.Combine(Dir, _case["name"] + "_report.txt"), report.ToString());
        Pictures();
        File.WriteAllText(Path.Combine(Dir, _case["name"] + "_profile.csv"), _sim.Profile());
        _sim.Dispose();
        _sim = null;
        Status($"{how} {_case["name"]}\n{report}");
    }

    // water height seen from above (blue low, white level, red high; grey hull) and the speed on the centre plane
    static void Pictures()
    {
        _sim.Read();
        Draw();
        File.WriteAllBytes(Path.Combine(Dir, _case["name"] + "_top.png"), _top.EncodeToPNG());
        File.WriteAllBytes(Path.Combine(Dir, _case["name"] + "_side.png"), _side.EncodeToPNG());
    }

    static Texture2D _top, _side;

    static void Draw()
    {
        var h = _sim.SurfaceHeights();
        float scale = Number("waveScale", 0.1f);
        _top = Sized(_top, _sim.Nx, _sim.Ny * 2);
        for (int j = 0; j < _sim.Ny; j++)
            for (int i = 0; i < _sim.Nx; i++)
            {
                float z = h[i + _sim.Nx * j];
                Color col;
                if (float.IsNaN(z)) col = new Color(0.25f, 0.25f, 0.25f);
                else
                {
                    float t = Mathf.Clamp(z / scale, -1f, 1f);
                    col = t < 0 ? Color.Lerp(new Color(0.85f, 0.87f, 0.9f), new Color(0.05f, 0.15f, 0.55f), -t)
                                : Color.Lerp(new Color(0.85f, 0.87f, 0.9f), new Color(0.75f, 0.1f, 0.05f), t);
                }
                _top.SetPixel(i, _sim.Ny + j, col);
                _top.SetPixel(i, _sim.Ny - 1 - j, col);       // the mirrored half
            }
        _top.Apply();
        var side = _sim.CentrePlane(out int height);
        _side = Sized(_side, _sim.Nx, height);
        _side.SetPixels(side);
        _side.Apply();
    }

    static Texture2D Sized(Texture2D t, int w, int h)
    {
        if (t != null && t.width == w && t.height == h) return t;
        if (t != null) UnityEngine.Object.DestroyImmediate(t);
        return new Texture2D(w, h, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
    }
}
