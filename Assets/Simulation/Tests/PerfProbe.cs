using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Unity.Profiling;
using Unity.Profiling.LowLevel;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;

/// <summary>
/// Performance diagnostic, not a pass/fail test. Sails the boat on its own (beam reach, rudder holds heading, hike holds
/// heel) and measures frame time and where it goes, in a series of scenarios: the scene as shipped (uncapped, and capped
/// at 120 and 60 fps) and the same with one feature switched off at a time, so the cost of each shows as a difference.
/// Output is JSON.
///
/// Start: create the text file Temp/run_perf.flag (line 1 = output folder, line 2 = comma separated scenario names or
/// "all"), then press Play. The probe finds the file, deletes it and runs. The Game view should be maximised and in front.
/// </summary>
[DisallowMultipleComponent]
public class PerfProbe : MonoBehaviour
{
    static string _outDir, _filter;
    public float windSpeed = 6f, windFromDeg = 100f, sheetDeg = 45f, warmup = 3f, measure = 10f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        // Player: command line  -perf-out <folder> [-perf-scenarios a,b,c] [-perf-measure seconds]
        // Editor: the flag file described above
        string outDir = null, filter = "all"; float measureSecs = -1f;
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-perf-out") outDir = args[i + 1];
            else if (args[i] == "-perf-scenarios") filter = args[i + 1];
            else if (args[i] == "-perf-measure") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out measureSecs);
        }
        if (outDir == null)
        {
            string flag = Path.Combine(Application.dataPath, "..", "Temp", "run_perf.flag");
            if (!File.Exists(flag)) return;
            string[] lines = File.ReadAllLines(flag);
            File.Delete(flag);
            outDir = lines.Length > 0 ? lines[0].Trim() : Path.Combine(Application.dataPath, "..", "Temp");
            if (lines.Length > 1) filter = lines[1].Trim();
            if (lines.Length > 2) float.TryParse(lines[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out measureSecs);
        }
        _outDir = outDir; _filter = filter;
        var go = new GameObject("PerfProbe");
        DontDestroyOnLoad(go);
        var p = go.AddComponent<PerfProbe>();
        if (measureSecs > 0f) p.measure = measureSecs;
    }

    // ---------------------------------------------------------------- results

    [Serializable]
    public class Result
    {
        public string name, note;
        public int targetFps, frames, fixedSteps;
        public float seconds, fps, msMean, msP50, msP95, msP99, msMax, pctOver8_33, pctOver10, pctOver12_5;
        public float cpuMainMs, cpuRenderMs, gpuMs, presentWaitMs, waitForTargetMs;
        public float speedKn, heelRmsDeg, sailDriveN;   // behaviour fingerprint: the optimisations must not change the sailing
        public float gcBytesPerFrame, gcAllocsPerFrame, gcCollections, drawCalls, setPass, triangles, batches;
        public string[] markerName; public float[] markerMsPerSec; public float[] markerMsPerFrame;
    }

    [Serializable]
    public class Report
    {
        public string device, cpu, gpu, api, unityVersion, scriptingBackend, fullscreenMode;
        public int width, height, vsync, physicsHz;
        public float refreshHz;
        public float waveCount, sampleWaterUs, getHeightUs, wavesUsedBySampling;
        public float samplingMaxDiff, samplingPoints, clothSolverDiff, clothMeshDiff, hullForwardDotBow;   // exactness checks (see Verify)
        public Result[] results;
        public string[] availableMarkers;
    }

    class Scenario
    {
        public string name, note; public int fps = -1;
        public Action apply, revert;
    }

    // ---------------------------------------------------------------- state

    Rigidbody _rb; HullBuoyancy _hull; FoilForces _foils; BoomRig _rig; SailorPose _sailor; GerstnerWaveController _sea;
    float _headTarget, _hikeI;
    bool _measuring;
    int _fixedCount;
    double _sumSpeed, _sumHeel2, _sumDrive;
    SailCloth _cloth;

    readonly List<float> _frameMs = new List<float>(8192);
    readonly List<ProfilerRecorder> _recs = new List<ProfilerRecorder>();
    readonly List<string> _recNames = new List<string>();
    readonly List<double> _recSum = new List<double>();
    ProfilerRecorder _mainThread, _gc, _gcCount, _draw, _setPass, _tris, _batches;
    double _sMain, _sGc, _sGcCount, _sDraw, _sSetPass, _sTris, _sBatches; int _nSys;
    double _sCpuMain, _sRender, _sGpu, _sPresentWait; int _nTiming;
    readonly FrameTiming[] _ft = new FrameTiming[1];

    static readonly string[] ExtraMarkers =
    {
        "Update.ScriptRunBehaviourUpdate", "FixedUpdate.ScriptRunBehaviourFixedUpdate", "PreLateUpdate.ScriptRunBehaviourLateUpdate",
        "FixedUpdate.PhysicsFixedUpdate", "Physics.Simulate", "Physics.Processing", "Physics.FetchResults",
        "PostLateUpdate.FinishFrameRendering", "PostLateUpdate.UpdateAllRenderers", "PostLateUpdate.PlayerUpdateCanvases",
        "Camera.Render", "Gfx.WaitForPresentOnGfxThread", "Gfx.PresentFrame", "WaitForTargetFPS",
        "Animators.Update", "PreLateUpdate.DirectorUpdateAnimationBegin", "PreLateUpdate.AnimatorUpdate", "ParticleSystem.Update",
        "UGUI.Rendering.RenderOverlays", "GUI.Repaint", "IMGUI.Repaint", "PlayerLoop.GUIUpdate", "Update.GUIUpdate",
        "Gfx.ProcessCommands", "RenderPipelineManager.BeginContextRendering", "Inl_RenderCameraStack", "UniversalRenderPipeline.RenderSingleCameraInternal: Main Camera",
        "Graphics.Blit",
    };

    // ---------------------------------------------------------------- run

    void Start() { StartCoroutine(Run()); }

    IEnumerator Run()
    {
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        yield return new WaitForSeconds(1f);

        _hull = FindAnyObjectByType<HullBuoyancy>(FindObjectsInactive.Include);
        if (_hull == null) { Debug.LogError("PerfProbe: no HullBuoyancy in the scene."); yield break; }
        _rb = _hull.GetComponent<Rigidbody>();
        _foils = _hull.GetComponent<FoilForces>();
        _rig = _hull.GetComponentInChildren<BoomRig>(true);
        _sailor = _hull.GetComponentInChildren<SailorPose>(true);
        _cloth = _hull.GetComponentInChildren<SailCloth>(true);
        _sea = FindAnyObjectByType<GerstnerWaveController>();
        var weather = WeatherController.Instance;

        Vector3 fwd = Vector3.ProjectOnPlane(_hull.HullForward, Vector3.up).normalized;
        Vector3 from = Quaternion.AngleAxis(windFromDeg, Vector3.up) * fwd;
        Vector3 wind = -from;
        weather.SetWind(windSpeed, Mathf.Atan2(wind.z, wind.x) * Mathf.Rad2Deg);
        if (_rig != null) _rig.sheetMaxAngle = sheetDeg;
        if (_sea != null) _sea.SnapToWeather();
        _headTarget = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
        _autopilot = true;

        var scenarios = BuildScenarios();
        var results = new List<Result>();
        foreach (var sc in scenarios)
        {
            if (_filter != "all" && Array.IndexOf(_filter.Split(','), sc.name) < 0) continue;
            Debug.Log($"PerfProbe: scenario {sc.name} ...");
            sc.apply?.Invoke();
            Application.targetFrameRate = sc.fps;
            yield return new WaitForSecondsRealtime(warmup);
            BeginMeasure();
            float t0 = Time.realtimeSinceStartup;
            yield return new WaitForSecondsRealtime(measure);
            var r = EndMeasure(sc, Time.realtimeSinceStartup - t0);
            results.Add(r);
            sc.revert?.Invoke();
            yield return new WaitForSecondsRealtime(0.5f);
        }
        _autopilot = false;

        var rep = new Report
        {
            device = SystemInfo.deviceModel, cpu = SystemInfo.processorType + " x" + SystemInfo.processorCount,
            gpu = SystemInfo.graphicsDeviceName, api = SystemInfo.graphicsDeviceType.ToString(), unityVersion = Application.unityVersion,
            scriptingBackend = Application.isEditor ? "Editor (Mono JIT)" : "Player, development build, " + (UnityEngine.Scripting.GarbageCollector.isIncremental ? "incremental GC" : "GC"),
            width = Screen.width, height = Screen.height, vsync = QualitySettings.vSyncCount,
            refreshHz = (float)Screen.currentResolution.refreshRateRatio.value, fullscreenMode = Screen.fullScreenMode.ToString(),
            physicsHz = Mathf.RoundToInt(1f / Time.fixedDeltaTime),
            waveCount = _sea != null ? _sea.waveCount : 0,
            results = results.ToArray(),
        };
        Bench(rep);
        Verify(rep);
        rep.availableMarkers = ListMarkers();
        Directory.CreateDirectory(_outDir);
        File.WriteAllText(Path.Combine(_outDir, "perf_report.json"), JsonUtility.ToJson(rep, true));
        Debug.Log("PerfProbe: done, wrote " + Path.Combine(_outDir, "perf_report.json"));
        Application.targetFrameRate = -1;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---------------------------------------------------------------- scenarios

    List<Scenario> BuildScenarios()
    {
        var list = new List<Scenario>();
        var cam = Camera.main;
        var urp = UniversalRenderPipeline.asset;
        var light = FindObjectsByType<Light>(FindObjectsSortMode.None);
        var controls = _hull.GetComponent<BoatControls>();
        var polar = _hull.GetComponent<PolarDiagramHUD>();
        var cloth = _hull.GetComponentInChildren<SailCloth>(true);
        var particles = FindAnyObjectByType<WindParticles>();
        var clouds = FindAnyObjectByType<SkyClouds>();
        var volume = FindAnyObjectByType<Volume>();
        GameObject clipmap = null;
        var wc = FindAnyObjectByType<WaterClipmap>();
        Material waterMat = _sea != null ? _sea.waterMaterial : null;

        Scenario Add(string n, int fps, string note, Action a = null, Action r = null)
        { var s = new Scenario { name = n, fps = fps, note = note, apply = a, revert = r }; list.Add(s); return s; }

        Add("baseline", -1, "scene as shipped, uncapped (how much headroom there is)");
        Add("cap120", 120, "scene as shipped, capped at 120 fps (the test target)");
        Add("cap60", 60, "scene as shipped, capped at 60 fps (current FrameRateCap)");

        if (cam != null)
            Add("camera_off", -1, "camera disabled: simulation and scripts only, no rendering", () => cam.enabled = false, () => cam.enabled = true);
        if (wc != null)
            Add("water_off", -1, "ocean not drawn", () => { var root = GameObject.Find("Water Clipmap"); clipmap = root; if (root != null) root.SetActive(false); },
                () => { if (clipmap != null) clipmap.SetActive(true); });
        if (_sea != null)
        {
            bool pf = _sea.persistentFoam, hw = _sea.hullWaves;
            Add("foam_off", -1, "persistent foam map and hull waves off", () => _sea.persistentFoam = false, () => _sea.persistentFoam = pf);
            float fr = _sea.foamUpdateRate;
            Add("foam_perframe", -1, "foam map advanced every rendered frame instead of at Foam Update Rate", () => _sea.foamUpdateRate = 0f, () => _sea.foamUpdateRate = fr);
            Add("hullwaves_off", -1, "hull wave height field off (foam map stays)", () => _sea.hullWaves = false, () => _sea.hullWaves = hw);
            var hm = _sea.hullWaveModel;
            Add("hullwaves_simple", -1, "hull waves with the Simple model (before 2026-12-16)",
                () => _sea.hullWaveModel = GerstnerWaveController.HullWaveModel.Simple, () => _sea.hullWaveModel = hm);
            bool al = _sea.airLayer;
            Add("air_off", -1, "foam map without its air layer", () => _sea.airLayer = false, () => _sea.airLayer = al);
            var spray = FindAnyObjectByType<HullSpray>();
            if (spray != null) Add("spray_off", -1, "no spray off the hull", () => spray.enabled = false, () => spray.enabled = true);
        }
        if (light.Length > 0)
        {
            var old = new LightShadows[light.Length];
            for (int i = 0; i < light.Length; i++) old[i] = light[i].shadows;
            Add("shadows_off", -1, "light shadows off",
                () => { foreach (var l in light) l.shadows = LightShadows.None; },
                () => { for (int i = 0; i < light.Length; i++) light[i].shadows = old[i]; });
        }
        if (volume != null && volume.profile != null && volume.profile.TryGet(out Bloom bloom))
        {
            bool was = bloom.active;
            Add("bloom_off", -1, "bloom off", () => bloom.active = false, () => bloom.active = was);
        }
        if (clouds != null)
            Add("clouds_off", -1, "SkyClouds script off", () => clouds.enabled = false, () => clouds.enabled = true);
        if (controls != null || polar != null)
            Add("gui_off", -1, "IMGUI (controls readout, wind dial, polar diagram) off",
                () => { if (controls != null) controls.enabled = false; if (polar != null) polar.enabled = false; },
                () => { if (controls != null) controls.enabled = true; if (polar != null) polar.enabled = true; });
        if (cloth != null)
            Add("cloth_off", -1, "sail cloth simulation and mesh update off", () => cloth.enabled = false, () => cloth.enabled = true);
        if (particles != null)
            Add("particles_off", -1, "wind streak particles off", () => particles.gameObject.SetActive(false), () => particles.gameObject.SetActive(true));

        // diagnostics: these change the picture, they only show what the GPU is limited by
        if (urp != null)
        {
            float rs = urp.renderScale;
            Add("diag_res50", -1, "DIAGNOSTIC render scale 0.5: tells pixel-bound from vertex-bound", () => urp.renderScale = 0.5f, () => urp.renderScale = rs);
        }
        if (waterMat != null && waterMat.HasProperty("_TessPixels"))
        {
            float tp = waterMat.GetFloat("_TessPixels");
            Add("diag_tess16", -1, "DIAGNOSTIC target triangle edge 16 px instead of the material value", () => waterMat.SetFloat("_TessPixels", 16f), () => waterMat.SetFloat("_TessPixels", tp));
        }
        if (_sea != null)
        {
            int wcnt = _sea.waveCount;
            Add("diag_waves32", -1, "DIAGNOSTIC 32 waves instead of 64", () => { _sea.waveCount = 32; _sea.Rebuild(); }, () => { _sea.waveCount = wcnt; _sea.Rebuild(); });
        }
        return list;
    }

    // ---------------------------------------------------------------- measuring

    static Dictionary<string, ProfilerRecorderHandle> Handles()
    {
        var all = new List<ProfilerRecorderHandle>();
        ProfilerRecorderHandle.GetAvailable(all);
        var map = new Dictionary<string, ProfilerRecorderHandle>();
        foreach (var h in all)
        {
            var d = ProfilerRecorderHandle.GetDescription(h);
            if (!map.ContainsKey(d.Name)) map[d.Name] = h;
        }
        return map;
    }

    static string[] ListMarkers()
    {
        var names = new List<string>(Handles().Keys);
        names.Sort(StringComparer.Ordinal);
        return names.ToArray();
    }

    void BeginMeasure()
    {
        _frameMs.Clear(); _fixedCount = 0; _sumSpeed = _sumHeel2 = _sumDrive = 0;
        foreach (var r in _recs) r.Dispose();
        _recs.Clear(); _recNames.Clear(); _recSum.Clear();
        var map = Handles();
        var want = new List<string>(PerfMarkers.Names);
        want.AddRange(ExtraMarkers);
        foreach (var n in want)
            if (map.TryGetValue(n, out var h))
            {
                _recs.Add(new ProfilerRecorder(h, 1, ProfilerRecorderOptions.Default | ProfilerRecorderOptions.SumAllSamplesInFrame | ProfilerRecorderOptions.StartImmediately));
                _recNames.Add(n); _recSum.Add(0);
            }
        _mainThread = StartSys(map, "Main Thread");
        _gcCount = StartSys(map, "GC Allocation In Frame Count");
        _sGcCount = 0;
        _gc = StartSys(map, "GC Allocated In Frame");
        _draw = StartSys(map, "Draw Calls Count");
        _setPass = StartSys(map, "SetPass Calls Count");
        _tris = StartSys(map, "Triangles Count");
        _batches = StartSys(map, "Batches Count");
        _sMain = _sGc = _sDraw = _sSetPass = _sTris = _sBatches = 0; _nSys = 0;
        _sCpuMain = _sRender = _sGpu = _sPresentWait = 0; _nTiming = 0;
        _gcCollect0 = GC.CollectionCount(0);
        _measuring = true;
    }

    int _gcCollect0;

    static ProfilerRecorder StartSys(Dictionary<string, ProfilerRecorderHandle> map, string name)
    {
        return map.TryGetValue(name, out var h) ? new ProfilerRecorder(h, 1, ProfilerRecorderOptions.Default | ProfilerRecorderOptions.StartImmediately) : default;
    }

    Result EndMeasure(Scenario sc, float seconds)
    {
        _measuring = false;
        int n = _frameMs.Count;
        var sorted = new List<float>(_frameMs); sorted.Sort();
        float Pct(float p) => n == 0 ? 0f : sorted[Mathf.Min(n - 1, (int)(n * p))];
        float mean = 0f; int over = 0, over10 = 0, over125 = 0;
        foreach (var x in _frameMs) { mean += x; if (x > 8.34f) over++; if (x > 10f) over10++; if (x > 12.5f) over125++; }
        mean = n > 0 ? mean / n : 0f;
        var r = new Result
        {
            name = sc.name, note = sc.note, targetFps = sc.fps, frames = n, fixedSteps = _fixedCount, seconds = seconds,
            fps = seconds > 0f ? n / seconds : 0f, msMean = mean, msP50 = Pct(0.5f), msP95 = Pct(0.95f), msP99 = Pct(0.99f),
            msMax = n > 0 ? sorted[n - 1] : 0f, pctOver8_33 = n > 0 ? 100f * over / n : 0f, pctOver10 = n > 0 ? 100f * over10 / n : 0f, pctOver12_5 = n > 0 ? 100f * over125 / n : 0f,
            gcCollections = GC.CollectionCount(0) - _gcCollect0,
        };
        if (_fixedCount > 0) { r.speedKn = (float)(_sumSpeed / _fixedCount); r.heelRmsDeg = Mathf.Sqrt((float)(_sumHeel2 / _fixedCount)); r.sailDriveN = (float)(_sumDrive / _fixedCount); }
        if (_nTiming > 0) { r.cpuMainMs = (float)(_sCpuMain / _nTiming); r.cpuRenderMs = (float)(_sRender / _nTiming); r.gpuMs = (float)(_sGpu / _nTiming); r.presentWaitMs = (float)(_sPresentWait / _nTiming); }
        if (_nSys > 0)
        {
            r.gcAllocsPerFrame = (float)(_sGcCount / _nSys);
            r.gcBytesPerFrame = (float)(_sGc / _nSys); r.drawCalls = (float)(_sDraw / _nSys); r.setPass = (float)(_sSetPass / _nSys);
            r.triangles = (float)(_sTris / _nSys); r.batches = (float)(_sBatches / _nSys);
            if (_mainThread.Valid) { /* main thread ms reported through timing as well */ }
        }
        var names = new List<string>(); var perSec = new List<float>(); var perFrame = new List<float>();
        for (int i = 0; i < _recs.Count; i++)
        {
            names.Add(_recNames[i]);
            double ms = _recSum[i] * 1e-6;
            perSec.Add(seconds > 0f ? (float)(ms / seconds) : 0f);
            perFrame.Add(n > 0 ? (float)(ms / n) : 0f);
            if (_recNames[i] == "WaitForTargetFPS") r.waitForTargetMs = n > 0 ? (float)(ms / n) : 0f;
        }
        r.markerName = names.ToArray(); r.markerMsPerSec = perSec.ToArray(); r.markerMsPerFrame = perFrame.ToArray();
        foreach (var rec in _recs) rec.Dispose();
        _recs.Clear();
        _mainThread.Dispose(); _gc.Dispose(); _gcCount.Dispose(); _draw.Dispose(); _setPass.Dispose(); _tris.Dispose(); _batches.Dispose();
        return r;
    }

    void Update()
    {
        if (!_measuring) return;
        _frameMs.Add(Time.unscaledDeltaTime * 1000f);
        for (int i = 0; i < _recs.Count; i++) _recSum[i] += _recs[i].LastValue;
        if (_gc.Valid) { _sGc += _gc.LastValue; _nSys++; }
        if (_gcCount.Valid) _sGcCount += _gcCount.LastValue;
        if (_draw.Valid) _sDraw += _draw.LastValue;
        if (_setPass.Valid) _sSetPass += _setPass.LastValue;
        if (_tris.Valid) _sTris += _tris.LastValue;
        if (_batches.Valid) _sBatches += _batches.LastValue;
        FrameTimingManager.CaptureFrameTimings();
        if (FrameTimingManager.GetLatestTimings(1, _ft) > 0)
        {
            _sCpuMain += _ft[0].cpuMainThreadFrameTime; _sRender += _ft[0].cpuRenderThreadFrameTime;
            _sGpu += _ft[0].gpuFrameTime; _sPresentWait += _ft[0].cpuMainThreadPresentWaitTime; _nTiming++;
        }
    }

    // ---------------------------------------------------------------- autopilot (beam reach, as in SailingProbe)

    bool _autopilot;

    void FixedUpdate()
    {
        if (_measuring && _rb != null && _hull != null)
        {
            _fixedCount++;
            float heelNow = _hull.HeelDeg;
            _sumSpeed += _rb.linearVelocity.magnitude * 1.94384f; _sumHeel2 += heelNow * heelNow;
            if (_cloth != null) _sumDrive += _cloth.DriveForce;
        }
        if (!_autopilot || _foils == null || _rb == null) return;
        Vector3 f3 = Vector3.ProjectOnPlane(_hull.HullForward, Vector3.up).normalized;
        float head = Mathf.Atan2(f3.x, f3.z) * Mathf.Rad2Deg;
        float err = Mathf.DeltaAngle(head, _headTarget);
        _foils.rudderAngle = Mathf.Clamp(-0.8f * err - 0.5f * _rb.angularVelocity.y * Mathf.Rad2Deg * 0.1f, -20f, 20f);
        float heel = _hull.HeelDeg;
        if (_sailor != null) { _hikeI = Mathf.Clamp(_hikeI - 0.0004f * heel, -1f, 1f); _sailor.hike = Mathf.Clamp(-0.04f * heel + _hikeI, -1f, 1f); }
    }


    // ---------------------------------------------------------------- exactness checks

    // The sea sampling as it was before it was packed (all waves, sin and cos in every fixed-point pass), worked out from the
    // controller's own wave arrays through reflection, against what the controller returns now.
    void Verify(Report rep)
    {
        if (_sea != null)
        {
            var t = typeof(GerstnerWaveController);
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var wa = (Vector4[])t.GetField("_waveA", F).GetValue(_sea);
            var wb = (Vector4[])t.GetField("_waveB", F).GetValue(_sea);
            int count = (int)t.GetField("_count", F).GetValue(_sea);
            float kMax = _sea.samplingMinWavelength > 0.01f ? 2f * Mathf.PI / _sea.samplingMinWavelength : float.MaxValue;
            Vector3 Disp(Vector2 p)
            {
                Vector3 o = Vector3.zero;
                for (int i = 0; i < count; i++)
                {
                    Vector4 a = wa[i]; if (a.w > kMax) continue; Vector4 b = wb[i];
                    float ph = a.w * (a.x * p.x + a.y * p.y) + b.z, s = Mathf.Sin(ph), c = Mathf.Cos(ph);
                    o.x += b.x * a.z * a.x * c; o.z += b.x * a.z * a.y * c; o.y += a.z * s;
                }
                return o;
            }
            float worst = 0f; int pts = 0;
            Vector3 c0 = _rb != null ? _rb.position : Vector3.zero;
            var rnd = new System.Random(7);
            for (int n = 0; n < 400; n++)
            {
                Vector3 w = c0 + new Vector3((float)rnd.NextDouble() * 40f - 20f, 0f, (float)rnd.NextDouble() * 40f - 20f);
                Vector2 target = new Vector2(w.x, w.z), guess = target;
                for (int i = 0; i < 4; i++) { Vector3 d = Disp(guess); guess = target - new Vector2(d.x, d.z); }
                float hOld = _sea.BaseHeight + Disp(guess).y;
                Vector3 vOld = Vector3.zero;
                for (int i = 0; i < count; i++)
                {
                    Vector4 a = wa[i]; if (a.w > kMax) continue; Vector4 b = wb[i];
                    float ph = a.w * (a.x * guess.x + a.y * guess.y) + b.z, s = Mathf.Sin(ph), c = Mathf.Cos(ph), ww = b.y * _sea.timeScale;
                    vOld.x += b.x * a.z * a.x * s * ww; vOld.z += b.x * a.z * a.y * s * ww; vOld.y += -a.z * c * ww;
                }
                float hNew = _sea.SampleWater(w, out Vector3 vNew);
                worst = Mathf.Max(worst, Mathf.Abs(hNew - hOld), Mathf.Abs(_sea.GetHeight(w) - hOld), (vNew - vOld).magnitude);
                pts++;
            }
            rep.samplingMaxDiff = worst; rep.samplingPoints = pts;
        }
        // does HullForward (from the hull mesh's principal axis) point to the bow? bow = from the rudder to the centreboard
        if (_foils != null && _foils.foils != null && _foils.foils.Length >= 2 && _foils.foils[0].part != null && _foils.foils[1].part != null)
        {
            Vector3 bow = Vector3.ProjectOnPlane(_foils.foils[0].part.position - _foils.foils[1].part.position, Vector3.up).normalized;
            rep.hullForwardDotBow = Vector3.Dot(Vector3.ProjectOnPlane(_hull.HullForward, Vector3.up).normalized, bow);
        }
        if (_cloth != null && _cloth.VerifyNative(out float sd, out float md)) { rep.clothSolverDiff = sd; rep.clothMeshDiff = md; }
        else { rep.clothSolverDiff = rep.clothMeshDiff = -1f; }
    }

    // ---------------------------------------------------------------- CPU micro benchmark of the wave sampling

    void Bench(Report rep)
    {
        if (_sea == null) return;
        Vector3 p0 = _rb != null ? _rb.position : Vector3.zero;
        const int N = 4000;
        float sink = 0f;
        for (int i = 0; i < 200; i++) sink += _sea.SampleWater(p0 + new Vector3(i * 0.01f, 0, 0), out _);
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < N; i++) { sink += _sea.SampleWater(p0 + new Vector3(i * 0.013f, 0, i * 0.007f), out Vector3 v); sink += v.x; }
        sw.Stop(); rep.sampleWaterUs = (float)(sw.Elapsed.TotalMilliseconds * 1000.0 / N);
        sw.Restart();
        for (int i = 0; i < N; i++) sink += _sea.GetHeight(p0 + new Vector3(i * 0.013f, 0, i * 0.007f));
        sw.Stop(); rep.getHeightUs = (float)(sw.Elapsed.TotalMilliseconds * 1000.0 / N);
        if (sink == 12345.678f) Debug.Log(sink); // keep the loops
    }
}
