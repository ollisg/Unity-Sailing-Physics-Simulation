// Temporary: tows the boat at set speeds and heels, saves pictures and counts drops inside the hull. Not for the repository's Assets.
// Temp/wake_shots.flag: line 1 output folder (relative to the project), then lines "name wind_kn speed_ms heel_deg yaw_deg_s seconds". Enters Play by itself.
// Temp/wake_refresh.flag: refreshes the assets.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
static class TempWakeShots
{
    static string P(string f) => Path.Combine(Application.dataPath, "../Temp/" + f);
    static TempWakeShots()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += s =>
        {
            if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetInt("wakeGate", -1) >= 0)
            { StartMenuGate.Enabled = true; SessionState.EraseInt("wakeGate"); }
        };
    }
    class Case { public string name; public float wind, v, heel, yaw, secs, trim; }
    static List<Case> _cases; static int _i; static string _out; static float _t0; static StringBuilder _log;
    static Rigidbody _rb; static HullBuoyancy _hull; static Camera _cam; static float _head; static bool _begun; static float _nextCount;
    static long _drops, _inside; static List<float> _lat = new List<float>(), _hi = new List<float>(); static int _peak;
    static List<(string, ProfilerRecorder)> _rec; static Dictionary<string, double> _sum = new Dictionary<string, double>(); static int _frames; static double _frameMs; static int _lastFrame; static double _gpu; static int _gpuN; static bool _perf; static FrameTiming[] _ft = new FrameTiming[1];

    [MenuItem("Tools/Temp/Wake Shots")]
    static void Begin() { }

    static void Tick()
    {
        if (!EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (File.Exists(P("wake_refresh.flag"))) { File.Delete(P("wake_refresh.flag")); AssetDatabase.Refresh(); return; }
            if (!EditorApplication.isCompiling && File.Exists(P("wake_play.flag"))) { File.Delete(P("wake_play.flag")); EditorApplication.EnterPlaymode(); return; }
            if (EditorApplication.isCompiling || !File.Exists(P("wake_shots.flag"))) return;
            SessionState.SetInt("wakeGate", StartMenuGate.Enabled ? 1 : 0);
            StartMenuGate.Enabled = false;
            File.Move(P("wake_shots.flag"), P("wake_shots.run"));
            EditorApplication.EnterPlaymode();
            return;
        }
        if (!EditorApplication.isPlaying) return;
        if (File.Exists(P("wake_stop.flag"))) { File.Delete(P("wake_stop.flag")); EditorApplication.ExitPlaymode(); return; }
        if (_cases == null)
        {
            if (!File.Exists(P("wake_shots.run")) || Time.timeSinceLevelLoad < 1f) return;
            var l = File.ReadAllLines(P("wake_shots.run")); File.Delete(P("wake_shots.run"));
            Application.runInBackground = true; _perf = File.Exists(P("wake_perf.flag"));
            _out = Path.Combine(Application.dataPath, "..", l[0].Trim()); Directory.CreateDirectory(_out);
            _cases = l.Skip(1).Where(x => x.Trim().Length > 0).Select(x => x.Trim().Split(' ')).Select(a => new Case { name = a[0], wind = F(a[1]), v = F(a[2]), heel = F(a[3]), yaw = F(a[4]), secs = F(a[5]), trim = a.Length > 6 ? F(a[6]) : 0f }).ToList();
            _hull = Object.FindAnyObjectByType<HullBuoyancy>(); _rb = _hull.GetComponent<Rigidbody>(); _cam = Camera.main;
            var chase = _cam.GetComponent<MainCamera>(); if (chase != null) chase.enabled = false;
            Vector3 f0 = Vector3.ProjectOnPlane(_hull.HullForward, Vector3.up); _head = Mathf.Atan2(f0.x, f0.z) * Mathf.Rad2Deg;
            _log = new StringBuilder(); _i = 0; _begun = false;
        }
        if (_i >= _cases.Count)
        {
            File.WriteAllText(Path.Combine(_out, "report.txt"), _log.ToString());
            _cases = null; EditorApplication.ExitPlaymode(); return;
        }
        var c = _cases[_i];
        if (!_begun)
        {
            _begun = true; _t0 = Time.time; _drops = _inside = 0; _lat.Clear(); _hi.Clear(); _peak = 0; _frames = 0; _frameMs = 0; _gpu = 0; _gpuN = 0; _sum.Clear(); _rec = null;
            Vector3 f1 = Fwd(); Vector3 to = -Vector3.Cross(Vector3.up, f1);
            WeatherController.Instance.SetWind(c.wind * 0.514444f, Mathf.Atan2(to.z, to.x) * Mathf.Rad2Deg);
            Object.FindAnyObjectByType<GerstnerWaveController>().SnapToWeather();
        }
        float t = Time.time - _t0;
        if (_perf) { Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0; }
        if (t > c.secs - 2.5f) _head += c.yaw * Time.deltaTime;      // the turn is at the end
        Vector3 f = Fwd();
        _rb.linearVelocity = f * c.v + Vector3.up * _rb.linearVelocity.y;
        _rb.angularVelocity = Vector3.zero;
        _rb.rotation = Quaternion.AngleAxis(c.heel, f) * Quaternion.LookRotation(f, Vector3.up) * Quaternion.Euler(-c.trim, 0f, 0f) * Quaternion.Inverse(Quaternion.LookRotation(_hull.LocalForward, _hull.LocalUp));
        Vector3 p = _rb.position; p.y = 0f;
        _cam.transform.position = p - f * 8f + Vector3.up * 4f; _cam.transform.LookAt(p);
        if (t > 3f)
        {
            if (_rec == null)
            {
                var hs = new List<ProfilerRecorderHandle>(); ProfilerRecorderHandle.GetAvailable(hs);
                _rec = new List<(string, ProfilerRecorder)>();
                foreach (var h in hs)
                {
                    var d = ProfilerRecorderHandle.GetDescription(h);
                    if (d.UnitType == ProfilerMarkerDataUnit.TimeNanoseconds && (d.Name.StartsWith("HullSp") || d.Name.StartsWith("HullWake") || d.Name.StartsWith("HullWater") || d.Name.StartsWith("GerstnerWave") || d.Name == "ParticleSystem.Update" || d.Name.StartsWith("Sailing.")))
                    { var r = new ProfilerRecorder(h, 1, ProfilerRecorderOptions.Default); r.Start(); _rec.Add((d.Name, r)); }
                }
            }
            bool timing = _perf || t < 0.5f * c.secs;   // frame times first, the slow count of drops after
            if (timing && Time.frameCount != _lastFrame)
            {
                _lastFrame = Time.frameCount; _frames++; FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, _ft) > 0 && _ft[0].gpuFrameTime > 0) { _gpu += _ft[0].gpuFrameTime; _gpuN++; } _frameMs += Time.unscaledDeltaTime * 1000.0;
                foreach (var (n, r) in _rec) { _sum.TryGetValue(n, out double s); _sum[n] = s + r.LastValue * 1e-6; }
            }
            if (!timing && Time.time > _nextCount) { _nextCount = Time.time + 0.2f; Count(); }
        }
        if (t < c.secs) return;
        if (!_perf) Shots(c);
        _lat.Sort(); _hi.Sort();
        _log.AppendLine($"{c.name} v {c.v} heel {c.heel}: drops seen {_drops}, inside hull {_inside} ({100.0 * _inside / System.Math.Max(_drops, 1):F1} %), peak alive {_peak}, lateral p50 {Q(_lat, .5f):F2} p95 {Q(_lat, .95f):F2} m, height p95 {Q(_hi, .95f):F2} m, frame {_frameMs / Mathf.Max(_frames, 1):F2} ms, gpu {_gpu / Mathf.Max(_gpuN, 1):F2} ms ({_gpuN})");
        foreach (var kv in _sum.Where(k => k.Value / Mathf.Max(_frames, 1) > 0.002).OrderByDescending(k => k.Value)) _log.AppendLine($"    {kv.Key}: {kv.Value / Mathf.Max(_frames, 1):F3} ms per frame");
        foreach (var (_, r) in _rec) r.Dispose();
        _i++; _begun = false;
    }
    static float Q(List<float> l, float q) => l.Count == 0 ? 0f : l[Mathf.Min((int)(q * l.Count), l.Count - 1)];
    static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
    static Vector3 Fwd() => new Vector3(Mathf.Sin(_head * Mathf.Deg2Rad), 0f, Mathf.Cos(_head * Mathf.Deg2Rad));

    static ParticleSystem.Particle[] _buf = new ParticleSystem.Particle[20000];
    static void Count()
    {
        var v = _hull.LocalVertices; var tr = _hull.Triangles; var m = _hull.transform.worldToLocalMatrix;
        Vector3 up = _hull.LocalUp, side = _hull.LocalSide; int alive = 0;
        foreach (var ps in Resources.FindObjectsOfTypeAll<ParticleSystem>())
        {
            if (!ps.name.StartsWith("Hull") ) continue;
            int n = ps.GetParticles(_buf); alive += n;
            for (int i = 0; i < n; i++)
            {
                Vector3 q = m.MultiplyPoint3x4(_buf[i].position); _drops++;
                _lat.Add(Mathf.Abs(Vector3.Dot(q, side))); _hi.Add(_buf[i].position.y - _rb.position.y);
                int hits = 0;       // parity along an odd direction
                Vector3 d = (up + side * 0.0137f + _hull.LocalForward * 0.0071f).normalized;
                for (int k = 0; k < tr.Length; k += 3) if (Hit(q, d, v[tr[k]], v[tr[k + 1]], v[tr[k + 2]])) hits++;
                if ((hits & 1) == 1) _inside++;
            }
        }
        _peak = Mathf.Max(_peak, alive);
    }
    static bool Hit(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 e1 = b - a, e2 = c - a, h = Vector3.Cross(d, e2); float det = Vector3.Dot(e1, h); if (Mathf.Abs(det) < 1e-10f) return false;
        float inv = 1f / det; Vector3 s = o - a; float u = inv * Vector3.Dot(s, h); if (u < 0f || u > 1f) return false;
        Vector3 q = Vector3.Cross(s, e1); float w = inv * Vector3.Dot(d, q); if (w < 0f || u + w > 1f) return false;
        return inv * Vector3.Dot(e2, q) > 0f;
    }

    static void Shots(Case c)
    {
        Vector3 f = Fwd(), right = Vector3.Cross(Vector3.up, f), p = _rb.position; p.y = 0f;
        Vector3 lee = -right;
        void Shot(string n, Vector3 from, Vector3 look, float fov, Vector3 upv)
        {
            float old = _cam.fieldOfView; _cam.fieldOfView = fov;
            _cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from, upv));
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var was = _cam.targetTexture;
            _cam.targetTexture = rt; _cam.Render(); _cam.targetTexture = was;
            RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(_out, $"{c.name}_{n}.jpg"), tex.EncodeToJPG(88)); Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt); _cam.fieldOfView = old;
        }
        Shot("heli", p + lee * 16f - f * 8f + Vector3.up * 14f, p - f * 4.5f, 38f, Vector3.up);
        Shot("top", p - f * 5f + Vector3.up * 14f, p - f * 5f, 55f, right);
        Shot("lee", p + lee * 5.5f + f * 1.5f + Vector3.up * 1.2f, p + Vector3.up * 0.2f, 45f, Vector3.up);
        Shot("wind", p - lee * 5.5f + f * 1.5f + Vector3.up * 1.2f, p + Vector3.up * 0.2f, 45f, Vector3.up);
        Shot("stern", p - f * 6.5f + lee * 1.2f + Vector3.up * 2.6f, p + f * 0.5f, 55f, Vector3.up);
    }
}
