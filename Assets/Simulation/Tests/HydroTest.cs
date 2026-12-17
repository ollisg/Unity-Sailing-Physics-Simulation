using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Hydrodynamics checks, run by BoatTestSuite (Tools > Boat > Tests). The boat is towed with foils and sail force off,
/// like a hull in a towing tank.
///
///   1. Towing, flat water: tow force, dynamic trim and steadiness against the Day &amp; Nixon (2014) tank data. The model's
///      resistance and steady trim are BUILT from that data, so agreement shows the forces are put together correctly and
///      that nothing else (planing terms, added mass) disturbs them. It is a calibration check, not an independent
///      validation. The earlier linear-drag model is towed at three speeds for comparison.
///   2. Free decay: heave, pitch and roll periods and damping against the values the added mass, stiffness and damping
///      should give. This checks the added-mass solver.
///   3. A steady push into a head sea, speed free: how much speed the waves take. There is nothing measured to compare
///      with, so the checks are loose sanity limits: the boat must not nearly stop on a wave, and must keep most of its
///      flat-water speed on average.
///   With Compare Old Model on (off by default): the earlier linear-drag model is towed too, and both models are towed
///   through the same waves (reported, not graded: there are no measurements of an ILCA in waves to grade against).
///
/// Output: TestResults/hydro_report.txt, hydro_tow.csv, hydro_push.csv (and hydro_waves.csv with Compare Old Model).
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Hydrodynamics Test")]
public class HydroTest : MonoBehaviour
{
    public float[] towKnots = { 2f, 4f, 5f, 6f, 7f, 9f };
    [Tooltip("Also run the earlier linear-drag model: three tows, and both models towed through waves. Nothing is graded on " +
             "it, so it is off to keep the run short.")]
    public bool compareOldModel = false;
    public float[] oldModelKnots = { 4f, 6f, 8f };
    [Min(2f)] public float towSettle = 6f;
    [Min(1f)] public float towAverage = 3f;
    public float waveKnots = 8f;
    public float waveWind = 6f;
    [Min(2f)] public float waveSettle = 6f;
    [Min(5f)] public float waveSeconds = 25f;
    [Tooltip("Steady push into a head sea: the push that gives this speed in flat water, in seas built by these winds.")]
    public float pushKnots = 5f;
    public float[] pushWinds = { 8f };
    [Min(10f)] public float pushSeconds = 40f;

    public int Passed { get; private set; }
    public int Total { get; private set; }
    /// <summary>Mean grade of the checks, 0..1.</summary>
    public float Grade => Total > 0 ? _gradeSum / Total : float.NaN;
    float _gradeSum;
    public string Stage { get; private set; } = "";

    const float Knot = Physical.Knot;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    HullBuoyancy _hull; HullHydrodynamics _hydro; Rigidbody _rb; FoilForces _foils; SailCloth _cloth;
    GerstnerWaveController _sea; WeatherController _weather;
    bool _begun, _origHydro, _origFoils, _origCloth;
    Vector3 _pos0, _fwd0; Quaternion _rot0;
    float _pitch0, _y0;
    readonly StringBuilder _rep = new StringBuilder();
    string _dir;

    // ------------------------------------------------------------------ set-up

    public void Begin()
    {
        _hull = GetComponent<HullBuoyancy>(); _hydro = GetComponent<HullHydrodynamics>(); _rb = GetComponent<Rigidbody>();
        _foils = GetComponent<FoilForces>(); _cloth = GetComponentInChildren<SailCloth>(true);
        _sea = _hull.waves; _weather = WeatherController.Instance;
        _dir = ProjectPaths.Results;
        Directory.CreateDirectory(_dir);
        Passed = Total = 0; _gradeSum = 0f; Book.Clear(); _rep.Clear();
        _origHydro = _hull.useHydrodynamics;
        _origFoils = _foils != null && _foils.enabled;
        _origCloth = _cloth != null && _cloth.applyToBoat;
        _begun = true;
        if (_foils != null) { _foils.rudderAngle = 0f; _foils.enabled = false; }
        if (_cloth != null) _cloth.applyToBoat = false;
        _hull.useHydrodynamics = true;
        if (_hydro == null) _hydro = gameObject.AddComponent<HullHydrodynamics>();
        Line("HYDRODYNAMICS  " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
    }

    public void Restore()
    {
        if (!_begun) return;
        _begun = false;
        if (_hull != null) _hull.useHydrodynamics = _origHydro;
        if (_foils != null) _foils.enabled = _origFoils;
        if (_cloth != null) _cloth.applyToBoat = _origCloth;
    }

    public void Finish()
    {
        Line("");
        Line($"RESULT  ASSERTIVE {TestGrade.Percent(Book.assertive.Grade)} ({Book.assertive.within}/{Book.assertive.n}: guards and agreement with the model's own settings)   DERIVATIVE {TestGrade.Percent(Book.derivative.Grade)} ({Book.derivative.within}/{Book.derivative.n}: {Book.NoteText()})");
        File.WriteAllText(Path.Combine(_dir, "hydro_report.txt"), _rep.ToString());
        Debug.Log(_rep.ToString());
        Restore();
    }

    void Line(string s) { _rep.AppendLine(s); }

    // without a grade the check is a requirement (100 % or 0 %); see TestGrade
    // data: null = an assertive check (a guard, or agreement with the model's own settings); a note = derivative, against data (TestGrade.Book)
    public readonly TestGrade.Book Book = new TestGrade.Book();
    void Check(string name, bool ok, string detail, float? grade = null, string data = null)
    {
        float g = data == null ? TestGrade.Met(ok) : grade ?? TestGrade.Met(ok);   // assertive: pass or fail
        Total++; if (ok) Passed++;
        _gradeSum += g;
        if (data == null) Book.Assert(ok); else Book.Derive(g, ok, data);
        Line($"{TestGrade.Tag(g, ok)}  {(data == null ? "assertive  " : "derivative ")}{name}   {detail}{(data != null ? $"   [{data}]" : "")}");
    }

    static string F(float v, string fmt = "F3") => v.ToString(fmt, Inv);

    IEnumerator Level(float seconds)
    {
        Vector3 com = _rb.worldCenterOfMass;
        Quaternion q = Quaternion.FromToRotation(_hull.HullUp, Vector3.up);
        _rb.rotation = q * _rb.rotation;
        _rb.position = com + q * (_rb.position - com);
        transform.SetPositionAndRotation(_rb.position, _rb.rotation);
        _hull.PlaceAtWaterline();
        _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
        yield return new WaitForSeconds(seconds);
    }

    void PutAtStart(float speed)
    {
        _rb.position = _pos0; _rb.rotation = _rot0;
        transform.SetPositionAndRotation(_pos0, _rot0);
        _rb.linearVelocity = _fwd0 * speed; _rb.angularVelocity = Vector3.zero;
    }

    // Holds the speed with a tow force through the point where the resistance acts (so the two make no couple) and holds the
    // course with a side force and a yaw moment. Returns the tow force.
    float Tow(float speed, ref float integral)
    {
        Vector3 f = Vector3.ProjectOnPlane(_hull.HullForward, Vector3.up).normalized, s = Vector3.Cross(Vector3.up, f);
        Vector3 v = _rb.linearVelocity;
        float e = speed - Vector3.Dot(v, f);
        integral = Mathf.Clamp(integral + 250f * e * Time.fixedDeltaTime, -600f, 600f);
        float force = Mathf.Clamp(300f * e + integral, -600f, 600f);
        Vector3 at = _rb.worldCenterOfMass; at.y = _hydro.FlotationWorld.y;
        _rb.AddForceAtPosition(f * force, at);
        _rb.AddForce(s * (-250f * Vector3.Dot(v, s)));
        float off = Vector3.SignedAngle(f, _fwd0, Vector3.up) * Mathf.Deg2Rad;
        _rb.AddTorque(Vector3.up * (500f * off - 400f * _rb.angularVelocity.y));
        return force;
    }

    class Stats
    {
        public int n; double sum, sum2; public float min = float.MaxValue, max = float.MinValue;
        public void Add(float x) { n++; sum += x; sum2 += (double)x * x; min = Mathf.Min(min, x); max = Mathf.Max(max, x); }
        public float Mean => n == 0 ? float.NaN : (float)(sum / n);
        public float Rms => n == 0 ? float.NaN : (float)System.Math.Sqrt(sum2 / n);
        public float Sd => n == 0 ? float.NaN : (float)System.Math.Sqrt(System.Math.Max(0, sum2 / n - (sum / n) * (sum / n)));
    }

    // ------------------------------------------------------------------ calm water

    public IEnumerator RunCalm()
    {
        Stage = "settling";
        yield return Level(4f);
        if (!_hydro.Ready) { Check("hull hydrodynamics measured the hull", false, "HullHydrodynamics did not initialise"); yield break; }
        _pos0 = _rb.position; _rot0 = _rb.rotation;
        _fwd0 = Vector3.ProjectOnPlane(_hull.HullForward, Vector3.up).normalized;
        _pitch0 = _hull.PitchDeg; _y0 = _rb.worldCenterOfMass.y;
        // while tuning: a file TestResults/hydro_waves_only.flag skips straight to the wave runs
        if (File.Exists(Path.Combine(_dir, "hydro_waves_only.flag"))) { Line("   (calm-water checks skipped: hydro_waves_only.flag)"); yield break; }
        yield return Towing();
        yield return Decay();
    }

    IEnumerator Towing()
    {
        float volume = _rb.mass / _hull.WaterDensity;
        Line("");
        Line($"1. TOWING, flat water   displaced {volume:F4} m³, floating trim {_pitch0:F2}° bow up");
        Line("   reference: Day & Nixon (2014) hull-only resistance at this volume (scaled to the sim's water density) and dynamic trim.");
        Line("   The model is built from these data: a calibration check, not an independent validation.");
        Line("   kn    tow N    tank N    diff     trim°   tank°    rise cm   pitch sd°  heave sd mm");
        var csv = new StringBuilder("model,speed_kn,speed_reached_kn,tow_N,tank_N,trim_deg,tank_trim_deg,rise_cm,pitch_sd_deg,heave_sd_mm,model_resistance_N,planing_lift_N\n");
        float worstR = 0f, worstT = 0f, worstP = 0f, worstH = 0f, peakT = 0f;
        float integral = 0f;
        for (int model = 0; model < (compareOldModel ? 2 : 1); model++)
        {
            bool old = model == 1;
            _hull.useHydrodynamics = !old;
            float[] speeds = old ? oldModelKnots : towKnots;
            if (old) Line("   -- earlier model (linear drag), same tow --");
            integral = 0f;
            foreach (float kn in speeds)
            {
                Stage = $"1/3 towing {(old ? "(old model) " : "")}at {kn:F0} kn";
                float U = kn * Knot;
                PutAtStart(U);
                var force = new Stats(); var speed = new Stats(); var trim = new Stats(); var rise = new Stats();
                var resisting = new Stats(); var lift = new Stats();
                float t0 = Time.fixedTime;
                while (Time.fixedTime - t0 < towSettle + towAverage)
                {
                    yield return new WaitForFixedUpdate();
                    float pull = Tow(U, ref integral);
                    if (Time.fixedTime - t0 < towSettle) continue;
                    force.Add(pull); speed.Add(Vector3.Dot(_rb.linearVelocity, _fwd0)); trim.Add(_hull.PitchDeg - _pitch0);
                    rise.Add(_rb.worldCenterOfMass.y - _y0);
                    resisting.Add(old ? 0f : _hydro.ResistanceN); lift.Add(old ? 0f : _hydro.PlaningLiftN);
                }
                float refR = TankResistance(kn, volume), refT = TankTrim(kn);
                float diff = (force.Mean - refR) / refR;
                Line($"   {kn,3:F0}   {force.Mean,6:F1}   {refR,6:F1}   {diff * 100f,5:F1} %   {trim.Mean,5:F2}   {refT,5:F2}   {rise.Mean * 100f,7:F2}   {trim.Sd,8:F3}   {rise.Sd * 1000f,9:F1}");
                csv.AppendLine(string.Join(",", old ? "old" : "new", F(kn, "F1"), F(speed.Mean / Knot, "F2"), F(force.Mean, "F1"), F(refR, "F1"), F(trim.Mean), F(refT),
                                           F(rise.Mean * 100f), F(trim.Sd, "F4"), F(rise.Sd * 1000f, "F2"), F(resisting.Mean, "F1"), F(lift.Mean, "F1")));
                if (old) continue;
                if (kn >= 2.9f) worstR = Mathf.Max(worstR, Mathf.Abs(diff));
                worstT = Mathf.Max(worstT, Mathf.Abs(trim.Mean - refT)); peakT = Mathf.Max(peakT, Mathf.Abs(refT));
                worstP = Mathf.Max(worstP, trim.Sd); worstH = Mathf.Max(worstH, rise.Sd);
            }
        }
        _hull.useHydrodynamics = true;
        File.WriteAllText(Path.Combine(_dir, "hydro_tow.csv"), csv.ToString());
        float lim = TestGrade.DerivativeLimit;
        Check($"tow force within {lim * 100f:F0} % of the tank resistance, 4 to 9 kn", worstR < lim, $"worst {worstR * 100f:F1} %", TestGrade.FromError(worstR, lim), TestGrade.Tuned);   // fitted to the tank; the table replays its upright drag
        // trim passes through zero at low speed, so its 5 % is of the tank's largest trim in the range (3.2° at 9 kn)
        Check($"dynamic trim within {lim * 100f:F0} % of the tank's largest trim ({lim * peakT:F2}°), 2 to 9 kn", worstT < lim * peakT, $"worst {worstT:F2}° ({worstT / Mathf.Max(peakT, 1e-6f) * 100f:F0} % of {peakT:F2}°)", TestGrade.FromError(worstT / Mathf.Max(peakT, 1e-6f), lim), TestGrade.Tuned);
        Check("no porpoising: pitch steady in flat water (sd below 0.15°)", worstP < 0.15f, $"worst sd {worstP:F3}°", TestGrade.FromError(worstP, 0.15f));
        Check("no bouncing: heave steady in flat water (sd below 4 mm)", worstH < 0.004f, $"worst sd {worstH * 1000f:F1} mm", TestGrade.FromError(worstH, 0.004f));
    }

    // Values from the reference file: level trim, interpolated between the 70, 80 and 90 kg series by displaced volume.
    List<(string series, string quantity, float x, float y)> _ref;

    float Reference(string series, string quantity, float x)
    {
        if (_ref == null)
        {
            _ref = new List<(string, string, float, float)>();
            string path = Path.Combine(ProjectPaths.Reference, "day_nixon_2014_reference.csv");
            if (File.Exists(path))
                foreach (var line in File.ReadAllLines(path))
                {
                    var p = line.Split(',');
                    if (p.Length >= 6 && p[2] == "speed_kn" && float.TryParse(p[3], NumberStyles.Float, Inv, out float a)
                        && float.TryParse(p[5], NumberStyles.Float, Inv, out float b)) _ref.Add((p[1], p[4], a, b));
                }
        }
        float x0 = float.NaN, y0 = 0f, x1 = float.NaN, y1 = 0f;
        foreach (var r in _ref)
        {
            if (!r.series.StartsWith(series) || r.quantity != quantity) continue;
            if (r.x <= x + 1e-3f && (float.IsNaN(x0) || r.x > x0)) { x0 = r.x; y0 = r.y; }
            if (r.x >= x - 1e-3f && (float.IsNaN(x1) || r.x < x1)) { x1 = r.x; y1 = r.y; }
        }
        if (float.IsNaN(x0) || float.IsNaN(x1)) return float.NaN;
        return x1 - x0 < 1e-3f ? y0 : Mathf.Lerp(y0, y1, (x - x0) / (x1 - x0));
    }

    float TankResistance(float kn, float volume)
    {
        const string q = "Rt_N_hull_only_fresh15C";
        float r70 = Reference("level_70kg", q, kn), r80 = Reference("level_80kg", q, kn), r90 = Reference("level_90kg", q, kn);
        float r = volume < 0.16f ? Mathf.LerpUnclamped(r70, r80, (volume - 0.15f) / 0.01f) : Mathf.LerpUnclamped(r80, r90, (volume - 0.16f) / 0.01f);
        return r * _hull.WaterDensity / 999.1f;
    }

    float TankTrim(float kn) => Reference("level_80kg", "dynamic_trim_deg_(+bow_up)", kn);

    // ------------------------------------------------------------------ free decay

    IEnumerator Decay()
    {
        float m = _rb.mass;
        Quaternion q = _rot0 * _rb.inertiaTensorRotation;
        Vector3 side = Vector3.Cross(Vector3.up, _fwd0);
        float Ipitch = InertiaAbout(q, side), Iroll = InertiaAbout(q, _fwd0);
        Line("");
        Line("2. FREE DECAY, flat water, at rest   expected from stiffness, mass + added mass and the damping ratio set on Hull Hydrodynamics");
        Line($"   added mass: heave {_hydro.HeaveAddedMass:F0} kg (boat {m:F0} kg), pitch {_hydro.PitchAddedInertia:F0} kg·m² (boat {Ipitch:F0}), " +
             $"roll {_hydro.RollAddedInertia:F0} kg·m² (boat {Iroll:F0})");
        var runs = new[]
        {
            (name: "heave", T: Period(m + _hydro.HeaveAddedMass, _hydro.HeaveStiffness, _hydro.heaveDampingRatio), z: _hydro.heaveDampingRatio, tolT: 0.07f, tolZ: 0.06f),
            (name: "pitch", T: Period(Ipitch + _hydro.PitchAddedInertia, _hydro.PitchStiffness, _hydro.pitchDampingRatio), z: _hydro.pitchDampingRatio, tolT: 0.10f, tolZ: 0.07f),
            (name: "roll", T: Period(Iroll + _hydro.RollAddedInertia, _hydro.RollStiffness, _hydro.rollDampingRatio), z: _hydro.rollDampingRatio, tolT: 0.20f, tolZ: -1f),
        };
        foreach (var run in runs)
        {
            Stage = "2/3 decay: " + run.name;
            PutAtStart(0f);
            yield return Level(3f);
            Vector3 com = _rb.worldCenterOfMass;
            float rest = Value(run.name);
            if (run.name == "heave") _rb.position += Vector3.up * 0.02f;
            else
            {
                Vector3 pivot = run.name == "pitch" ? _hydro.FlotationWorld : com;
                Quaternion turn = run.name == "pitch" ? Quaternion.AngleAxis(2f, Vector3.Cross(_fwd0, Vector3.up)) : Quaternion.AngleAxis(4f, _fwd0);
                _rb.position = pivot + turn * (_rb.position - pivot);
                _rb.rotation = turn * _rb.rotation;
            }
            transform.SetPositionAndRotation(_rb.position, _rb.rotation);
            var t = new List<float>(); var x = new List<float>();
            float t0 = Time.fixedTime;
            t.Add(0f); x.Add(Value(run.name) - rest);
            while (Time.fixedTime - t0 < 4f)
            {
                yield return new WaitForFixedUpdate();
                t.Add(Time.fixedTime - t0); x.Add(Value(run.name) - rest);
            }
            Analyse(t, x, out float period, out float zeta);
            string detail = $"period {period:F2} s (expected {run.T:F2}), damping ratio {zeta:F2} (set {run.z:F2})";
            Check($"{run.name}: period within {run.tolT * 100f:F0} % of expected", Mathf.Abs(period - run.T) < run.tolT * run.T, detail,
                  TestGrade.FromError(period - run.T, run.tolT * run.T));
            if (run.tolZ > 0f) Check($"{run.name}: damping ratio within {run.tolZ:F2} of the set value", Mathf.Abs(zeta - run.z) < run.tolZ, detail,
                                    TestGrade.FromError(zeta - run.z, run.tolZ));
        }
    }

    float Value(string what) => what == "heave" ? _hydro.FlotationWorld.y : what == "pitch" ? _hull.PitchDeg : _hull.HeelDeg;

    static float Period(float inertia, float stiffness, float zeta) => 2f * Mathf.PI * Mathf.Sqrt(inertia / stiffness) / Mathf.Sqrt(1f - zeta * zeta);

    float InertiaAbout(Quaternion principal, Vector3 axis)
    {
        Vector3 a = Quaternion.Inverse(principal) * axis.normalized, I = _rb.inertiaTensor;
        return I.x * a.x * a.x + I.y * a.y * a.y + I.z * a.z * a.z;
    }

    // Damped period from the first two zero crossings (half a period apart) and the damping ratio from how much smaller the
    // first swing to the other side is than the release.
    static void Analyse(List<float> t, List<float> x, out float period, out float zeta)
    {
        period = zeta = float.NaN;
        var crossings = new List<float>();
        float trough = 0f;
        for (int i = 1; i < x.Count && crossings.Count < 2; i++)
        {
            if ((x[i - 1] > 0f) != (x[i] > 0f)) crossings.Add(Mathf.Lerp(t[i - 1], t[i], x[i - 1] / (x[i - 1] - x[i])));
            if (crossings.Count == 1 && Mathf.Abs(x[i]) > Mathf.Abs(trough)) trough = x[i];
        }
        if (crossings.Count < 2) return;
        period = 2f * (crossings[1] - crossings[0]);
        float d = Mathf.Log(Mathf.Abs(x[0]) / Mathf.Max(Mathf.Abs(trough), 1e-9f));
        zeta = d / Mathf.Sqrt(Mathf.PI * Mathf.PI + d * d);
    }

    // ------------------------------------------------------------------ waves

    public IEnumerator RunWaves()
    {
        if (!_hydro.Ready) yield break;
        float origSpeed = _weather.windSpeed, origDir = _weather.windDirection;
        yield return SteadyPush();
        if (compareOldModel) yield return TowedWaves();
        _weather.SetWind(origSpeed, origDir);
        _sea.forceFlatSea = true; _sea.SnapToWeather(); _hull.flatWater = true;
        _hull.useHydrodynamics = true;
        PutAtStart(0f);
    }

    // both models towed at the same speed through the same waves
    IEnumerator TowedWaves()
    {
        float U = waveKnots * Knot;
        Line("");
        Line($"4. WAVES, towed at {waveKnots:F0} kn, sea built by {waveWind:F0} m/s wind, same waves for both models ({waveSeconds:F0} s each). Reported, not graded.");
        Line("   heading     model   Hs cm   pitch sd°   pitch range°      vert. accel rms m/s²   height over water sd cm   tow N   speed sd kn");
        var csv = new StringBuilder("heading,model,t,pitch_deg,height_over_water_m,vert_accel_ms2,speed_kn,tow_N,heading_err_deg,heel_deg,submerged_L,water_slope_deg\n");
        _sea.forceFlatSea = false; _hull.flatWater = false;
        for (int h = 0; h < 2; h++)
        {
            string heading = h == 0 ? "head sea" : "following";
            Vector3 blowsTo = h == 0 ? -_fwd0 : _fwd0;
            for (int model = 0; model < 2; model++)
            {
                bool old = model == 0;
                Stage = $"waves comparison: {heading}, {(old ? "old" : "new")} model";
                _hull.useHydrodynamics = !old;
                _weather.SetWind(waveWind, Mathf.Atan2(blowsTo.z, blowsTo.x) * Mathf.Rad2Deg);
                _sea.ResetPhases();
                PutAtStart(U);
                _hull.PlaceAtWaterline();
                var pitch = new Stats(); var over = new Stats(); var acc = new Stats(); var force = new Stats(); var speed = new Stats(); var hs = new Stats();
                float integral = 0f, t0 = Time.fixedTime, vy = _rb.linearVelocity.y;
                int step = 0;
                while (Time.fixedTime - t0 < waveSettle + waveSeconds)
                {
                    yield return new WaitForFixedUpdate();
                    float pull = Tow(U, ref integral);
                    float a = (_rb.linearVelocity.y - vy) / Time.fixedDeltaTime; vy = _rb.linearVelocity.y;
                    if (Time.fixedTime - t0 < waveSettle) continue;
                    Vector3 p = _hydro.FlotationWorld;
                    float height = p.y - _sea.SampleFootprint(p, _hull.HullForward, 1.8f, 0.55f, Vector3.zero).height;
                    float kn = Vector3.Dot(_rb.linearVelocity, _fwd0) / Knot;
                    pitch.Add(_hull.PitchDeg); over.Add(height); acc.Add(a); force.Add(pull); speed.Add(kn); hs.Add(_sea.LiveWaveHeight);
                    if (step++ % 5 == 0)
                        csv.AppendLine(string.Join(",", heading, old ? "old" : "new", F(Time.fixedTime - t0, "F2"), F(_hull.PitchDeg), F(height, "F4"), F(a), F(kn, "F2"), F(pull, "F1"),
                                                   F(Vector3.SignedAngle(Vector3.ProjectOnPlane(_hull.HullForward, Vector3.up), _fwd0, Vector3.up), "F1"), F(_hull.HeelDeg, "F1"),
                                                   F(_hull.SubmergedVolume * 1000f, "F1"),
                                                   F(Mathf.Atan(_hull.Water.slopeX * _fwd0.x + _hull.Water.slopeZ * _fwd0.z) * Mathf.Rad2Deg, "F2")));
                    if (float.IsNaN(_rb.position.y)) { Check($"waves {heading}: boat stays finite", false, "position became NaN"); break; }
                }
                Line($"   {heading,-10}  {(old ? "old" : "new"),-5}  {hs.Mean * 100f,6:F0}   {pitch.Sd,8:F2}   {pitch.min,6:F2} .. {pitch.max,5:F2}   {acc.Rms,12:F2}   {over.Sd * 100f,18:F1}   {force.Mean,10:F0}   {speed.Sd,8:F2}");
            }
        }
        File.WriteAllText(Path.Combine(_dir, "hydro_waves.csv"), csv.ToString());
    }

    // The boat is pushed along its course with a constant force and free to speed up and slow down: what the waves do to
    // the speed. Course held as in towing. "wave slope" is the push of the sloping surface (as gravity on a hill);
    // "other" is whatever else acts along the course: mass x acceleration minus push, resistance and wave slope.
    IEnumerator SteadyPush()
    {
        float flat = pushKnots * Knot, push = TankResistance(pushKnots, _rb.mass / _hull.WaterDensity);
        Line("");
        Line($"3. STEADY PUSH into a head sea   {push:F0} N, which gives {pushKnots:F0} kn in flat water; {pushSeconds:F0} s each, speed over the ground");
        Line("   wind m/s   Hs cm   mean kn   lowest kn   5 % below   highest kn   along the course, rms N: wave slope   other   pitch sd°   vert. accel rms m/s²");
        var csv = new StringBuilder("wind_ms,t,speed_kn,pitch_deg,water_slope_deg,wave_slope_N,resistance_N,other_N,water_rise_ms\n");
        _sea.forceFlatSea = false; _hull.flatWater = false;
        _hull.useHydrodynamics = true;
        foreach (float wind in pushWinds)
        {
            Stage = $"3/3 steady push into a head sea, wind {wind:F0} m/s";
            _weather.SetWind(wind, Mathf.Atan2(-_fwd0.z, -_fwd0.x) * Mathf.Rad2Deg);
            _sea.ResetPhases();
            PutAtStart(flat);
            _hull.PlaceAtWaterline();
            var speed = new Stats(); var slope = new Stats(); var other = new Stats(); var hs = new Stats();
            var pitch = new Stats(); var acc = new Stats();
            float vy = _rb.linearVelocity.y;
            var all = new List<float>();
            float t0 = Time.fixedTime, last = Vector3.Dot(_rb.linearVelocity, _fwd0);
            int step = 0;
            while (Time.fixedTime - t0 < waveSettle + pushSeconds)
            {
                yield return new WaitForFixedUpdate();
                Vector3 f = Vector3.ProjectOnPlane(_hull.HullForward, Vector3.up).normalized, s = Vector3.Cross(Vector3.up, f);
                float u = Vector3.Dot(_rb.linearVelocity, _fwd0);
                float acceleration = (u - last) / Time.fixedDeltaTime; last = u;
                float heave = (_rb.linearVelocity.y - vy) / Time.fixedDeltaTime; vy = _rb.linearVelocity.y;
                float lean = Vector3.Dot(_hull.LeanForce, _fwd0), resisting = _hydro.ResistanceN * Mathf.Sign(u);
                float rest = _rb.mass * acceleration - push + resisting - lean;     // of the step just taken (push applied below)
                Vector3 at = _rb.worldCenterOfMass; at.y = _hydro.FlotationWorld.y;
                _rb.AddForceAtPosition(f * push, at);
                _rb.AddForce(s * (-250f * Vector3.Dot(_rb.linearVelocity, s)));
                float off = Vector3.SignedAngle(f, _fwd0, Vector3.up) * Mathf.Deg2Rad;
                _rb.AddTorque(Vector3.up * (500f * off - 400f * _rb.angularVelocity.y));
                if (float.IsNaN(_rb.position.y)) { Check($"push, {wind:F0} m/s sea: boat stays finite", false, "position became NaN"); break; }
                if (Time.fixedTime - t0 < waveSettle) continue;
                float kn = u / Knot;
                speed.Add(kn); slope.Add(lean); other.Add(rest); hs.Add(_sea.LiveWaveHeight); all.Add(kn);
                pitch.Add(_hull.PitchDeg); acc.Add(heave);
                if (step++ % 5 == 0)
                    csv.AppendLine(string.Join(",", F(wind, "F0"), F(Time.fixedTime - t0, "F2"), F(kn, "F2"), F(_hull.PitchDeg, "F2"),
                                               F(Mathf.Atan(_hull.Water.slopeX * _fwd0.x + _hull.Water.slopeZ * _fwd0.z) * Mathf.Rad2Deg, "F2"),
                                               F(lean, "F1"), F(resisting, "F1"), F(rest, "F1"), F(_hull.Water.rise)));
            }
            if (all.Count == 0) continue;
            all.Sort();
            Line($"   {wind,8:F0}   {hs.Mean * 100f,5:F0}   {speed.Mean,7:F2}   {speed.min,9:F2}   {all[all.Count / 20],9:F2}   {speed.max,10:F2}   {slope.Rms,36:F0}   {other.Rms,5:F0}   {pitch.Sd,9:F2}   {acc.Rms,20:F2}");
            Check($"push, {wind:F0} m/s sea: the boat never nearly stops (lowest speed above 35 % of the flat-water speed)", speed.min > 0.35f * pushKnots,
                  $"lowest {speed.min:F2} kn of {pushKnots:F0} kn");
            Check($"push, {wind:F0} m/s sea: mean speed at least 70 % of the flat-water speed", speed.Mean > 0.7f * pushKnots, $"mean {speed.Mean:F2} kn");
        }
        File.WriteAllText(Path.Combine(_dir, "hydro_push.csv"), csv.ToString());
        _weather.SetWind(0f, _weather.windDirection);
        _sea.forceFlatSea = true; _sea.SnapToWeather(); _hull.flatWater = true;
        PutAtStart(0f);
    }
}
