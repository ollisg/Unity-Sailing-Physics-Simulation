using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Diagnostic, not graded: how the boat gets going again close-hauled from nearly stopped, as after a slow tack, and which
/// assumption of the model holds it back. Run: Tools > Boat > Tests > Run Acceleration Probe (diagnostic), or put a line in
/// TestResults/run_accel.flag and press Play. About 5 min. Output: TestResults/accel_report.txt, accel.csv (one line
/// per case), accel_series.csv.
///
/// Flat water, wind 17.9 kn (9.2 m/s, the tack study's), the same at every height, wind drag on. The boat is put upright on
/// a heading 45° off the wind, moving straight ahead, and an automatic sailor holds that heading with the rudder (at most
/// Max Rudder), hikes to hold the heel and eases the sheet past Heel Limit, as the tack comparison's sailor does after its
/// turn. Sail held at Flat 0.7 and Twist as the tack comparison sets them. Cases change one thing at a time:
///   from 5 kn               the same start already moving: the speed it settles at (80 % of it is the target below)
///   as it is                from 1 kn
///   sail holds its shape    luffing only below 2° of attack (was from 10°, chosen) and refilling at once (0.3 s, assumed)
///   foils stall at 18°      board and rudder (14°, the thin-wing figure; a stubby foil stalls later, assumed)
///   sheet eased 10°         for the first 5 s, then back as it was
///   footing                 heading 55° off the wind for the first 5 s, then 45°
///   rudder up to 35°        the keyboard's limit, instead of 20°
///   ..., stall limit        and kept within the blade's stall as hand steering is (FoilForces.RudderStallRange)
/// then the same from pointing 25° off the wind at 0.5 kn, as out of a slow tack: the sailor has to bear away to 45° first.
/// </summary>
[DisallowMultipleComponent]
public class AccelProbe : MonoBehaviour
{
    public const string RequestKey = "AccelProbe.RunOnce";
    const float Knot = Physical.Knot;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    [Min(3f)] public float windKnots = 9.2f / Knot;
    [Range(35f, 60f)] public float heading = 45f;
    [Min(5f)] public float runTime = 25f;
    [Range(5f, 40f)] public float sheet = 20f;
    [Range(0f, 25f)] public float heelLimit = 8f;
    [Range(SailWing.MinFlat, 1f)] public float sailFlat = 0.7f;
    [Range(0f, SailWing.MaxTwist)] public float sailTwist = AutoSailor.AutoTwist;
    public float maxRudder = 20f, rudderRate = 60f;
    [Tooltip("The automatic sailor's hiking (AutoSailor, the speed test's; chosen). Until 2026-12-08 this probe hiked at 0.08 per " +
             "degree and 0.03 per °/s, a stale copy of the tack test's earlier sailor.")]
    public AutoSailor.HikeGains hiking = AutoSailor.HikeGains.Gentle;

    class Case
    {
        public string name;
        public float startKn = 1f;
        public float startTwa = float.NaN;   // degrees off the wind at the start (NaN = the heading); the sailor bears away to it
        public bool fullSail;
        public float stall = float.NaN;
        public float easeFirst;      // degrees of sheet eased for the first 5 s
        public float footFirst;      // degrees further off the wind for the first 5 s
        public float rudderLimit = float.NaN;
        public bool stallLimit;      // the rudder kept within its stall, as Boat Controls does (10° always allowed)
    }

    static readonly Case[] Cases =
    {
        new Case { name = "from 5 kn", startKn = 5f },
        new Case { name = "as it is" },
        new Case { name = "sail holds its shape", fullSail = true },
        new Case { name = "foils stall at 18°", stall = 18f },
        new Case { name = "sheet eased 10° for 5 s", easeFirst = 10f },
        new Case { name = "footing: 55° for 5 s", footFirst = 10f },
        new Case { name = "rudder up to 35°", rudderLimit = 35f },
        new Case { name = "rudder up to 35°, stall limit", rudderLimit = 35f, stallLimit = true },
        // out of a slow tack: pointing 25° off the wind at 0.5 kn, so the sailor must bear away to 45° first
        new Case { name = "from 25°, 0.5 kn", startTwa = 25f, startKn = 0.5f },
        new Case { name = "from 25°, 0.5 kn, sail holds its shape", startTwa = 25f, startKn = 0.5f, fullSail = true },
        new Case { name = "from 25°, 0.5 kn, foils stall at 18°", startTwa = 25f, startKn = 0.5f, stall = 18f },
        new Case { name = "from 25°, 0.5 kn, sheet eased 10° for 5 s", startTwa = 25f, startKn = 0.5f, easeFirst = 10f },
        new Case { name = "from 25°, 0.5 kn, rudder up to 35°", startTwa = 25f, startKn = 0.5f, rudderLimit = 35f },
        new Case { name = "from 25°, 0.5 kn, rudder up to 35°, stall limit", startTwa = 25f, startKn = 0.5f, rudderLimit = 35f, stallLimit = true },
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        int req = PlayerPrefs.GetInt(RequestKey, 0);
        string flag = Path.Combine(ProjectPaths.Results, "run_accel.flag");
        if (req <= 0 && File.Exists(flag)) { req = 1; File.Delete(flag); }
        if (req <= 0) return;
        PlayerPrefs.DeleteKey(RequestKey); PlayerPrefs.Save();
        var h = FindAnyObjectByType<HullBuoyancy>(FindObjectsInactive.Include);
        if (h == null) { Debug.LogError("AccelProbe: no HullBuoyancy in the scene."); return; }
        var p = h.GetComponent<AccelProbe>(); if (p == null) p = h.gameObject.AddComponent<AccelProbe>();
        p.StartCoroutine(p.Run());
    }

    HullBuoyancy _hull; Rigidbody _rb; BoomRig _rig; SailCloth _cloth; SailorPose _sailor; FoilForces _foils;
    WeatherController _weather; GerstnerWaveController _sea; HullHydrodynamics _hydro; Windage _windage;
    BoatControls _controls; BoatMassModel _mass;
    FoilForces.Foil _rudder, _board;
    string _stage = "";
    readonly StringBuilder _rep = new StringBuilder(), _table = new StringBuilder(), _series = new StringBuilder();

    static string F(float v, string fmt = "F2") => float.IsNaN(v) ? "" : v.ToString(fmt, Inv);
    static string D(float v, string fmt = "F1") => float.IsNaN(v) ? "-" : v.ToString(fmt, Inv);
    static Vector3 Flat(Vector3 v) => Vector3.ProjectOnPlane(v, Vector3.up);
    void Line(string s) { _rep.AppendLine(s); }

    void OnGUI()
    {
        if (string.IsNullOrEmpty(_stage)) return;
        GUI.Label(new Rect(10, Screen.height - 30, 900, 24), "Acceleration probe · " + _stage);
    }

    // upright, heading along the course, moving straight ahead (as TackTest.PutOnCourse)
    void PutOnCourse(Vector3 course, float speed)
    {
        Vector3 com = _rb.worldCenterOfMass;
        Quaternion level = Quaternion.FromToRotation(_hull.HullUp, Vector3.up);
        Vector3 h = Flat(level * _hull.HullForward).normalized;
        Quaternion q = Quaternion.AngleAxis(Vector3.SignedAngle(h, course, Vector3.up), Vector3.up) * level;
        _rb.rotation = q * _rb.rotation;
        _rb.position = com + q * (_rb.position - com);
        transform.SetPositionAndRotation(_rb.position, _rb.rotation);
        Physics.SyncTransforms();
        _hull.PlaceAtWaterline();
        _rb.linearVelocity = course * speed; _rb.angularVelocity = Vector3.zero;
    }

    class Mean
    {
        int _n; double _s;
        public void Add(float x) { _n++; _s += x; }
        public float Value => _n == 0 ? float.NaN : (float)(_s / _n);
    }

    IEnumerator Run()
    {
        yield return new WaitForSeconds(0.5f);
        _hull = GetComponent<HullBuoyancy>(); _rb = GetComponent<Rigidbody>();
        _rig = GetComponentInChildren<BoomRig>(true); _cloth = GetComponentInChildren<SailCloth>(true);
        _sailor = GetComponentInChildren<SailorPose>(true); _foils = GetComponent<FoilForces>();
        _weather = WeatherController.Instance; _sea = FindAnyObjectByType<GerstnerWaveController>();
        _hydro = GetComponent<HullHydrodynamics>(); _windage = GetComponent<Windage>();
        _controls = GetComponent<BoatControls>(); _mass = GetComponent<BoatMassModel>();
        if (_foils != null && _foils.foils != null)
            foreach (var f in _foils.foils) if (f != null) { if (f.isRudder) _rudder = f; else _board = f; }
        string dir = ProjectPaths.Results;
        Directory.CreateDirectory(dir);
        if (_rig == null || _rig.wing == null || _cloth == null || _sailor == null || _rudder == null || _board == null || _hydro == null || _weather == null || _sea == null)
        {
            File.WriteAllText(Path.Combine(dir, "accel_report.txt"), "ACCELERATION PROBE: cannot run, a part of the boat or the weather is missing\n");
            yield break;
        }

        // keep what the editor had
        var w = _rig.wing;
        float oSpeed = _weather.windSpeed, oDir = _weather.windDirection;
        bool oFlatHull = _hull.flatWater, oFlatSea = _sea.forceFlatSea, oKin = _rb.isKinematic, oCtl = _controls != null && _controls.enabled;
        bool oWindage = _windage != null && _windage.apply;
        float oSheet = _rig.sheetMaxAngle, oHike = _sailor.hike, oFore = _sailor.foreAft, oBoard = _foils.boardUp, oRudder = _foils.rudderAngle;
        float oFlat = w.flat, oTwist = w.twist, oInertia = _mass != null ? _mass.inertiaScale : 1f;
        float oLuffE = w.luffEmptyDeg, oLuffF = w.luffFullDeg, oRefill = w.refillTime, oStall = _foils.stallAngle; bool oSection = _foils.sectionStall;

        if (_controls != null) _controls.enabled = false;
        _hull.flatWater = true; _sea.forceFlatSea = true; _sea.SnapToWeather();
        if (_windage != null) _windage.apply = true;
        if (_mass != null) _mass.inertiaScale = 1f;
        _rb.isKinematic = false; _sailor.foreAft = 0f; _foils.boardUp = 0f;

        float tws = windKnots * Knot;
        Line("ACCELERATION PROBE  " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "   (diagnostic, nothing is graded)");
        Line($"   wind {windKnots:F1} kn (the tack study's), the same at every height, flat water, boat {_rb.mass:F0} kg, board down, " +
             $"wind drag {(_windage != null && _windage.apply ? "on" : "off")}, sail from the {(_rig.WingActive ? "wing model" : "cloth")}");
        Line($"   start upright, heading {heading:F0}° off the wind, moving straight ahead; the sailor holds the heading (rudder at most {maxRudder:F0}° at {rudderRate:F0}°/s),");
        Line($"   hikes at up to {hiking.rate:F1}/s for the heel, sheet {sheet:F0}° eased past {heelLimit:F0}° of heel; Flat {sailFlat:F2}, Twist {sailTwist:F2}; {runTime:F0} s each");
        Line($"   model as it is: luffing {oLuffE:F0}° to {oLuffF:F0}° of attack, refill {oRefill:F2} s, foils stall at " +
             (oSection ? $"the section's lift {_foils.sectionMaxLift:F1} (about 17° for the blades)" : $"{oStall:F0}°"));
        Line($"   times are from the start, on forward speed; 80 % = of the speed the 'from 5 kn' case settles at. The tack study's sailors were back to 80 %");
        Line($"   of entry speed about 2.6 s after head to wind (7.6 ± 1.4 s into a window that starts 5 s before it): not the same start, a scale only.");
        _table.AppendLine("case,name,start_kn,start_twa_deg,t_bore_away_s,t2_s,t3_s,t4_s,t80_s,speed_5s_kn,speed_10s_kn,speed_end_kn,fill_mean_8s,board_attack_mean_8s_deg,rudder_mean_8s_deg,rudder_attack_mean_8s_deg,leeway_mean_8s_deg,sail_drive_mean_8s_N,foil_drag_mean_8s_N");
        _series.AppendLine("case,t,twa_deg,speed_kn,forward_kn,leeway_deg,yaw_rate_deg_s,rudder_deg,rudder_attack_deg,board_attack_deg,heel_deg,hike,sheet_deg,fill,sail_drive_N,board_along_N,rudder_along_N,resistance_N");

        float steady = float.NaN;
        for (int i = 0; i < Cases.Length; i++)
        {
            Case c = Cases[i];
            int id = i + 1;
            _stage = $"{id}/{Cases.Length}: {c.name}";

            Vector3 now = Flat(_hull.HullForward).normalized;
            Vector3 from = Quaternion.AngleAxis(heading, Vector3.up) * now;          // wind from 'heading' to starboard of the bow
            _weather.SetWind(tws, Mathf.Atan2(-from.z, -from.x) * Mathf.Rad2Deg);
            _sailor.hike = 0f; _foils.rudderAngle = 0f; _foils.boardUp = 0f;
            w.flat = sailFlat; w.twist = sailTwist;
            w.luffEmptyDeg = c.fullSail ? 0f : oLuffE; w.luffFullDeg = c.fullSail ? 2f : oLuffF; w.refillTime = c.fullSail ? 0f : oRefill;
            _foils.stallAngle = float.IsNaN(c.stall) ? oStall : c.stall;
            _foils.sectionStall = float.IsNaN(c.stall) && oSection;   // a fixed stall angle replaces the section stall
            float limit = float.IsNaN(c.rudderLimit) ? maxRudder : c.rudderLimit;
            _rig.ResetState(0f);
            _rig.sheetMaxAngle = sheet;
            PutOnCourse(Quaternion.AngleAxis(-(float.IsNaN(c.startTwa) ? heading : c.startTwa), Vector3.up) * from, c.startKn * Knot);

            float t0 = Time.fixedTime;
            var sailor = new AutoSailor(); sailor.Reset(_hull.HeelDeg);
            float tBore = float.IsNaN(c.startTwa) ? 0f : float.NaN, twaMin = 180f;
            float t2 = float.NaN, t3 = float.NaN, t4 = float.NaN, t80 = float.NaN, s5 = float.NaN, s10 = float.NaN;
            var fill = new Mean(); var bAtt = new Mean(); var rud = new Mean(); var rAtt = new Mean(); var lee = new Mean(); var drive = new Mean(); var fdrag = new Mean();
            var tail = new Mean();
            int step = 0;
            while (true)
            {
                yield return new WaitForFixedUpdate();
                float dt = Time.fixedDeltaTime, t = Time.fixedTime - t0;
                Vector3 f = Flat(_hull.HullForward).normalized, v = Flat(_rb.linearVelocity);
                float u = Vector3.Dot(v, f) / Knot, kn = v.magnitude / Knot;
                float leeway = v.magnitude > 0.05f ? Vector3.Angle(f, v) : 0f;
                float twa = Vector3.Angle(f, from);
                float yaw = _rb.angularVelocity.y * Mathf.Rad2Deg;
                Vector3 along = v.sqrMagnitude > 0.0025f ? v.normalized : f;
                Vector3 fSail = _cloth.SailForce * _cloth.boatForceScale;
                float sailDrive = Vector3.Dot(fSail, f);
                float boardN = Vector3.Dot(_board.lift + _board.drag, along), rudderN = Vector3.Dot(_rudder.lift + _rudder.drag, along);

                if (float.IsNaN(tBore) && twa >= heading - 5f) tBore = t;
                if (t >= 1f) twaMin = Mathf.Min(twaMin, twa);
                if (float.IsNaN(t2) && u >= 2f) t2 = t;
                if (float.IsNaN(t3) && u >= 3f) t3 = t;
                if (float.IsNaN(t4) && u >= 4f) t4 = t;
                if (float.IsNaN(t80) && !float.IsNaN(steady) && u >= 0.8f * steady) t80 = t;
                if (float.IsNaN(s5) && t >= 5f) s5 = u;
                if (float.IsNaN(s10) && t >= 10f) s10 = u;
                if (t <= 8f)
                {
                    fill.Add(_rig.WingFill); bAtt.Add(Mathf.Abs(_board.angleOfAttackDeg)); rud.Add(Mathf.Abs(_foils.rudderAngle));
                    rAtt.Add(Mathf.Abs(_rudder.angleOfAttackDeg)); lee.Add(leeway); drive.Add(sailDrive); fdrag.Add(-(boardN + rudderN));
                }
                if (t >= runTime - 5f) tail.Add(u);

                // ---------- the sailor (as TackTest after its turn) ----------
                float aim = heading + (t < 5f ? c.footFirst : 0f);
                Vector3 course = Quaternion.AngleAxis(-aim, Vector3.up) * from;
                float steer = sailor.Steer(f, v, course, _rb.angularVelocity.y, dt, overGround: false, limit: limit);
                if (u < -0.3f) steer = -steer;
                if (c.stallLimit) { _foils.RudderStallRange(limit, 10f, out float lo, out float hi); steer = Mathf.Clamp(steer, lo, hi); }
                _foils.rudderAngle = Mathf.MoveTowards(_foils.rudderAngle, steer, rudderRate * dt);
                sailor.TrackRoll(_hull.HeelDeg, dt);
                _sailor.hike = sailor.Hike(_sailor.hike, _hull.HeelDeg, dt, hiking);
                float heel = AutoSailor.LeewardHeel(_hull.HullUp, f, from);   // + to leeward
                float ease = sailor.EaseFor(heel, heelLimit, dt, 60f);
                float sheetWant = Mathf.Min(sheet + ease + AutoSailor.Overshoot(heel, heelLimit) + (t < 5f ? c.easeFirst : 0f), 90f);
                _rig.sheetMaxAngle = Mathf.MoveTowards(_rig.sheetMaxAngle, sheetWant, 30f * dt);

                if (step++ % 5 == 0)
                    _series.AppendLine(string.Join(",", id.ToString(Inv), F(t), F(twa, "F1"), F(kn), F(u), F(leeway, "F1"), F(yaw, "F1"), F(_foils.rudderAngle, "F1"),
                        F(_rudder.angleOfAttackDeg, "F1"), F(_board.angleOfAttackDeg, "F1"), F(heel, "F1"), F(_sailor.hike), F(_rig.sheetMaxAngle, "F1"),
                        F(_rig.WingFill), F(sailDrive, "F0"), F(boardN, "F0"), F(rudderN, "F0"), F(_hydro.ResistanceN, "F0")));
                if (float.IsNaN(_rb.position.y) || t >= runTime) break;
            }
            float end = tail.Value;
            if (i == 0) steady = end;
            Line("");
            Line($"   {id}: {c.name}   (start {c.startKn:F1} kn, {(float.IsNaN(c.startTwa) ? heading : c.startTwa):F0}° off the wind)");
            if (!float.IsNaN(c.startTwa)) Line($"      bore away to {heading - 5f:F0}° after {D(tBore)} s; closest to the wind after the first second {twaMin:F0}°");
            Line($"      forward speed 2 / 3 / 4 kn after {D(t2)} / {D(t3)} / {D(t4)} s, 80 % ({D(0.8f * steady, "F2")} kn) after {D(t80)} s;  at 5 s {D(s5, "F2")}, 10 s {D(s10, "F2")}, last 5 s {D(end, "F2")} kn");
            Line($"      first 8 s on average: sail fill {D(fill.Value, "F2")}, drive {D(drive.Value, "F0")} N, leeway {D(lee.Value, "F0")}°, board meets the water at {D(bAtt.Value, "F0")}°, " +
                 $"rudder {D(rud.Value, "F0")}° (meets the water at {D(rAtt.Value, "F0")}°), board and rudder drag {D(fdrag.Value, "F0")} N");
            _table.AppendLine(string.Join(",", id.ToString(Inv), c.name, F(c.startKn, "F1"), F(float.IsNaN(c.startTwa) ? heading : c.startTwa, "F0"), F(tBore), F(t2), F(t3), F(t4), F(t80), F(s5), F(s10), F(end),
                F(fill.Value), F(bAtt.Value, "F1"), F(rud.Value, "F1"), F(rAtt.Value, "F1"), F(lee.Value, "F1"), F(drive.Value, "F0"), F(fdrag.Value, "F0")));
        }

        // put back what the editor had
        _weather.SetWind(oSpeed, oDir);
        _hull.flatWater = oFlatHull; _sea.forceFlatSea = oFlatSea; _sea.SnapToWeather(); _rb.isKinematic = oKin;
        if (_windage != null) _windage.apply = oWindage;
        if (_mass != null) _mass.inertiaScale = oInertia;
        _rig.sheetMaxAngle = oSheet; _sailor.hike = oHike; _sailor.foreAft = oFore; _foils.boardUp = oBoard; _foils.rudderAngle = oRudder;
        w.flat = oFlat; w.twist = oTwist; w.luffEmptyDeg = oLuffE; w.luffFullDeg = oLuffF; w.refillTime = oRefill; _foils.stallAngle = oStall; _foils.sectionStall = oSection;
        _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
        if (_controls != null) _controls.enabled = oCtl;

        File.WriteAllText(Path.Combine(dir, "accel_report.txt"), _rep.ToString());
        File.WriteAllText(Path.Combine(dir, "accel.csv"), _table.ToString());
        File.WriteAllText(Path.Combine(dir, "accel_series.csv"), _series.ToString());
        Debug.Log(_rep.ToString());
        _stage = "";
    }
}
