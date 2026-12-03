using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Wind tests for the sail, run in Play mode (Tools > Boat > Run Sail Wind Tests). The boat is held still (upright,
/// kinematic, flat water, no sailor weight) so only the sail and boom react; the real WeatherController wind is used
/// and the force the cloth delivers (SailCloth.SailForce, DriveForce, SideForce ...) is read back.
///
///   TEST A  Sail force against the wind (static aerodynamics)
///     A1  the force never pushes against the wind (a flat plate can only be pushed downwind)
///     A2  the sail sits on the lee side of the boat (boom swung away from the wind)
///     A3  force grows with wind speed squared (log-log slope of force against speed is about 2)
///     A4  mirror symmetry: wind from the right and from the left give mirrored drive and side force
///     A5  drive is forward on a reach, side force is small running dead downwind, and the head-to-wind sail luffs
///     A6  the force stays under the safety ceiling in strong wind
///
///   TEST B  Boom and sail dynamics
///     B1  the boom is held at the sheet limit by the wind, for three sheet settings
///     B2  tack: the wind swings from one side to the other; the boom must cross over, settle on the new lee side, within the limit
///     B3  gust: wind steps 3 -> 9 m/s; force rises about 9x (v squared), quickly and without a big overshoot
///
/// Results: Console + BuoyancyTests/sail_wind_report.txt, sail_wind.csv (steady cases), sail_wind_series.csv (tack and gust
/// time series), sail_wind_history.csv (one line per run). Angles: "wind from +a" means the wind comes from the right of the
/// bow for a positive angle (0 = straight at the bow, 180 = from astern).
/// The boat is restored (wind, sheet, flat-water flag, physics) afterwards.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Sail Wind Test")]
public class SailWindTest : MonoBehaviour
{
    public const string RequestKey = "SailWindTest.RunOnce";
    [Tooltip("Run the tests every time Play starts (Tools > Boat > Run Sail Wind Tests runs them once).")]
    public bool runOnPlay = false;
    [Min(1f)] public float windSpeed = 6f;
    [Tooltip("Seconds the sail gets to settle after a change before it is measured.")]
    [Min(1f)] public float settleTime = 4f;
    [Min(0.5f)] public float averageTime = 2f;
    [Tooltip("Wind angles for test A (degrees from the bow, 0 = head to wind, 180 = dead downwind).")]
    public float[] windAngles = { 0f, 40f, 60f, 90f, 120f, 150f, 180f };
    [Tooltip("Wind speeds for the v-squared check (A3), at 90 degrees.")]
    public float[] speedSteps = { 3f, 6f, 9f, 12f };
    [Tooltip("Angles (positive side) that are repeated from the other side for the symmetry check (A4).")]
    public float[] mirrorAngles = { 60f, 120f };
    [Tooltip("Sheet limits tried in B1 (degrees).")]
    public float[] sheetSteps = { 20f, 45f, 80f };

    [Header("Read-only")]
    [SerializeField] string stage = "idle";

    HullBuoyancy _b;
    Rigidbody _rb;
    SailorPose _sailor;
    BoomRig _rig;
    SailCloth _cloth;
    WeatherController _weather;
    Vector3 _wind;                      // direction the wind blows towards (unit, horizontal)
    readonly StringBuilder _report = new StringBuilder();
    readonly StringBuilder _csv = new StringBuilder();
    readonly StringBuilder _series = new StringBuilder();
    int _pass, _count;
    string _dir;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    class Meas { public float drive, side, mag, along, eff, luff, boomAbs, boomSigned, lateral; }

    void Start()
    {
        bool requested = PlayerPrefs.GetInt(RequestKey, 0) == 1;
        if (requested) { PlayerPrefs.DeleteKey(RequestKey); PlayerPrefs.Save(); }
        if (runOnPlay || requested) StartCoroutine(Run());
    }

    [ContextMenu("Run Sail Wind Tests")]
    public void RunTests() { if (Application.isPlaying) StartCoroutine(Run()); }

    // ------------------------------------------------------------------ helpers

    void SetSheet(float deg) { _rig.sheetMaxAngle = Mathf.Clamp(deg, 0f, 90f); }
    static float SheetFor(float twa) { return Mathf.Clamp((twa - 20f) * 0.55f, 8f, 88f); }   // roughly what a sailor would trim

    void SetWind(float fromDeg, float speed)
    {
        Vector3 fwd = Vector3.ProjectOnPlane(_b.HullForward, Vector3.up).normalized;
        Vector3 from = Quaternion.AngleAxis(fromDeg, Vector3.up) * fwd;
        _wind = -from;
        _weather.SetWind(speed, Mathf.Atan2(_wind.z, _wind.x) * Mathf.Rad2Deg);
    }

    void Sample(Meas m)
    {
        Vector3 f = _cloth.SailForce;
        m.drive = Vector3.Dot(f, _b.HullForward);
        m.side = Vector3.Dot(f, _b.HullSide);
        m.mag = f.magnitude;
        m.along = Vector3.Dot(f, _wind);
        m.eff = _cloth.SailEfficiency;
        m.luff = _cloth.LuffFraction;
        m.boomAbs = Mathf.Abs(_rig.Angle * Mathf.Rad2Deg);
        m.boomSigned = _rig.SignedAngleDeg;
        m.lateral = _b.LateralOffsetOf(_rig.SailCentreWorld);
    }

    // mean over a window (vector averaged first, so a flapping sail is judged by its mean force)
    IEnumerator Measure(float seconds, Meas m)
    {
        Vector3 fSum = Vector3.zero; float eff = 0, luff = 0, boom = 0, boomS = 0, lat = 0; int n = 0;
        float t0 = Time.fixedTime;
        while (Time.fixedTime - t0 < seconds)
        {
            yield return new WaitForFixedUpdate();
            CheckHeld();
            fSum += _cloth.SailForce; eff += _cloth.SailEfficiency; luff += _cloth.LuffFraction;
            boom += Mathf.Abs(_rig.Angle * Mathf.Rad2Deg); boomS += _rig.SignedAngleDeg; lat += _b.LateralOffsetOf(_rig.SailCentreWorld); n++;
        }
        n = Mathf.Max(n, 1);
        Vector3 f = fSum / n;
        m.drive = Vector3.Dot(f, _b.HullForward); m.side = Vector3.Dot(f, _b.HullSide);
        m.mag = f.magnitude; m.along = Vector3.Dot(f, _wind);
        m.eff = eff / n; m.luff = luff / n; m.boomAbs = boom / n; m.boomSigned = boomS / n; m.lateral = lat / n;
    }

    IEnumerator Case(string test, string label, float from, float speed, float sheet, Meas m)
    {
        stage = $"{test}: {label}";
        // Every case starts from the same state: boom on the centreline, cloth at rest. A luffing sail has more than one resting
        // state (the boom can sit backwinded on the wrong side), and which one a case ended in used to depend on the case before it,
        // so two runs of the same code could disagree. The boom still has to find its lee side by itself.
        _rig.ResetState(0f);
        _cloth.ResetShape();
        SetSheet(sheet);
        SetWind(from, speed);
        // from dead astern the sail has next to nothing pushing the boom off the centreline, so it takes longer to get there
        bool astern = Mathf.Abs(Mathf.DeltaAngle(from, 180f)) < 5f;
        yield return new WaitForSeconds(settleTime + (astern ? 3f : 0f));
        yield return Measure(averageTime, m);
        _csv.AppendLine(string.Format(Inv, "{0},{1},{2:F0},{3:F1},{4:F1},{5:F1},{6:F1},{7:F1},{8:F1},{9:F2},{10:F2},{11:F1},{12:F3},{13:F1}",
            test, label, from, speed, sheet, m.drive, m.side, m.mag, m.along, m.eff, m.luff, m.boomAbs, m.lateral, m.boomSigned));
        Line($"   {label,-22} drive {m.drive,7:F1} N   side {m.side,7:F1} N   |F| {m.mag,7:F1} N   efficiency {m.eff:F2}   luff {m.luff * 100f,4:F0} %   boom {m.boomAbs,5:F1}° (sheet {sheet:F0}°)   signed {m.boomSigned,6:F1}°");
    }

    // without a grade the check is a requirement (100 % or 0 %); see TestGrade
    void Check(string name, bool pass, string detail, float? grade = null)
    {
        float g = grade ?? TestGrade.Met(pass);
        _count++; if (pass) _pass++;
        _gradeSum += g;
        Line($"{TestGrade.Tag(g, pass)}  {name}   {detail}");
    }
    float _gradeSum;

    void Line(string s) { _report.AppendLine(s); }

    static bool Slope(List<float> v, List<float> f, out float slope)
    {
        slope = float.NaN;
        int n = v.Count; if (n < 2) return false;
        float sx = 0, sy = 0, sxx = 0, sxy = 0;
        for (int i = 0; i < n; i++)
        {
            if (f[i] <= 1e-3f || v[i] <= 1e-3f) return false;
            float x = Mathf.Log(v[i]), y = Mathf.Log(f[i]);
            sx += x; sy += y; sxx += x * x; sxy += x * y;
        }
        float d = n * sxx - sx * sx; if (Mathf.Abs(d) < 1e-9f) return false;
        slope = (n * sxy - sx * sy) / d;
        return true;
    }


    // ------------------------------------------------------------------ wind tunnel benchmark
    // Magnander & Larsson 2023, J. Sailing Technology 8(1); dataset Zenodo 7905074 (ILCA 7 MkII sail coefficients, downwind).
    // 1/7 scale ILCA 7 sail, same 7.06 m² area, upright, mean of the three kicker trims (LKT/MKT/TKT), coefficients F / (0.5 rho V^2 S).
    // Sheet angles are the tunnel's; the tolerance has to cover the kicker spread (about 0.05) because our sail has no kicker.
    public int BenchPassed { get; private set; }
    public int BenchTotal { get; private set; }
    public float BenchScore { get; private set; }

    class Bench { public float awa, speed; public float[] sheet; public float[] cfx; public float[] cfy; public string tag; }
    static readonly Bench[] BenchData =
    {
        new Bench { tag="light", awa=150f, speed=4f, sheet=new[]{60f,70f,80f,90f}, cfx=new[]{1.2207f,1.3334f,1.3843f,1.3811f}, cfy=new[]{-0.6105f,-0.3712f,-0.1435f,0.1010f} },
        new Bench { tag="light", awa=170f, speed=4f, sheet=new[]{60f,70f,80f,90f}, cfx=new[]{1.2737f,1.3531f,1.4088f,1.4278f}, cfy=new[]{-0.6353f,-0.3917f,-0.1522f,0.0941f} },
        new Bench { tag="strong", awa=180f, speed=7f, sheet=new[]{60f,80f,90f},     cfx=new[]{1.3267f,1.3889f,1.3629f},         cfy=new[]{-0.4676f,-0.0157f,0.2270f} },
    };
    public float benchCfxTol = 0.06f;   // drive coefficient: kicker spread +-0.05
    public float benchCfyTol = 0.10f;   // side coefficient: same spread, but it also moves steeply with sheet angle

    float _benchScoreSum; int _benchN;
    readonly StringBuilder _benchCsv = new StringBuilder();

    void BenchCheck(string name, float model, float reference, float tol)
    {
        float err = Mathf.Abs(model - reference);
        float score = TestGrade.FromError(err, tol);
        _benchScoreSum += score; _benchN++;
        Check(name, err <= tol, $"model {model:F2}, tunnel {reference:F2} (±{tol:F2})", score);
        _benchCsv.AppendLine(string.Format(Inv, "{0},{1:F3},{2:F3},{3:F3},{4:F3},{5:F3}", name.Replace(',', ';'), model, reference, err, tol, score));
    }

    // apparent wind angle (deg), lift and viscous drag coefficient of a fully powered mainsail
    static readonly float[][] OrcUpwind =
    {
        new[] { 28f, 1.347f, 0.033f }, new[] { 60f, 1.239f, 0.113f }, new[] { 90f, 1.125f, 0.383f }, new[] { 120f, 0.838f, 0.969f }
    };

    // the sheet angle at which the wing model drives hardest at this apparent wind angle (a trimmed sail)
    float BestSheet(float awa)
    {
        Vector3 wind = new Vector3(-Mathf.Cos(awa * Mathf.Deg2Rad), 0f, Mathf.Sin(awa * Mathf.Deg2Rad));   // x forward, z to leeward
        float best = float.MinValue, sheet = 0f;
        for (float s = 0f; s <= Mathf.Min(awa, 90f); s += 0.5f)
        {
            Vector3 chord = new Vector3(-Mathf.Cos(s * Mathf.Deg2Rad), 0f, Mathf.Sin(s * Mathf.Deg2Rad));
            float drive = _rig.wing.Coefficient(wind, chord, s, _rig.CamberDepth, windSpeed, out _, out _, out _, out _).x;
            if (drive > best) { best = drive; sheet = s; }
        }
        return sheet;
    }

    IEnumerator WindTunnelBenchmark()
    {
        Line(""); Line("TEST W  Real ILCA 7 sail against wind tunnel data (Magnander & Larsson 2023), boat held upright");
        Line("        CFx = drive / (0.5 rho V² S), CFy = side force (negative = to leeward), tunnel values are the mean of three kicker trims");
        int p0 = _pass, c0 = _count; _benchScoreSum = 0f; _benchN = 0; _benchCsv.Clear();
        _benchCsv.AppendLine("check,model,tunnel,error,tolerance,score");
        foreach (var b in BenchData)
        {
            float q = 0.5f * _rig.airDensity * b.speed * b.speed * _rig.sailArea;
            for (int i = 0; i < b.sheet.Length; i++)
            {
                var m = new Meas();
                yield return Case("W", $"{b.tag} AWA {b.awa:F0}°, sheet {b.sheet[i]:F0}°", b.awa, b.speed, b.sheet[i], m);
                string id = $"W {b.speed:F0} m/s AWA {b.awa:F0}° sheet {b.sheet[i]:F0}°";
                BenchCheck(id + " drive CFx", m.drive / q, b.cfx[i], benchCfxTol);
                // the tunnel's CFy is negative towards the lee side, i.e. towards the side the sail is on: measured the same way, so
                // it does not depend on which tack the wind angle puts the boat on (AWA 190 deg is the mirror of 170, 180 deg has no side)
                float cfyModel = -m.side * Mathf.Sign(m.lateral) / q;
                BenchCheck(id + " side CFy", cfyModel, b.cfy[i], benchCfyTol);
            }
        }
        BenchPassed = _pass - p0; BenchTotal = _count - c0;
        BenchScore = _benchN > 0 ? _benchScoreSum / _benchN : 0f;
        Line($"   wind tunnel benchmark: grade {BenchScore * 100f:F1} %  ({BenchPassed} / {BenchTotal} within tolerance)");
        Line("   note: the tunnel has no upwind data (AWA >= 150 only) and our sail has no kicker, so this grades the downwind sail only");
    }

    // ------------------------------------------------------------------ run

    public string Stage => stage;
    public int Passed => _pass;
    public int Total => _count;
    /// <summary>Mean grade of the checks, 0..1.</summary>
    public float Grade => _count > 0 ? _gradeSum / _count : float.NaN;

    /// <summary>The compact settings the test suite uses (the serialized values on the component are replaced, not the scene).</summary>
    public void ApplySuiteProfile()
    {
        windSpeed = 6f; settleTime = 2.5f; averageTime = 1f;
        windAngles = new[] { 0f, 40f, 60f, 90f, 120f, 150f, 180f };
        speedSteps = new[] { 3f, 6f, 12f };                 // 3 -> 9 m/s is measured again by the gust (B3)
        mirrorAngles = new[] { 60f };
        sheetSteps = new[] { 20f, 45f, 80f };
    }

    public IEnumerator Run()
    {
        _b = GetComponent<HullBuoyancy>(); if (_b == null) _b = FindAnyObjectByType<HullBuoyancy>();
        if (_b == null) { Debug.LogError("SailWindTest: no HullBuoyancy in the scene."); yield break; }
        _rb = _b.GetComponent<Rigidbody>();
        _sailor = _b.GetComponentInChildren<SailorPose>(true);
        _rig = _b.GetComponentInChildren<BoomRig>(true);
        _cloth = _b.GetComponentInChildren<SailCloth>(true);
        _weather = WeatherController.Instance;
        if (_rig == null || _cloth == null || _weather == null)
        {
            Debug.LogError($"SailWindTest: needs BoomRig ({(_rig != null ? "ok" : "missing")}), SailCloth ({(_cloth != null ? "ok" : "missing")}) and a WeatherController ({(_weather != null ? "ok" : "missing")}).");
            yield break;
        }
        float wait = 0f;
        while (!_cloth.Ready && wait < 5f) { wait += Time.deltaTime; yield return null; }
        if (!_cloth.Ready) { Debug.LogError("SailWindTest: the sail cloth never became ready."); yield break; }

        _dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "BuoyancyTests"));
        Directory.CreateDirectory(_dir);
        _report.Clear(); _csv.Clear(); _series.Clear(); _pass = 0; _count = 0; _gradeSum = 0f; BenchPassed = 0; BenchTotal = 0; BenchScore = 0f;
        _csv.AppendLine("test,case,wind_from_deg,wind_ms,sheet_deg,drive_N,side_N,force_N,along_wind_N,efficiency,luff_fraction,boom_deg,sail_lateral_m,boom_signed_deg");
        _series.AppendLine("test,t,wind_ms,wind_from_deg,boom_deg_signed,sail_lateral_m,drive_N,side_N,force_N");
        Line("SAIL WIND TEST  " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        Line($"   boat held still (upright, kinematic, flat water), wind {windSpeed:F1} m/s, settle {settleTime:F1} s, average {averageTime:F0} s");
        Line("   wind uniform over height, as in the wind tunnel and the theory used here (only test C switches the height profile on)");
        Line($"   sail force and boom torque: {(_rig.WingActive ? "wing model (SailWing); the cloth is only the picture" : _rig.simpleWindTorque ? "cloth force; the boom is driven by BoomRig's flat-plate placeholder torque" : "cloth force; simple boom torque off")}");
        Line($"   sail: area {_rig.sailArea:F2} m², cloth wind gain {_cloth.clothWindGain:F2}, cloth wind ceiling {_cloth.maxClothWind:F1} m/s, force ceiling {_cloth.maxBoatForce:F0} N");

        bool oldFlat = _b.flatWater, oldKin = _rb.isKinematic;
        var sea = _b.waves != null ? _b.waves : FindAnyObjectByType<GerstnerWaveController>();
        bool oldFlatSea = sea != null && sea.forceFlatSea;
        float oldSheet = _rig.sheetMaxAngle, oldWindS = _weather.windSpeed, oldWindD = _weather.windDirection;
        float oldHike = _sailor != null ? _sailor.hike : 0f;
        bool oldGradient = _weather.windGradient;
        _weather.windGradient = false;
        bool ok = true;
        try
        {
            _b.flatWater = true;
            if (sea != null) { sea.forceFlatSea = true; sea.SnapToWeather(); }   // the picture matches the physics: no waves (the suite does the same)
            if (_sailor != null) _sailor.hike = 0f;
            _weather.SetWind(0f, 0f);
            _placeFailed = false;
            yield return Place();
            if (_placeFailed) goto finish;

            // ---------------- TEST A ----------------
            Line(""); Line("TEST A  Sail force against the wind (boat held still)");
            var mA = new Dictionary<float, Meas>();
            foreach (float a in windAngles)
            {
                var m = new Meas(); mA[a] = m;
                yield return Case("A", $"wind from {a:F0}°", a, windSpeed, SheetFor(a), m);
            }
            var mMirror = new Dictionary<float, Meas>();
            foreach (float a in mirrorAngles)
            {
                var m = new Meas(); mMirror[a] = m;
                yield return Case("A", $"wind from {-a:F0}° (mirror)", -a, windSpeed, SheetFor(a), m);
            }
            var vs = new List<float>(); var fs = new List<float>(); float topForce = 0f;
            foreach (float v in speedSteps)
            {
                // the speed that equals the sweep's wind speed at 90 degrees is the same case: reuse it instead of measuring twice
                if (Mathf.Approximately(v, windSpeed) && mA.ContainsKey(90f)) { var r = mA[90f]; vs.Add(v); fs.Add(r.mag); topForce = Mathf.Max(topForce, r.mag); continue; }
                var m = new Meas();
                yield return Case("A", $"90°, {v:F0} m/s", 90f, v, SheetFor(90f), m);
                vs.Add(v); fs.Add(m.mag); topForce = Mathf.Max(topForce, m.mag);
            }

            Line("   checks:");
            // A1
            {
                float worst = float.MaxValue; float worstA = 0f;
                foreach (var kv in mA) if (kv.Value.along < worst) { worst = kv.Value.along; worstA = kv.Key; }
                Check("A1 force never pushes against the wind", worst > -2f, $"lowest force along the wind {worst:F1} N (at {worstA:F0}°), limit -2 N");
            }
            // A2
            {
                bool all = true; string bad = "";
                foreach (var kv in mA)
                {
                    float a = kv.Key; if (a < 30f || a > 150f) continue;
                    if (kv.Value.boomAbs < 1.5f) continue;               // boom still on the centreline: no side to judge
                    SetWind(a, windSpeed);
                    float windSide = Mathf.Sign(Vector3.Dot(_wind, _b.HullSide));
                    if (Mathf.Sign(kv.Value.lateral) != windSide) { all = false; bad += $" {a:F0}°"; }
                }
                Check("A2 sail is on the lee side (wind from 30°-150°)", all, all ? "boom swung away from the wind in every case" : "sail on the windward side at:" + bad);
            }
            // A3
            {
                bool got = Slope(vs, fs, out float s);
                Check("A3 force grows with wind speed squared", got && Mathf.Abs(s - 2f) <= 0.4f,
                      got ? $"log-log slope {s:F2} (2.00 expected, limit ±0.40) over {vs[0]:F0}-{vs[vs.Count - 1]:F0} m/s" : "not enough data",
                      got ? TestGrade.FromError(s - 2f, 0.4f) : 0f);
            }
            // A4
            foreach (float a in mirrorAngles)
            {
                var p = mA.ContainsKey(a) ? mA[a] : null; var q = mMirror[a];
                if (p == null) continue;
                float scale = Mathf.Max(Mathf.Max(Mathf.Abs(p.drive), Mathf.Abs(q.drive)), 20f);
                float dDrive = Mathf.Abs(p.drive - q.drive) / scale;
                float scaleS = Mathf.Max(Mathf.Max(Mathf.Abs(p.side), Mathf.Abs(q.side)), 20f);
                float dSide = Mathf.Abs(p.side + q.side) / scaleS;
                Check($"A4 mirror symmetry at {a:F0}°", dDrive <= 0.15f && dSide <= 0.15f,
                      $"drive {p.drive:F1} vs {q.drive:F1} N (diff {dDrive * 100f:F0} %), side {p.side:F1} vs {q.side:F1} N (opposite, diff {dSide * 100f:F0} %), limit 15 %",
                      TestGrade.FromError(Mathf.Max(dDrive, dSide), 0.15f));
            }
            // A5
            {
                foreach (float a in new[] { 60f, 90f, 120f, 150f })
                    if (mA.ContainsKey(a)) Check($"A5 drive is forward at {a:F0}°", mA[a].drive > 0f, $"drive {mA[a].drive:F1} N");
                if (mA.ContainsKey(180f))
                    Check("A5 dead downwind: side force small", Mathf.Abs(mA[180f].side) <= 0.15f * Mathf.Max(mA[180f].mag, 20f),
                          $"side {mA[180f].side:F1} N of {mA[180f].mag:F1} N total, limit 15 %",
                          TestGrade.FromError(mA[180f].side / Mathf.Max(mA[180f].mag, 20f), 0.15f));
                if (mA.ContainsKey(0f) && mA.ContainsKey(90f))
                    Check("A5 head to wind: the sail luffs", mA[0f].luff > 0.3f || mA[0f].mag < 0.35f * mA[90f].mag,
                          $"luff {mA[0f].luff * 100f:F0} % of the area, force {mA[0f].mag:F1} N against {mA[90f].mag:F1} N at 90°");
                if (mA.Count > 1)
                {
                    float best = float.MinValue, bestA = 0f;
                    foreach (var kv in mA) if (kv.Value.drive > best) { best = kv.Value.drive; bestA = kv.Key; }
                    Line($"   info: most drive {best:F1} N at wind from {bestA:F0}° (boat held still, so no boat speed: a flat plate gives most drive dead downwind; with boat speed the apparent wind drops there and the peak moves to a reach, check that in the polar diagram)");
                }
            }
            // A6
            Check("A6 force stays under the safety ceiling", topForce < 0.95f * _cloth.maxBoatForce,
                  $"largest force {topForce:F0} N at {speedSteps[speedSteps.Length - 1]:F0} m/s, ceiling {_cloth.maxBoatForce:F0} N");

            // ---------------- TEST B ----------------
            Line(""); Line("TEST B  Boom and sail dynamics (boat held still)");
            // B1 sheet limit
            foreach (float sh in sheetSteps)
            {
                var m = new Meas();
                yield return Case("B1", $"sheet {sh:F0}°, wind from 120°", 120f, windSpeed, sh, m);
                SetWind(120f, windSpeed);
                bool lee = Mathf.Sign(m.lateral) == Mathf.Sign(Vector3.Dot(_wind, _b.HullSide));
                Check($"B1 boom held at the sheet limit ({sh:F0}°)", m.boomAbs >= 0.85f * sh && m.boomAbs <= sh + 1f && lee,
                      $"boom {m.boomAbs:F1}° (needs {0.85f * sh:F1}°-{sh + 1f:F0}°), {(lee ? "lee side" : "WRONG SIDE")}",
                      !lee ? 0f : TestGrade.FromError(m.boomAbs - sh, m.boomAbs > sh ? 1f : 0.15f * sh));
            }

            // B2 tack
            {
                stage = "B2: tack"; float sheet = 45f; SetSheet(sheet);
                SetWind(100f, windSpeed); yield return new WaitForSeconds(settleTime + 2f);
                var before = new Meas(); Sample(before);
                float sideBefore = Mathf.Sign(before.lateral);
                SetWind(-100f, windSpeed);
                float t0 = Time.fixedTime, tCross = -1f, peakForce = 0f, peakBoom = 0f; bool crossed = false;
                float newSide = -sideBefore;
                while (Time.fixedTime - t0 < 5f)
                {
                    yield return new WaitForFixedUpdate();
                    var s = new Meas(); Sample(s);
                    float t = Time.fixedTime - t0;
                    peakForce = Mathf.Max(peakForce, s.mag); peakBoom = Mathf.Max(peakBoom, s.boomAbs);
                    if (!crossed && Mathf.Sign(s.lateral) == newSide && s.boomAbs > 2f) { crossed = true; tCross = t; }
                    _series.AppendLine(string.Format(Inv, "B2,{0:F3},{1:F1},{2:F0},{3:F2},{4:F3},{5:F1},{6:F1},{7:F1}", t, windSpeed, -100f, _rig.SignedAngleDeg, s.lateral, s.drive, s.side, s.mag));
                }
                var after = new Meas(); yield return Measure(1.0f, after);
                bool settledLee = Mathf.Sign(after.lateral) == newSide && after.boomAbs >= 0.85f * sheet;
                Line($"   tack 100° -> -100° at {windSpeed:F0} m/s, sheet {sheet:F0}°: before side {(sideBefore > 0 ? "+" : "-")}, boom crossed at {(crossed ? tCross.ToString("F2", Inv) + " s" : "never")}, peak boom {peakBoom:F1}°, peak force {peakForce:F0} N");
                Check("B2 boom crosses to the new lee side", crossed && tCross <= 4f, crossed ? $"crossed after {tCross:F2} s (limit 4 s)" : "the boom never crossed");
                Check("B2 settles on the new lee side at the sheet limit", settledLee, $"boom {after.boomAbs:F1}° of {sheet:F0}° on the {(Mathf.Sign(after.lateral) == newSide ? "new lee" : "OLD")} side",
                      Mathf.Sign(after.lateral) != newSide ? 0f : TestGrade.FromError(Mathf.Max(0f, sheet - after.boomAbs), 0.15f * sheet));
                Check("B2 no boom overshoot past the sheet limit", peakBoom <= sheet + 1.5f, $"peak {peakBoom:F1}° against limit {sheet:F0}°");
                Check("B2 force stays finite and under the ceiling", peakForce < 0.95f * _cloth.maxBoatForce && !float.IsNaN(peakForce), $"peak {peakForce:F0} N");
            }

            // B3 gust
            {
                stage = "B3: gust"; SetSheet(SheetFor(90f));
                SetWind(90f, 3f); yield return new WaitForSeconds(settleTime + 1f);
                var pre = new Meas(); yield return Measure(1.5f, pre);
                SetWind(90f, 9f);
                float t0 = Time.fixedTime; var trace = new List<float>(); var times = new List<float>();
                while (Time.fixedTime - t0 < 4f)
                {
                    yield return new WaitForFixedUpdate();
                    var s = new Meas(); Sample(s);
                    trace.Add(s.mag); times.Add(Time.fixedTime - t0);
                    _series.AppendLine(string.Format(Inv, "B3,{0:F3},{1:F1},{2:F0},{3:F2},{4:F3},{5:F1},{6:F1},{7:F1}", times[times.Count - 1], 9f, 90f, _rig.SignedAngleDeg, s.lateral, s.drive, s.side, s.mag));
                }
                float fin = 0f; int nl = 0;
                for (int i = 0; i < trace.Count; i++) if (times[i] > 3f) { fin += trace[i]; nl++; }
                fin /= Mathf.Max(nl, 1);
                float peak = 0f, tRise = -1f;
                for (int i = 0; i < trace.Count; i++)
                {
                    peak = Mathf.Max(peak, trace[i]);
                    if (tRise < 0f && trace[i] >= pre.mag + 0.9f * (fin - pre.mag)) tRise = times[i];
                }
                float ratio = pre.mag > 1f ? fin / pre.mag : float.NaN;
                float over = fin > 1f ? (peak - fin) / fin : 0f;
                Line($"   gust 3 -> 9 m/s at 90°: force {pre.mag:F1} N -> {fin:F1} N (ratio {ratio:F1}, 9 expected from v²), 90 % rise {(tRise >= 0f ? tRise.ToString("F2", Inv) + " s" : "never")}, overshoot {over * 100f:F0} %");
                Check("B3 force rises about with v² (ratio 5-13)", !float.IsNaN(ratio) && ratio >= 5f && ratio <= 13f, $"ratio {ratio:F1} (9 expected)",
                      TestGrade.FromError(ratio - 9f, 4f));
                Check("B3 force responds quickly (90 % within 2 s)", tRise >= 0f && tRise <= 2f, tRise >= 0f ? $"{tRise:F2} s" : "never reached");
                Check("B3 gust overshoot is moderate (≤ 40 %)", over <= 0.4f, $"{over * 100f:F0} %");
            }
            yield return WindTunnelBenchmark();

            // ---------------- TEST C ----------------
            Line(""); Line("TEST C  Wind weaker towards the water (90°, compared with the same case in uniform wind)");
            if (mA.ContainsKey(90f))
            {
                _weather.windGradient = true;
                var mC = new Meas();
                yield return Case("C", "90°, height profile", 90f, windSpeed, SheetFor(90f), mC);
                float ceHeight = _cloth.CentreOfEffort.y - _b.WaterLevel;
                float factor = _weather.SpeedFactor(ceHeight);
                float ratio = mC.mag / Mathf.Max(mA[90f].mag, 1e-3f);
                _weather.windGradient = false;
                Check("C1 sail force falls as the wind at the centre of effort squared (±0.06)", Mathf.Abs(ratio - factor * factor) <= 0.06f,
                      $"force ratio {ratio:F2}, expected {factor * factor:F2} (centre of effort {ceHeight:F2} m above the water, wind there {factor * 100f:F0} % of the 10 m value)",
                      TestGrade.FromError(ratio - factor * factor, 0.06f));
            }

            // ---------------- TEST D ----------------
            Line(""); Line("TEST D  Upwind and reaching against the ORC mainsail table (Day 2017, 'low lift'), each at the wing model's best sheet");
            Line("        drag = viscous (table) + CL² (1/(π 4.5) + 0.005). The wing model's upwind numbers are fitted to this table: a check of the sim, not an independent validation.");
            foreach (var r in OrcUpwind)
            {
                float awa = r[0], refCl = r[1], refCd = r[2] + r[1] * r[1] * (1f / (Mathf.PI * 4.5f) + 0.005f);
                float refDrive = refCl * Mathf.Sin(awa * Mathf.Deg2Rad) - refCd * Mathf.Cos(awa * Mathf.Deg2Rad);
                float sheet = BestSheet(awa);
                var m = new Meas();
                yield return Case("D", $"AWA {awa:F0}°, sheet {sheet:F1}°", awa, windSpeed, sheet, m);
                float q = 0.5f * _rig.airDensity * windSpeed * windSpeed * _rig.sailArea;
                float drag = m.along, lift = Mathf.Sqrt(Mathf.Max(0f, m.drive * m.drive + m.side * m.side - drag * drag));
                Check($"D AWA {awa:F0}° lift coefficient (±0.12)", Mathf.Abs(lift / q - refCl) <= 0.12f, $"sim {lift / q:F2}, ORC {refCl:F2}  (drag sim {drag / q:F2}, ORC {refCd:F2})",
                      TestGrade.FromError(lift / q - refCl, 0.12f));
                Check($"D AWA {awa:F0}° drive coefficient (±0.08)", Mathf.Abs(m.drive / q - refDrive) <= 0.08f, $"sim {m.drive / q:F2}, ORC {refDrive:F2}  (side {Mathf.Abs(m.side) / q:F2})",
                      TestGrade.FromError(m.drive / q - refDrive, 0.08f));
            }

            Check("boat stayed upright and at its height while held", _moved == 0,
                  _moved == 0 ? $"largest height change {_worstUp * 100f:F1} cm, turn {_worstTurn:F2}°; sideways creep {_worstFlat * 100f:F0} cm (not used)"
                              : $"it moved in {_moved} measuring steps (height up to {_worstUp * 100f:F0} cm, turn up to {_worstTurn:F1}°); {_moveInfo}");
            finish:;
        }
        finally
        {
            _rb.isKinematic = oldKin;
            _b.flatWater = oldFlat;
            _rig.sheetMaxAngle = oldSheet;
            _weather.SetWind(oldWindS, oldWindD);
            if (sea != null) { sea.forceFlatSea = oldFlatSea; sea.SnapToWeather(); }
            if (_sailor != null) _sailor.hike = oldHike;
            _weather.windGradient = oldGradient;
            stage = "done";
        }

        // ---------------- output ----------------
        Line(""); Line($"RESULT  grade {TestGrade.Percent(Grade)}  ({_pass} / {_count} checks within limit)");
        File.WriteAllText(Path.Combine(_dir, "sail_wind_report.txt"), _report.ToString());
        File.WriteAllText(Path.Combine(_dir, "sail_wind.csv"), _csv.ToString());
        File.WriteAllText(Path.Combine(_dir, "sail_wind_series.csv"), _series.ToString());
        File.WriteAllText(Path.Combine(_dir, "sail_wind_benchmark.csv"), _benchCsv.ToString());
        string hist = Path.Combine(_dir, "sail_wind_history.csv");
        TestGrade.AppendHistory(hist, "time,checks_passed,checks,grade_pct",
            string.Format(Inv, "{0:yyyy-MM-dd HH:mm},{1},{2},{3:F1}", System.DateTime.Now, _pass, _count, Grade * 100f));
        Debug.Log(_report.ToString());
        _ = ok;
    }

    // Upright, on the water, still, then held (kinematic) so the sail force cannot move the boat. Every number in this test
    // assumes that, so the placement is checked: a boat that is tilted, under water or in the air (it was, in some runs) is put
    // back and, if it will not stay, the run says so and stops instead of reporting numbers for a boat in the wrong place.
    Vector3 _placedPos; Quaternion _placedRot; int _moved; float _worstTurn;

    IEnumerator Place()
    {
        stage = "placing the boat";
        Vector3 posBefore = _rb.position; float tiltBefore = Vector3.Angle(_b.HullUp, Vector3.up);
        bool ok = false; float tilt = 0f, dy = 0f;
        for (int attempt = 1; attempt <= 3 && !ok; attempt++)
        {
            _rb.isKinematic = false;
            _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
            // upright about the centre of mass, heading kept (a boat exactly upside down has no unique shortest turn: roll it about its own length)
            Vector3 up = _b.HullUp;
            Quaternion q = Vector3.Dot(up, Vector3.up) < -0.999f
                ? Quaternion.AngleAxis(180f, Vector3.ProjectOnPlane(_b.HullForward, Vector3.up).normalized)
                : Quaternion.FromToRotation(up, Vector3.up);
            Vector3 com = _rb.worldCenterOfMass;
            _rb.rotation = q * _rb.rotation;
            _rb.position = com + q * (_rb.position - com);
            Physics.SyncTransforms();
            _b.PlaceAtWaterline();                                     // and onto the water, wherever it was
            float yPlaced = _rb.position.y;
            yield return new WaitForSeconds(4f);                       // settle upright on flat water, no wind
            tilt = Vector3.Angle(_b.HullUp, Vector3.up); dy = _rb.position.y - yPlaced;
            ok = tilt < 3f && Mathf.Abs(dy) < 0.15f;
            if (!ok) Line($"   boat placement attempt {attempt}: tilt {tilt:F1}°, moved {dy * 100f:F0} cm while settling: trying again");
        }
        Line($"   boat placed: before {tiltBefore:F0}° from upright at height {posBefore.y:F2} m, now {tilt:F1}° from upright, heel {_b.HeelDeg:F1}°, trim {_b.PitchDeg:F1}°");
        _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
        _rb.isKinematic = true;
        Physics.SyncTransforms();
        yield return new WaitForFixedUpdate();
        _placedPos = _rb.position; _placedRot = _rb.rotation; _moved = 0; _worstUp = 0f; _worstFlat = 0f; _worstTurn = 0f; _moveInfo = null;
        if (!ok)
        {
            Check("boat could be placed upright on the water", false, $"tilt {tilt:F1}° and {dy * 100f:F0} cm of drift after 3 tries: nothing below can be trusted");
            _placeFailed = true;
        }
    }
    bool _placeFailed;

    // A held boat should not move. Its rotation and height decide how the sail sits in the wind and above the water, so those
    // must stay put; sideways creep does not change any number here (still sea, no current) and is only reported. A held (kinematic)
    // body creeps by a few centimetres over a run (up to about 30 cm seen, no code in the project writes its pose); that is reported
    // in the detail line and does not fail the check.
    float _worstUp, _worstFlat;
    void CheckHeld()
    {
        Vector3 d = _rb.position - _placedPos;
        float up = Mathf.Abs(d.y), flat = new Vector2(d.x, d.z).magnitude, turn = Quaternion.Angle(_rb.rotation, _placedRot);
        _worstUp = Mathf.Max(_worstUp, up); _worstFlat = Mathf.Max(_worstFlat, flat); _worstTurn = Mathf.Max(_worstTurn, turn);
        if (up > 0.5f || turn > 0.5f)   // a boat that really fell, flew or rolled; a few cm of creep in a held body changes nothing here
        {
            _moved++;
            if (_moveInfo == null) _moveInfo = $"first at '{stage}' t={Time.time:F1}: height {d.y * 100f:F1} cm, turn {turn:F2}°, kinematic {_rb.isKinematic}";
        }
    }
    string _moveInfo;

    void OnGUI()
    {
        if (stage == "idle" || stage.StartsWith("done")) return;
        GUI.Box(new Rect(10, 84, 420, 24), GUIContent.none);
        GUI.Label(new Rect(18, 87, 410, 20), "Sail wind test: " + stage);
    }
}
