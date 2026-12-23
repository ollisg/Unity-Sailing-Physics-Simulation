using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using static SimFormat;

public enum TestCategory { All = 0, Hydrostatics = 1, SailAerodynamics = 2, BuoyancyModes = 3, Hydrodynamics = 4, Speed = 5, Tack = 6, SpeedVariants = 7, TackPaper = 8, TackVideo = 9, GybeVideo = 10, SpeedGps = 11 }

/// <summary>
/// One runner for all boat tests (Tools > Boat > Tests). Every category runs in an environment that the runner
/// sets, checks and keeps, whatever the scene or the WeatherController says when Play is pressed:
///
///   Hydrostatics       wind 0 m/s (locked, any change is undone and reported), sea flat (0 m waves), hull on flat water,
///                      boat free to move, no sail force.                 -> BuoyancyTest (static, heave, heel, righting curve, symmetry, grid, Laser data)
///   Sail aerodynamics  sea flat (0 m waves), hull on flat water, boat held still; the wind is set by each test case.
///                                                                        -> SailWindTest (force vs wind angle / speed / sheet, tack, gust)
///   Hydrodynamics      wind 0 m/s, sea flat, boat towed with foils and sail force off; then a wave comparison with the sea
///                      HydroTest sets itself. -> HydroTest
///   Speed              sea flat, hull on flat water, boat free and sailed by an automatic sailor, wind set by each leg;
///                      only from its own menu item (a few minutes of sailing, not part of Run All). -> SpeedTest
///   Speed variants     the speed environment, a few legs with one thing changed at a time; ungraded, own menu item. -> SpeedTest
///   Tack               boat free and sailed by an automatic sailor through tacks, first on flat water, then in the waves of
///                      the same wind; a diagnostic, not graded; only from its own menu item. -> TackTest
///
/// The editor's wind (WeatherController) and every changed setting are put back afterwards. While the suite runs the
/// boat controls (keyboard, wind dial) are switched off so nothing can disturb the environment.
/// To add a category: write an IEnumerator like Hydrostatics(), start it from RunSuite, and give it an environment.
/// Left out on purpose: the capsize drill (a comparison with a video, no pass/fail), which has its own menu item.
/// Results: Console + TestResults/suite_report.txt and suite_history.csv (the individual test files are still written).
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Boat Test Suite")]
public class BoatTestSuite : MonoBehaviour
{
    public const string RequestKey = "BoatTestSuite.RunOnce";

    class Env { public string name, text; public bool calmWind, windage; }
    class Result
    {
        public string name, extra = "";
        public float grade = float.NaN;
        public readonly TestGrade.Book book = new TestGrade.Book();   // ASSERTIVE and DERIVATIVE checks apart (TestGrade.Book)
        public readonly List<string> envLines = new List<string>();
        public int envPass, envTotal;
    }

    HullBuoyancy _hull; Rigidbody _rb; BoomRig _rig; SailorPose _sailor; BoatMassModel _mass;
    Seabed _seabed;
    WeatherController _weather; GerstnerWaveController _sea; BoatControls _controls; FoilForces _foils; Windage _windage;
    BuoyancyTest _buoy; SailWindTest _aero; HydroTest _hydro; SpeedTest _speed; TackTest _tack; GybeVideoTest _gybe;
    Env _env; Result _cur; int _violations;
    string _stage = "idle"; bool _running; float _t0;
    public bool Running => _running;
    readonly List<Result> _results = new List<Result>();
    readonly StringBuilder _rep = new StringBuilder();
    float _origSpeed, _origDir; bool _origFlatHull, _origFlatSea, _origKin, _origControls; float _origSheet, _origHike, _origForeAft, _origBoardUp, _origInertia, _origFlat, _origTwist; bool _origWindage;

    // ------------------------------------------------------------------ start-up

    // The menu sets a request and enters Play; nothing in the scene has to be added or saved.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        int req = PlayerPrefs.GetInt(RequestKey, 0);
        string flag = System.IO.Path.Combine(ProjectPaths.Results, "run_suite.flag");   // drop a file with 1 (all), 2 (hydrostatics), 3 (aerodynamics) 4 (hydrostatics in both buoyancy modes, columns vs plane) 5 (hydrodynamics), 6 (speed), 7 (tack), 8 (speed variants) 9 (tack comparison with a study) 10 (the filmed tack, London 2012) 11 (the filmed leeward mark rounding, same race) or 12 (speeds against GPS of ILCA 7 fleets) to run on the next Play
        if (req <= 0 && File.Exists(flag)) { int.TryParse(File.ReadAllText(flag).Trim(), out req); File.Delete(flag); }
        if (req <= 0) return;
        PlayerPrefs.DeleteKey(RequestKey); PlayerPrefs.Save();
        var h = FindAnyObjectByType<HullBuoyancy>(FindObjectsInactive.Include);
        if (h == null) { Debug.LogError("BoatTestSuite: no HullBuoyancy in the scene."); return; }
        Launch(h, (TestCategory)(req - 1));
    }

    public static BoatTestSuite Launch(HullBuoyancy hull, TestCategory which)
    {
        var s = hull.GetComponent<BoatTestSuite>();
        if (s == null) s = hull.gameObject.AddComponent<BoatTestSuite>();
        if (!s._running) s.StartCoroutine(s.RunSuite(which));
        return s;
    }

    // ------------------------------------------------------------------ suite

    IEnumerator RunSuite(TestCategory which)
    {
        _running = true; _t0 = Time.realtimeSinceStartup;
        _results.Clear(); _rep.Clear(); _violations = 0; _cur = null; _env = null;
        _stage = "starting";
        yield return new WaitForSeconds(0.5f);   // let every component finish its own Start

        _hull = GetComponent<HullBuoyancy>(); _rb = GetComponent<Rigidbody>();
        _rig = GetComponentInChildren<BoomRig>(true); _sailor = GetComponentInChildren<SailorPose>(true);
        _mass = GetComponent<BoatMassModel>(); _controls = GetComponent<BoatControls>();
        _weather = WeatherController.Instance;
        _sea = _hull != null && _hull.waves != null ? _hull.waves : FindAnyObjectByType<GerstnerWaveController>();
        if (_hull == null || _rb == null || _weather == null || _sea == null)
        {
            Debug.LogError($"BoatTestSuite: needs HullBuoyancy ({(_hull != null ? "ok" : "missing")}), Rigidbody ({(_rb != null ? "ok" : "missing")}), " +
                           $"WeatherController ({(_weather != null ? "ok" : "missing")}) and GerstnerWaveController ({(_sea != null ? "ok" : "missing")}).");
            _running = false; _stage = "idle"; yield break;
        }

        // remember everything the suite touches
        _origSpeed = _weather.windSpeed; _origDir = _weather.windDirection;
        _origFlatHull = _hull.flatWater; _origFlatSea = _sea.forceFlatSea; _origKin = _rb.isKinematic;
        _origSheet = _rig != null ? _rig.sheetMaxAngle : 0f; _origHike = _sailor != null ? _sailor.hike : 0f;
        _origForeAft = _sailor != null ? _sailor.foreAft : 0f;
        _origFlat = _rig != null ? _rig.wing.flat : 1f; _origTwist = _rig != null ? _rig.wing.twist : 0f;
        _foils = GetComponent<FoilForces>(); _origBoardUp = _foils != null ? _foils.boardUp : 0f;
        _origInertia = _mass != null ? _mass.inertiaScale : 1f;
        // the tests are for open water: a seabed would change the waves and could put the boat aground
        _seabed = Seabed.Active; if (_seabed != null) _seabed.enabled = false;
        _windage = GetComponent<Windage>(); _origWindage = _windage != null && _windage.apply;
        _origControls = _controls != null && _controls.enabled;
        if (_controls != null) _controls.enabled = false;   // no keyboard / wind-dial input while the tests run

        _buoy = GetComponent<BuoyancyTest>(); if (_buoy == null) { _buoy = gameObject.AddComponent<BuoyancyTest>(); yield return null; }
        _aero = GetComponent<SailWindTest>(); if (_aero == null) { _aero = gameObject.AddComponent<SailWindTest>(); yield return null; }
        _hydro = GetComponent<HydroTest>(); if (_hydro == null) { _hydro = gameObject.AddComponent<HydroTest>(); yield return null; }
        _speed = GetComponent<SpeedTest>(); if (_speed == null) { _speed = gameObject.AddComponent<SpeedTest>(); yield return null; }
        _tack = GetComponent<TackTest>(); if (_tack == null) { _tack = gameObject.AddComponent<TackTest>(); yield return null; }

        try
        {
            if (which == TestCategory.All || which == TestCategory.Hydrostatics) yield return Hydrostatics();
            if (which == TestCategory.All || which == TestCategory.SailAerodynamics) yield return SailAerodynamics();
            if (which == TestCategory.All || which == TestCategory.Hydrodynamics) yield return Hydrodynamics();
            if (which == TestCategory.BuoyancyModes) yield return ModeComparison();
            if (which == TestCategory.Speed) yield return SpeedRuns(false);
            if (which == TestCategory.SpeedVariants) yield return SpeedRuns(true);
            if (which == TestCategory.Tack) yield return TackRuns(false, false);
            if (which == TestCategory.TackPaper) yield return TackRuns(true, false);
            if (which == TestCategory.TackVideo) yield return TackRuns(false, true);
            if (which == TestCategory.GybeVideo) yield return GybeRun();
            if (which == TestCategory.SpeedGps) yield return SpeedRuns(false, true);
        }
        finally
        {
            Restore();
        }
        WriteReport(which);
        _stage = "done"; _running = false;
    }

    IEnumerator Hydrostatics(string label = "")
    {
        var env = new Env { name = label.Length > 0 ? $"Hydrostatics ({label})" : "Hydrostatics", calmWind = true,
            text = "wind 0 m/s, sea flat (0 m waves), hull on flat water, boat free, no sail force" };
        yield return EnterEnvironment(env);
        _stage = env.name;
        _buoy.ApplySuiteProfile();
        yield return StartCoroutine(_buoy.Run());
        _cur.book.Merge(_buoy.Book);
        LeaveEnvironment(env);
    }

    // The hydrostatics category twice, once per buoyancy model, on the same hull and the same checks.
    // Writes report_<mode>.txt and scorecard_<mode>.csv for each run and mode_comparison.csv with the two side by side.
    IEnumerator ModeComparison()
    {
        string dir = ProjectPaths.Results;
        var origMode = _hull.mode;
        var modes = new[] { BuoyancyMode.Columns, BuoyancyMode.Plane };
        var cards = new List<List<List<string>>>();
        var summary = new List<string>();
        foreach (var md in modes)
        {
            _hull.mode = md;
            string label = md.ToString().ToLowerInvariant();
            yield return Hydrostatics(label);
            string rep = Path.Combine(dir, "report.txt"), card = Path.Combine(dir, "scorecard.csv");
            if (File.Exists(rep)) File.Copy(rep, Path.Combine(dir, $"report_{label}.txt"), true);
            var rows = new List<List<string>>();
            if (File.Exists(card))
            {
                File.Copy(card, Path.Combine(dir, $"scorecard_{label}.csv"), true);
                foreach (var l in File.ReadAllLines(card)) rows.Add(SplitCsv(l));
            }
            cards.Add(rows);
            summary.Add($"{md,-8} assertive {_buoy.AssertivePassed}/{_buoy.AssertiveTotal} ({_buoy.AssertiveScore:F1} %), derivative {_buoy.Passed}/{_buoy.Total} within limit ({_buoy.LastScore:F1} %)");
        }
        _hull.mode = origMode;

        // join the two scorecards on the check name (columns: group, check, measured, reference, error, limit, unit, relative, score, weight)
        var plane = new Dictionary<string, List<string>>();
        for (int i = 1; i < cards[1].Count; i++) if (cards[1][i].Count >= 10) plane[cards[1][i][1]] = cards[1][i];
        var csv = new StringBuilder("group,check,unit,reference,limit,columns_measured,columns_score,plane_measured,plane_score\n");
        Line("");
        Line("BUOYANCY MODES  (same hydrostatics checks, columns vs plane)");
        foreach (var sline in summary) Line("   " + sline);
        Line("   check                                                                   columns         plane");
        for (int i = 1; i < cards[0].Count; i++)
        {
            var c = cards[0][i]; if (c.Count < 10) continue;
            plane.TryGetValue(c[1], out var p);
            string pm = p != null ? p[2] : "", ps = p != null ? p[8] : "";
            csv.AppendLine($"{Q(c[0])},{Q(c[1])},{Q(c[6])},{c[3]},{c[5]},{c[2]},{c[8]},{pm},{ps}");
            float.TryParse(c[8], NumberStyles.Float, Inv, out float sc); float.TryParse(ps, NumberStyles.Float, Inv, out float sp);
            string nm = c[1].Length > 66 ? c[1].Substring(0, 66) : c[1];
            Line($"   {nm,-68} {sc * 100f,6:F0} %  {(p != null ? (sp * 100f).ToString("F0", Inv) + " %" : "n/a"),8}");
        }
        foreach (var kv in plane)
            if (!cards[0].Exists(r => r.Count >= 10 && r[1] == kv.Key))
                csv.AppendLine($"{Q(kv.Value[0])},{Q(kv.Key)},{Q(kv.Value[6])},{kv.Value[3]},{kv.Value[5]},,,{kv.Value[2]},{kv.Value[8]}");
        File.WriteAllText(Path.Combine(dir, "mode_comparison.csv"), csv.ToString());
    }

    static string Q(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";

    static List<string> SplitCsv(string line)
    {
        var r = new List<string>(); var sb = new StringBuilder(); bool q = false;
        for (int i = 0; i < line.Length; i++)
        {
            char ch = line[i];
            if (q) { if (ch == '"') { if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; } else q = false; } else sb.Append(ch); }
            else if (ch == '"') q = true;
            else if (ch == ',') { r.Add(sb.ToString()); sb.Clear(); }
            else sb.Append(ch);
        }
        r.Add(sb.ToString());
        return r;
    }

    IEnumerator SailAerodynamics()
    {
        var env = new Env { name = "Sail aerodynamics", calmWind = false,
            text = "sea flat (0 m waves), hull on flat water, boat held still, wind set by each test case, uniform over height" };
        yield return EnterEnvironment(env);
        _stage = env.name;
        _aero.ApplySuiteProfile();
        yield return StartCoroutine(_aero.Run());
        _cur.book.Merge(_aero.Book);
        _cur.extra = $"wind tunnel benchmark grade {_aero.BenchScore * 100f:F1} % ({_aero.BenchPassed}/{_aero.BenchTotal} within tolerance)";
        LeaveEnvironment(env);
    }

    IEnumerator Hydrodynamics()
    {
        var env = new Env { name = "Hydrodynamics", calmWind = true,
            text = "wind 0 m/s, sea flat (0 m waves), hull on flat water, boat towed, foils and sail force off" };
        yield return EnterEnvironment(env);
        _stage = env.name;
        _hydro.Begin();
        yield return StartCoroutine(_hydro.RunCalm());
        LeaveEnvironment(env);
        _stage = env.name + ": waves";
        yield return StartCoroutine(_hydro.RunWaves());     // its own sea and wind, the same for both models
        _hydro.Finish();
        _cur.book.Merge(_hydro.Book); _cur.extra = "(towing, decay and head-sea speed checks)";
    }

    IEnumerator SpeedRuns(bool variants, bool gps = false)
    {
        var env = new Env { name = "Speed", calmWind = false, windage = true,
            text = "sea flat (0 m waves), hull on flat water, boat free, automatic sailor, wind set by each leg, wind drag on hull, mast and sailor" };
        yield return EnterEnvironment(env);
        _stage = env.name;
        _speed.variants = variants; _speed.gps = gps;
        yield return StartCoroutine(_speed.Run());
        _cur.book.Merge(_speed.Book);
        _cur.extra = _speed.Summary + (variants || gps ? "" : " (sim / Day 2017)");
        LeaveEnvironment(env);
    }

    IEnumerator TackRuns(bool paper, bool video)
    {
        var env = new Env { name = "Tack", calmWind = false, windage = true,
            text = "sea flat (0 m waves), hull on flat water, boat free, automatic sailor, wind drag on hull, mast and sailor; the cases in waves follow" };
        yield return EnterEnvironment(env);
        _stage = env.name;
        _tack.paper = paper; _tack.video = video;
        bool ok = _tack.Begin();
        if (ok && !video) yield return StartCoroutine(_tack.RunCases(_sea, false));   // the video tack has no flat-water cases
        LeaveEnvironment(env);
        if (ok)
        {
            _stage = env.name + ": waves";
            _hull.flatWater = false;
            _sea.forceFlatSea = false;
            yield return StartCoroutine(_tack.RunCases(_sea, true));     // its own sea, built by the wind
            _tack.Finish();
        }
        if (paper) _cur.book.Merge(_tack.Book);
        _cur.extra = _tack.Summary;
    }

    IEnumerator GybeRun()
    {
        var env = new Env { name = "Video gybe", calmWind = false, windage = true, text = "boat free, automatic sailor, wind drag on hull, mast and sailor; the filmed rounding follows in its waves" };
        yield return EnterEnvironment(env);
        LeaveEnvironment(env);
        _stage = "Video gybe";
        _gybe = GetComponent<GybeVideoTest>(); if (_gybe == null) { _gybe = gameObject.AddComponent<GybeVideoTest>(); yield return null; }
        if (_gybe.Begin())
        {
            _hull.flatWater = false; _sea.forceFlatSea = false;
            yield return StartCoroutine(_gybe.Run(_sea));
            _gybe.Finish();
        }
        _cur.extra = _gybe.Summary;
    }

    // ------------------------------------------------------------------ environment

    IEnumerator EnterEnvironment(Env env)
    {
        _env = env; _violations = 0;
        _cur = new Result { name = env.name }; _results.Add(_cur);
        _stage = env.name + ": setting the environment";
        _hull.flatWater = true;
        _sea.forceFlatSea = true;
        _weather.SetWind(0f, _origDir);
        _sea.SnapToWeather();                              // no gradual build-down: the sea is flat now
        if (_mass != null) _mass.inertiaScale = 1f;
        if (_windage != null) _windage.apply = env.windage;   // off in the water-only and sail-only categories
        _rb.isKinematic = false;
        if (_sailor != null) { _sailor.hike = 0f; _sailor.foreAft = 0f; }
        if (_foils != null) _foils.boardUp = 0f;
        if (_rig != null) { _rig.sheetMaxAngle = 0f; _rig.wing.flat = 1f; _rig.wing.twist = 0f; }
        yield return new WaitForSeconds(0.5f);
        float wh = _sea.LiveWaveHeight;
        bool ok = _weather.windSpeed < 1e-4f && wh < 0.001f && _hull.flatWater && _sea.forceFlatSea;
        EnvCheck($"environment set: {env.text}", ok, $"wind {_weather.windSpeed:F2} m/s, wave height {wh * 100f:F2} cm");
    }

    void LeaveEnvironment(Env env)
    {
        float wh = _sea.LiveWaveHeight;
        EnvCheck("sea stayed flat", wh < 0.001f, $"wave height {wh * 100f:F2} cm");
        EnvCheck(env.calmWind ? "wind stayed 0 and the hull stayed on flat water" : "hull stayed on flat water", _violations == 0,
                 _violations == 0 ? "nothing was changed during the run" : $"{_violations} change(s) were undone (something altered the wind or the flat-water flag)");
        _env = null;
    }

    void EnvCheck(string name, bool ok, string detail)
    {
        _cur.envTotal++; if (ok) _cur.envPass++;
        _cur.envLines.Add($"{TestGrade.Tag(TestGrade.Met(ok), ok)}  {name}   {detail}");
    }

    // keeps the environment true while a category runs
    void FixedUpdate()
    {
        if (_env == null || _weather == null || _hull == null) return;
        if (_env.calmWind && _weather.windSpeed > 1e-4f) { _weather.SetWind(0f, _origDir); _violations++; }
        if (SpeedTest.DiagnosticWaves) return;    // -speedopt waves: the speed legs are sailed in the sea on purpose
        if (!_hull.flatWater) { _hull.flatWater = true; _violations++; }
        if (_sea != null && !_sea.forceFlatSea) { _sea.forceFlatSea = true; _violations++; }
    }

    void Restore()
    {
        _env = null;
        if (_hydro != null) _hydro.Restore();
        if (_tack != null) _tack.Restore();
        if (_gybe != null) _gybe.Restore();
        if (_weather != null) _weather.SetWind(_origSpeed, _origDir);
        if (_seabed != null) { _seabed.enabled = true; _seabed = null; }
        if (_sea != null) { _sea.forceFlatSea = _origFlatSea; _sea.SnapToWeather(); }   // the editor's sea is back at once
        if (_hull != null) _hull.flatWater = _origFlatHull;
        if (_rb != null) _rb.isKinematic = _origKin;
        if (_rig != null) { _rig.sheetMaxAngle = _origSheet; _rig.wing.flat = _origFlat; _rig.wing.twist = _origTwist; }
        if (_sailor != null) { _sailor.hike = _origHike; _sailor.foreAft = _origForeAft; }
        if (_foils != null) _foils.boardUp = _origBoardUp;
        if (_mass != null) _mass.inertiaScale = _origInertia;
        if (_windage != null) _windage.apply = _origWindage;
        if (_controls != null) _controls.enabled = _origControls;
    }

    // ------------------------------------------------------------------ report

    void Line(string s) { _rep.AppendLine(s); }

    void WriteReport(TestCategory which)
    {
        string dir = ProjectPaths.Results;
        Directory.CreateDirectory(dir);
        float secs = Time.realtimeSinceStartup - _t0;

        // previous suite run, for the change column
        string hist = Path.Combine(dir, "suite_history.csv");
        string[] prev = null;
        if (File.Exists(hist))
        {
            var lines = File.ReadAllLines(hist);
            if (lines.Length > 1) prev = lines[lines.Length - 1].Split(',');
        }
        bool cmp = which == TestCategory.BuoyancyModes;
        Result hy = _results.Find(r => r.name == "Hydrostatics"), ae = _results.Find(r => r.name == "Sail aerodynamics");

        Line("BOAT TEST SUITE  " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + $"   ({which}, {secs:F0} s)");
        Line($"   editor wind was {_origSpeed:F1} m/s towards {_origDir:F0}°: replaced by each category's environment, now put back");
        if (_hull != null) Line($"   model: hull {_hull.hullModel}, buoyancy {_hull.mode}, hull force table {(_hull.hullForceTable != null ? "on" : "off")}");   // reports did not say which until 2026-12-17
        foreach (var r in _results)
        {
            Line("");
            var rb = r.book;
            string asr = rb.assertive.Any ? $"ASSERTIVE {TestGrade.Percent(rb.assertive.Grade)} ({rb.assertive.within}/{rb.assertive.n})" : "";
            string der = rb.derivative.Any ? $"DERIVATIVE {TestGrade.Percent(rb.derivative.Grade)} ({rb.derivative.within}/{rb.derivative.n}: {rb.NoteText()})" : "";
            if (!rb.assertive.Any && !rb.derivative.Any) asr = "diagnostic, not graded";
            Line($"{r.name.ToUpperInvariant()}   {asr}   {der}{(r.extra.Length > 0 ? "   " + r.extra : "")}   environment {r.envPass}/{r.envTotal}");
            foreach (var l in r.envLines) Line(l);
        }
        Line("");
        // the two kinds of check (2026-12-17, the author's split; TestGrade.Book)
        var all = new TestGrade.Book(); float asSum = 0f, deSum = 0f; int asN = 0, deN = 0;
        foreach (var r in _results)
        {
            all.Merge(r.book);
            if (r.book.assertive.Any) { asSum += r.book.assertive.Grade; asN++; }
            if (r.book.derivative.Any) { deSum += r.book.derivative.Grade; deN++; }
        }
        if (asN > 0) Line($"ASSERTIVE   mean {TestGrade.Percent(asSum / asN)} over {asN} categories ({all.assertive.within}/{all.assertive.n} within limit): the answer is known (a spec, a symmetry, two ways of computing one thing, a guard). About 100 % or something is broken; it says nothing about the physics.");
        if (deN > 0) Line($"DERIVATIVE  mean {TestGrade.Percent(deSum / deN)} over {deN} categories ({all.derivative.within}/{all.derivative.n} within limit): the answer comes from published data through the model; this is how good the physics is. By what we did with the data: {all.NoteText()}.");
        Line("   Derivative checks in the suite: hull form, towing, the sail tunnel and ORC table (tuned to), the speed against Day's calculation and the tack comparison (iterated against: the sailor's settings were chosen after seeing it), Taylor's restoring moment (untouched, weight 0.5).");
        Line("");
        Line("Details: TestResults/report.txt (hydrostatics), sail_wind_report.txt (sail aerodynamics), hydro_report.txt (hydrodynamics), speed_report.txt (speed), tack_report.txt (tack), tack_paper_report.txt (tack comparison), tack_video_report.txt (video tack)");
        if (prev != null && prev.Length >= 7 && prev[0].Length > 0)
            Line($"   last run ({prev[0]}): assertive {prev[1]} % ({prev[2]}/{prev[3]}), derivative {prev[4]} % ({prev[5]}/{prev[6]})");
        Line("Not part of Run All: the speed test (Tools > Boat > Tests > Run Speed Test), the tack test (Run Tack Test) and the capsize drill (video comparison, Tools > Boat > Tests > Run Capsize Drill).");

        string report = _rep.ToString();
        File.WriteAllText(Path.Combine(dir, "suite_report.txt"), report);
        if (cmp) { Debug.Log(report); return; }   // the mode comparison has its own files; the history stays for normal runs
        int ep = 0, et = 0; foreach (var r in _results) { ep += r.envPass; et += r.envTotal; }
        string P(float v) => float.IsNaN(v) ? "" : (v * 100f).ToString("0.0", Inv);
        TestGrade.AppendHistory(hist, "time,assertive_pct,assertive_within,assertive_checks,derivative_pct,derivative_within,derivative_checks,env_pass,env_total",
            $"{System.DateTime.Now:yyyy-MM-dd HH:mm},{(asN > 0 ? P(asSum / asN) : "")},{all.assertive.within},{all.assertive.n},{(deN > 0 ? P(deSum / deN) : "")},{all.derivative.within},{all.derivative.n},{ep},{et}");
        Debug.Log(report);
    }

    void OnGUI()
    {
        if (!_running) return;
        string sub = _stage.StartsWith("Hydrostatics") && _buoy != null ? _buoy.Stage
                   : _stage.StartsWith("Hydrodynamics") && _hydro != null ? _hydro.Stage
                   : _stage.StartsWith("Speed") && _speed != null ? _speed.Stage
                   : _stage == "Video gybe" && _gybe != null ? _gybe.Stage
                   : _stage.StartsWith("Tack") && _tack != null ? _tack.Stage
                   : _stage.StartsWith("Sail") && _aero != null ? _aero.Stage : "";
        float w = 560f;
        GUI.Box(new Rect((Screen.width - w) * 0.5f, Screen.height - 46f, w, 28f), GUIContent.none);
        GUI.Label(new Rect((Screen.width - w) * 0.5f + 8f, Screen.height - 43f, w - 16f, 22f),
                  $"Test suite  ·  {_stage}{(sub.Length > 0 ? "  ·  " + sub : "")}  ·  {Time.realtimeSinceStartup - _t0:F0} s   (controls off)");
    }
}
