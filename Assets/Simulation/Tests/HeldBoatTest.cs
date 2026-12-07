using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Diagnostic, not graded: the boat is held at a chosen speed, heel and leeway and the forces are read one part at a
/// time, to set beside published numbers. Flat water, sailor in the middle, no wind drag on the boat.
/// Run: Tools > Boat > Tests > Run Held-Boat Forces (diagnostic), or create BuoyancyTests/run_captive.flag and press Play.
/// About 2½ min. Output: BuoyancyTests/captive_report.txt, captive.csv (one line per condition).
///
/// Held: heading, heel, horizontal speed and its direction (leeway). Free: height and pitch, so the hull finds its own
/// waterline. The state is set again after every physics step; the forces are the ones the force scripts put on the
/// Rigidbody in that step (HelmTap*), before the added-mass correction.
///
///   A  rudder        upright, no leeway, rudder turned: its side force, beside Finn rudders in a towing tank
///   B  bare hull     foils off, speed, heel and leeway: side force and turning moment, beside Day's hull formula
///   C  hull + foils  rudder centred: where the water's side force acts, beside the 470 tank tests
///   D  sail          held at a fixed sheet, heel changed: does the turning moment grow as drive x height x sin(heel)
/// </summary>
[DisallowMultipleComponent]
public class HeldBoatTest : MonoBehaviour
{
    public const string RequestKey = "HeldBoatTest.RunOnce";
    const float Knot = 0.514444f;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    [Min(1f)] public float settle = 3f;
    [Min(1f)] public float sailSettle = 6f;
    [Min(0.2f)] public float average = 1f;
    [Tooltip("Sail cases: wind at 10 m (knots), degrees off the bow, sheet angle, boat speed (m/s).")]
    public float sailWindKnots = 14f, sailTwa = 45f, sailSheet = 15f, sailSpeed = 2.5f;

    class Cond
    {
        public string set;
        public float speed, heel, leeway, helm;   // m/s; degrees to leeward; degrees; rudder + = bearing away
        public float yawRate;                     // °/s held, + = bow turning towards the wind
        public int side = 1;                      // which side is leeward: +1 starboard, -1 port (mirrored)
        public bool foils, sail;
    }

    struct Reading
    {
        public float hullSide, hullDrag, hullM, crossM, munkM, resM, restM;
        public float foilSide, foilM, rudderSide, rudderWet, rudderArea, rudderAttack, rudderFlow;
        public float totalSide, totalDrag, totalM, comAheadOfMid, pitch;
        public float drive, sailSide, ceAhead, ceLee, ceHeight, sailM;
        public float rudderM, boardM, boardAttack, rudderX, boardX, yawDampM;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        bool req = PlayerPrefs.GetInt(RequestKey, 0) > 0;
        string flag = Path.Combine(Application.dataPath, "..", "BuoyancyTests", "run_captive.flag");
        if (File.Exists(flag)) { req = true; File.Delete(flag); }
        if (!req) return;
        PlayerPrefs.DeleteKey(RequestKey); PlayerPrefs.Save();
        var h = FindAnyObjectByType<HullBuoyancy>(FindObjectsInactive.Include);
        if (h == null) { Debug.LogError("HeldBoatTest: no HullBuoyancy in the scene."); return; }
        var t = h.GetComponent<HeldBoatTest>(); if (t == null) t = h.gameObject.AddComponent<HeldBoatTest>();
        t.StartCoroutine(t.Run());
    }

    HullBuoyancy _hull; Rigidbody _rb; BoomRig _rig; SailCloth _cloth; SailorPose _sailor; FoilForces _foils;
    WeatherController _weather; GerstnerWaveController _sea; HullHydrodynamics _hydro; Windage _windage; BoatControls _controls;
    FoilForces.Foil _rudder, _board;
    HelmTap _tHull, _tFoils, _tWind, _tHydro;
    Vector3 _heading, _midL;
    Quaternion _axesInBody;
    float _lwl;
    string _stage = "", _dir;
    Reading _out;
    readonly StringBuilder _rep = new StringBuilder(), _table = new StringBuilder();

    static string F(float v, string fmt = "F1") => float.IsNaN(v) || float.IsInfinity(v) ? "" : v.ToString(fmt, Inv);
    static Vector3 Flat(Vector3 v) => Vector3.ProjectOnPlane(v, Vector3.up);
    void Line(string s) { _rep.AppendLine(s); }
    T Tap<T>() where T : HelmTap { var t = GetComponent<T>(); return t != null ? t : gameObject.AddComponent<T>(); }
    Vector3 Lee(int side) => side * Vector3.Cross(Vector3.up, _heading).normalized;

    // ------------------------------------------------------------------ holding

    // Sets heading, heel and horizontal velocity, keeping the height, the pitch and their rates as the physics left them.
    void Pose(Cond c, float pitchDeg)
    {
        Vector3 lee = Lee(c.side);
        float p = pitchDeg * Mathf.Deg2Rad, h = c.heel * Mathf.Deg2Rad, b = c.leeway * Mathf.Deg2Rad;
        Vector3 f = _heading * Mathf.Cos(p) + Vector3.up * Mathf.Sin(p);
        Vector3 up = Vector3.ProjectOnPlane(Vector3.up, f).normalized;
        Vector3 across = Vector3.ProjectOnPlane(lee, f).normalized;
        Quaternion q = Quaternion.LookRotation(f, up * Mathf.Cos(h) + across * Mathf.Sin(h)) * Quaternion.Inverse(_axesInBody);
        Vector3 com = _rb.worldCenterOfMass;
        _rb.rotation = q;
        _rb.position = com - q * _rb.centerOfMass;
        transform.SetPositionAndRotation(_rb.position, _rb.rotation);
        Physics.SyncTransforms();
        Vector3 pitchAxis = Vector3.Cross(_heading, Vector3.up).normalized;
        float vy = _rb.linearVelocity.y;
        _rb.linearVelocity = (_heading * Mathf.Cos(b) + lee * Mathf.Sin(b)) * c.speed + Vector3.up * vy;
        _rb.angularVelocity = pitchAxis * Vector3.Dot(_rb.angularVelocity, pitchAxis) + Vector3.up * (-c.side * c.yawRate * Mathf.Deg2Rad);
    }

    float PitchNow() => Mathf.Asin(Mathf.Clamp(_hull.HullForward.y, -1f, 1f)) * Mathf.Rad2Deg;

    IEnumerator Hold(Cond c)
    {
        float ws = -c.side;                       // + yaw towards the wind (the wind is opposite the leeward side)
        _foils.enabled = c.foils;
        _foils.rudderAngle = -c.helm * ws; _foils.boardUp = 0f;
        _sailor.hike = 0f; _sailor.foreAft = 0f;
        if (c.sail)
        {
            Vector3 from = Quaternion.AngleAxis(sailTwa * ws, Vector3.up) * _heading;
            _weather.SetWind(sailWindKnots * Knot, Mathf.Atan2(-from.z, -from.x) * Mathf.Rad2Deg);
            _rig.sheetMaxAngle = sailSheet;
        }
        else _weather.SetWind(0f, _weather.windDirection);

        _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
        Pose(c, 0f);
        _hull.PlaceAtWaterline();

        float wait = c.sail ? sailSettle : settle, t0 = Time.fixedTime;
        var sum = new float[30]; int n = 0;
        while (Time.fixedTime - t0 < wait + average)
        {
            yield return new WaitForFixedUpdate();
            if (Time.fixedTime - t0 >= wait) { Add(sum, Read(c, ws)); n++; }
            Pose(c, PitchNow());
        }
        _out = Mean(sum, n);
    }

    // the forces of the step just simulated
    Reading Read(Cond c, float ws)
    {
        Vector3 lee = Lee(c.side), windward = -lee;
        float b = c.leeway * Mathf.Deg2Rad;
        Vector3 course = _heading * Mathf.Cos(b) + lee * Mathf.Sin(b);
        Vector3 hull = _tHull.Force + (_tHydro.Force - _tWind.Force);
        Vector3 foils = _tFoils.Force - _tHull.Force;
        Vector3 total = Flat(_tHydro.Force);
        Vector3 com = _tHydro.Com;
        var r = new Reading
        {
            hullSide = Vector3.Dot(Flat(hull), windward), hullDrag = -Vector3.Dot(Flat(hull), course),
            crossM = _tHull.Yaw * ws, munkM = _hydro.HullYawMoment * ws, resM = _hydro.ResistanceYawMoment * ws,
            hullM = (_tHull.Yaw + _tHydro.Yaw - _tWind.Yaw) * ws,
            foilSide = Vector3.Dot(Flat(foils), windward), foilM = (_tFoils.Yaw - _tHull.Yaw) * ws,
            totalSide = Vector3.Dot(total, windward), totalDrag = -Vector3.Dot(total, course), totalM = _tHydro.Yaw * ws,
            comAheadOfMid = Vector3.Dot(com - transform.TransformPoint(_midL), _heading), pitch = PitchNow(),
            yawDampM = _hydro.HullYawDamping * ws
        };
        r.restM = r.hullM - r.crossM - r.munkM - r.resM;
        if (c.foils)
        {
            r.rudderSide = Vector3.Dot(Flat(_rudder.lift + _rudder.drag), windward);
            r.rudderWet = _rudder.wetFraction; r.rudderArea = _rudder.AreaBelow(_rudder.wetFraction);
            r.rudderAttack = Mathf.Abs(Mathf.DeltaAngle(0f, _rudder.angleOfAttackDeg)); r.rudderFlow = _rudder.flowSpeed;
            float FoilM(FoilForces.Foil f) => f == null ? 0f : Vector3.Cross(f.centreOfPressure - com, f.lift + f.drag).y * ws;
            r.rudderM = FoilM(_rudder); r.boardM = FoilM(_board);
            r.boardAttack = _board != null ? Mathf.Abs(Mathf.DeltaAngle(0f, _board.angleOfAttackDeg)) : 0f;
            r.rudderX = Vector3.Dot(_rudder.centreOfPressure - com, _heading);
            r.boardX = _board != null ? Vector3.Dot(_board.centreOfPressure - com, _heading) : 0f;
        }
        if (c.sail)
        {
            Vector3 fs = _cloth.SailForce * _cloth.boatForceScale;
            Vector3 ce = _rig.WingActive ? _rig.WingPoint : _cloth.CentreOfEffort;
            Vector3 mid = transform.TransformPoint(_midL);          // on the centre plane at the waterline, half way along it
            r.drive = Vector3.Dot(fs, _heading); r.sailSide = Vector3.Dot(fs, lee);
            r.ceAhead = Vector3.Dot(ce - mid, _heading); r.ceLee = Vector3.Dot(ce - mid, lee);
            r.ceHeight = ce.y - _hull.WaterLevel;
            r.sailM = r.drive * r.ceLee - r.sailSide * r.ceAhead;   // about that point, + towards the wind
        }
        return r;
    }

    static void Add(float[] s, Reading r)
    {
        float[] v =
        {
            r.hullSide, r.hullDrag, r.hullM, r.crossM, r.munkM, r.resM, r.restM, r.foilSide, r.foilM, r.rudderSide, r.rudderWet, r.rudderArea,
            r.rudderAttack, r.rudderFlow, r.totalSide, r.totalDrag, r.totalM, r.comAheadOfMid, r.pitch, r.drive, r.sailSide, r.ceAhead, r.ceLee, r.ceHeight,
            r.rudderM, r.boardM, r.boardAttack, r.rudderX, r.boardX, r.yawDampM
        };
        for (int i = 0; i < v.Length; i++) s[i] += v[i];
    }

    static Reading Mean(float[] s, int n)
    {
        float k = n > 0 ? 1f / n : float.NaN;
        var r = new Reading
        {
            hullSide = s[0] * k, hullDrag = s[1] * k, hullM = s[2] * k, crossM = s[3] * k, munkM = s[4] * k, resM = s[5] * k, restM = s[6] * k,
            foilSide = s[7] * k, foilM = s[8] * k, rudderSide = s[9] * k, rudderWet = s[10] * k, rudderArea = s[11] * k, rudderAttack = s[12] * k,
            rudderFlow = s[13] * k, totalSide = s[14] * k, totalDrag = s[15] * k, totalM = s[16] * k, comAheadOfMid = s[17] * k, pitch = s[18] * k,
            drive = s[19] * k, sailSide = s[20] * k, ceAhead = s[21] * k, ceLee = s[22] * k, ceHeight = s[23] * k,
            rudderM = s[24] * k, boardM = s[25] * k, boardAttack = s[26] * k, rudderX = s[27] * k, boardX = s[28] * k, yawDampM = s[29] * k
        };
        r.sailM = r.drive * r.ceLee - r.sailSide * r.ceAhead;
        return r;
    }

    void Row(Cond c, Reading r)
    {
        _table.AppendLine(string.Join(",", c.set, F(c.speed, "F3"), F(c.heel, "F0"), F(c.leeway, "F0"), F(c.helm, "F0"), c.side > 0 ? "starboard" : "port",
            F(r.hullSide), F(r.hullDrag), F(r.hullM), F(r.crossM), F(r.munkM), F(r.resM), F(r.restM), F(r.foilSide), F(r.foilM),
            F(r.rudderSide), F(r.rudderWet, "F3"), F(r.rudderArea, "F4"), F(r.rudderAttack, "F2"), F(r.rudderFlow, "F2"),
            F(r.totalSide), F(r.totalDrag), F(r.totalM), F(r.comAheadOfMid, "F3"), F(r.pitch, "F2"),
            F(r.drive), F(r.sailSide), F(r.ceAhead, "F3"), F(r.ceLee, "F3"), F(r.ceHeight, "F3"), F(r.sailM)));
    }

    static string Mirror(string what, float a, float b, string unit)
    {
        bool ok = Mathf.Abs(a - b) <= Mathf.Max(1f, 0.02f * Mathf.Abs(a));
        return $"   mirrored ({what}): {a:F1} and {b:F1} {unit}: {(ok ? "same" : "DIFFERENT")}";
    }

    void Save()
    {
        File.WriteAllText(Path.Combine(_dir, "captive_report.txt"), _rep.ToString());
        File.WriteAllText(Path.Combine(_dir, "captive.csv"), _table.ToString());
    }

    // ------------------------------------------------------------------ run

    IEnumerator Run()
    {
        yield return new WaitForSeconds(0.5f);
        _hull = GetComponent<HullBuoyancy>(); _rb = GetComponent<Rigidbody>();
        _rig = GetComponentInChildren<BoomRig>(true); _cloth = GetComponentInChildren<SailCloth>(true);
        _sailor = GetComponentInChildren<SailorPose>(true); _foils = GetComponent<FoilForces>();
        _weather = WeatherController.Instance; _sea = FindAnyObjectByType<GerstnerWaveController>();
        _hydro = GetComponent<HullHydrodynamics>(); _windage = GetComponent<Windage>(); _controls = GetComponent<BoatControls>();
        if (_foils != null && _foils.foils != null)
            foreach (var f in _foils.foils) if (f != null) { if (f.isRudder) _rudder = f; else _board = f; }
        _dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "BuoyancyTests"));
        Directory.CreateDirectory(_dir);
        if (_rig == null || _cloth == null || _sailor == null || _rudder == null || _hydro == null || _weather == null || _sea == null)
        {
            File.WriteAllText(Path.Combine(_dir, "captive_report.txt"), "HELD-BOAT FORCES: cannot run, a part of the boat or the weather is missing\n");
            yield break;
        }
        _tHull = Tap<HelmTapAfterHull>(); _tFoils = Tap<HelmTapAfterFoils>(); _tWind = Tap<HelmTapAfterWindage>(); _tHydro = Tap<HelmTapAfterHydro>();

        // keep what the editor had
        float oSpeed = _weather.windSpeed, oDir = _weather.windDirection;
        bool oFlatHull = _hull.flatWater, oFlatSea = _sea.forceFlatSea;
        bool oCtl = _controls != null && _controls.enabled, oWindage = _windage != null && _windage.apply, oApply = _cloth.applyToBoat, oFoils = _foils.enabled;
        float oSheet = _rig.sheetMaxAngle, oHike = _sailor.hike, oFore = _sailor.foreAft, oBoard = _foils.boardUp, oRudder = _foils.rudderAngle;
        Vector3 oPos = _rb.position; Quaternion oRot = _rb.rotation;

        if (_controls != null) _controls.enabled = false;
        _hull.flatWater = true; _sea.forceFlatSea = true; _sea.SnapToWeather();
        if (_windage != null) _windage.apply = false;
        _cloth.applyToBoat = false;                 // the sail is read, never allowed to move the held boat
        _rb.isKinematic = false;

        // the hull's own axes, level and at rest, and the middle of its waterline
        _heading = Flat(_hull.HullForward).normalized;
        _axesInBody = Quaternion.Inverse(_rb.rotation) * Quaternion.LookRotation(_hull.HullForward, _hull.HullUp);
        _stage = "Held-boat forces: settling at rest";
        var rest = new Cond { set = "rest", foils = true };
        _midL = Vector3.zero;
        yield return Hold(rest);
        {
            float water = _hull.WaterLevel, lo = float.MaxValue, hi = float.MinValue;
            foreach (var v in _hull.hull.sharedMesh.vertices)
            {
                Vector3 w = _hull.hull.transform.TransformPoint(v);
                if (w.y > water) continue;
                float a = Vector3.Dot(w, _heading); lo = Mathf.Min(lo, a); hi = Mathf.Max(hi, a);
            }
            _lwl = hi - lo;
            Vector3 com = _rb.worldCenterOfMass;
            Vector3 mid = com + _heading * (0.5f * (lo + hi) - Vector3.Dot(com, _heading));
            mid.y = water;
            _midL = transform.InverseTransformPoint(mid);
        }

        Line("HELD-BOAT FORCES  " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "   (diagnostic, nothing is graded)");
        Line($"   boat {_rb.mass:F0} kg, flat water, sailor in the middle, no wind drag on the boat, waterline length {_lwl:F2} m");
        Line("   held: heading, heel, speed, leeway; free: height and pitch.  side forces + = to windward;  moments + = bow towards the wind");
        Line("   references are not this boat unless said: they show size and trend, they do not validate");
        _table.AppendLine("set,speed_ms,heel_deg,leeway_deg,helm_deg,leeward_side,hull_side_N,hull_drag_N,hull_m,hull_cross_m,hull_munk_m,hull_resistance_m,hull_rest_m," +
                          "foil_side_N,foil_m,rudder_side_N,rudder_wet_fraction,rudder_wet_area_m2,rudder_attack_deg,rudder_flow_ms," +
                          "total_side_N,total_drag_N,total_m,com_ahead_of_mid_waterline_m,pitch_deg,sail_drive_N,sail_side_N,ce_ahead_of_mid_m,ce_lee_m,ce_height_m,sail_m");

        // ---------- A: rudder
        Line("");
        Line("A. RUDDER, upright, no leeway, 2.315 m/s.  Finn rudders in a towing tank at the same speed (Persson et al. 2018, other class, larger blade)");
        Line("   angle    sim side N    N per °    Finn N    sim / Finn    wet share of blade    wet area m²");
        float[] angles = { 0f, 1f, 2f, 5f, 10f }, finn = { 0f, 19.4f, 38.8f, 96.9f, 194f };
        float at5 = 0f;
        for (int i = 0; i < angles.Length; i++)
        {
            var c = new Cond { set = "rudder", speed = 2.315f, helm = angles[i], foils = true };
            _stage = $"Held boat A: rudder {angles[i]:F0}°";
            yield return Hold(c); Row(c, _out);
            if (angles[i] == 5f) at5 = _out.rudderSide;
            Line($"   {angles[i],4:F0}°   {_out.rudderSide,10:F1}   {(angles[i] > 0f ? F(_out.rudderSide / angles[i]) : "-"),8}   {(finn[i] > 0f ? F(finn[i]) : "-"),7}   " +
                 $"{(finn[i] > 0f ? F(_out.rudderSide / finn[i], "F2") : "-"),9}   {_out.rudderWet,16:P0}   {_out.rudderArea,14:F3}");
        }
        {
            var c = new Cond { set = "rudder", speed = 2.315f, helm = 5f, side = -1, foils = true };
            yield return Hold(c); Row(c, _out);
            Line(Mirror("5°, other side", at5, _out.rudderSide, "N"));
        }
        Line("   heeled, rudder 5°:  heel    sim side N    wet share    wet area m²");
        foreach (float heel in new[] { 10f, 20f, 30f })
        {
            var c = new Cond { set = "rudder", speed = 2.315f, heel = heel, helm = 5f, foils = true };
            _stage = $"Held boat A: rudder 5°, heel {heel:F0}°";
            yield return Hold(c); Row(c, _out);
            Line($"                        {heel,4:F0}°   {_out.rudderSide,10:F1}   {_out.rudderWet,9:P0}   {_out.rudderArea,12:F3}");
        }
        Save();

        // ---------- B: bare hull
        Line("");
        Line("B. BARE HULL (foils off).  Day (2017): the hull's turning moment at leeway, a formula the sim also uses, so agreement checks the code only");
        Line("   speed  heel  leeway   side N   drag N   moment N·m = cross-flow + side force & Munk + resistance + rest     Day N·m");
        var hullCases = new List<Cond>();
        foreach (float heel in new[] { 0f, 10f, 20f, 30f })
            foreach (float lw in new[] { 0f, 4f }) hullCases.Add(new Cond { set = "hull", speed = 2.5f, heel = heel, leeway = lw });
        hullCases.Add(new Cond { set = "hull", speed = 2f, heel = 20f });
        hullCases.Add(new Cond { set = "hull", speed = 3f, heel = 20f });
        hullCases.Add(new Cond { set = "hull", speed = 2.5f, heel = 20f, leeway = 4f, side = -1 });
        float hull204 = 0f;
        foreach (var c in hullCases)
        {
            _stage = $"Held boat B: hull, {c.speed:F1} m/s, heel {c.heel:F0}°, leeway {c.leeway:F0}°";
            yield return Hold(c); Row(c, _out);
            if (c.side < 0) { Line(Mirror("heel 20°, leeway 4°, moment", hull204, _out.hullM, "N·m")); continue; }
            if (c.speed == 2.5f && c.heel == 20f && c.leeway == 4f) hull204 = _out.hullM;
            float day = 0.5f * Mathf.PI * _hull.WaterDensity * c.speed * c.speed * Mathf.Sin(c.leeway * Mathf.Deg2Rad) * Mathf.Cos(c.leeway * Mathf.Deg2Rad)
                        * HullHydrodynamics.DayYawVolume(_rb.mass, c.heel);
            Line($"   {c.speed,5:F1}  {c.heel,3:F0}°  {c.leeway,5:F0}°  {_out.hullSide,7:F1}  {_out.hullDrag,7:F1}   {_out.hullM,10:F1} = {_out.crossM,8:F1} + {_out.munkM,10:F1} + {_out.resM,8:F1} + {_out.restM,5:F1}     {day,6:F1}");
        }
        Line("   at no leeway, whatever moment is left is the sim's whole moment from heel alone (measured keel yachts have one besides the resistance's)");
        Save();

        // ---------- C: hull and foils
        Line("");
        Line("C. HULL + CENTREBOARD + RUDDER centred, 2.5 m/s.  Where the water's side force acts, ahead of the middle of the waterline");
        Line("   470 dinghy in a towing tank, upright (Masuyama and Ogihara 2020, read from figures): 0.050 lengths at 4° leeway, 0.017 at 10°");
        Line("   heel  leeway   side N    hull      foils    moment about CoM    ahead of mid-waterline: m    lengths    470");
        var wet = new[]
        {
            new Cond { set = "foils", speed = 2.5f, leeway = 4f, foils = true }, new Cond { set = "foils", speed = 2.5f, leeway = 10f, foils = true },
            new Cond { set = "foils", speed = 2.5f, heel = 20f, leeway = 4f, foils = true }, new Cond { set = "foils", speed = 2.5f, leeway = 4f, side = -1, foils = true }
        };
        float side4 = 0f;
        foreach (var c in wet)
        {
            _stage = $"Held boat C: hull and foils, heel {c.heel:F0}°, leeway {c.leeway:F0}°";
            yield return Hold(c); Row(c, _out);
            if (c.side < 0) { Line(Mirror("upright, leeway 4°, side force", side4, _out.totalSide, "N")); continue; }
            if (c.heel == 0f && c.leeway == 4f) side4 = _out.totalSide;
            float ahead = Mathf.Abs(_out.totalSide) > 5f ? _out.totalM / _out.totalSide + _out.comAheadOfMid : float.NaN;
            string other = c.heel > 0f ? "-" : c.leeway == 4f ? "0.050" : "0.017";
            Line($"   {c.heel,3:F0}°  {c.leeway,5:F0}°  {_out.totalSide,7:F0}  {_out.hullSide,6:F0}  {_out.foilSide,9:F0}   {_out.totalM,16:F1}   {F(ahead, "F3"),27}   {F(ahead / _lwl, "F3"),8}   {other,6}");
        }
        Save();

        // ---------- D: sail against heel
        Line("");
        Line($"D. SAIL against heel: {sailWindKnots:F0} kn at 10 m, {sailTwa:F0}° off the bow, boat {sailSpeed:F1} m/s straight, sheet {sailSheet:F0}°.  About the middle of the waterline");
        Line("   heel    drive N   side N   force acts: ahead m, leeward m, height m    moment N·m    rise from upright    drive x upright height x sin(heel)    ratio");
        Reading upright = default;
        float m20 = 0f;
        var sail = new[]
        {
            new Cond { set = "sail", speed = sailSpeed, sail = true }, new Cond { set = "sail", speed = sailSpeed, heel = 10f, sail = true },
            new Cond { set = "sail", speed = sailSpeed, heel = 20f, sail = true }, new Cond { set = "sail", speed = sailSpeed, heel = 30f, sail = true },
            new Cond { set = "sail", speed = sailSpeed, heel = 20f, side = -1, sail = true }
        };
        foreach (var c in sail)
        {
            _stage = $"Held boat D: sail, heel {c.heel:F0}°";
            yield return Hold(c); Row(c, _out);
            if (c.side < 0) { Line(Mirror("heel 20°, moment", m20, _out.sailM, "N·m")); continue; }
            if (c.heel == 0f) upright = _out;
            if (c.heel == 20f) m20 = _out.sailM;
            float rise = _out.sailM - upright.sailM, simple = _out.drive * upright.ceHeight * Mathf.Sin(c.heel * Mathf.Deg2Rad);
            Line($"   {c.heel,3:F0}°  {_out.drive,9:F0}  {_out.sailSide,7:F0}   {_out.ceAhead,18:F2}, {_out.ceLee,8:F2}, {_out.ceHeight,8:F2}   {_out.sailM,10:F0}   " +
                 $"{(c.heel > 0f ? F(rise, "F0") : "-"),17}   {(c.heel > 0f ? F(simple, "F0") : "-"),34}   {(c.heel > 0f ? F(rise / simple, "F2") : "-"),6}");
        }
        Line("   the rise also holds what heel does to the side force's lever and to the force itself; a ratio near 1 means those are small");
        Save();

        // ---------- E: turning
        Line("");
        Line("E. TURNING, upright, board down, rudder centred, no leeway at the centre of mass: the boat is held at a speed and turned at a");
        Line("   steady rate, as on a rotating arm.  Moments + = bow towards the wind, so a moment that resists the turn is negative.");
        Line("   Check of the code: the rudder's flow angle should be atan(rate x its distance aft / speed), the turn's own sideways flow there.");
        float iYaw = 0f;
        {
            Quaternion q = _rb.rotation * _rb.inertiaTensorRotation; Vector3 I = _rb.inertiaTensor;
            for (int k = 0; k < 3; k++) { float d = Vector3.Dot(q * (k == 0 ? Vector3.right : k == 1 ? Vector3.up : Vector3.forward), Vector3.up); iYaw += I[k] * d * d; }
        }
        float iAdd = _hydro.YawAddedInertia;
        Line($"   yaw inertia: boat {iYaw:F0} kg·m² + hull added {iAdd:F0} kg·m² (the foils' added mass not included)");
        Line("   speed  rate   moment N·m = rudder + board + hull cross-flow + Munk + resistance + hull turning + rest   rudder angle: sim / geometry   board   N_r N·m·s   time constant s");
        var turns = new[]
        {
            new Cond { set = "turn", speed = 2.5f, yawRate = 5f, foils = true }, new Cond { set = "turn", speed = 2.5f, yawRate = 15f, foils = true },
            new Cond { set = "turn", speed = 2.5f, yawRate = 30f, foils = true },
            new Cond { set = "turn", speed = 1f, yawRate = 5f, foils = true }, new Cond { set = "turn", speed = 1f, yawRate = 15f, foils = true },
            new Cond { set = "turn", speed = 0.3f, yawRate = 15f, foils = true },
            new Cond { set = "turn", speed = 2.5f, yawRate = 15f },
            new Cond { set = "turn", speed = 2.5f, yawRate = 15f, side = -1, foils = true }
        };
        float t15 = 0f;
        foreach (var c in turns)
        {
            _stage = $"Held boat E: turning {c.yawRate:F0}°/s at {c.speed:F1} m/s{(c.foils ? "" : ", foils off")}";
            yield return Hold(c); Row(c, _out);
            if (c.side < 0) { Line(Mirror("2.5 m/s, 15°/s, moment", t15, _out.totalM, "N·m")); continue; }
            if (c.foils && c.speed == 2.5f && c.yawRate == 15f) t15 = _out.totalM;
            float r = c.yawRate * Mathf.Deg2Rad;
            float geo = Mathf.Atan2(r * Mathf.Abs(_out.rudderX), c.speed) * Mathf.Rad2Deg;
            float nr = -_out.totalM / r, tau = nr > 1e-3f ? (iYaw + iAdd) / nr : float.NaN;
            Line($"   {c.speed,4:F1}  {c.yawRate,3:F0}°/s  {_out.totalM,8:F0} = {_out.rudderM,6:F0} + {_out.boardM,5:F0} + {_out.crossM,6:F0} + {_out.munkM,6:F0} + {_out.resM,5:F0} + {_out.yawDampM,6:F0} + " +
                 $"{_out.totalM - _out.rudderM - _out.boardM - _out.crossM - _out.munkM - _out.resM - _out.yawDampM,5:F0}{(c.foils ? "" : "  (foils off)")}" +
                 $"   {(c.foils ? $"{_out.rudderAttack,5:F1}° / {geo,5:F1}°" : "      -      "),16}   {(c.foils ? F(_out.boardAttack) + "°" : "-"),6}   {nr,8:F0}   {F(tau, "F2"),6}");
        }
        Line($"   rudder centre of pressure {Mathf.Abs(_out.rudderX):F2} m behind the centre of mass, board {_out.boardX:+0.00;-0.00} m ahead (last case)");
        Line("   time constant = (inertia + added inertia) / N_r: how fast a turn dies out with the rudder centred, if the moment grew in step with the rate");

        Save();
        Debug.Log(_rep.ToString());

        // back to what the editor had
        _weather.SetWind(oSpeed, oDir);
        _hull.flatWater = oFlatHull; _sea.forceFlatSea = oFlatSea; _sea.SnapToWeather();
        if (_windage != null) _windage.apply = oWindage;
        _cloth.applyToBoat = oApply; _foils.enabled = oFoils;
        _rig.sheetMaxAngle = oSheet; _sailor.hike = oHike; _sailor.foreAft = oFore; _foils.boardUp = oBoard; _foils.rudderAngle = oRudder;
        _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
        _rb.position = oPos; _rb.rotation = oRot; transform.SetPositionAndRotation(oPos, oRot); Physics.SyncTransforms();
        _hull.PlaceAtWaterline();
        if (_controls != null) _controls.enabled = oCtl;
        _stage = "Held-boat forces done: BuoyancyTests/captive_report.txt";
    }

    void OnGUI()
    {
        if (string.IsNullOrEmpty(_stage)) return;
        GUI.Label(new Rect(10, Screen.height - 30, 900, 24), _stage);
    }
}
