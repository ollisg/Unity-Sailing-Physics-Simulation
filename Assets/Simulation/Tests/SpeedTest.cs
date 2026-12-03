using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// How fast the whole boat sails, against published ILCA 7 / Laser figures. Run by BoatTestSuite
/// (Tools > Boat > Tests > Run Speed Test); not part of Run All, because it takes a few minutes of sailing.
///
/// Flat water, boat free, the wind as the sim has it (set value at 10 m, weaker towards the water). An automatic sailor
/// steers the course over the ground, hikes against the heel, sets the sheet to the wing model's best drive for the
/// apparent wind and eases it when full hiking is not enough to hold the boat down. Off the wind it raises the centreboard
/// (half way downwind, as Day's prediction assumes; a quarter on a beam reach). Each leg: time to settle, then an average.
///
/// Reference (BuoyancyTests/reference/ilca_speed_reference.csv):
///   Day (2017)          a velocity prediction program for a Laser with an 80 kg sailor in flat water. A calculation, itself
///                       checked against the measurements below; the checks grade against it because it is flat water too.
///   Binns et al. (2002) on-water measurements, as re-plotted by Day. Shown, not graded: waves (and surfing downwind) were
///                       present and the sailor is not described.
/// The sail model's upwind coefficients were fitted to the ORC table that Day also uses, so agreement upwind is not a fully
/// independent test of the sail. It does test the whole boat: hull resistance, foils, balance, hiking and sheeting.
///
/// Output: BuoyancyTests/speed_report.txt, speed.csv (one line per leg), speed_series.csv, speed_history.csv.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Speed Test")]
public class SpeedTest : MonoBehaviour
{
    class Leg
    {
        public float wind, twa;     // true wind (knots at 10 m), true wind angle of the course over ground (degrees)
        public bool newWind;        // the boat is put back on course at the reference speed; otherwise it just turns
    }

    [Min(5f)] public float firstSettle = 18f;
    [Tooltip("Settling time after turning to the next course in the same wind.")]
    [Min(5f)] public float turnSettle = 16f;
    [Min(5f)] public float averageTime = 10f;
    [Tooltip("Leeward heel (degrees) the sailor holds by easing the sheet once hiking is not enough.")]
    [Range(0f, 25f)] public float heelLimit = 8f;
    [Tooltip("Share of the centreboard raised on courses from 60 up to 120 degrees to the wind.")]
    [Range(0f, 0.75f)] public float reachBoardUp = 0.25f;
    [Tooltip("Share of the centreboard raised from 120 degrees on (Day 2017: half).")]
    [Range(0f, 0.75f)] public float runBoardUp = 0.5f;
    [Tooltip("Allowed difference from Day's flat-water prediction upwind and downwind, as a share.")]
    [Range(0.02f, 0.5f)] public float upwindTolerance = 0.10f;
    [Range(0.02f, 0.5f)] public float downwindTolerance = 0.15f;

    public int Passed { get; private set; }
    public int Total { get; private set; }
    /// <summary>Mean grade of the checks, 0..1.</summary>
    public float Grade => Total > 0 ? _gradeSum / Total : float.NaN;
    float _gradeSum;
    public string Stage { get; private set; } = "";
    public string Summary { get; private set; } = "";

    const float Knot = 0.514444f;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    static readonly Leg[] Legs =
    {
        new Leg { wind = 6f,  twa = 45f,  newWind = true },
        new Leg { wind = 9f,  twa = 45f,  newWind = true },
        new Leg { wind = 9f,  twa = 150f },
        new Leg { wind = 12f, twa = 45f,  newWind = true },
        new Leg { wind = 12f, twa = 90f },
        new Leg { wind = 12f, twa = 150f },
        new Leg { wind = 15f, twa = 45f,  newWind = true },
    };

    HullBuoyancy _hull; Rigidbody _rb; BoomRig _rig; SailCloth _cloth; SailorPose _sailor; FoilForces _foils;
    WeatherController _weather; HullHydrodynamics _hydro;
    readonly StringBuilder _rep = new StringBuilder();
    readonly List<(string source, string kind, float wind, float twa, float speed)> _ref = new List<(string, string, float, float, float)>();
    string _dir;

    void Line(string s) { _rep.AppendLine(s); }

    // without a grade the check is a requirement (100 % or 0 %); see TestGrade
    void Check(string name, bool ok, string detail, float? grade = null)
    {
        float g = grade ?? TestGrade.Met(ok);
        Total++; if (ok) Passed++;
        _gradeSum += g;
        Line($"{TestGrade.Tag(g, ok)}  {name}   {detail}");
    }

    static string F(float v, string fmt = "F2") => float.IsNaN(v) ? "" : v.ToString(fmt, Inv);

    void LoadReference()
    {
        _ref.Clear();
        string path = Path.Combine(_dir, "reference", "ilca_speed_reference.csv");
        if (!File.Exists(path)) return;
        foreach (var line in File.ReadAllLines(path))
        {
            var p = line.Split(',');
            if (p.Length >= 5 && float.TryParse(p[2], NumberStyles.Float, Inv, out float w) && float.TryParse(p[3], NumberStyles.Float, Inv, out float a)
                && float.TryParse(p[4], NumberStyles.Float, Inv, out float v)) _ref.Add((p[0], p[1], w, a, v));
        }
    }

    // speed at this angle from one source's curve for this wind, interpolated between its points; NaN outside them
    float Curve(string source, float wind, float twa)
    {
        float a0 = float.NaN, v0 = 0f, a1 = float.NaN, v1 = 0f;
        foreach (var r in _ref)
        {
            if (r.source != source || r.kind != "polar" || Mathf.Abs(r.wind - wind) > 0.1f) continue;
            if (r.twa <= twa + 0.01f && (float.IsNaN(a0) || r.twa > a0)) { a0 = r.twa; v0 = r.speed; }
            if (r.twa >= twa - 0.01f && (float.IsNaN(a1) || r.twa < a1)) { a1 = r.twa; v1 = r.speed; }
        }
        if (float.IsNaN(a0) || float.IsNaN(a1) || a1 - a0 > 31f) return float.NaN;
        return a1 - a0 < 0.01f ? v0 : Mathf.Lerp(v0, v1, (twa - a0) / (a1 - a0));
    }

    // Day's prediction for a leg: from the curve at this wind, or (upwind, where no curve is given) the best-upwind point,
    // whose angle is within a couple of degrees of the leg's.
    float Predicted(Leg leg, out string note)
    {
        note = "";
        float v = Curve("Day2017_VPP", leg.wind, leg.twa);
        if (!float.IsNaN(v)) return v;
        if (leg.twa < 60f)
            foreach (var r in _ref)
                if (r.kind == "best_upwind" && Mathf.Abs(r.wind - leg.wind) < 0.1f) { note = $"at {r.twa:F1}°"; return r.speed; }
        return float.NaN;
    }

    // Day's best speed made good towards the wind
    float PredictedVmg(float wind)
    {
        foreach (var r in _ref)
            if (r.kind == "best_upwind" && Mathf.Abs(r.wind - wind) < 0.1f) return r.speed * Mathf.Cos(r.twa * Mathf.Deg2Rad);
        return float.NaN;
    }

    // the sheet angle at which the wing model drives hardest at this apparent wind angle
    float BestSheet(float awa, float speed)
    {
        if (!_rig.WingActive) return Mathf.Clamp((awa - 20f) * 0.55f, 8f, 88f);
        Vector3 wind = new Vector3(-Mathf.Cos(awa * Mathf.Deg2Rad), 0f, Mathf.Sin(awa * Mathf.Deg2Rad));   // x forward, z to leeward
        float best = float.MinValue, sheet = 0f;
        for (float s = 0f; s <= Mathf.Min(awa, 90f); s += 1f)
        {
            Vector3 chord = new Vector3(-Mathf.Cos(s * Mathf.Deg2Rad), 0f, Mathf.Sin(s * Mathf.Deg2Rad));
            float drive = _rig.wing.Coefficient(wind, chord, s, _rig.CamberDepth, speed, out _, out _, out _, out _).x;
            if (drive > best) { best = drive; sheet = s; }
        }
        return sheet;
    }

    static Vector3 Flat(Vector3 v) => Vector3.ProjectOnPlane(v, Vector3.up);

    // upright, heading along the course, already moving
    void PutOnCourse(Vector3 course, float speed)
    {
        Vector3 com = _rb.worldCenterOfMass;
        Quaternion level = Quaternion.FromToRotation(_hull.HullUp, Vector3.up);
        Vector3 heading = Flat(level * _hull.HullForward).normalized;
        Quaternion q = Quaternion.AngleAxis(Vector3.SignedAngle(heading, course, Vector3.up), Vector3.up) * level;
        _rb.rotation = q * _rb.rotation;
        _rb.position = com + q * (_rb.position - com);
        transform.SetPositionAndRotation(_rb.position, _rb.rotation);
        Physics.SyncTransforms();
        _hull.PlaceAtWaterline();
        _rb.linearVelocity = course * speed; _rb.angularVelocity = Vector3.zero;
    }

    class Sum
    {
        public int n; double s, s2; public float max = float.MinValue;
        public void Add(float x) { n++; s += x; s2 += (double)x * x; max = Mathf.Max(max, x); }
        public float Mean => n == 0 ? float.NaN : (float)(s / n);
        public float Sd => n == 0 ? float.NaN : (float)System.Math.Sqrt(System.Math.Max(0, s2 / n - (s / n) * (s / n)));
    }

    public IEnumerator Run()
    {
        _hull = GetComponent<HullBuoyancy>(); _rb = GetComponent<Rigidbody>();
        _rig = GetComponentInChildren<BoomRig>(true); _cloth = GetComponentInChildren<SailCloth>(true);
        _sailor = GetComponentInChildren<SailorPose>(true); _foils = GetComponent<FoilForces>();
        _weather = WeatherController.Instance;
        _hydro = GetComponent<HullHydrodynamics>();
        _dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "BuoyancyTests"));
        Directory.CreateDirectory(_dir);
        Passed = Total = 0; _gradeSum = 0f; Summary = ""; _rep.Clear();
        LoadReference();
        if (_rig == null || _cloth == null || _foils == null || _sailor == null || _ref.Count == 0)
        {
            Check("speed test can run", false, _ref.Count == 0 ? "reference/ilca_speed_reference.csv is missing" : "the boat lacks a rig, sail, foils or sailor");
            File.WriteAllText(Path.Combine(_dir, "speed_report.txt"), _rep.ToString());
            yield break;
        }

        float oldRudder = _foils.rudderAngle, oldSheet = _rig.sheetMaxAngle, oldHike = _sailor.hike, oldBoard = _foils.boardUp;
        Line("SPEED TEST  " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        Line($"   flat water, boat {_rb.mass:F0} kg, wind {(_weather.windGradient ? "set at 10 m, weaker towards the water" : "uniform over height")}, " +
             $"sail force from {(_rig.wing.useWingModel ? "the wing model" : "the cloth (earlier model)")}");
        Line($"   automatic sailor: holds the course over the ground, hikes, sheets for most drive and eases to hold {heelLimit:F0}° of heel; " +
             $"{firstSettle:F0} s to settle ({turnSettle:F0} s after a turn), then {averageTime:F0} s average");
        Line("");
        Line($"   centreboard: down upwind, {reachBoardUp * 100f:F0} % up on reaches, {runBoardUp * 100f:F0} % up downwind");
        Line("");
        Line("   wind kn  course   speed kn   Day kn   diff     measured kn   made good kn   heel°  sheet°   hike   leeway°  speed sd");
        var table = new StringBuilder("wind_kn,twa_target_deg,twa_sailed_deg,speed_kn,day_vpp_kn,measured_kn,vmg_kn,day_best_vmg_kn,heel_lee_deg,sheet_deg,hike,leeway_deg,drive_N,resistance_N,speed_sd_kn\n");
        var series = new StringBuilder("wind_kn,twa_target_deg,t,twa_sailed_deg,speed_kn,heel_lee_deg,sheet_deg,hike,rudder_deg,awa_deg,drive_N\n");
        var checks = new List<(string name, bool ok, string detail, float? grade)>();
        var summary = new List<string>();

        Vector3 from = Vector3.forward;
        float comp = 0f, rudderTrim = 0f, hikeI = 0f, ease = 0f;
        foreach (var leg in Legs)
        {
            float tws = leg.wind * Knot, predicted = Predicted(leg, out string note);
            if (leg.newWind)
            {
                // the same layout whatever heading the boat has: the wind comes from 45° to starboard of where it points now
                Vector3 now = Flat(_hull.HullForward).normalized;
                from = Quaternion.AngleAxis(leg.twa, Vector3.up) * now;
                _weather.SetWind(tws, Mathf.Atan2(-from.z, -from.x) * Mathf.Rad2Deg);
            }
            Vector3 course = Quaternion.AngleAxis(-leg.twa, Vector3.up) * from;      // wind on the starboard side
            if (leg.newWind)
            {
                _sailor.hike = 0f; _foils.rudderAngle = 0f;
                _rig.sheetMaxAngle = BestSheet(30f, tws) + 10f;
                PutOnCourse(course, (float.IsNaN(predicted) ? 3f : 0.9f * predicted) * Knot);
                comp = rudderTrim = hikeI = ease = 0f;
            }
            _foils.boardUp = leg.twa < 60f ? 0f : leg.twa < 120f ? reachBoardUp : runBoardUp;
            Stage = $"{leg.wind:F0} kn wind, course {leg.twa:F0}° to the wind";

            float settle = leg.newWind ? firstSettle : turnSettle;
            var speed = new Sum(); var sailed = new Sum(); var vmg = new Sum(); var heelS = new Sum(); var sheetS = new Sum();
            var hikeS = new Sum(); var leeway = new Sum(); var driveS = new Sum(); var resist = new Sum();
            float t0 = Time.fixedTime, best = _rig.sheetMaxAngle, awa = 0f;
            int step = 0;
            while (Time.fixedTime - t0 < settle + averageTime)
            {
                yield return new WaitForFixedUpdate();
                float dt = Time.fixedDeltaTime, t = Time.fixedTime - t0;
                Vector3 f = Flat(_hull.HullForward).normalized, v = Flat(_rb.linearVelocity);

                // steering: the heading is offset from the course by as much as it takes for the track to follow it (leeway)
                float off = Vector3.SignedAngle(v, course, Vector3.up);
                if (v.magnitude > 0.8f && Mathf.Abs(off) < 15f) comp = Mathf.Clamp(comp + 0.4f * off * dt, -20f, 20f);   // not during a turn
                float err = Vector3.SignedAngle(f, Quaternion.AngleAxis(comp, Vector3.up) * course, Vector3.up);
                if (Mathf.Abs(err) < 15f) rudderTrim = Mathf.Clamp(rudderTrim + 0.5f * err * dt, -12f, 12f);
                _foils.rudderAngle = Mathf.Clamp(0.8f * err + rudderTrim - 0.05f * _rb.angularVelocity.y * Mathf.Rad2Deg, -20f, 20f);

                // heel, + = mast towards leeward
                Vector3 lee = Vector3.Cross(Vector3.up, f).normalized;
                if (Vector3.Dot(lee, -from) < 0f) lee = -lee;
                float heel = Mathf.Asin(Mathf.Clamp(Vector3.Dot(_hull.HullUp, lee), -1f, 1f)) * Mathf.Rad2Deg;

                // hiking against the heel (HeelDeg's sign is the one the sailor's hike works on)
                hikeI = Mathf.Clamp(hikeI - 0.02f * _hull.HeelDeg * dt, -1f, 1f);
                _sailor.hike = Mathf.Clamp(-0.04f * _hull.HeelDeg + hikeI, -1f, 1f);

                // sheet: most drive for the apparent wind at the sail, eased while the boat heels past the limit
                float ceHeight = _cloth.CentreOfEffort.y - _hull.WaterLevel;
                Vector3 apparent = Flat(_weather.WindAt(ceHeight) - v);
                awa = Mathf.Abs(Vector3.SignedAngle(f, -apparent, Vector3.up));
                if (step % 5 == 0) best = BestSheet(awa, apparent.magnitude);
                ease = Mathf.Clamp(ease + 1.2f * (heel - heelLimit) * dt, 0f, 70f);
                float want = Mathf.Min(best + ease + Mathf.Max(0f, heel - heelLimit - 6f), 90f);
                _rig.sheetMaxAngle = Mathf.MoveTowards(_rig.sheetMaxAngle, want, 30f * dt);

                float drive = Vector3.Dot(_cloth.SailForce, f), kn = v.magnitude / Knot;
                float angle = v.magnitude > 0.3f ? Vector3.Angle(v, from) : float.NaN;
                if (step++ % 25 == 0)
                    series.AppendLine(string.Join(",", F(leg.wind, "F0"), F(leg.twa, "F0"), F(t, "F1"), F(angle, "F1"), F(kn), F(heel, "F1"),
                                                  F(_rig.sheetMaxAngle, "F1"), F(_sailor.hike), F(_foils.rudderAngle, "F1"), F(awa, "F1"), F(drive, "F0")));
                if (float.IsNaN(_rb.position.y)) break;
                if (t < settle) continue;
                speed.Add(kn); if (!float.IsNaN(angle)) sailed.Add(angle); vmg.Add(Vector3.Dot(v, from) / Knot); heelS.Add(heel);
                sheetS.Add(_rig.sheetMaxAngle); hikeS.Add(Mathf.Abs(_sailor.hike)); leeway.Add(Mathf.Abs(_foils.LeewayDeg)); driveS.Add(drive);
                resist.Add(_hydro != null ? _hydro.ResistanceN : 0f);
            }

            float measured = Curve("Binns2002_measured", leg.wind, leg.twa);
            float diff = float.IsNaN(predicted) ? float.NaN : (speed.Mean - predicted) / predicted;
            float bestVmg = leg.twa < 60f ? PredictedVmg(leg.wind) : float.NaN;
            Line($"   {leg.wind,7:F0}  {leg.twa,5:F0}°   {speed.Mean,8:F2}   {(float.IsNaN(predicted) ? "-" : predicted.ToString("F2", Inv)),6}   " +
                 $"{(float.IsNaN(diff) ? "-" : (diff * 100f).ToString("+0;-0;0", Inv) + " %"),6}   {(float.IsNaN(measured) ? "-" : measured.ToString("F2", Inv)),11}   " +
                 $"{vmg.Mean,12:F2}   {heelS.Mean,5:F1}  {sheetS.Mean,6:F1}   {hikeS.Mean,4:F2}   {leeway.Mean,7:F1}  {speed.Sd,8:F2}" +
                 (note.Length > 0 ? $"   (Day {note})" : "") + (float.IsNaN(bestVmg) ? "" : $"   (Day's best made good {bestVmg:F2})"));
            table.AppendLine(string.Join(",", F(leg.wind, "F0"), F(leg.twa, "F0"), F(sailed.Mean, "F1"), F(speed.Mean), F(predicted), F(measured), F(vmg.Mean), F(bestVmg),
                                         F(heelS.Mean, "F1"), F(sheetS.Mean, "F1"), F(hikeS.Mean), F(leeway.Mean, "F1"), F(driveS.Mean, "F0"), F(resist.Mean, "F0"), F(speed.Sd)));

            string id = $"{leg.wind:F0} kn, {leg.twa:F0}°";
            checks.Add(($"{id}: course held and boat upright", Mathf.Abs(sailed.Mean - leg.twa) < 6f && heelS.max < 45f && speed.n > 0,
                        $"sailed {sailed.Mean:F0}° to the wind, largest heel {heelS.max:F0}°", null));
            if (!float.IsNaN(predicted))
            {
                float tol = leg.twa < 100f ? upwindTolerance : downwindTolerance;
                checks.Add(($"{id}: speed within {tol * 100f:F0} % of Day's flat-water prediction", Mathf.Abs(diff) <= tol,
                            $"{speed.Mean:F2} kn against {predicted:F2} kn ({diff * 100f:+0;-0;0} %)", TestGrade.FromError(diff, tol)));
                summary.Add($"{id}: {speed.Mean:F1}/{predicted:F1} kn");
            }
        }

        Line("");
        Line("   Day: flat-water prediction, 80 kg sailor (a calculation). measured: Binns et al. 2002 on the water (waves present, surfing likely downwind).");
        Line("   made good: speed towards the wind (negative downwind). heel + = to leeward.");
        Line("");
        foreach (var c in checks) Check(c.name, c.ok, c.detail, c.grade);
        Line("");
        Line($"RESULT  grade {TestGrade.Percent(Grade)}  ({Passed}/{Total} checks within limit)");
        Summary = string.Join("; ", summary);
        _foils.rudderAngle = oldRudder; _rig.sheetMaxAngle = oldSheet; _sailor.hike = oldHike; _foils.boardUp = oldBoard;
        _weather.SetWind(0f, _weather.windDirection);
        _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
        File.WriteAllText(Path.Combine(_dir, "speed_report.txt"), _rep.ToString());
        File.WriteAllText(Path.Combine(_dir, "speed.csv"), table.ToString());
        File.WriteAllText(Path.Combine(_dir, "speed_series.csv"), series.ToString());
        string hist = Path.Combine(_dir, "speed_history.csv");
        TestGrade.AppendHistory(hist, "time,checks_passed,checks,speeds,grade_pct",
            string.Format(Inv, "{0:yyyy-MM-dd HH:mm},{1},{2},\"{3}\",{4:F1}", System.DateTime.Now, Passed, Total, Summary, Grade * 100f));
        Debug.Log(_rep.ToString());
        Stage = "";
    }
}
