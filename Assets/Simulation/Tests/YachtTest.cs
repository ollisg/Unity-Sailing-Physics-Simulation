using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Ungraded speed and turning runs for a keel yacht (the sailing Delft Sysser 1; no reference data for its speed or its turning).
/// Started from the start menu (Tests) with the chosen boat. Flat water, a steady wind, no hiking: an automatic helm holds the course over
/// the ground (AutoSailor.Steer, as the speed test's sailor does), the sheet is set for the most drive at the apparent wind and the
/// sail is flattened and twisted (AutoSailor.Depower) then the sheet eased while the boat heels past Heel Limit.
///
/// Speed (YachtSpeed): legs of Settle seconds then Average seconds at several wind speeds and angles; mean speed, heel, leeway,
/// sheet, rudder, sail drive, hull resistance and speed made good to the wind. TestResults/yacht_speed_report.txt, yacht_speed.csv.
///
/// Turning (YachtTurning): the boat is brought to a steady beam reach, then the rudder is put over, to leeward, to each angle in
/// Rudder Angles at the tiller rate and held for Turn Time. Time to turn 90 and 180 degrees, the speed then and the lowest, heel, and the mean yaw rate to 90 degrees. TestResults/yacht_turning_report.txt, yacht_turning.csv and _series.csv.
/// Stability (YachtStability): no sailing. The boat is put at heel angles from 0 to 180 degrees in flat water, the water level and the trim set
/// so it displaces its weight with the centre of buoyancy under the centre of mass fore and aft (the sim's own HullBuoyancy.MeasureFlat), and the
/// righting arm read off. TestResults/yacht_stability_report.txt, yacht_stability.csv. A static reading: nothing moves.
/// Quasi-steady, assumed: nothing here is measured on a real boat; the hull's turning forces are the CFD drift-run ones (docs/openfoam-method.md).
/// </summary>
[DisallowMultipleComponent]
public class YachtTest : MonoBehaviour
{
    class Leg { public float wind, twa; }

    static readonly Leg[] SpeedLegs =
    {
        new Leg { wind = 10f, twa = 45f }, new Leg { wind = 10f, twa = 60f }, new Leg { wind = 10f, twa = 90f },
        new Leg { wind = 10f, twa = 120f }, new Leg { wind = 10f, twa = 150f },
        new Leg { wind = 15f, twa = 45f }, new Leg { wind = 15f, twa = 90f }, new Leg { wind = 15f, twa = 135f },
    };

    [Tooltip("Time to settle on a new leg (s). A 9.4 t yacht gets up to speed slowly.")] [Min(10f)] public float settle = 75f;
    [Min(5f)] public float average = 30f;
    [Tooltip("Speed legs: the helm's rudder (degrees) per degree a second of yaw rate. 0.5 (a dinghy's, the AutoSailor's) let the 9.4 t " +
             "yacht weave 40 to 115 degrees on a leg; 3 holds it within a few degrees (chosen 2026-12-16 after seeing that, docs/results-log.md).")]
    [Min(0f)] public float yawDamping = 3f;
    [Tooltip("Speed legs: hold the heading (off: the course over the ground, as before 2026-12-16; with the leeway it kept pointing up into a stall).")]
    public bool steerByHeading = true;
    [Tooltip("Leeward heel (degrees) above which the helm flattens the sail, twists it, then eases the sheet.")] [Range(0f, 30f)] public float heelLimit = 15f;
    [Tooltip("Turning test: wind (knots) and true wind angle of the steady reach it starts from.")] public Vector2 turnLeg = new Vector2(12f, 90f);
    [Tooltip("Turning test: rudder angles (degrees to leeward).")] public float[] rudderAngles = { 8f, 16f, 24f };
    [Min(10f)] public float turnTime = 45f;
    [Tooltip("Tiller rate (degrees per second).")] [Min(5f)] public float rudderRate = 40f;

    public string Stage { get; private set; } = "";
    public bool Done { get; private set; }

    HullBuoyancy _hull; Rigidbody _rb; BoomRig _rig; SailCloth _cloth; FoilForces _foils; WeatherController _weather; HullHydrodynamics _hydro;
    BoatControls _controls; Seabed _seabed;
    bool _turning, _origControls, _origRunInBackground, _runningInBackground;

    // A run takes many minutes and the project's Run In Background is off, so Play would pause whenever Unity is not the
    // front app (2026-12-14: 3 minutes of sailing in 23). On for the run, put back after it (or when Play is stopped).
    void KeepRunning() { _origRunInBackground = Application.runInBackground; Application.runInBackground = true; _runningInBackground = true; }
    void LetPause() { if (_runningInBackground) Application.runInBackground = _origRunInBackground; _runningInBackground = false; }
    void OnDestroy() => LetPause();
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    const float Knot = Physical.Knot;

    /// <summary>Starts the run on this boat now (the start menu calls it): the speed legs, or the turning runs.</summary>
    public static YachtTest Launch(HullBuoyancy hull, bool turning)
    {
        if (hull == null) { Debug.LogError("YachtTest: no boat that sails in the scene."); return null; }
        var t = hull.gameObject.GetComponent<YachtTest>();
        if (t == null) t = hull.gameObject.AddComponent<YachtTest>();
        t._turning = turning;
        t.StartCoroutine(t.Run());
        return t;
    }

    /// <summary>Starts the static stability reading on this boat (the start menu calls it).</summary>
    public static YachtTest LaunchStability(HullBuoyancy hull)
    {
        if (hull == null) { Debug.LogError("YachtTest: no boat that sails in the scene."); return null; }
        var t = hull.gameObject.GetComponent<YachtTest>();
        if (t == null) t = hull.gameObject.AddComponent<YachtTest>();
        t.StartCoroutine(t.RunStability());
        return t;
    }

    // DSYHS Sysser 1 waterplane area at 0, 10, 20 and 30 degrees of heel (model scale, m²; TU Delft hydrostatics, CC0), same displaced volume
    static readonly float[] DsyhsAw = { 0.558566f, 0.554317f, 0.547226f, 0.541875f };
    const float DsyhsScale = 6.25f;

    IEnumerator RunStability()
    {
        Done = false;
        _hull = GetComponent<HullBuoyancy>(); _rb = GetComponent<Rigidbody>(); _weather = WeatherController.Instance;
        Stage = "stability";
        float oldWind = _weather != null ? _weather.windSpeed : 0f, oldDir = _weather != null ? _weather.windDirection : 0f;
        if (_weather != null) _weather.SetWind(0f, oldDir);
        yield return new WaitForSeconds(4f);                                   // the rig built, the boom quiet, the masses set
        var mass = GetComponent<BoatMassModel>();
        bool wasKinematic = _rb.isKinematic; var interpolation = _rb.interpolation;
        _rb.isKinematic = true; _rb.interpolation = RigidbodyInterpolation.None;
        Vector3 position = transform.position; Quaternion rotation = transform.rotation;
        Quaternion fixUp = Quaternion.FromToRotation(_hull.HullUp, Vector3.up);
        Quaternion q0 = fixUp * rotation;
        Vector3 axis = Flat(fixUp * _hull.HullForward).normalized, side = Vector3.Cross(Vector3.up, axis).normalized;
        Vector3 g = _rb.centerOfMass;                                          // boat-local
        float volume = _rb.mass / _hull.WaterDensity, weight = _rb.mass * Physics.gravity.magnitude;

        // one pose: heel about the length axis, then trim (bow up +) about the side axis; the water level that floats the weight
        HullBuoyancy.Hydro Float(float heel, float trim, out float level)
        {
            transform.rotation = Quaternion.AngleAxis(-trim, side) * Quaternion.AngleAxis(heel, axis) * q0;
            float lo = _hull.MeasureFlat(0f, false).lowestBottom, hi = lo + 6f;
            for (int i = 0; i < 26; i++)
            {
                float mid = 0.5f * (lo + hi);
                if (_hull.MeasureFlat(mid, false).volume < volume) lo = mid; else hi = mid;
            }
            level = 0.5f * (lo + hi);
            return _hull.MeasureFlat(level, false);
        }
        // the trim that puts the centre of buoyancy under the centre of mass (secant steps), and the righting arm there
        float Arm(float heel, out float trim, out HullBuoyancy.Hydro hy, out float level)
        {
            float a = 0f, b = 1f;
            hy = Float(heel, a, out level);
            float fa = Vector3.Dot(hy.centreOfBuoyancy - transform.TransformPoint(g), axis);
            for (int i = 0; i < 8; i++)
            {
                hy = Float(heel, b, out level);
                float fb = Vector3.Dot(hy.centreOfBuoyancy - transform.TransformPoint(g), axis);
                if (Mathf.Abs(fb) < 1e-4f || Mathf.Abs(fb - fa) < 1e-6f) break;
                float next = Mathf.Clamp(b - fb * (b - a) / (fb - fa), -30f, 30f);
                a = b; fa = fb; b = next;
            }
            trim = b; hy = Float(heel, b, out level);
            return Vector3.Dot(hy.centreOfBuoyancy - transform.TransformPoint(g), side);
        }

        var up0 = Float(0f, 0f, out float level0);
        float sign = Mathf.Sign(Arm(5f, out _, out _, out _));                  // righting = + at +5°
        var rep = new StringBuilder("YACHT STABILITY  " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "   (static, flat water; nothing moves)\n");
        float armUp = sign * Arm(0f, out float trim0, out up0, out level0);
        float yG = transform.TransformPoint(g).y - level0, yB = up0.centreOfBuoyancy.y - level0;
        float bm = up0.rollInertia / up0.volume;
        rep.AppendLine($"   mass {_rb.mass:F0} kg, displaced volume {up0.volume:F3} m³, trim at rest {trim0:F2}° (bow up +)");
        rep.AppendLine($"   heights above the water: centre of mass {yG:F2} m, centre of buoyancy {yB:F2} m, metacentre {yB + bm:F2} m (BM {bm:F2} m); GM from these {yB + bm - yG:F2} m");
        if (mass != null)
        {
            transform.rotation = q0; Float(0f, trim0, out level0);
            rep.AppendLine("   mass parts (kg, height of the centre above the water, m):");
            foreach (var p in mass.fixedParts)
            {
                if (p.part == null) continue;
                var mf = p.part.GetComponent<MeshFilter>();
                float y = (mf != null && mf.sharedMesh != null ? p.part.TransformPoint(mf.sharedMesh.bounds.center) : p.part.position).y - level0;
                rep.AppendLine($"      {p.part.name,-12} {p.mass,7:F0}   {y,6:F2}");
            }
            rep.AppendLine($"      {"fittings",-12} {mass.fittingsMass,7:F0}   {transform.TransformPoint(mass.FittingsPositionLocal).y - level0,6:F2}");
        }

        var level = Float(0f, 0f, out _);
        float ahead = -Vector3.Dot(level.centreOfBuoyancy - transform.TransformPoint(g), axis);    // centre of mass ahead of centre of buoyancy, hull level
        rep.AppendLine($"   hull level: the centre of mass is {ahead:F3} m ahead of the centre of buoyancy" +
                       (mass != null && mass.fittingsMass > 0f ? $" (the fittings {ahead * _rb.mass / mass.fittingsMass:F2} m further aft would take that out)" : ""));
        var csv = new StringBuilder("heel_deg,righting_arm_m,righting_moment_kNm,trim_deg\n");
        var table = new StringBuilder("   heel°   righting arm m   righting moment kN·m   trim°\n");
        float best = 0f, bestAt = 0f, vanishing = float.NaN, previous = 0f, gm5 = float.NaN;
        var aw = new float[4];
        for (int heel = 0; heel <= 180; heel += 5)
        {
            float arm = sign * Arm(heel, out float trim, out var hy, out _);
            float rm = weight * arm / 1000f;
            if (heel == 5) gm5 = (arm - armUp) / Mathf.Sin(5f * Mathf.Deg2Rad);
            if (arm > best) { best = arm; bestAt = heel; }
            if (float.IsNaN(vanishing) && heel > 10 && arm < 0f) vanishing = heel - 5f * arm / (arm - previous);
            previous = arm;
            // the sim measures the cut face projected onto the hull's deck plane: back to the area on the water (the hull is still at the pose)
            if (heel <= 30 && heel % 10 == 0) aw[heel / 10] = hy.waterplaneArea / Mathf.Abs(Vector3.Dot(_hull.HullUp, Vector3.up));
            csv.AppendLine(string.Join(",", F(heel, "F0"), F(arm, "F3"), F(rm, "F1"), F(trim)));
            if (heel <= 30 ? heel % 5 == 0 : heel % 15 == 0) table.AppendLine($"   {heel,5}   {arm,14:F2}   {rm,20:F1}   {trim,5:F1}");
        }
        rep.AppendLine($"   GM from the righting arm at 5°: {gm5:F2} m. Largest righting arm {best:F2} m at {bestAt:F0}°. Stability vanishes at {(float.IsNaN(vanishing) ? "no angle up to 180" : vanishing.ToString("F0", Inv))}°.");
        rep.AppendLine();
        rep.Append(table);
        rep.AppendLine();
        rep.AppendLine("   hull check, waterplane area against the DSYHS hydrostatics at the same displaced volume (independent of the sim's masses):");
        rep.AppendLine("   heel°   sim m²   DSYHS m²   difference");
        for (int i = 0; i < 4; i++)
        {
            float tank = DsyhsAw[i] * DsyhsScale * DsyhsScale;
            rep.AppendLine($"   {i * 10,5}   {aw[i],6:F2}   {tank,8:F2}   {(aw[i] / tank - 1f) * 100f,6:F1} %");
        }
        rep.AppendLine();
        rep.AppendLine("   The flat deck closes the hull (no coachroof or cockpit), the sails and boom are centred, the keel's own buoyancy is not counted (HullBuoyancy is the hull only).");

        transform.SetPositionAndRotation(position, rotation);
        _rb.interpolation = interpolation; _rb.isKinematic = wasKinematic;
        Physics.SyncTransforms();
        if (_weather != null) _weather.SetWind(oldWind, oldDir);
        var dir = ProjectPaths.Results; Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "yacht_stability_report.txt"), rep.ToString());
        File.WriteAllText(Path.Combine(dir, "yacht_stability.csv"), csv.ToString());
        Debug.Log(rep.ToString());
        Stage = ""; Done = true;
    }

    static string F(float v, string fmt = "F2") => float.IsNaN(v) ? "" : v.ToString(fmt, Inv);
    static Vector3 Flat(Vector3 v) => Vector3.ProjectOnPlane(v, Vector3.up);

    class Sum
    {
        int _n; double _s;
        public void Add(float x) { _n++; _s += x; }
        public float Mean => _n == 0 ? float.NaN : (float)(_s / _n);
    }

    IEnumerator Run()
    {
        Done = false;
        _hull = GetComponent<HullBuoyancy>(); _rb = GetComponent<Rigidbody>(); _rig = GetComponentInChildren<BoomRig>(true);
        _cloth = GetComponentInChildren<SailCloth>(true); _foils = GetComponent<FoilForces>(); _weather = WeatherController.Instance;
        _hydro = GetComponent<HullHydrodynamics>(); _controls = GetComponent<BoatControls>();
        var dir = ProjectPaths.Results; Directory.CreateDirectory(dir);
        string stem = _turning ? "yacht_turning" : ProjectPaths.Argument("-hand") != null ? "yacht_hand" : "yacht_speed";
        var rep = new StringBuilder((_turning ? "YACHT TURNING  " : "YACHT SPEED  ") + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "   (ungraded, nothing here is a reference)\n");
        if (_rig == null || _cloth == null || _foils == null || _weather == null || _hull == null)
        {
            rep.AppendLine("   cannot run: the boat lacks a rig, sail, foils, hull or the weather controller");
            File.WriteAllText(Path.Combine(dir, stem + "_report.txt"), rep.ToString());
            Done = true; yield break;
        }
        _seabed = Seabed.Active; if (_seabed != null) _seabed.enabled = false;     // far from the island, whatever the course
        _origControls = _controls != null && _controls.enabled;
        if (_controls != null) _controls.enabled = false;
        // flat water, as the report says (until 2026-12-14 these runs sailed in the wind's sea, different at every Play)
        var sea = _hull.waves != null ? _hull.waves : FindAnyObjectByType<GerstnerWaveController>();
        bool oldFlatHull = _hull.flatWater, oldFlatSea = sea != null && sea.forceFlatSea;
        _hull.flatWater = true;
        if (sea != null) sea.forceFlatSea = true;
        KeepRunning();
        float oldRudder = _foils.rudderAngle, oldSheet = _rig.sheetMaxAngle, oldFlat = _rig.wing.flat, oldTwist = _rig.wing.twist, oldBoard = _foils.boardUp;
        rep.AppendLine($"   flat water, all-up mass {_rb.mass:F0} kg, sail {_rig.sailArea:F1} m², no hiking; sheets for most drive, flattens and eases past {heelLimit:F0}° of heel");
        rep.AppendLine($"   hull forces: {(_hull.GeneralHull ? "General" : "Tank")} model, force table {(GetComponent<HullFaceForces>() != null && GetComponent<HullFaceForces>().forceTable != null ? GetComponent<HullFaceForces>().forceTable.name : "none (Michell)")}");
        rep.AppendLine("");
        var csv = new StringBuilder();
        var series = new StringBuilder();
        var sailor = new AutoSailor();
        Vector3 from = Vector3.forward;

        if (!_turning && ProjectPaths.Argument("-hand") == null)
        {
            csv.AppendLine("wind_kn,twa_deg,speed_kn,vmg_kn,heel_lee_deg,leeway_deg,sheet_deg,rudder_deg,drive_N,resistance_N,awa_deg");
            series.AppendLine("wind_kn,twa_deg,t,speed_kn,heading_to_wind_deg,track_to_wind_deg,leeway_deg,awa_deg,heel_lee_deg,rudder_deg,sheet_deg,drive_N,resistance_N");
            // diagnostics (headless arguments, 2026-12-16): "-startspeed 0.6" starts every leg at that share of the wind speed;
            // "-steer ground" holds the course over the ground, "-steer water" the heading (Steer By Heading otherwise)
            float startShare = float.TryParse(ProjectPaths.Argument("-startspeed"), NumberStyles.Float, Inv, out float ss) ? ss : float.NaN;
            string steerArg = ProjectPaths.Argument("-steer");
            bool overGround = steerArg == "ground" || (steerArg != "water" && !steerByHeading);
            // "-yawdamping 0.5" sets the helm's rudder per degree a second of yaw rate (Yaw Damping otherwise)
            float yawDamp = float.TryParse(ProjectPaths.Argument("-yawdamping"), NumberStyles.Float, Inv, out float yd) ? yd : yawDamping;
            if (!float.IsNaN(startShare))
                rep.AppendLine($"   diagnostic run: every leg started at {startShare:F2} of the wind speed");
            // "-heellimit 25" sets the heel past which the helm depowers (Heel Limit otherwise)
            if (float.TryParse(ProjectPaths.Argument("-heellimit"), NumberStyles.Float, Inv, out float hlim))
            { heelLimit = hlim; rep.AppendLine($"   diagnostic run: depowering from {hlim:F0}° of heel"); }
            rep.AppendLine($"   helm: holds the {(overGround ? "course over the ground" : "heading")}, yaw damping {yawDamp:F1}° of rudder per °/s");
            rep.AppendLine("");
            rep.AppendLine("   wind kn  twa°   speed kn   vmg kn   heel°   leeway°   sheet°   rudder°   drive N   resistance N   awa°");
            float windNow = float.NaN;
            foreach (var leg in SpeedLegs)
            {
                float tws = leg.wind * Knot;
                bool newWind = leg.wind != windNow; windNow = leg.wind;
                if (newWind)
                {
                    Vector3 now = Flat(_hull.HullForward).normalized;
                    from = Quaternion.AngleAxis(leg.twa, Vector3.up) * now;
                    _weather.SetWind(tws, Mathf.Atan2(-from.z, -from.x) * Mathf.Rad2Deg);
                }
                Vector3 course = Quaternion.AngleAxis(-leg.twa, Vector3.up) * from;
                _foils.rudderAngle = 0f; _rig.wing.flat = 1f; _rig.wing.twist = 0f; _foils.boardUp = 0f;
                _rig.sheetMaxAngle = BestSheet(leg.twa * 0.7f, tws) + 5f;
                PutOnCourse(course, (float.IsNaN(startShare) ? StartSpeed(leg) : startShare * leg.wind) * Knot);
                sailor.Reset(_hull.HeelDeg);
                Stage = $"{leg.wind:F0} kn, {leg.twa:F0}° to the wind";
                var speed = new Sum(); var vmg = new Sum(); var heelS = new Sum(); var leeS = new Sum(); var sheetS = new Sum(); var rudS = new Sum();
                var driveS = new Sum(); var resS = new Sum(); var awaS = new Sum();
                float t0 = Time.fixedTime, best = _rig.sheetMaxAngle; int step = 0;
                while (Time.fixedTime - t0 < settle + average)
                {
                    yield return new WaitForFixedUpdate();
                    float dt = Time.fixedDeltaTime, t = Time.fixedTime - t0;
                    Vector3 f = Flat(_hull.HullForward).normalized, v = Flat(_rb.linearVelocity);
                    _foils.rudderAngle = sailor.Steer(f, v, course, _rb.angularVelocity.y, dt, overGround: overGround, limit: 30f, damping: yawDamp);
                    float heel = AutoSailor.LeewardHeel(_hull.HullUp, f, from);
                    Vector3 apparent = Flat(_weather.WindVector - v);
                    float awa = Mathf.Abs(Vector3.SignedAngle(f, -apparent, Vector3.up));
                    if (step % 50 == 0)   // once a second
                        series.AppendLine(string.Join(",", F(leg.wind, "F0"), F(leg.twa, "F0"), F(t, "F1"), F(v.magnitude / Knot), F(Vector3.Angle(f, from), "F1"),
                                                      F(Vector3.Angle(v, from), "F1"), F(_foils.LeewayDeg, "F1"), F(awa, "F1"), F(heel, "F1"), F(_foils.rudderAngle, "F1"),
                                                      F(_rig.sheetMaxAngle, "F1"), F(Vector3.Dot(_cloth.SailForce, f), "F0"), F(_hydro != null ? _hydro.ResistanceN : 0f, "F0")));
                    if (step++ % 5 == 0) best = BestSheet(awa, apparent.magnitude);
                    float ease = sailor.EaseFor(heel, heelLimit, dt, 70f + AutoSailor.FlattenEffort + AutoSailor.TwistEffort);
                    float extra = AutoSailor.Depower(_rig.wing, ease);
                    float want = Mathf.Min(best + extra + AutoSailor.Overshoot(heel, heelLimit), 90f);
                    _rig.sheetMaxAngle = Mathf.MoveTowards(_rig.sheetMaxAngle, want, 30f * dt);
                    if (float.IsNaN(_rb.position.y)) break;
                    if (t < settle) continue;
                    float kn = v.magnitude / Knot;
                    speed.Add(kn); vmg.Add(Vector3.Dot(v, from) / Knot);
                    heelS.Add(heel); leeS.Add(Mathf.Abs(_foils.LeewayDeg)); sheetS.Add(_rig.sheetMaxAngle); rudS.Add(_foils.rudderAngle);
                    driveS.Add(Vector3.Dot(_cloth.SailForce, f)); resS.Add(_hydro != null ? _hydro.ResistanceN : 0f); awaS.Add(awa);
                }
                rep.AppendLine($"   {leg.wind,6:F0}  {leg.twa,5:F0}   {speed.Mean,8:F2}   {vmg.Mean,6:F2}   {heelS.Mean,5:F1}   {leeS.Mean,7:F1}   {sheetS.Mean,6:F1}   {rudS.Mean,7:F1}   {driveS.Mean,7:F0}   {resS.Mean,12:F0}   {awaS.Mean,4:F0}");
                csv.AppendLine(string.Join(",", F(leg.wind, "F0"), F(leg.twa, "F0"), F(speed.Mean), F(vmg.Mean), F(heelS.Mean, "F1"), F(leeS.Mean, "F1"), F(sheetS.Mean, "F1"),
                                           F(rudS.Mean, "F1"), F(driveS.Mean, "F0"), F(resS.Mean, "F0"), F(awaS.Mean, "F0")));
            }
        }
        else if (ProjectPaths.Argument("-hand") != null)
        {
            yield return HandRuns(rep, csv);
        }
        else
        {
            rep.AppendLine($"   steady reach: {turnLeg.x:F0} kn wind, {turnLeg.y:F0}° to the wind; then rudder to leeward at {rudderRate:F0}°/s and held for {turnTime:F0} s");
            rep.AppendLine("   rudder°   speed before kn   at 90° turned kn   min kn   mean yaw rate to 90° °/s   to 90° s   to 180° s   max heel°");
            csv.AppendLine("rudder_deg,speed_before_kn,speed_at_90_kn,speed_min_kn,yaw_rate_to_90_deg_s,t90_s,t180_s,max_heel_deg");
            series.AppendLine("rudder_set_deg,t,heading_change_deg,yaw_rate_deg_s,speed_kn,heel_lee_deg,rudder_deg,awa_deg");
            float tws = turnLeg.x * Knot;
            Vector3 now = Flat(_hull.HullForward).normalized;
            from = Quaternion.AngleAxis(turnLeg.y, Vector3.up) * now;
            _weather.SetWind(tws, Mathf.Atan2(-from.z, -from.x) * Mathf.Rad2Deg);
            Vector3 course = Quaternion.AngleAxis(-turnLeg.y, Vector3.up) * from;
            _foils.boardUp = 0f;
            float sheetHeld = 0f;
            foreach (float target in rudderAngles)
            {
                _foils.rudderAngle = 0f; _rig.wing.flat = 1f; _rig.wing.twist = 0f;
                _rig.sheetMaxAngle = BestSheet(turnLeg.y * 0.85f, tws);
                PutOnCourse(course, 3f * Knot);
                sailor.Reset(_hull.HeelDeg);
                Stage = $"turning: steady reach before the {target:F0}° rudder";
                float t0 = Time.fixedTime, best = _rig.sheetMaxAngle; int step = 0;
                var before = new Sum();
                while (Time.fixedTime - t0 < settle)
                {
                    yield return new WaitForFixedUpdate();
                    float dt = Time.fixedDeltaTime, t = Time.fixedTime - t0;
                    Vector3 f = Flat(_hull.HullForward).normalized, v = Flat(_rb.linearVelocity);
                    _foils.rudderAngle = sailor.Steer(f, v, course, _rb.angularVelocity.y, dt, overGround: true, limit: 30f, damping: 0.5f);
                    float heel = AutoSailor.LeewardHeel(_hull.HullUp, f, from);
                    Vector3 apparent = Flat(_weather.WindVector - v);
                    float awa = Mathf.Abs(Vector3.SignedAngle(f, -apparent, Vector3.up));
                    if (step++ % 5 == 0) best = BestSheet(awa, apparent.magnitude);
                    float ease = sailor.EaseFor(heel, heelLimit, dt, 70f + AutoSailor.FlattenEffort + AutoSailor.TwistEffort);
                    float extra = AutoSailor.Depower(_rig.wing, ease);
                    _rig.sheetMaxAngle = Mathf.MoveTowards(_rig.sheetMaxAngle, Mathf.Min(best + extra + AutoSailor.Overshoot(heel, heelLimit), 90f), 30f * dt);
                    if (t > settle - 10f) before.Add(v.magnitude / Knot);
                }
                sheetHeld = _rig.sheetMaxAngle;
                Stage = $"turning: rudder {target:F0}° to leeward";
                // leeward is away from the wind: the wind is on the starboard side of the course, so leeward is port (negative angles turn to port)
                float sign = Vector3.Dot(Vector3.Cross(Vector3.up, Flat(_hull.HullForward)), from) > 0f ? -1f : 1f;
                Vector3 h0 = Flat(_hull.HullForward).normalized; float yawStart = 0f;
                float t90 = float.NaN, t180 = float.NaN, speed90 = float.NaN, minSpeed = float.MaxValue, maxHeel = 0f;
                float tt0 = Time.fixedTime; int s2 = 0;
                while (Time.fixedTime - tt0 < turnTime)
                {
                    yield return new WaitForFixedUpdate();
                    float dt = Time.fixedDeltaTime, t = Time.fixedTime - tt0;
                    _foils.rudderAngle = Mathf.MoveTowards(_foils.rudderAngle, sign * target, rudderRate * dt);
                    Vector3 f = Flat(_hull.HullForward).normalized, v = Flat(_rb.linearVelocity);
                    float change = Mathf.Abs(UnwrapAngle(ref yawStart, Vector3.SignedAngle(h0, f, Vector3.up)));
                    float rate = Mathf.Abs(_rb.angularVelocity.y) * Mathf.Rad2Deg;
                    float kn = v.magnitude / Knot, heel = AutoSailor.LeewardHeel(_hull.HullUp, f, from);
                    if (float.IsNaN(t90) && change >= 90f) { t90 = t; speed90 = v.magnitude / Knot; }
                    if (float.IsNaN(t180) && change >= 180f) t180 = t;
                    minSpeed = Mathf.Min(minSpeed, kn); maxHeel = Mathf.Max(maxHeel, Mathf.Abs(heel));
                    Vector3 apparent = Flat(_weather.WindVector - v);
                    if (s2++ % 25 == 0)
                        series.AppendLine(string.Join(",", F(sign * target, "F0"), F(t, "F1"), F(change, "F1"), F(rate, "F2"), F(kn), F(heel, "F1"), F(_foils.rudderAngle, "F1"),
                                                        F(Mathf.Abs(Vector3.SignedAngle(f, -apparent, Vector3.up)), "F0")));
                    if (float.IsNaN(_rb.position.y)) break;
                }
                float rate90 = float.IsNaN(t90) ? float.NaN : 90f / t90;
                rep.AppendLine($"   {target,7:F0}   {before.Mean,15:F2}   {speed90,16:F2}   {minSpeed,6:F2}   {rate90,22:F2}   {t90,8:F1}   {t180,9:F1}   {maxHeel,9:F1}");
                csv.AppendLine(string.Join(",", F(target, "F0"), F(before.Mean), F(speed90), F(minSpeed), F(rate90), F(t90, "F1"), F(t180, "F1"), F(maxHeel, "F1")));
            }
        }
        rep.AppendLine("");
        rep.AppendLine("   Not graded: no measured speed or turning data for this boat; its hull force table is the tank's and CFD (docs/openfoam-method.md), the rig and masses are assumed (docs/boats.md).");
        File.WriteAllText(Path.Combine(dir, stem + "_report.txt"), rep.ToString());
        File.WriteAllText(Path.Combine(dir, stem + ".csv"), csv.ToString());
        if (series.Length > 0) File.WriteAllText(Path.Combine(dir, stem + "_series.csv"), series.ToString());
        Debug.Log(rep.ToString());
        _foils.rudderAngle = oldRudder; _rig.sheetMaxAngle = oldSheet; _rig.wing.flat = oldFlat; _rig.wing.twist = oldTwist; _foils.boardUp = oldBoard;
        if (_controls != null) _controls.enabled = _origControls;
        if (_seabed != null) _seabed.enabled = true;
        _hull.flatWater = oldFlatHull;
        if (sea != null) sea.forceFlatSea = oldFlatSea;
        LetPause();
        Stage = ""; Done = true;
    }

    // Diagnostic (headless "-hand yes" with YachtSpeed): the boat sailed as by the keys (BoatControls.HandStep: the rudder with
    // its stall limit, auto-trim), from rest or moving, a beam reach to start; "steered" presses A / D as a person holding the reach would.
    // Writes to yacht_hand_report.txt and yacht_hand.csv. Added 2026-12-16: the other tests start moving and steer with their own helm.
    IEnumerator HandRuns(StringBuilder rep, StringBuilder csv)
    {
        csv.AppendLine("wind_kn,case,t,speed_kn,forward_kn,leeway_deg,twa_deg,yaw_rate_deg_s,heel_deg,rudder_deg,rudder_attack_deg,keel_attack_deg,sheet_deg,boom_deg,flat");
        rep.AppendLine("   wind  case                      speed 10/20/40 s kn    twa 10/20/40 s°     max leeway°  mean rudder°  mean |rudder attack|°");
        float[] winds = { 8f, 12f, 16f };
        var cases = new (string name, float start, float sheet, float key)[]
        {
            ("rest sheet0 no key", 0f, 0f, 0f), ("rest sheet0 A", 0f, 0f, -1f), ("rest sheet45 no key", 0f, 45f, 0f), ("rest sheet45 A", 0f, 45f, -1f),
            ("moving sheet0 no key", 0.45f, 0f, 0f), ("moving sheet0 A", 0.45f, 0f, -1f), ("moving sheet40 no key", 0.45f, 40f, 0f), ("moving sheet40 D", 0.45f, 40f, 1f),
            ("rest sheet45 steered", 0f, 45f, 2f), ("moving sheet40 steered", 0.45f, 40f, 2f),
        };
        _controls.autoTrim = true;
        foreach (float kn in winds)
            foreach (var c in cases)
            {
                float tws = kn * Knot;
                Vector3 now = Flat(_hull.HullForward).normalized;
                Vector3 from = Quaternion.AngleAxis(90f, Vector3.up) * now;
                _weather.SetWind(tws, Mathf.Atan2(-from.z, -from.x) * Mathf.Rad2Deg);
                _foils.rudderAngle = 0f; _rig.wing.flat = 1f; _rig.wing.twist = 0f; _foils.boardUp = 0f;
                _rig.sheetMaxAngle = c.sheet;
                PutOnCourse(Quaternion.AngleAxis(-90f, Vector3.up) * from, c.start * tws);
                Stage = $"hand: {kn:F0} kn, {c.name}";
                float t0 = Time.fixedTime, maxLee = 0f; int n = 0; float sumRud = 0f, sumAtt = 0f;
                float lastTwa = 90f, offSum = 0f, flapSum = 0f; int flapN = 0;
                float[] sp = new float[3], tw = new float[3]; float[] at = { 10f, 20f, 40f }; int k = 0, step = 0;
                while (Time.fixedTime - t0 < 40f)
                {
                    yield return new WaitForFixedUpdate();
                    float dt = Time.fixedDeltaTime, t = Time.fixedTime - t0;
                    float key = c.key;
                    if (key == 2f)   // as a person steers: A / D to hold a beam reach, watching how fast the bow swings
                    {
                        float a = Vector3.Angle(Flat(_hull.HullForward), from), ahead = a + 1.5f * (a - lastTwa) / dt;
                        lastTwa = a; key = ahead < 85f ? -1f : ahead > 95f ? 1f : 0f;
                        if (t > 15f) offSum += Mathf.Abs(a - 90f) * dt / 25f;
                    }
                    _controls.HandStep(key, dt);
                    if (t > 5f) { flapSum += _cloth.FlapSpeed; flapN++; }
                    Vector3 f = Flat(_hull.HullForward).normalized, v = Flat(_rb.linearVelocity);
                    float speed = v.magnitude / Knot, fwd = Vector3.Dot(v, f) / Knot;
                    float leeway = v.magnitude > 0.2f ? Vector3.Angle(f, v) : 0f;
                    float twa = Vector3.Angle(f, from);
                    FoilForces.Foil keel = null, rud = null;
                    foreach (var fo in _foils.foils) if (fo.isRudder) rud = fo; else keel = fo;
                    maxLee = Mathf.Max(maxLee, leeway);
                    sumRud += _foils.rudderAngle; sumAtt += Mathf.Abs(rud.angleOfAttackDeg); n++;
                    if (k < 3 && t >= at[k] - 0.02f) { sp[k] = speed; tw[k] = twa; k++; }
                    if (step++ % 25 == 0)
                        csv.AppendLine(string.Join(",", F(kn, "F0"), c.name, F(t, "F1"), F(speed), F(fwd), F(leeway, "F0"), F(twa, "F0"), F(_rb.angularVelocity.y * Mathf.Rad2Deg, "F1"),
                                                   F(_hull.HeelDeg, "F1"), F(_foils.rudderAngle, "F1"), F(rud.angleOfAttackDeg, "F0"), F(keel.angleOfAttackDeg, "F0"),
                                                   F(_rig.sheetMaxAngle, "F0"), F(_rig.Angle * Mathf.Rad2Deg, "F0"), F(_rig.wing.flat)));
                }
                rep.AppendLine($"   {kn,4:F0}  {c.name,-24} {sp[0],5:F2} {sp[1],5:F2} {sp[2],5:F2}   {tw[0],5:F0} {tw[1],4:F0} {tw[2],4:F0}   {maxLee,8:F0}   {sumRud / n,10:F1}   {sumAtt / n,14:F0}{(c.key == 2f ? $"   off course after 15 s {offSum:F0}°" : "")}   flap {flapSum / Mathf.Max(1, flapN):F3} m/s");
            }
    }

    // a speed to start a leg at, near what the boat should do, so the keel works from the first second (kn)
    static float StartSpeed(Leg leg) => (leg.twa < 70f ? 0.35f : leg.twa < 110f ? 0.45f : 0.4f) * leg.wind;

    // a signed angle that wraps at +-180 turned into a running total
    static float UnwrapAngle(ref float total, float wrapped)
    {
        total += Mathf.DeltaAngle(Mathf.Repeat(total + 180f, 360f) - 180f, wrapped);
        return total;
    }

    // the sheet angle at which the wing model drives hardest at this apparent wind angle
    float BestSheet(float awa, float speed)
    {
        if (!_rig.WingActive) return Mathf.Clamp((awa - 20f) * 0.55f, 8f, 88f);
        Vector3 wind = new Vector3(-Mathf.Cos(awa * Mathf.Deg2Rad), 0f, Mathf.Sin(awa * Mathf.Deg2Rad));
        float best = float.MinValue, sheet = 0f;
        for (float s = 0f; s <= Mathf.Min(awa, 90f); s += 1f)
        {
            Vector3 chord = new Vector3(-Mathf.Cos(s * Mathf.Deg2Rad), 0f, Mathf.Sin(s * Mathf.Deg2Rad));
            float drive = _rig.wing.Coefficient(wind, chord, s, _rig.CamberDepth, speed, _rig.sailArea, out _, out _, out _, out _).x;
            if (drive > best) { best = drive; sheet = s; }
        }
        return sheet;
    }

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
}
