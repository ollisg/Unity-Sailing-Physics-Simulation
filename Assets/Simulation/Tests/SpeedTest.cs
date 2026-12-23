using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using static SimFormat;

/// <summary>
/// How fast the whole boat sails, against published ILCA 7 / Laser figures. Run by BoatTestSuite
/// (Tools > Boat > Tests > Run Speed Test); not part of Run All, because it takes a few minutes of sailing.
///
/// Flat water, boat free, the wind the same at every height. An automatic sailor
/// steers the course over the ground, hikes against the heel, sets the sheet to the wing model's best drive for the
/// apparent wind and eases it when full hiking is not enough to hold the boat down. Off the wind it raises the centreboard
/// (half way downwind, as Day's prediction assumes; a quarter on a beam reach). Each leg: time to settle, then an average.
///
/// Reference (ReferenceData/ilca_speed_reference.csv):
///   Day (2017)          a velocity prediction program for a Laser with an 80 kg sailor in flat water. A calculation, itself
///                       checked against the measurements below; the checks grade against it because it is flat water too.
///   Binns et al. (2002) on-water measurements (Bethwaite's faired curve in the paper; the method, sailor and sea are not
///                       described). Graded upwind and at 90°; shown, not graded, from 120° on, where the runs were made
///                       in surfing conditions a steady flat-water boat cannot reach (2026-12-18, docs/results-log.md).
/// Reaches in 12 kn and more (90° and 120°) are where the boat planes. Day gives no reaching speeds, so these legs have only
/// the course-held check; the report shows trim, planing lift and Froude number with them.
/// The sail model's upwind coefficients were fitted to the ORC table that Day also uses, so agreement upwind is not a fully
/// independent test of the sail. It does test the whole boat: hull resistance, foils, balance, hiking and sheeting.
///
/// Output: TestResults/speed_report.txt, speed.csv (one line per leg), speed_series.csv, speed_history.csv.
///
/// Speed variants (ungraded, Run Speed Variants): a few of the legs sailed again with one thing changed at a time, to show
/// what each part of the model costs or gives. Output: TestResults/speed_variants.txt only.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Speed Test")]
public class SpeedTest : MonoBehaviour
{
    class Leg
    {
        public float wind, twa;     // true wind (knots at 10 m), true wind angle of the course over ground (degrees)
        public bool newWind;        // the boat is put back on course at the reference speed; otherwise it just turns
        public bool untouched;      // its check against Day had its limit fixed before the first run (evidence-ledger.md)
    }

    [Min(5f)] public float firstSettle = 18f;
    [Tooltip("Settling time after turning to the next course in the same wind.")]
    [Min(5f)] public float turnSettle = 16f;
    [Min(5f)] public float averageTime = 10f;
    [Tooltip("Leeward heel (degrees) the sailor holds once hiking is not enough: flatten the sail, then twist it, then ease the sheet.")]
    [Range(0f, 25f)] public float heelLimit = 8f;
    [Tooltip("The automatic sailor's hiking (AutoSailor; chosen 2026-12-07). Heel gain 0.04 before then: above about 0.03 the " +
             "sailor's weight is stiffer than the hull's own righting and, with the body's lag, pumps the roll downwind.")]
    public AutoSailor.HikeGains hiking = AutoSailor.HikeGains.Gentle;
    [Tooltip("Share of the centreboard raised on courses from 60 up to 120 degrees to the wind.")]
    [Range(0f, 0.75f)] public float reachBoardUp = 0.25f;
    [Tooltip("Share of the centreboard raised from 120 degrees on (Day 2017: half).")]
    [Range(0f, 0.75f)] public float runBoardUp = 0.5f;

    public int Passed { get; private set; }
    public int Total { get; private set; }
    /// <summary>Mean grade of all the checks, 0..1.</summary>
    public float Grade => Total > 0 ? _gradeSum / Total : float.NaN;
    float _gradeSum;
    /// <summary>Course held and upright are assertive; speed against Day's prediction is derivative (iterated against).</summary>
    public readonly TestGrade.Book Book = new TestGrade.Book();
    public string Stage { get; private set; } = "";
    public string Summary { get; private set; } = "";

    /// <summary>Set before Run: sail the variants (ungraded) instead of the graded legs.</summary>
    [System.NonSerialized] public bool variants;

    /// <summary>Set before Run: the GPS test (ILCA 7 fleets, ungraded) instead of the graded legs.</summary>
    [System.NonSerialized] public bool gps;

    // The GPS test (2026-12-23; one test since the same day, four courses): the sim sails upwind, across the wind, on broad reaches and downwind in a row of winds, on flat water with a
    // sailor who only steers, hikes and trims. Every race leg of ReferenceData/ilca7_gps_legs.csv is then compared at its own wind and angle, read between those runs. A second check needs no
    // wind reading: downwind / upwind speed of the same race, at the same mean of the two (miami_ilca7_up_down_pairs.csv).
    // Legs, courses, winds and margins were fixed before the first run of the four courses, but not blind: upwind and downwind had been compared in an earlier form, the reaches roughly by hand.
    const float GpsUp = 44f, GpsDown = 168f;                          // median course to the wind before a tack and before a gybe
    static readonly float[] GpsWinds = { 8f, 10f, 12f, 15f, 18f, 20f }, GpsReaches = { 85f, 95f, 105f, 115f, 125f, 135f };
    static Leg[] GpsLegs()
    {
        var l = new List<Leg>();
        foreach (float w in GpsWinds)
        {
            l.Add(new Leg { wind = w, twa = GpsUp, newWind = true });
            if (w >= 10f) foreach (float a in GpsReaches) l.Add(new Leg { wind = w, twa = a });
            l.Add(new Leg { wind = w, twa = GpsDown, newWind = true });
        }
        return l.ToArray();
    }
    // margins (kn): two standard errors of the regattas' means, 10 % of the wind and 5 degrees of course by the fleets' own slopes, added as squares; the ratios': two standard errors of the races
    static readonly (string course, float margin)[] GpsCourses = { ("upwind", 0.30f), ("side", 0.66f), ("broad", 0.79f), ("downwind", 0.66f) };
    static readonly (float from, float to, float margin)[] GpsRatios = { (4.5f, 5f, 0.05f), (5f, 6f, 0.07f) };

    static List<string[]> Rows(string file)
    {
        var rows = new List<string[]>(); string path = Path.Combine(ProjectPaths.Reference, file); if (!File.Exists(path)) return rows;
        foreach (var line in File.ReadAllLines(path)) if (line.Length > 0 && line[0] != '#') rows.Add(line.Split(','));
        if (rows.Count > 0) rows.RemoveAt(0);
        return rows;
    }

    static float At(List<Vector2> curve, float x)                      // straight lines between the points, NaN outside
    {
        for (int i = 1; i < curve.Count; i++) if (x >= curve[i - 1].x && x <= curve[i].x) return Mathf.Lerp(curve[i - 1].y, curve[i].y, (x - curve[i - 1].x) / (curve[i].x - curve[i - 1].x));
        return float.NaN;
    }

    // speeds: only the runs that held their course; a leg next to one that did not is left out and counted
    void CompareGps(Dictionary<(int wind, int twa), float> speeds)
    {
        float Speed(float w, float a) => speeds.TryGetValue(((int)w, (int)a), out float v) ? v : float.NaN;
        List<Vector2> OverWind(float a) { var l = new List<Vector2>(); foreach (float w in GpsWinds) if (w >= 10f || a == GpsUp || a == GpsDown) l.Add(new Vector2(w, Speed(w, a))); return l; }
        var up = OverWind(GpsUp); var down = OverWind(GpsDown); var reach = new List<Vector2>[GpsReaches.Length];
        for (int i = 0; i < reach.Length; i++) reach[i] = OverWind(GpsReaches[i]);
        float Sim(string course, float w, float a)
        {
            if (course == "upwind") return At(up, w);
            if (course == "downwind") return At(down, w);
            var l = new List<Vector2>(); for (int i = 0; i < reach.Length; i++) l.Add(new Vector2(GpsReaches[i], At(reach[i], w)));
            return At(l, Mathf.Clamp(a, GpsReaches[0], GpsReaches[GpsReaches.Length - 1]));
        }
        var csv = new StringBuilder("measure,sim,measured,margin,unit,accuracy_pct,within,legs\n"); var each = new StringBuilder("course,wind_kn,twa_deg,fleet_kn,sim_kn\n"); int inside = 0;
        bool Row(string name, float sim, float real, float margin, string unit, int legs, string note)
        {
            float accuracy = float.IsNaN(sim) ? float.NaN : 100f * Mathf.Max(0f, 1f - Mathf.Abs(sim - real) / real); bool ok = Mathf.Abs(sim - real) <= margin;
            Line($"      {name,-42} sim {F(sim),5} {unit,-2}  measured {real:F2} ± {margin:F2}   {(sim / real - 1f) * 100f,4:+0;-0;0} %   accuracy {F(accuracy, "F0"),3} %   {(ok ? "within" : "OUTSIDE")}   {note}");
            csv.AppendLine(string.Join(",", name.Replace(",", ""), F(sim, "F3"), F(real, "F3"), F(margin, "F3"), unit, F(accuracy, "F1"), ok ? "1" : "0", legs.ToString(Inv)));
            return ok;
        }
        Line(""); Line("SUMMARY  (accuracy = 100 % less the error as a share of the measured value; each real leg compared at its own wind and angle)");
        var rows = Rows("ilca7_gps_legs.csv"); var bands = new StringBuilder();
        foreach (var c in GpsCourses)
        {
            float sim = 0f, real = 0f, wind = 0f, angle = 0f; int n = 0, lost = 0; var part = new float[3, 3]; var races = new HashSet<string>();
            foreach (var p in rows)
            {
                if (p[0] != c.course) continue;
                float w = float.Parse(p[3], Inv), a = float.Parse(p[4], Inv), v = float.Parse(p[5], Inv), s = Sim(c.course, w, a);
                each.AppendLine(string.Join(",", c.course, F(w), F(a, "F0"), F(v), F(s)));
                if (float.IsNaN(s)) { lost++; continue; }
                n++; sim += s; real += v; wind += w; angle += a; races.Add(p[1] + p[2]); int b = w < 13f ? 0 : w < 16f ? 1 : 2; part[b, 0]++; part[b, 1] += s; part[b, 2] += v;
            }
            if (n == 0) { Line($"      {c.course}: nothing to compare"); continue; }
            if (Row($"{c.course}, {angle / n:F0}° in {wind / n:F1} kn of wind", sim / n, real / n, c.margin, "kn", n, $"{n} legs of {races.Count} races{(lost > 0 ? $"; {lost} left out, the sim did not hold its course there" : "")}")) inside++;
            bands.Append($"      {c.course,-9}");
            for (int b = 0; b < 3; b++) bands.Append(part[b, 0] > 0 ? $"   {(b == 0 ? "10-13" : b == 1 ? "13-16" : "16-20")} kn: {(part[b, 1] / part[b, 2] - 1f) * 100f,4:+0;-0;0} % ({part[b, 0]:F0} legs)" : "");
            bands.AppendLine();
        }
        Line("   by wind, the sim against the fleets:"); _rep.Append(bands);
        Line("   Without any wind reading: downwind / upwind speed of the same race at the same mean of the two:");
        var ratio = new List<Vector2>(); for (int i = 0; i < GpsWinds.Length; i++) ratio.Add(new Vector2(0.5f * (up[i].y + down[i].y), down[i].y / up[i].y));
        var pairs = Rows("miami_ilca7_up_down_pairs.csv");
        foreach (var b in GpsRatios)
        {
            float mean = 0f, q = 0f; int c = 0; var races = new HashSet<string>();
            foreach (var p in pairs)
            {
                float u = float.Parse(p[1], Inv), d = float.Parse(p[2], Inv), m = 0.5f * (u + d); if (m < b.from || m >= b.to) continue;
                mean += m; q += d / u; c++; races.Add(p[0]);
            }
            if (c > 0) Row($"ratio where the mean speed is {mean / c:F1} kn", At(ratio, mean / c), q / c, b.margin, "", c, $"{c} legs of {races.Count} races");
        }
        Line(""); Line("   Not in the sim here, and in the fleets: waves, the sailor working boat and sail (S-turns, rolling, staying on waves), gusts, current, chop upwind, other boats' wind.");
        Line($"RESULT  {inside}/{GpsCourses.Length} courses within the margins (a comparison, not graded)"); Summary = $"{inside}/{GpsCourses.Length} courses within the margins of the GPS data";
        File.WriteAllText(Path.Combine(_dir, "speed_gps_summary.csv"), csv.ToString()); File.WriteAllText(Path.Combine(_dir, "speed_gps_legs.csv"), each.ToString());
    }

    class Variant
    {
        public string name = "the model as it is";
        public bool noWindage, hullCrossFlow, noYawTopUp, noMastBend, sheetOnly;
        public float heel;          // the heel the sailor holds, degrees, + to leeward
        public float foreAft;       // where the sailor sits, metres from the starting spot, + towards the bow (Sailor Pose)
        public int[] legs;          // which of Legs are sailed (null = all)
    }

    // legs 1, 2 and 7: 9 kn upwind, 9 kn at 150 degrees, 15 kn upwind; 0: 6 kn upwind; 4, 5, 8, 11: the planing reaches.
    // The sailor's seat (2026-12-09, chosen, not measured): 0.3 m forward in light air upwind and 0.45 m aft on the
    // planing reaches, where dinghy sailors move to; the test sailor otherwise stays at the starting spot.
    static readonly Variant[] Variants =
    {
        new Variant { legs = new[] { 0, 1, 2, 4, 5, 7, 8, 11 } },
        new Variant { name = "no wind drag on hull, mast and sailor", noWindage = true, legs = new[] { 1, 2, 7 } },
        new Variant { name = "hull wind drag by cross flow instead of Day's blend", hullCrossFlow = true, legs = new[] { 1, 2, 7 } },
        new Variant { name = "sailor holds 10° of heel to windward", heel = -10f, legs = new[] { 1, 2 } },
        new Variant { name = "hull yaw moment not topped up to Day's", noYawTopUp = true, legs = new[] { 1, 7 } },
        new Variant { name = "sail force not carried aft by mast bend", noMastBend = true, legs = new[] { 1, 7 } },
        new Variant { name = "depowering with the sheet alone", sheetOnly = true, legs = new[] { 7 } },
        new Variant { name = "sailor sits 0.3 m forward", foreAft = 0.3f, legs = new[] { 0, 1 } },
        new Variant { name = "sailor sits 0.45 m aft", foreAft = -0.45f, legs = new[] { 4, 5, 8, 11 } },
    };

    const float Knot = Physical.Knot;

    static readonly Leg[] Legs =
    {
        new Leg { wind = 6f,  twa = 45f,  newWind = true },
        new Leg { wind = 9f,  twa = 45f,  newWind = true },
        new Leg { wind = 9f,  twa = 150f },
        new Leg { wind = 12f, twa = 45f,  newWind = true },
        new Leg { wind = 12f, twa = 90f },
        new Leg { wind = 12f, twa = 120f },
        new Leg { wind = 12f, twa = 150f },
        new Leg { wind = 15f, twa = 45f,  newWind = true },
        new Leg { wind = 15f, twa = 90f },
        new Leg { wind = 15f, twa = 120f },
        // Day's best downwind at 15 kn (VMG 6.30 kn at 179.4°): added 2026-12-18, limit fixed before the first run
        new Leg { wind = 15f, twa = 179.4f, untouched = true },
        new Leg { wind = 18f, twa = 120f, newWind = true },
    };

    // -speedopt strong (diagnostic, 2026-12-18): strong-wind reaches only, for comparing with ILCA 7 race legs
    // (ReferenceData/sap_ilca7_race_legs.csv); no reference speeds, nothing graded
    static readonly Leg[] StrongLegs =
    {
        new Leg { wind = 18f, twa = 90f,  newWind = true },
        new Leg { wind = 18f, twa = 105f },
        new Leg { wind = 18f, twa = 120f },
        new Leg { wind = 20f, twa = 90f,  newWind = true },
        new Leg { wind = 20f, twa = 105f },
        new Leg { wind = 20f, twa = 120f },
    };

    /// <summary>The number after key= in a comma-separated option string, or NaN.</summary>
    static float OptValue(string opts, string key)
    {
        int i = opts.IndexOf("," + key + "=", System.StringComparison.Ordinal);
        if (i < 0) return float.NaN;
        i += key.Length + 2; int j = opts.IndexOf(',', i); if (j < 0) j = opts.Length;
        return float.TryParse(opts.Substring(i, j - i), NumberStyles.Float, Inv, out float v) ? v : float.NaN;
    }
    GerstnerWaveController _sea;   // only with -speedopt waves
    public static bool DiagnosticWaves;   // read by the suite's environment guard
    HullBuoyancy _hull; Rigidbody _rb; BoomRig _rig; SailCloth _cloth; SailorPose _sailor; FoilForces _foils; Windage _windage;
    WeatherController _weather; HullHydrodynamics _hydro;
    readonly StringBuilder _rep = new StringBuilder();
    readonly List<(string source, string kind, float wind, float twa, float speed)> _ref = new List<(string, string, float, float, float)>();
    string _dir;

    void Line(string s) { _rep.AppendLine(s); }

    // without a grade the check is a requirement (100 % or 0 %); see TestGrade
    void Check(string name, bool ok, string detail, float? grade = null, bool derivative = false, string note = null)
    {
        note ??= TestGrade.Iterated;
        if (note == TestGrade.Shown) { Line($"{TestGrade.ShownTag}  derivative {name}   {detail}   [{note}]"); return; }
        float g = derivative ? grade ?? TestGrade.Met(ok) : TestGrade.Met(ok);   // assertive: pass or fail
        Total++; if (ok) Passed++; _gradeSum += g;
        // Day's prediction is a calculation from the same tank and tunnel data, and the sim was iterated while looking at this test
        if (derivative) Book.Derive(g, ok, note); else Book.Assert(ok);
        Line($"{TestGrade.Tag(g, ok)}  {(derivative ? "derivative " : "assertive  ")}{name}   {detail}{(derivative ? $"   [{note}]" : "")}");
    }

    static string F(float v, string fmt = "F2") => float.IsNaN(v) ? "" : v.ToString(fmt, Inv);

    void LoadReference()
    {
        _ref.Clear();
        string path = Path.Combine(ProjectPaths.Reference, "ilca_speed_reference.csv");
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
        if (leg.twa > 170f)   // dead downwind with no curve (15 kn): the best-downwind point, if the leg sails its angle
            foreach (var r in _ref)
                if (r.kind == "best_downwind" && Mathf.Abs(r.wind - leg.wind) < 0.1f && Mathf.Abs(r.twa - leg.twa) < 1f) { note = $"best downwind at {r.twa:F1}°"; return r.speed; }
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
            float drive = _rig.wing.Coefficient(wind, chord, s, _rig.CamberDepth, speed, _rig.sailArea, out _, out _, out _, out _).x;
            if (drive > best) { best = drive; sheet = s; }
        }
        return sheet;
    }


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

    // Pan and Sun 2022: leg-average VMG of 63 Laser races by wind band (fleet average). Upwind only, one standard deviation across
    // races and sailors as the limit, the band's middle as the wind (6, 10, 15 kn; 10 kn from the 9 and 12 kn legs). The race
    // average includes 14 to 18 tacks, so the steady sim should come out at or above it. Limits fixed 2026-12-17, before the
    // first run; the numbers had been compared by hand on 2026-12-09 (docs/evidence-ledger.md). Downwind and reaching are not
    // graded: the races sail the deeper angle with surfing and pumping, and the reaching course angle is not given.
    // Shown, not graded, since 2026-12-22 (docs/evidence-ledger.md): the race averages hold 14 to 18 tacks and the sim's leg none, so 5 % both ways
    // is not like for like; Binns at 90° is one curve with waves and no wind record, where half a knot of wind is half a knot of speed.
    static bool ShownOnly(string name) => name.StartsWith("race upwind VMG") || (name.Contains(", 90°") && name.Contains("Binns"));

    void AddRaceChecks(List<(string name, bool ok, string detail, float? grade, bool prediction)> checks, Dictionary<(int wind, int twa), float> vmg)
    {
        string path = Path.Combine(ProjectPaths.Reference, "pan_sun_2022_race_vmg.csv");
        if (!File.Exists(path)) return;
        foreach (var line in File.ReadAllLines(path))
        {
            var p = line.Split(',');
            if (line.StartsWith("#") || p.Length < 5 || p[1] != "upwind" || p[2] != "avg") continue;
            if (!float.TryParse(p[3], NumberStyles.Float, Inv, out float race) || !float.TryParse(p[4], NumberStyles.Float, Inv, out float sd)) continue;
            float wind = p[0] == "<8" ? 6f : p[0] == "8-12" ? 10f : 15f, sim;
            if (wind == 10f)
            {
                if (!vmg.TryGetValue((9, 45), out float a) || !vmg.TryGetValue((12, 45), out float b)) continue;
                sim = a + (b - a) / 3f;
            }
            else if (!vmg.TryGetValue(((int)wind, 45), out sim)) continue;
            float diff = sim - race, limRace = TestGrade.DerivativeLimit * race;   // 5 % (the fleet's spread, one sd = {sd}, is shown but no longer the limit)
            checks.Add(($"race upwind VMG, wind {p[0]} kn ({wind:F0} kn leg): within {TestGrade.DerivativeLimit * 100f:F0} % (the fleet's sd is {sd:F1} kn)", Mathf.Abs(diff) <= limRace,
                        $"{sim:F2} kn against the fleet's {race:F1} kn ({(diff / race) * 100f:+0;-0;0} %)", TestGrade.FromError(diff, limRace), true));
        }
    }

    class Sum
    {
        public int n; double s, s2; public float max = float.MinValue, min = float.MaxValue;
        public void Add(float x) { n++; s += x; s2 += (double)x * x; max = Mathf.Max(max, x); min = Mathf.Min(min, x); }
        public float Mean => n == 0 ? float.NaN : (float)(s / n);
        public float Sd => n == 0 ? float.NaN : (float)System.Math.Sqrt(System.Math.Max(0, s2 / n - (s / n) * (s / n)));
    }

    public IEnumerator Run()
    {
        _hull = GetComponent<HullBuoyancy>(); _rb = GetComponent<Rigidbody>();
        _rig = GetComponentInChildren<BoomRig>(true); _cloth = GetComponentInChildren<SailCloth>(true);
        _sailor = GetComponentInChildren<SailorPose>(true); _foils = GetComponent<FoilForces>();
        _weather = WeatherController.Instance;
        _hydro = GetComponent<HullHydrodynamics>(); _windage = GetComponent<Windage>();
        _dir = ProjectPaths.Results;
        Directory.CreateDirectory(_dir);
        // diagnostic player argument for comparing switches on the graded legs (2026-12-17): -speedopt waves,tank
        //   waves: the legs sailed in the sea the wind builds (Binns's boats had waves); tank: hull model Tank instead of General;
        //   strong: the StrongLegs instead of the graded legs
        string speedOpt = "," + (ProjectPaths.Argument("-speedopt") ?? "") + ",";
        bool optWaves = speedOpt.Contains(",waves,");
        DiagnosticWaves = optWaves;
        _sea = optWaves ? FindAnyObjectByType<GerstnerWaveController>() : null;
        if (optWaves && _sea != null) { _hull.flatWater = false; _sea.forceFlatSea = false; }
        if (speedOpt.Contains(",tank,")) _hull.hullModel = HullModel.Tank;
        bool runsOnly = gps && speedOpt.Contains(",run,");       // -speedopt run (with the GPS comparison): only the downwind legs, no comparison; for trying causes (2026-12-23)
        var legs = runsOnly ? System.Array.FindAll(GpsLegs(), l => l.twa == GpsDown && (!speedOpt.Contains(",fetch=") || l.wind == 8f || l.wind == 12f || l.wind == 15f || l.wind == 18f)) : gps ? GpsLegs() : speedOpt.Contains(",strong,") ? StrongLegs : Legs;
        // diagnostic (2026-12-23): crossflow, evenwind = the wind drag's two switches (Windage), put back at the end
        bool airCross = _windage != null && _windage.hullCrossFlow, airSlow = _windage != null && _windage.windSlowsNearWater;
        if (_windage != null) { _windage.hullCrossFlow |= speedOpt.Contains(",crossflow,"); _windage.windSlowsNearWater &= !speedOpt.Contains(",evenwind,"); }
        // diagnostic (2026-12-19): w=N,a=M sails only the leg at N kn, M degrees; flat=F caps the sail's flat (the depowering sweep of
        // docs/research/sail-reaching-data-search-2026-12-19.md). Nothing is graded when a leg is picked.
        float optW = OptValue(speedOpt, "w"), optA = OptValue(speedOpt, "a"), optFlat = OptValue(speedOpt, "flat");
        if (!float.IsNaN(optW) && !float.IsNaN(optA))
        {
            legs = System.Array.FindAll(legs, l => Mathf.Approximately(l.wind, optW) && Mathf.Approximately(l.twa, optA));
            if (legs.Length == 0) legs = new[] { new Leg { wind = optW, twa = optA, newWind = true } };   // any other wind and course (2026-12-22)
        }
        //   heel=N: the test sailor's heel limit in degrees (default 8, at least 1); plate=K: the sail's separated-flow plate force times K (default 1)
        float optHeel = OptValue(speedOpt, "heel"), optPlate = OptValue(speedOpt, "plate");
        if (!float.IsNaN(optHeel)) heelLimit = Mathf.Max(1f, optHeel);   // at 0° the boat never heels below the limit, so the depowering never winds back
        if (!float.IsNaN(optPlate) && _rig != null) _rig.wing.plateForce *= optPlate;
        //   gust=G: gusts of G times free sail's (1 = +-25 %, sd reported), shift=D: wind shifts of up to D degrees (0 unless given), seed=N: which gusts,
        //   avg=S: seconds averaged (2026-12-22)
        float optGust = OptValue(speedOpt, "gust"), optShift = OptValue(speedOpt, "shift"), optSeed = OptValue(speedOpt, "seed"), optAvg = OptValue(speedOpt, "avg");
        //   ease=G: how fast the test sailor depowers (AutoSailor.EaseFor, default AutoSailor.DepowerGain, degrees of sheet per degree of heel and second), damp=D: its rudder's
        //   turn damping (AutoSailor.Steer, 0.05) (2026-12-22)
        float optEase = OptValue(speedOpt, "ease"), optDamp = OptValue(speedOpt, "damp");
        float easeGain = float.IsNaN(optEase) ? AutoSailor.DepowerGain : optEase, steerDamping = float.IsNaN(optDamp) ? 0.05f : optDamp;
        //   fetch=K: with waves, the sea that K km of open water give instead of the ocean's (2026-12-23)
        float optFetch = OptValue(speedOpt, "fetch"), oldSeaLength = _sea != null ? _sea.wavelengthScale : 1f, oldSeaHeight = _sea != null ? _sea.heightScale : 1f;
        float oldShift = _weather.shiftDegrees, oldAverage = averageTime;
        if (!float.IsNaN(optAvg)) averageTime = Mathf.Max(5f, optAvg);
        Passed = Total = 0; _gradeSum = 0f; Book.Clear(); Summary = ""; _rep.Clear();
        LoadReference();
        if (_rig == null || _cloth == null || _foils == null || _sailor == null || _ref.Count == 0)
        {
            Check("speed test can run", false, _ref.Count == 0 ? "ReferenceData/ilca_speed_reference.csv is missing" : "the boat lacks a rig, sail, foils or sailor");
            File.WriteAllText(Path.Combine(_dir, "speed_report.txt"), _rep.ToString());
            yield break;
        }

        float oldRudder = _foils.rudderAngle, oldSheet = _rig.sheetMaxAngle, oldHike = _sailor.hike, oldBoard = _foils.boardUp, oldFore = _sailor.foreAft;
        float oldFlat = _rig.wing.flat, oldTwist = _rig.wing.twist, oldRake = _rig.wing.bentRakeDeg;
        bool oldWindage = _windage != null && _windage.apply, oldCross = _windage != null && _windage.hullCrossFlow, oldYaw = _hydro != null && _hydro.dayYawMoment;
        var alt = new StringBuilder();
        alt.AppendLine("SPEED VARIANTS  " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "   (diagnostic, nothing is graded)");
        alt.AppendLine($"   flat water, all-up mass {_rb.mass:F0} kg; the speed test's automatic sailor, with one thing changed at a time");
        Line((gps ? "GPS TEST against ILCA 7 fleets, four courses  " : "SPEED TEST  ") + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + (speedOpt.Length > 2 ? $"   DIAGNOSTIC -speedopt {speedOpt.Trim(',')}: hull {_hull.hullModel}, {(_sea != null ? "in waves" : "flat water")}, plate force {_rig.wing.plateForce:F3}" : ""));
        Line($"   flat water, all-up mass {_rb.mass:F0} kg, wind drag on hull, mast and sailor {(_windage != null && _windage.apply ? "on" : "off")}, wind {(_windage != null && _windage.windSlowsNearWater ? "slower near the water on them" : "the same at every height")}, " +
             $"sail force from {(_rig.wing.useWingModel ? "the wing model" : "the cloth (earlier model)")}");
        Line($"   automatic sailor: holds the course over the ground, hikes, sheets for most drive; to hold {heelLimit:F0}° of heel flattens, twists, then eases the sheet; " +
             $"{firstSettle:F0} s to settle ({turnSettle:F0} s after a turn), then {averageTime:F0} s average");
        Line("");
        Line($"   centreboard: down upwind, {reachBoardUp * 100f:F0} % up on reaches, {runBoardUp * 100f:F0} % up downwind");
        Line("");
        Line("   wind kn  course   speed kn   Day kn   diff     measured kn   made good kn   heel°  sheet°   hike   leeway°  speed sd   flat  twist  wind drag N  rudder°   trim°  plane lift %   Fn");
        var table = new StringBuilder("wind_kn,twa_target_deg,twa_sailed_deg,speed_kn,day_vpp_kn,measured_kn,vmg_kn,day_best_vmg_kn,heel_lee_deg,sheet_deg,hike,leeway_deg,drive_N,resistance_N,speed_sd_kn,flat,twist,windage_drive_N,rudder_deg,mast_bend_aft_m,trim_deg,planing_lift_share,froude\n");
        var series = new StringBuilder("wind_kn,twa_target_deg,t,twa_sailed_deg,speed_kn,heel_lee_deg,sheet_deg,hike,rudder_deg,awa_deg,drive_N,flat,twist,windage_drive_N\n");
        var checks = new List<(string name, bool ok, string detail, float? grade, bool prediction)>();
        var untouchedChecks = new HashSet<string>();   // names of checks whose limit was fixed before their first run
        var summary = new List<string>();

        Vector3 from = Vector3.forward;
        var sailor = new AutoSailor();
        var asItIs = new Dictionary<int, float>();
        var legSpeed = new Dictionary<(int wind, int twa), float>(); 
        var legVmg = new Dictionary<(int wind, int twa), float>();    // made-good speed of each leg, for the race comparison
        float windNow = float.NaN;
        foreach (var variant in variants ? Variants : new[] { new Variant() })
        {
        if (_windage != null) { _windage.apply = oldWindage && !variant.noWindage; _windage.hullCrossFlow = oldCross || variant.hullCrossFlow; }
        if (_hydro != null) _hydro.dayYawMoment = oldYaw && !variant.noYawTopUp;
        _rig.wing.bentRakeDeg = variant.noMastBend ? 0f : oldRake;
        _sailor.foreAft = variants ? variant.foreAft : oldFore;
        if (variants)
        {
            alt.AppendLine();
            alt.AppendLine(variant.name.ToUpperInvariant());
            alt.AppendLine("   wind kn  course   speed kn   change   made good kn   heel°  sheet°   hike   leeway°  flat  twist  sail drive N  hull drag N  wind drag N  rudder°  trim°");
        }
        for (int number = 0; number < legs.Length; number++)
        {
            if (variant.legs != null && System.Array.IndexOf(variant.legs, number) < 0) continue;
            var leg = legs[number];
            float tws = leg.wind * Knot, predicted = Predicted(leg, out string note);
            // a new wind also when a variant skips the leg that would have set this one (else it sails in the last wind)
            bool newWind = leg.newWind || leg.wind != windNow;
            windNow = leg.wind;
            if (newWind)
            {
                // the same layout whatever heading the boat has: the wind comes from 45° to starboard of where it points now
                Vector3 now = Flat(_hull.HullForward).normalized;
                from = Quaternion.AngleAxis(leg.twa, Vector3.up) * now;
                _weather.SetWind(tws, Mathf.Atan2(-from.z, -from.x) * Mathf.Rad2Deg);
                if (_sea != null && !float.IsNaN(optFetch))
                {
                    // the JONSWAP growth laws for a wind of this strength over optFetch km of open water: significant height and peak length
                    float x = 9.81f * optFetch * 1000f / (tws * tws), hs = 0.0016f * Mathf.Sqrt(x) * tws * tws / 9.81f, fp = 3.5f * Mathf.Pow(x, -0.33f) * 9.81f / tws, length = 9.81f / (2f * Mathf.PI * fp * fp);
                    _sea.wavelengthScale = length / (0.83f * tws * tws); _sea.heightScale = hs / (_sea.heightCoefficient * Mathf.Pow(tws, _sea.heightExponent));
                    Line($"      sea of {optFetch:F0} km fetch: {hs:F2} m high, {length:F1} m long, running at {Mathf.Sqrt(9.81f * length / (2f * Mathf.PI)) / Knot:F1} kn");
                }
                if (_sea != null) _sea.SnapToWeather();   // -speedopt waves: the sea of this wind at once
            }
            Vector3 course = Quaternion.AngleAxis(-leg.twa, Vector3.up) * from;      // wind on the starboard side
            if (newWind)
            {
                _sailor.hike = 0f; _foils.rudderAngle = 0f;
                _rig.wing.flat = 1f; _rig.wing.twist = 0f;
                _rig.sheetMaxAngle = BestSheet(30f, tws) + 10f;
                PutOnCourse(course, (float.IsNaN(predicted) ? 3f : 0.9f * predicted) * Knot);
                sailor.Reset(_hull.HeelDeg);
            }
            if (optGust > 0f)
            {
                _weather.shiftDegrees = float.IsNaN(optShift) ? 0f : optShift;
                _weather.SetGustSeed(float.IsNaN(optSeed) ? 1.37f : 1.37f + 7.31f * optSeed);
                _weather.gustLevel = optGust;
            }
            _foils.boardUp = leg.twa < 60f ? 0f : leg.twa < 120f ? reachBoardUp : runBoardUp;
            Stage = $"{leg.wind:F0} kn wind, course {leg.twa:F0}° to the wind" + (variants ? $": {variant.name}" : "");

            float settle = newWind ? firstSettle : turnSettle;
            var speed = new Sum(); var sailed = new Sum(); var vmg = new Sum(); var heelS = new Sum(); var sheetS = new Sum();
            var hikeS = new Sum(); var leeway = new Sum(); var driveS = new Sum(); var resist = new Sum();
            var flatS = new Sum(); var twistS = new Sum(); var windS = new Sum(); var rudderS = new Sum(); var bendS = new Sum();
            var trimS = new Sum(); var liftS = new Sum(); var froudeS = new Sum();
            var sailMomS = new Sum(); var sailSideS = new Sum(); var ceHeightS = new Sum();   // diagnostic (2026-12-19): the sail's heeling moment about the boat's forward axis through the centre of mass
            var trueWind = new Sum();   // the wind met, gusts included (knots)
            float t0 = Time.fixedTime, best = _rig.sheetMaxAngle, awa = 0f;
            sailor.ResetRoll(_hull.HeelDeg);
            int step = 0;
            while (Time.fixedTime - t0 < settle + averageTime)
            {
                yield return new WaitForFixedUpdate();
                float dt = Time.fixedDeltaTime, t = Time.fixedTime - t0;
                Vector3 f = Flat(_hull.HullForward).normalized, v = Flat(_rb.linearVelocity);

                // steering: the heading is offset from the course by as much as it takes for the track to follow it (leeway)
                _foils.rudderAngle = sailor.Steer(f, v, course, _rb.angularVelocity.y, dt, overGround: true, damping: steerDamping);
                float heel = AutoSailor.LeewardHeel(_hull.HullUp, f, from);      // + = mast towards leeward

                // hiking against the heel (HeelDeg's sign is the one the sailor's hike works on), its roll rate and a
                // slowly built-up part; moved no faster than a person
                Vector3 lee = Vector3.Cross(Vector3.up, f).normalized;
                if (Vector3.Dot(lee, -from) < 0f) lee = -lee;
                float side = Vector3.Dot(lee, Vector3.Cross(Vector3.up, f)) > 0f ? 1f : -1f;      // HeelDeg = -side · heel
                sailor.TrackRoll(_hull.HeelDeg, dt);
                _sailor.hike = sailor.Hike(_sailor.hike, _hull.HeelDeg + side * variant.heel, dt, hiking);

                // sheet: most drive for the apparent wind at the sail, eased while the boat heels past the limit
                float ceHeight = _cloth.CentreOfEffort.y - _hull.WaterLevel;
                Vector3 apparent = Flat(_weather.WindVector - v);
                awa = Mathf.Abs(Vector3.SignedAngle(f, -apparent, Vector3.up));
                if (step % 5 == 0) best = BestSheet(awa, apparent.magnitude);
                float ease = sailor.EaseFor(heel, heelLimit, dt, 70f + AutoSailor.FlattenEffort + AutoSailor.TwistEffort, easeGain);
                float extra = variant.sheetOnly ? ease : AutoSailor.Depower(_rig.wing, ease);
                if (!float.IsNaN(optFlat)) _rig.wing.flat = Mathf.Min(_rig.wing.flat, optFlat);   // diagnostic -speedopt flat=F
                float want = Mathf.Min(best + extra + AutoSailor.Overshoot(heel, heelLimit), 90f);
                _rig.sheetMaxAngle = Mathf.MoveTowards(_rig.sheetMaxAngle, want, 30f * dt);

                float drive = Vector3.Dot(_cloth.SailForce, f), kn = v.magnitude / Knot;
                float angle = v.magnitude > 0.3f ? Vector3.Angle(v, from) : float.NaN;
                if (step++ % 25 == 0)
                    series.AppendLine(string.Join(",", F(leg.wind, "F0"), F(leg.twa, "F0"), F(t, "F1"), F(angle, "F1"), F(kn), F(heel, "F1"),
                                                  F(_rig.sheetMaxAngle, "F1"), F(_sailor.hike), F(_foils.rudderAngle, "F1"), F(awa, "F1"), F(drive, "F0"),
                                                  F(_rig.wing.flat), F(_rig.wing.twist), F(_windage != null ? _windage.DriveForce : 0f, "F1")));
                if (float.IsNaN(_rb.position.y)) break;
                if (t < settle) continue;
                trueWind.Add(_weather.SpeedNow / Knot);
                speed.Add(kn); if (!float.IsNaN(angle)) sailed.Add(angle); vmg.Add(Vector3.Dot(v, from) / Knot); heelS.Add(heel);
                sheetS.Add(_rig.sheetMaxAngle); hikeS.Add(Mathf.Abs(_sailor.hike)); leeway.Add(Mathf.Abs(_foils.LeewayDeg)); driveS.Add(drive);
                resist.Add(_hydro != null ? _hydro.ResistanceN : 0f);
                {
                    Vector3 fw = Flat(_hull.HullForward).normalized;
                    Vector3 torque = Vector3.Cross(_cloth.CentreOfEffort - _rb.worldCenterOfMass, _cloth.SailForce);
                    sailMomS.Add(Mathf.Abs(Vector3.Dot(torque, fw)));
                    sailSideS.Add(Mathf.Abs(Vector3.Dot(_cloth.SailForce, Vector3.Cross(Vector3.up, fw))));
                    ceHeightS.Add(ceHeight);
                }
                flatS.Add(_rig.wing.flat); twistS.Add(_rig.wing.twist); windS.Add(_windage != null ? _windage.DriveForce : 0f);
                rudderS.Add(_foils.rudderAngle); bendS.Add(_rig.BendAft);
                if (_hydro != null)
                {
                    trimS.Add(_hydro.TrimFromRestDeg); froudeS.Add(_hydro.FroudeNumber);
                    liftS.Add(_hydro.PlaningLiftN / (_rb.mass * Physics.gravity.magnitude));
                }
            }

            float measured = Curve("Binns2002_measured", leg.wind, leg.twa);
            float diff = float.IsNaN(predicted) ? float.NaN : (speed.Mean - predicted) / predicted;
            float bestVmg = leg.twa < 60f ? PredictedVmg(leg.wind) : float.NaN;
            Line($"   {leg.wind,7:F0}  {leg.twa,5:F0}°   {speed.Mean,8:F2}   {(float.IsNaN(predicted) ? "-" : predicted.ToString("F2", Inv)),6}   " +
                 $"{(float.IsNaN(diff) ? "-" : (diff * 100f).ToString("+0;-0;0", Inv) + " %"),6}   {(float.IsNaN(measured) ? "-" : measured.ToString("F2", Inv)),11}   " +
                 $"{vmg.Mean,12:F2}   {heelS.Mean,5:F1}  {sheetS.Mean,6:F1}   {hikeS.Mean,4:F2}   {leeway.Mean,7:F1}  {speed.Sd,8:F2}   " +
                 $"{flatS.Mean,4:F2}  {twistS.Mean,5:F2}  {windS.Mean,11:F1}  {rudderS.Mean,7:F1}   {trimS.Mean,5:F1}  {liftS.Mean * 100f,12:F0}  {froudeS.Mean,4:F2}" +
                 (note.Length > 0 ? $"   (Day {note})" : "") + (float.IsNaN(bestVmg) ? "" : $"   (Day's best made good {bestVmg:F2})"));
            if (!float.IsNaN(optW) && !float.IsNaN(optA))
                Line($"      sail heeling moment about the forward axis through the CoM {sailMomS.Mean:F0} N·m, side force {sailSideS.Mean:F0} N, centre of effort {ceHeightS.Mean:F2} m above the water, " +
                     $"hike {hikeS.Mean:F2}, heel {heelS.Mean:F1}°, drive {driveS.Mean:F0} N");
            if (optGust > 0f)
                Line($"      gusts: wind met {trueWind.Mean:F2} kn, sd {trueWind.Sd:F2}, {trueWind.min:F1} to {trueWind.max:F1}; averaged {averageTime:F0} s");
            table.AppendLine(string.Join(",", F(leg.wind, "F0"), F(leg.twa, "F0"), F(sailed.Mean, "F1"), F(speed.Mean), F(predicted), F(measured), F(vmg.Mean), F(bestVmg),
                                         F(heelS.Mean, "F1"), F(sheetS.Mean, "F1"), F(hikeS.Mean), F(leeway.Mean, "F1"), F(driveS.Mean, "F0"), F(resist.Mean, "F0"), F(speed.Sd),
                                         F(flatS.Mean), F(twistS.Mean), F(windS.Mean, "F1"), F(rudderS.Mean, "F1"), F(bendS.Mean),
                                         F(trimS.Mean), F(liftS.Mean, "F3"), F(froudeS.Mean)));

            if (variants)
            {
                if (variant == Variants[0]) asItIs[number] = speed.Mean;
                string change = variant != Variants[0] && asItIs.TryGetValue(number, out float was) ? (speed.Mean - was).ToString("+0.00;-0.00;0.00", Inv) : "-";
                alt.AppendLine($"   {leg.wind,7:F0}  {leg.twa,5:F0}°   {speed.Mean,8:F2}   {change,6}   {vmg.Mean,12:F2}   {heelS.Mean,5:F1}  {sheetS.Mean,6:F1}   " +
                               $"{hikeS.Mean,4:F2}   {leeway.Mean,7:F1}  {flatS.Mean,4:F2}  {twistS.Mean,5:F2}  {driveS.Mean,12:F0}  {resist.Mean,11:F0}  " +
                               $"{windS.Mean,11:F1}  {rudderS.Mean,7:F1}  {trimS.Mean,5:F1}");
                File.WriteAllText(Path.Combine(_dir, "speed_variants.txt"), alt.ToString());
            }

            string id = $"{leg.wind:F0} kn, {leg.twa:F0}°";
            legVmg[((int)leg.wind, (int)leg.twa)] = vmg.Mean;
            if (Mathf.Abs(sailed.Mean - leg.twa) < 6f && sailed.Sd < 2f && heelS.max < 45f && speed.n > 0) legSpeed[((int)leg.wind, (int)leg.twa)] = speed.Mean;
            else if (gps) Line("      this run did not hold its course steadily: not used");
            // Binns et al. 2002, measured on the water with waves (docs/evidence-ledger.md): graded at the 5 % rule upwind and at 90°.
            // Not from 120° on (ungraded 2026-12-18): Binns's runs were in surfing conditions, and a steady flat-water boat cannot
            // make his 120° point (drive coefficient about 1.5 needed, the ORC tables give 1.1 to 1.26; results-log.md).
            if (!variants && !float.IsNaN(measured) && leg.twa <= 90f)
            {
                float tolB = TestGrade.DerivativeLimit, dB = (speed.Mean - measured) / measured;
                checks.Add(($"{id}: speed within {tolB * 100f:F0} % of Binns's measurement on the water", Mathf.Abs(dB) <= tolB,
                            $"{speed.Mean:F2} kn against {measured:F2} kn ({dB * 100f:+0;-0;0} %)", TestGrade.FromError(dB, tolB), true));
            }
            // steady (2026-12-22): the mean alone hid a boat that swung 17° and was slow for it; 2° of standard deviation is chosen
            checks.Add(($"{id}: course held, steady and boat upright", Mathf.Abs(sailed.Mean - leg.twa) < 6f && sailed.Sd < 2f && heelS.max < 45f && speed.n > 0,
                        $"sailed {sailed.Mean:F0}° to the wind (sd {sailed.Sd:F1}°, limit 2), largest heel {heelS.max:F0}°", null, false));
            if (!float.IsNaN(predicted))
            {
                float tol = TestGrade.DerivativeLimit;   // 5 % everywhere (10 % upwind and 15 % downwind until 2026-12-17)
                if (leg.untouched) untouchedChecks.Add($"{id}: speed within {tol * 100f:F0} % of Day's flat-water prediction");
                checks.Add(($"{id}: speed within {tol * 100f:F0} % of Day's flat-water prediction", Mathf.Abs(diff) <= tol,
                            $"{speed.Mean:F2} kn against {predicted:F2} kn ({diff * 100f:+0;-0;0} %)", TestGrade.FromError(diff, tol), true));
                summary.Add($"{id}: {speed.Mean:F1}/{predicted:F1} kn");
            }
        }

        }
        if (_windage != null) { _windage.apply = oldWindage; _windage.hullCrossFlow = airCross; _windage.windSlowsNearWater = airSlow; }
        if (_hydro != null) _hydro.dayYawMoment = oldYaw;
        _rig.wing.bentRakeDeg = oldRake;
        _sailor.foreAft = oldFore;
        _weather.gustLevel = 0f; _weather.shiftDegrees = oldShift; averageTime = oldAverage;
        if (_sea != null) { _sea.wavelengthScale = oldSeaLength; _sea.heightScale = oldSeaHeight; }
        if (gps)
        {
            if (!runsOnly) CompareGps(legSpeed);
            _foils.rudderAngle = oldRudder; _rig.sheetMaxAngle = oldSheet; _sailor.hike = oldHike; _foils.boardUp = oldBoard; _rig.wing.flat = oldFlat; _rig.wing.twist = oldTwist;
            _weather.SetWind(0f, _weather.windDirection); _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
            Passed = Total = 0; Book.Clear();
            File.WriteAllText(Path.Combine(_dir, runsOnly ? "speed_run_report.txt" : "speed_gps_report.txt"), _rep.ToString()); File.WriteAllText(Path.Combine(_dir, runsOnly ? "speed_run.csv" : "speed_gps.csv"), table.ToString());
            if (runsOnly) File.WriteAllText(Path.Combine(_dir, "speed_run_series.csv"), series.ToString());
            Debug.Log(_rep.ToString()); Stage = "";
            yield break;
        }
        if (!variants) AddRaceChecks(checks, legVmg);
        if (variants)
        {
            _foils.rudderAngle = oldRudder; _rig.sheetMaxAngle = oldSheet; _sailor.hike = oldHike; _foils.boardUp = oldBoard;
            _rig.wing.flat = oldFlat; _rig.wing.twist = oldTwist;
            _weather.SetWind(0f, _weather.windDirection);
            _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
            alt.AppendLine();
            alt.AppendLine("   change: speed against the model as it is, same leg (knots). hull drag: the tank resistance, without foils. wind drag: along the boat, - = holding back.");
            File.WriteAllText(Path.Combine(_dir, "speed_variants.txt"), alt.ToString());
            Passed = Total = 0; Book.Clear(); Summary = "speed variants (ungraded): speed_variants.txt";
            Debug.Log(alt.ToString());
            Stage = "";
            yield break;
        }
        Line("");
        Line("   Day: flat-water prediction, 80 kg sailor plus 5 kg clothing (a calculation). measured: Binns et al. 2002 on the water (waves present, surfing likely downwind).");
        Line("   made good: speed towards the wind (negative downwind). heel + = to leeward.");
        Line("   trim: bow up from the floating pose. plane lift: the hull's planing lift as a share of the boat's weight. Fn: Froude number on the waterline length.");
        Line("");
        foreach (var c in checks) Check(c.name, c.ok, c.detail, c.grade, c.prediction, untouchedChecks.Contains(c.name) ? TestGrade.Untouched : ShownOnly(c.name) ? TestGrade.Shown : null);   // the tuple's last item says derivative
        Line("");
        Line($"RESULT  ASSERTIVE {TestGrade.Percent(Book.assertive.Grade)} ({Book.assertive.within}/{Book.assertive.n} course held and upright)   DERIVATIVE {TestGrade.Percent(Book.derivative.Grade)} ({Book.derivative.within}/{Book.derivative.n} speeds against Day (a calculation), Binns (on the water):{Book.NoteText()})");
        Summary = string.Join("; ", summary);
        _foils.rudderAngle = oldRudder; _rig.sheetMaxAngle = oldSheet; _sailor.hike = oldHike; _foils.boardUp = oldBoard;
        _rig.wing.flat = oldFlat; _rig.wing.twist = oldTwist;
        _weather.SetWind(0f, _weather.windDirection);
        _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
        File.WriteAllText(Path.Combine(_dir, "speed_report.txt"), _rep.ToString());
        File.WriteAllText(Path.Combine(_dir, "speed.csv"), table.ToString());
        File.WriteAllText(Path.Combine(_dir, "speed_series.csv"), series.ToString());
        string hist = Path.Combine(_dir, "speed_history.csv");
        // grade_pct is over all 17 checks as before; from 2026-12-17 the two kinds are also given apart (assertive: course held,
        // derivative: speed against Day's prediction)
        TestGrade.AppendHistory(hist, "time,checks_passed,checks,speeds,grade_pct,assertive_passed,assertive_checks,assertive_grade_pct,derivative_passed,derivative_checks,derivative_grade_pct",
            string.Format(Inv, "{0:yyyy-MM-dd HH:mm},{1},{2},\"{3}\",{4:F1},{5},{6},{7:F1},{8},{9},{10:F1}", System.DateTime.Now, Passed, Total, Summary, Grade * 100f,
                          Book.assertive.within, Book.assertive.n, Book.assertive.Grade * 100f, Book.derivative.within, Book.derivative.n, Book.derivative.Grade * 100f));
        Debug.Log(_rep.ToString());
        Stage = "";
    }
}
