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
    static GpuFlowSim _sim, _previous;
    // the floating hull's pose against its rest pose: centre of mass moved up (m), bow up (degrees)
    static float _rise, _trim, _cgX, _heelRise;
    static List<float[]> _bins;
    const string RestHull = "Assets/Experiments/GpuFlow/Hulls/ilca_rest.stl";
    static string RestPath => _case.TryGetValue("rest", out string p) ? p : RestHull;       // another hull to float: rest=path.stl
    static float _restForce;                                                                   // its buoyancy at rest: the weight, unless given
    static Dictionary<string, string> _case;
    static List<float[]> _rows;
    static System.Diagnostics.Stopwatch _clock;
    static int _total, _every, _nextRead;
    static float _expected;
    static double _startMass, _poll;

    static GpuFlowRunner() => EditorApplication.update += Update;

    const string Menu = "Tools/Boat/GPU Flow (experiment)/";

    // A hull is free to heave and pitch (free=1): a boat under tow floats. hold=1 keeps it at the given pose (the tanks' measured
    // ones, author's choice 2026-12-15, for the data set). A hull without free=1 is refused in Begin. The two
    // numerical checks below (still water, a body far under water) have a known answer and are not tows (check=1).
    [MenuItem(Menu + "Float and tow ILCA 6 kn, 5 cm, 10 stages (about 8 min)")]
    static void FloatTow()
    {
        const string box = "xmin=-5 xmax=8 width=4 depth=2 air=0.4 sin=2 sout=4 sside=1.5 waveScale=0.15 every=0.5 free=1 kn=6 dx=0.05";
        Add($"name=float6_0 {box} rise=-1.4 trim=1.86 seconds=6");
        for (int i = 1; i <= 9; i++) Add($"name=float6_{i} {box} from=last seconds=6");
    }

    [MenuItem(Menu + "Check: still water, ILCA at rest (about 1 min)")]
    static void Rest() => Add($"name=rest5 stl={Ilca} check=1 kn=0 dx=0.05 seconds=8");

    [MenuItem(Menu + "Check: smooth body far under water, drag should be 0 (about 2 min)")]
    static void Sunk() => Add($"name=sunk_body stl={Spheroid} check=1 kn=6 lower=2.5 depth=5 dx=0.05 seconds=8");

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
        if (c.ContainsKey("stl") && Number("free", 0f) <= 0f && Number("check", 0f) <= 0f)
            throw new Exception("a hull held at a fixed pose is not allowed: a towed boat floats. Use free=1 with rest=hull.stl, or check=1 for a numerical check with a known answer (still water, a body far under water).");
        if (Number("free", 0f) > 0f && Number("update", 1f) <= 0f)
            throw new Exception("update=0 is gone: to hold the hull at a tank's measured pose, say so with hold=1.");
        var shader = AssetDatabase.LoadAssetAtPath<ComputeShader>(ShaderPath);
        var bad = new StringBuilder();
        foreach (var m in ShaderUtil.GetComputeShaderMessages(shader)) bad.AppendLine($"{m.severity} line {m.line}: {m.message}");
        if (bad.ToString().Contains("Error")) throw new Exception("shader: " + bad);

        // a relative path is taken from the project folder
        Vector3[][] hull = c.TryGetValue("stl", out string stl) ? GpuFlowSim.ReadStl(Path.Combine(Root, stl)) : new Vector3[0][];
        float lower = Number("lower", 0f);        // sink the hull (m): deep under, it should have no pressure drag
        float shiftX = Number("shiftx", 0f);       // slide the hull along the tank (m), to see how much the cube grid matters
        foreach (var t in hull) for (int i = 0; i < 3; i++) { t[i].z -= lower; t[i].x += shiftX; }
        bool full = Number("full", 0f) > 0f;
        if ((Number("heel", 0f) != 0f || Number("leeway", 0f) != 0f) && !full)
            throw new Exception("heel= and leeway= need full=1: the half model is mirrored at the centre plane");
        if (full && Number("free", 0f) <= 0f) hull = Whole(hull);
        _heelRise = 0f;
        if (Number("free", 0f) > 0f)
        {
            Vector3[][] rest = GpuFlowSim.ReadStl(Path.Combine(Root, RestPath));
            GpuFlowSim.Buoyancy(rest, out _restForce, out _cgX);              // at rest the centre of mass is over the buoyancy's
            if (c.ContainsKey("rise")) { _rise = Number("rise", 0f) / 1000f; _trim = Number("trim", 0f); }
            if (full)
            {
                // heel and leeway (author's plan 2026-12-15, a matrix for the sim): heeled about the waterline's centre line, then
                // raised or lowered so that in still water it displaces what the upright hull does at the same rise and trim
                var whole = Whole(rest);
                float heel = Number("heel", 0f), leeway = Number("leeway", 0f);
                GpuFlowSim.Buoyancy(Posed(rest, _rise, _trim), out float want, out _);
                float lo = -0.2f, hi = 0.2f;
                for (int it = 0; heel != 0f && it < 40; it++)
                {
                    float mid = 0.5f * (lo + hi);
                    GpuFlowSim.Buoyancy(Posed(whole, _rise + mid, _trim, heel), out float f, out _, true);
                    if (f > want) lo = mid; else hi = mid;
                }
                _heelRise = heel != 0f ? 0.5f * (lo + hi) : 0f;
                hull = Posed(whole, _rise + _heelRise, _trim, heel, leeway);
            }
            else hull = Posed(rest, _rise, _trim);
        }
        var setup = new GpuFlowSim.Setup
        {
            dx = Number("dx", 0.05f), speed = Number("kn", 0f) * 0.514444f, latticeSpeed = Number("ulat", 0.05f),
            xMin = Number("xmin", -6f), xMax = Number("xmax", 12f), width = Number("width", 6f),
            depth = Number("depth", 2.5f), air = Number("air", 0.5f), smagorinsky = Number("cs", 0.25f),
            spongeMetres = new Vector3(Number("sin", 2f), Number("sout", 4f), Number("sside", 2f)),
            spongeStrength = Number("sponge", 0.1f), slip = Number("slip", 1f), blocky = Number("blocky", 0f), full = full
        };
        _sim = new GpuFlowSim(shader, setup, hull, c.ContainsKey("from") ? _previous : null);
        if (Number("vent", 0f) > 0f && hull.Length > 0)
        {
            // an air pocket behind the transom: from the transom's bottom edge up, so the water leaves that edge clean
            float xTop = float.MinValue, zLow = float.MaxValue;
            foreach (var t in hull) for (int i = 0; i < 3; i++) { xTop = Mathf.Max(xTop, t[i].x); }
            foreach (var t in hull) for (int i = 0; i < 3; i++) if (t[i].x > xTop - 0.3f) zLow = Mathf.Min(zLow, t[i].z);
            float xEdge = float.MinValue;
            foreach (var t in hull) for (int i = 0; i < 3; i++) if (t[i].x > xTop - 0.3f && t[i].z < zLow + 0.03f) xEdge = Mathf.Max(xEdge, t[i].x);
            _sim.SetVent(xEdge, xEdge + Number("ventlen", 0.8f), Number("ventwidth", 0.45f), zLow + Number("ventdz", 0f));
            Debug.Log($"vent pocket: from x {xEdge:F2} m, {Number("ventlen", 0.8f):F2} m long, {Number("ventwidth", 0.45f):F2} m wide, above z {zLow + Number("ventdz", 0f):F3} m");
        }
        _sim.Pivot = new Vector3(_cgX - Number("cgfwd", 0f), 0f, 0f);      // cgfwd: the centre of mass this far forward of the rest buoyancy (m), a diagnostic
        _total = Mathf.CeilToInt(Number("seconds", 10f) / _sim.Dt);
        _every = Mathf.Max(1, Mathf.RoundToInt(Number("every", 0.25f) / _sim.Dt));
        _nextRead = 0;
        _rows = new List<float[]>();
        _bins = new List<float[]>();
        if (Number("volume", 0f) > 0f) _total = 1;          // only the set-up: how the hull sits in the cells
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
                          st.near.x, st.near.z, Ripple(), st.moment, st.force.y, st.yaw, st.roll });
        var along = new float[2 * GpuFlowSim.Bins];
        st.binFx.CopyTo(along, 0); st.binFz.CopyTo(along, GpuFlowSim.Bins);
        _bins.Add(along);
        var sb = new StringBuilder("time_s,drag_n,vertical_n,water_mass_change_kg,max_speed_ms,surface_cells,near_drag_n,near_vertical_n,surface_rms_mm,pitch_moment_nm,side_n,yaw_nm,roll_nm\n");
        foreach (var r in _rows) sb.AppendLine(string.Join(",", Array.ConvertAll(r, v => v.ToString("G6", CultureInfo.InvariantCulture))));
        File.WriteAllText(Path.Combine(Dir, _case["name"] + ".csv"), sb.ToString());
        Status($"running {_case["name"]}: t {_sim.Time:F2} s ({100f * _sim.Steps / _total:F0} %), drag {st.force.x:F1} N, vertical {st.force.z:F0} N, " +
               $"mass {st.waterMass - _startMass:F1} kg, max speed {st.maxSpeed:F2} m/s at {st.fastest}");
        if (float.IsNaN(st.maxSpeed) || float.IsNaN(st.force.z)) { Finish("blew up (NaN)"); return; }
        if (_sim.Steps >= _total) Finish("done");
    }

    // heel + puts the starboard side (+y) down, about the rest waterline's centre line; then trim (bow up) about the pivot, the
    // rise; leeway + last, about a vertical line through the pivot: the bow turns to port, so the hull slides to starboard
    static Vector3[][] Posed(Vector3[][] rest, float rise, float trim, float heel = 0f, float leeway = 0f)
    {
        float sin = Mathf.Sin(trim * Mathf.Deg2Rad), cos = Mathf.Cos(trim * Mathf.Deg2Rad);
        float sh = Mathf.Sin(heel * Mathf.Deg2Rad), ch = Mathf.Cos(heel * Mathf.Deg2Rad);
        float sl = Mathf.Sin(leeway * Mathf.Deg2Rad), cl = Mathf.Cos(leeway * Mathf.Deg2Rad);
        var hull = new Vector3[rest.Length][];
        for (int i = 0; i < rest.Length; i++)
        {
            hull[i] = new Vector3[3];
            for (int k = 0; k < 3; k++)
            {
                Vector3 p = rest[i][k];
                p = new Vector3(p.x, p.y * ch + p.z * sh, -p.y * sh + p.z * ch);
                float x = p.x - _cgX;
                p = new Vector3(x * cos + p.z * sin, p.y, -x * sin + p.z * cos + rise);
                hull[i][k] = new Vector3(_cgX + p.x * cl - p.y * sl, p.x * sl + p.y * cl, p.z);
            }
        }
        return hull;
    }

    // the half hull (open at the centre plane) and its mirror image, wound outward
    static Vector3[][] Whole(Vector3[][] half)
    {
        var whole = new List<Vector3[]>(half);
        foreach (var t in half)
            whole.Add(new[] { new Vector3(t[0].x, -t[0].y, t[0].z), new Vector3(t[2].x, -t[2].y, t[2].z), new Vector3(t[1].x, -t[1].y, t[1].z) });
        return whole.ToArray();
    }

    // the next pose: where the water's lift would carry the weight with no pitching moment, taking the change of
    // buoyancy with sinkage and trim as the stiffness
    static string Float(float up, float moment, float drag)
    {
        // a horizontal tow at towz metres above the waterline pulls forward with the hull's drag: a bow-down moment (no friction)
        float towz = Number("towz", 0f);
        moment -= drag * towz;
        // towdeg: the line runs that many degrees down from the hull toward the tower, attached towx metres forward of the pivot
        // (the bow): it pulls the hull down by drag x tan(angle) there, a bow-down moment too
        float towDown = drag * Mathf.Tan(Number("towdeg", 0f) * Mathf.Deg2Rad);
        up -= towDown;
        moment -= towDown * Number("towx", 0f);
        float weight = Number("weight", _case.ContainsKey("rest") ? _restForce : 1570f);
        var rest = GpuFlowSim.ReadStl(Path.Combine(Root, RestPath));
        void Still(float rise, float trim, out float force, out float bowUp)
        {
            GpuFlowSim.Buoyancy(Posed(rest, rise, trim), out force, out float x);
            bowUp = -(x - (_cgX - Number("cgfwd", 0f))) * force;
        }
        float stepRise = Number("steprise", 0.005f), stepTrim = Number("steptrim", 0.25f);      // the probe steps for the stiffness
        float ef = weight - up, em = -moment;
        float maxRise = Number("maxrise", 0.025f), maxTrim = Number("maxtrim", 0.8f);
        float dRise, dTrim;
        if (Number("newton", 0f) > 0f)
        {
            // the first scheme (to 2026-12-15): coupled hydrostatic stiffness at the present pose. At 9 kn on the ILCA it ran away
            // (the water's bow-up moment made it rise and trim further, losing lift each stage: the hull "hung" with half its weight unheld)
            Still(_rise, _trim, out float f0, out float m0);
            Still(_rise + stepRise, _trim, out float fr, out float mr);
            Still(_rise, _trim + stepTrim, out float ft, out float mt);
            float a = (fr - f0) / stepRise, b = (ft - f0) / stepTrim, c = (mr - m0) / stepRise, d = (mt - m0) / stepTrim;
            float det = a * d - b * c;
            dRise = 0.8f * (ef * d - b * em) / det;
            dTrim = 0.8f * (a * em - ef * c) / det;
        }
        else
        {
            // heave and pitch each by the hull's own stiffness at rest (level, still water): the lift is put right by sinking or
            // rising, the moment by trimming. Same balance point as a coupled step where one exists, and it cannot run away.
            Still(0f, 0f, out float f0, out float m0);
            Still(stepRise, 0f, out float fr, out float _);
            Still(0f, stepTrim, out float _, out float mt);
            dRise = 0.8f * ef / ((fr - f0) / stepRise);
            dTrim = 0.8f * em / ((mt - m0) / stepTrim);
        }
        dRise = Mathf.Clamp(dRise, -maxRise, maxRise);
        dTrim = Mathf.Clamp(dTrim, -maxTrim, maxTrim);
        string text = $"floating: rise {_rise * 1000:F1} mm, trim {_trim:F2} deg (bow up); lift {up:F0} N of {weight:F0} N weight, " +
                      $"pitch moment {moment:F0} Nm (with the tow {towz:F2} m up, drag {drag:F0} N)\n";
        if (Number("hold", 0f) > 0f)
        {
            // held at the given pose (author's choice 2026-12-15, for the data set at the tanks' measured poses): the force balance is
            // reported, the hull is not moved
            text += "held at this pose (hold=1): lift and moment are what the water gives here\n";
            return text;
        }
        _rise += dRise; _trim += dTrim;
        text += $"next pose: rise {_rise * 1000:F1} mm, trim {_trim:F2} deg\n";
        return text;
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
        int from = Number("free", 0f) > 0f ? _rows.Count / 2 : _rows.Count * 2 / 3;
        const int Columns = 13;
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
        var restMesh = GpuFlowSim.ReadStl(Path.Combine(Root, Number("free", 0f) > 0f ? RestPath : (_case.TryGetValue("stl", out string s0) ? s0 : RestPath)));
        float lwl = GpuFlowSim.WaterlineLength(restMesh);
        GpuFlowSim.Buoyancy(restMesh, out float restBuoyancy, out float _);
        float volume = restBuoyancy / (GpuFlowSim.WaterDensity * GpuFlowSim.Gravity);
        float froude = Number("kn", 0f) * 0.514444f / Mathf.Sqrt(GpuFlowSim.Gravity * Mathf.Max(lwl, 1e-6f));
        float lam = lwl / Mathf.Pow(Mathf.Max(volume, 1e-9f), 1f / 3f);
        float factor = GpuFlowSim.DragFactor(_sim.Dx, lwl), speedFactor = GpuFlowSim.SpeedFactor(froude, lam);
        report.AppendLine($"cell {_sim.Dx * 100:F1} cm = {_sim.Dx / Mathf.Max(lwl, 1e-6f) * 100:F2} % of the {lwl:F2} m waterline: cell factor x{factor:F3}; " +
                          $"Froude {froude:F3}, Lwl/volume^(1/3) {lam:F2}: speed factor x{speedFactor:F3}; corrected drag {mean[1] * factor * speedFactor:F1} N");
        if (RestPath.EndsWith("ilca_rest.stl") && Mathf.Abs(_sim.Dx - 0.05f) < 0.002f)
            report.AppendLine($"ILCA factor from the held tank-pose runs x{GpuFlowSim.IlcaHeldFactor(froude):F3}: drag {mean[1] * GpuFlowSim.IlcaHeldFactor(froude):F1} N");
        report.AppendLine($"drag {mean[1]:F1} ± {sd[1]:F1} N   vertical {mean[2]:F0} ± {sd[2]:F0} N" +
                          (_expected > 0f ? $"   buoyancy of the mesh at rest {_expected:F0} N" : ""));
        if (_sim.Full)
            report.AppendLine($"whole hull (full=1), heel {Number("heel", 0f):F1} deg, leeway {Number("leeway", 0f):F1} deg, heel rise {_heelRise * 1000:F1} mm: " +
                              $"side {mean[10]:F1} ± {sd[10]:F1} N (+ to starboard)   yaw {mean[11]:F1} ± {sd[11]:F1} Nm (+ bow to port)   " +
                              $"roll {mean[12]:F1} ± {sd[12]:F1} Nm (+ starboard up)   pitch {mean[9]:F0} Nm, about x {_sim.Pivot.x:F3} m");
        if (_expected > 0f)
        {
            report.AppendLine($"pressure as read 1.2 cells out: drag {mean[6]:F1} ± {sd[6]:F1} N   vertical {mean[7]:F0} ± {sd[7]:F0} N");
        }
        if (_expected > 0f)
            report.AppendLine($"hull in cells: {_sim.VoxelVolume * 1000:F1} litres below the water against the mesh's " +
                              $"{_expected / (GpuFlowSim.WaterDensity * GpuFlowSim.Gravity) * 1000:F1} litres; " +
                              $"{_sim.ThinShare:F0} % of the wet skin has less than a cell of hull behind it");
        report.AppendLine($"water mass change {mean[3]:F1} kg   max speed {mean[4]:F2} m/s   surface rms {mean[8]:F1} mm   (means over the last {(Number("free", 0f) > 0f ? "half" : "third")})");
        _sim.Read();
        report.AppendLine($"fastest cell at the end: {_sim.Measure().fastest}");
        if (_expected > 0f)
        {
            _sim.Read();
            var last = _sim.Measure();
            report.AppendLine($"hull below the still level with no water found beside it {last.drySharePercent:F1} %; " +
                              $"pressure read minus still water's {last.pressureErrorPa:F0} Pa (mean)");
        }
        if (Number("free", 0f) > 0f) report.Append(Float(mean[2], mean[9], mean[1]));
        File.WriteAllText(Path.Combine(Dir, _case["name"] + "_report.txt"), report.ToString());
        Pictures();
        File.WriteAllText(Path.Combine(Dir, _case["name"] + "_profile.csv"), _sim.Profile());
        if (Number("stern", 0f) > 0f)          // the water against the hull's underside near the stern, at three offsets from the centre line
            File.WriteAllText(Path.Combine(Dir, _case["name"] + "_stern.csv"), _sim.SternTable(new[] { 0.02f, 0.15f, 0.3f }, Number("sternfrom", 0f), Number("sternto", 2.6f)));
        if (_expected > 0f && n > 0)
        {
            var along = new StringBuilder("x_m,drag_n,vertical_n\n");
            for (int b = 0; b < GpuFlowSim.Bins; b++)
            {
                float fx = 0, fz = 0;
                for (int i = from; i < _bins.Count; i++) { fx += _bins[i][b]; fz += _bins[i][GpuFlowSim.Bins + b]; }
                along.AppendLine($"{-2.75f + 0.25f * (b + 0.5f):F3},{fx / n:F1},{fz / n:F1}");
            }
            File.WriteAllText(Path.Combine(Dir, _case["name"] + "_hullforce.csv"), along.ToString());
        }
        _previous = _sim;                 // its cells stay readable, so a later case can carry on from them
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
        _top = Sized(_top, _sim.Nx, _sim.Full ? _sim.Ny : _sim.Ny * 2);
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
                if (_sim.Full) { _top.SetPixel(i, j, col); continue; }      // starboard (+y) at the top, as in the half model's picture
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
