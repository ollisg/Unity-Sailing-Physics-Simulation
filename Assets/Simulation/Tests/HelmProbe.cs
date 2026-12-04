using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Diagnostic, not graded: what turns the boat, and can the rudder hold it, at 14 kn of wind on flat water.
/// Run: Tools > Boat > Tests > Run Helm Probe (diagnostic), or put a line in BuoyancyTests/run_helm.flag and press Play.
/// About 5 min. Output: BuoyancyTests/helm_report.txt, helm.csv (one line per steady case), helm_series.csv.
///
/// Steady cases: an automatic sailor holds a heading (not a track) to the true wind and, by hiking, a heel angle; it eases
/// the sheet only if full hiking cannot hold that heel. After it settles, the yaw moment of each part about the centre of
/// mass is averaged, + = turning the bow towards the wind. Then, in some cases, a manoeuvre from that state: the rudder
/// put over to bear away at 60°/s (to 30°), with or without easing the sheet at 30°/s, or the
/// rudder let go (it centres at 45°/s). Last, starts from nearly stopped close to the wind.
///
/// The moments are read from the Rigidbody's accumulated torque between the scripts (HelmTap*, by execution order), so
/// every force counts, not only those a part reports:
///   sail          the wing model's force at its centre of effort (worked out here; SailCloth applies it)
///   hull cross    HullBuoyancy: cross-flow drag on the hull columns          (tap after HullBuoyancy - sail)
///   board, rudder FoilForces (worked out here from each foil's force and centre of pressure; their sum is checked
///                 against the taps)
///   windage       Windage: hull topsides, mast, sailor
///   hull hydro    HullHydrodynamics: side force and Munk moment at leeway (its own HullYawMoment is also shown), the
///                 resistance acting at the centre of the displaced water (also shown), plus the part of its pitch and
///                 roll couples that points up when the boat heels
///   other         added-mass correction (AddedMass) and the rig in the water (RigWaterContact)
/// </summary>
[DisallowMultipleComponent]
public class HelmProbe : MonoBehaviour
{
    public const string RequestKey = "HelmProbe.RunOnce";
    const float Knot = 0.514444f;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    [Min(3f)] public float windKnots = 14f;
    [Min(2f)] public float settle = 10f;
    [Min(1f)] public float average = 4f;
    [Min(2f)] public float manoeuvreTime = 10f;
    [Tooltip("Keyboard rates (Boat Controls): rudder over, rudder back to the middle when let go, sheet.")]
    public float rudderRate = 60f, rudderReturn = 45f, sheetRate = 30f, maxRudder = 30f;

    enum Move { None, LetGo, BearAway, BearAwayEase, Irons, IronsEased, Weathercock, Recover }

    class Case
    {
        public string name;
        public float twa, heel, sheet, flat = 1f, twist = 0f;
        public Move move;
        public float rudder = 30f;      // rudder angle used in the manoeuvre
        public bool noBend, noMunk;     // mast bend off, hull yaw moment not topped up to Day's
        // the assumption sweeps change one of these (NaN = leave it)
        public string variant;
        public float centreAft = float.NaN, rake = float.NaN, downwash = float.NaN, inflow = float.NaN;
        public bool allWet;
    }

    static readonly Case[] Cases =
    {
        new Case { name = "45°, flat boat, then rudder let go", twa = 45f, heel = 0f, sheet = 8f, move = Move.LetGo },
        new Case { name = "45°, heel 10°, then bear away: rudder 30°", twa = 45f, heel = 10f, sheet = 8f, move = Move.BearAway },
        new Case { name = "45°, heel 10°, then bear away: rudder 30° and ease", twa = 45f, heel = 10f, sheet = 8f, move = Move.BearAwayEase },
        new Case { name = "45°, heel 20°, then bear away: rudder 30°", twa = 45f, heel = 20f, sheet = 8f, move = Move.BearAway },
        new Case { name = "45°, heel 20°, then bear away: rudder 30° and ease", twa = 45f, heel = 20f, sheet = 8f, move = Move.BearAwayEase },
        new Case { name = "45°, heel 30°, then rudder let go", twa = 45f, heel = 30f, sheet = 8f, move = Move.LetGo },
        new Case { name = "45°, heel 30°, then bear away: rudder 30° and ease", twa = 45f, heel = 30f, sheet = 8f, move = Move.BearAwayEase },
        new Case { name = "45°, heel 10°, Flat 0.6, Twist 0.3", twa = 45f, heel = 10f, sheet = 8f, flat = 0.6f, twist = 0.3f },
        new Case { name = "70°, flat boat", twa = 70f, heel = 0f, sheet = 25f },
        new Case { name = "70°, heel 20°, then bear away: rudder 30°", twa = 70f, heel = 20f, sheet = 25f, move = Move.BearAway },
        new Case { name = "nearly stopped at 20°, sheet 15°: rudder 30° to bear away", twa = 20f, sheet = 15f, move = Move.Irons },
        new Case { name = "nearly stopped at 20°, sheet let right out: rudder 30° to bear away", twa = 20f, sheet = 15f, move = Move.IronsEased },
        new Case { name = "nearly stopped at 50°, sheet 15°, rudder in the middle", twa = 50f, sheet = 15f, move = Move.Weathercock },
    };

    // Run 2 (Tools > Boat > Tests > Run Helm Probe, slow-boat variants; or "2" in run_helm.flag): the stuck state near the
    // wind with less rudder, a way out of it, and the same states with two assumed parts of the model switched off.
    static readonly Case[] Cases2 =
    {
        new Case { name = "nearly stopped at 20°, sheet 15°: rudder 10° to bear away", twa = 20f, sheet = 15f, move = Move.Irons, rudder = 10f },
        new Case { name = "nearly stopped at 20°: sheet out, rudder 10°, sheet in to 25° from 60° to the wind", twa = 20f, sheet = 15f, move = Move.Recover, rudder = 10f },
        new Case { name = "nearly stopped at 20°: sheet out, rudder 30°, sheet in to 25° from 60° to the wind", twa = 20f, sheet = 15f, move = Move.Recover, rudder = 30f },
        new Case { name = "nearly stopped at 50°, sheet 15°, rudder in the middle, no mast bend", twa = 50f, sheet = 15f, move = Move.Weathercock, noBend = true },
        new Case { name = "nearly stopped at 50°, sheet 15°, rudder in the middle, no Munk top-up", twa = 50f, sheet = 15f, move = Move.Weathercock, noMunk = true },
        new Case { name = "nearly stopped at 20°, sheet 15°: rudder 10°, no mast bend", twa = 20f, sheet = 15f, move = Move.Irons, rudder = 10f, noBend = true },
        new Case { name = "45°, heel 20°, no mast bend", twa = 45f, heel = 20f, sheet = 8f, noBend = true },
    };

    // Run 3 (Tools > Boat > Tests > Run Helm Probe, assumption sweeps; or "3" in run_helm.flag): three steady states,
    // each sailed with one assumption of the model changed at a time.
    static Case[] Sweeps()
    {
        var bases = new[]
        {
            new Case { name = "45°, flat boat", twa = 45f, heel = 0f, sheet = 8f },
            new Case { name = "45°, heel 10°", twa = 45f, heel = 10f, sheet = 8f },
            new Case { name = "70°, flat boat", twa = 70f, heel = 0f, sheet = 25f },
        };
        var list = new System.Collections.Generic.List<Case>();
        foreach (var b in bases)
        {
            Case Make(string v) => new Case { name = b.name + ": " + v, twa = b.twa, heel = b.heel, sheet = b.sheet, variant = v };
            list.Add(Make("as it is"));
            var c = Make("force at 27 % of the foot"); c.centreAft = 0.27f; list.Add(c);
            c = Make("force at 39 % of the foot"); c.centreAft = 0.39f; list.Add(c);
            c = Make("no mast bend"); c.rake = 0f; list.Add(c);
            c = Make("mast rake 7.6°"); c.rake = 7.6f; list.Add(c);
            c = Make("mast rake 13.6°"); c.rake = 13.6f; list.Add(c);
            c = Make("no downwash on the rudder"); c.downwash = 0f; list.Add(c);
            c = Make("full downwash"); c.downwash = 1f; list.Add(c);
            c = Make("rudder meets 90 % of the flow"); c.inflow = 0.9f; list.Add(c);
            c = Make("whole rudder under water"); c.allWet = true; list.Add(c);
        }
        return list.ToArray();
    }

    // ------------------------------------------------------------------ start

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        int req = PlayerPrefs.GetInt(RequestKey, 0);
        string flag = Path.Combine(Application.dataPath, "..", "BuoyancyTests", "run_helm.flag");
        if (req <= 0 && File.Exists(flag)) { string s = File.ReadAllText(flag).Trim(); req = s == "3" ? 3 : s == "2" ? 2 : 1; File.Delete(flag); }
        if (req <= 0) return;
        PlayerPrefs.DeleteKey(RequestKey); PlayerPrefs.Save();
        var h = FindAnyObjectByType<HullBuoyancy>(FindObjectsInactive.Include);
        if (h == null) { Debug.LogError("HelmProbe: no HullBuoyancy in the scene."); return; }
        var p = h.GetComponent<HelmProbe>(); if (p == null) p = h.gameObject.AddComponent<HelmProbe>();
        p.StartCoroutine(p.Run(req == 3 ? Sweeps() : req == 2 ? Cases2 : Cases));
    }

    // ------------------------------------------------------------------ parts

    HullBuoyancy _hull; Rigidbody _rb; BoomRig _rig; SailCloth _cloth; SailorPose _sailor; FoilForces _foils;
    WeatherController _weather; GerstnerWaveController _sea; HullHydrodynamics _hydro; Windage _windage;
    BoatControls _controls; BoatMassModel _mass;
    FoilForces.Foil _rudder, _board;
    HelmTap _tHull, _tFoils, _tWind, _tHydro, _tAll;
    string _stage = "";
    readonly StringBuilder _rep = new StringBuilder(), _table = new StringBuilder(), _series = new StringBuilder();

    static string F(float v, string fmt = "F1") => float.IsNaN(v) ? "" : v.ToString(fmt, Inv);
    static Vector3 Flat(Vector3 v) => Vector3.ProjectOnPlane(v, Vector3.up);
    void Line(string s) { _rep.AppendLine(s); }

    T Tap<T>() where T : HelmTap { var t = GetComponent<T>(); return t != null ? t : gameObject.AddComponent<T>(); }

    // ------------------------------------------------------------------ one step's moments

    struct Moments
    {
        public float sail, cross, board, rudder, windage, hydro, hydroOwn, hydroDrag, other, total, tapCheck;
        public static Moments operator +(Moments a, Moments b) => new Moments
        {
            sail = a.sail + b.sail, cross = a.cross + b.cross, board = a.board + b.board, rudder = a.rudder + b.rudder,
            windage = a.windage + b.windage, hydro = a.hydro + b.hydro, hydroOwn = a.hydroOwn + b.hydroOwn,
            hydroDrag = a.hydroDrag + b.hydroDrag, other = a.other + b.other,
            total = a.total + b.total, tapCheck = a.tapCheck + b.tapCheck
        };
        public Moments Times(float k) => new Moments
        {
            sail = sail * k, cross = cross * k, board = board * k, rudder = rudder * k, windage = windage * k, hydro = hydro * k,
            hydroOwn = hydroOwn * k, hydroDrag = hydroDrag * k, other = other * k, total = total * k, tapCheck = tapCheck * k
        };
    }

    // The moments of the step that has just been simulated, about the centre of mass, + = bow towards the wind ('ws').
    Moments Read(float ws)
    {
        Vector3 com = _tAll.Com;          // the forces and their points are from before the step, so the centre of mass is too
        Vector3 fSail = _cloth.SailForce * _cloth.boatForceScale;
        Vector3 sailPoint = _rig.WingActive ? _rig.WingPoint : _cloth.CentreOfEffort;
        Vector3 fR = _rudder.lift + _rudder.drag, fB = _board.lift + _board.drag;
        var m = new Moments();
        m.sail = Vector3.Cross(sailPoint - com, fSail).y;
        m.rudder = fR == Vector3.zero ? 0f : Vector3.Cross(_rudder.centreOfPressure - com, fR).y;
        m.board = fB == Vector3.zero ? 0f : Vector3.Cross(_board.centreOfPressure - com, fB).y;
        m.cross = _tHull.Yaw - m.sail;
        float foils = _tFoils.Yaw - _tHull.Yaw;
        m.tapCheck = foils - m.rudder - m.board;
        m.windage = _tWind.Yaw - _tFoils.Yaw;
        m.hydro = _tHydro.Yaw - _tWind.Yaw;
        m.hydroOwn = _hydro.HullYawMoment;
        m.hydroDrag = _hydro.ResistanceYawMoment;
        m.other = _tAll.Yaw - _tHydro.Yaw;
        m.total = _tAll.Yaw;
        return m.Times(ws);
    }

    // ------------------------------------------------------------------ run

    IEnumerator Run(Case[] Cases)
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
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "BuoyancyTests"));
        bool sweep = Cases.Length > 0 && Cases[0].variant != null;
        string tag = sweep ? "helm3" : Cases == Cases2 ? "helm2" : "helm";
        var summary = new System.Collections.Generic.List<(string name, string variant, float helm, float low, float high, float speed, float heel, float sail)>();
        Directory.CreateDirectory(dir);
        if (_rig == null || _cloth == null || _sailor == null || _rudder == null || _board == null || _hydro == null || _weather == null || _sea == null)
        {
            File.WriteAllText(Path.Combine(dir, tag + "_report.txt"), "HELM PROBE: cannot run, a part of the boat or the weather is missing\n");
            yield break;
        }
        _tHull = Tap<HelmTapAfterHull>(); _tFoils = Tap<HelmTapAfterFoils>(); _tWind = Tap<HelmTapAfterWindage>();
        _tHydro = Tap<HelmTapAfterHydro>(); _tAll = Tap<HelmTapAfterAll>();

        // keep what the editor had
        float oSpeed = _weather.windSpeed, oDir = _weather.windDirection;
        bool oFlatHull = _hull.flatWater, oFlatSea = _sea.forceFlatSea, oKin = _rb.isKinematic, oCtl = _controls != null && _controls.enabled;
        bool oWindage = _windage != null && _windage.apply;
        float oSheet = _rig.sheetMaxAngle, oHike = _sailor.hike, oFore = _sailor.foreAft, oBoard = _foils.boardUp, oRudder = _foils.rudderAngle;
        float oFlat = _rig.wing.flat, oTwist = _rig.wing.twist, oInertia = _mass != null ? _mass.inertiaScale : 1f;
        float oBend = _rig.wing.bentRakeDeg; bool oMunk = _hydro.dayYawMoment;
        float oAft = _rig.wing.centreAft, oDownwash = _foils.downwash, oInflow = _foils.rudderInflow;

        if (_controls != null) _controls.enabled = false;
        _hull.flatWater = true; _sea.forceFlatSea = true; _sea.SnapToWeather();
        if (_windage != null) _windage.apply = true;
        if (_mass != null) _mass.inertiaScale = 1f;
        _rb.isKinematic = false; _sailor.foreAft = 0f; _foils.boardUp = 0f;

        float tws = windKnots * Knot;
        Line("HELM PROBE  " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "   (diagnostic, nothing is graded)");
        Line($"   wind {windKnots:F0} kn at 10 m{(_weather.windGradient ? ", weaker towards the water" : ", same at every height")}, flat water, boat {_rb.mass:F0} kg, " +
             $"board down, wind drag {(_windage != null && _windage.apply ? "on" : "off")}, sail from the {(_rig.WingActive ? "wing model" : "cloth")}");
        Line($"   steady: heading held (not the track), heel held by hiking, sheet eased only when full hiking is not enough; {settle:F0} s to settle, {average:F0} s average");
        Line($"   moments about the centre of mass, N·m, + = bow towards the wind; 'helm' = rudder angle that bears away (+ = weather helm)");
        Line($"   manoeuvres: rudder at {rudderRate:F0}°/s to {maxRudder:F0}°, sheet at {sheetRate:F0}°/s, let go = rudder back at {rudderReturn:F0}°/s; {manoeuvreTime:F0} s");
        _table.AppendLine("case,name,twa_deg,heel_target_deg,heel_deg,hike,sheet_deg,flat,twist,speed_kn,leeway_deg,helm_deg,rudder_attack_deg," +
                          "sail_side_N,sail_drive_N,sail_ce_fwd_m,sail_ce_lee_m,board_cp_fwd_m,rudder_cp_fwd_m,bend_aft_m," +
                          "m_sail,m_hull_cross,m_board,m_rudder,m_windage,m_hull_hydro,m_hull_hydro_own,m_hull_resistance,m_other,m_total,tap_check,rudder_stall_moment_Nm," +
                          "move,move_turned_deg,move_t90_s,move_min_twa_deg,move_max_twa_deg,move_end_twa_deg,move_end_speed_kn,move_max_heel_deg");
        _series.AppendLine("case,t,twa_deg,speed_kn,forward_kn,yaw_rate_deg_s,heel_deg,hike,sheet_deg,helm_deg,rudder_attack_deg," +
                           "m_sail,m_hull_cross,m_board,m_rudder,m_windage,m_hull_hydro,m_other,m_total," +
                           "rudder_wet_fraction,rudder_wet_area_m2,rudder_wet_aspect,rudder_flow_ms,rudder_downwash_deg,apparent_wind_ms,apparent_wind_deg,sail_attack_deg,boom_deg," +
                           "sail_side_N,sail_drive_N,sail_ce_fwd_m,sail_ce_lee_m,resistance_N,m_resistance,resistance_lee_m,rudder_integrator_deg,hike_integrator,sheet_ease_deg,tap_check");

        for (int i = 0; i < Cases.Length; i++)
        {
            Case c = Cases[i];
            int id = i + 1;
            _stage = $"Helm probe {id}/{Cases.Length}: {c.name}";
            bool slowStart = c.move == Move.Irons || c.move == Move.IronsEased || c.move == Move.Weathercock || c.move == Move.Recover;

            // the wind comes from 'twa' to starboard of where the bow points now
            Vector3 now = Flat(_hull.HullForward).normalized;
            Vector3 from = Quaternion.AngleAxis(c.twa, Vector3.up) * now;
            _weather.SetWind(tws, Mathf.Atan2(-from.z, -from.x) * Mathf.Rad2Deg);
            Vector3 course = Quaternion.AngleAxis(-c.twa, Vector3.up) * from;
            _sailor.hike = 0f; _foils.rudderAngle = 0f; _foils.boardUp = 0f;
            _rig.wing.flat = c.flat; _rig.wing.twist = c.twist;
            _rig.sheetMaxAngle = c.sheet;
            _rig.wing.bentRakeDeg = c.noBend ? 0f : float.IsNaN(c.rake) ? oBend : c.rake; _hydro.dayYawMoment = !c.noMunk && oMunk;
            _rig.wing.centreAft = float.IsNaN(c.centreAft) ? oAft : c.centreAft;
            _foils.downwash = float.IsNaN(c.downwash) ? oDownwash : c.downwash;
            _foils.rudderInflow = float.IsNaN(c.inflow) ? oInflow : c.inflow;
            _foils.rudderAllWet = c.allWet;
            PutOnCourse(course, (slowStart ? 0.4f : 4.5f) * Knot);

            float trim = 0f, hikeI = 0f, ease = 0f;
            var sum = new Moments(); int n = 0;
            float sHeel = 0f, sHike = 0f, sSheet = 0f, sSpeed = 0f, sLee = 0f, sHelm = 0f, sAtt = 0f, sSide = 0f, sDrive = 0f;
            float sCeF = 0f, sCeL = 0f, sBoardF = 0f, sRudF = 0f, sStall = 0f, sBend = 0f;
            float t0 = Time.fixedTime;
            float steadyEnd = slowStart ? 0f : settle + average;
            float slowTime = c.move == Move.Recover ? 20f : 12f;
            float end = steadyEnd + (c.move == Move.None ? 0f : slowStart ? slowTime : manoeuvreTime);
            float helmLow = float.MaxValue, helmHigh = float.MinValue;
            float moveTurned = float.NaN, t90 = float.NaN, minTwa = float.MaxValue, maxTwa = float.MinValue, endTwa = float.NaN, endSpeed = float.NaN, maxHeel = 0f;
            float twaAtMove = float.NaN, holdHike = 0f;
            bool recovering = false;
            int step = 0;

            while (true)
            {
                yield return new WaitForFixedUpdate();
                float dt = Time.fixedDeltaTime, t = Time.fixedTime - t0;
                Vector3 f = Flat(_hull.HullForward).normalized, v = Flat(_rb.linearVelocity);
                float u = Vector3.Dot(v, f);
                float ws = Mathf.Sign(Vector3.SignedAngle(f, from, Vector3.up));   // + yaw towards the wind
                float twa = Mathf.Abs(Vector3.SignedAngle(f, from, Vector3.up));    // 0 = head to wind
                float yaw = _rb.angularVelocity.y * Mathf.Rad2Deg * ws;            // + = turning towards the wind
                Vector3 lee = Vector3.Cross(Vector3.up, f).normalized;
                if (Vector3.Dot(lee, -from) < 0f) lee = -lee;
                float heel = Mathf.Asin(Mathf.Clamp(Vector3.Dot(_hull.HullUp, lee), -1f, 1f)) * Mathf.Rad2Deg;   // + to leeward
                float side = Vector3.Dot(lee, Vector3.Cross(Vector3.up, f)) > 0f ? 1f : -1f;                 // HeelDeg = -side · heel
                var m = Read(ws);
                float helm = -_foils.rudderAngle * ws;                                // + = rudder bearing away
                bool moving = t >= steadyEnd;

                // ---------- the sailor
                if (!moving)
                {
                    float err = Vector3.SignedAngle(f, course, Vector3.up);
                    if (Mathf.Abs(err) < 15f) trim = Mathf.Clamp(trim + 0.5f * err * dt, -maxRudder, maxRudder);
                    _foils.rudderAngle = Mathf.MoveTowards(_foils.rudderAngle,
                        Mathf.Clamp(0.8f * err + trim - 0.05f * _rb.angularVelocity.y * Mathf.Rad2Deg, -maxRudder, maxRudder), rudderRate * dt);
                    float heelError = _hull.HeelDeg + side * c.heel;
                    hikeI = Mathf.Clamp(hikeI - 0.02f * heelError * dt, -1f, 1f);
                    _sailor.hike = Mathf.Clamp(-0.04f * heelError + hikeI, -1f, 1f);
                    ease = Mathf.Clamp(ease + 1.0f * (heel - c.heel - 3f) * dt, 0f, 60f);
                    _rig.sheetMaxAngle = Mathf.MoveTowards(_rig.sheetMaxAngle, Mathf.Min(c.sheet + ease, 90f), sheetRate * dt);
                    holdHike = _sailor.hike;
                }
                else
                {
                    if (float.IsNaN(twaAtMove)) twaAtMove = twa;
                    float bearAway = -ws * c.rudder * (u < -0.15f ? -1f : 1f);         // a sailor reverses the tiller going backwards
                    switch (c.move)
                    {
                        case Move.LetGo:
                            _foils.rudderAngle = Mathf.MoveTowards(_foils.rudderAngle, 0f, rudderReturn * dt);
                            break;
                        case Move.BearAway:
                        case Move.Irons:
                            _foils.rudderAngle = Mathf.MoveTowards(_foils.rudderAngle, bearAway, rudderRate * dt);
                            break;
                        case Move.BearAwayEase:
                            _foils.rudderAngle = Mathf.MoveTowards(_foils.rudderAngle, bearAway, rudderRate * dt);
                            _rig.sheetMaxAngle = Mathf.MoveTowards(_rig.sheetMaxAngle, 60f, sheetRate * dt);
                            break;
                        case Move.IronsEased:
                            _foils.rudderAngle = Mathf.MoveTowards(_foils.rudderAngle, bearAway, rudderRate * dt);
                            _rig.sheetMaxAngle = 90f;
                            break;
                        case Move.Weathercock:
                            _foils.rudderAngle = 0f;
                            break;
                        case Move.Recover:
                            // sheet right out and bear away; once 60° off the wind, the rudder back to the middle and the sheet in
                            if (twa >= 60f) recovering = true;
                            _foils.rudderAngle = Mathf.MoveTowards(_foils.rudderAngle, recovering ? 0f : bearAway, rudderRate * dt);
                            _rig.sheetMaxAngle = recovering ? Mathf.MoveTowards(_rig.sheetMaxAngle, 25f, sheetRate * dt) : 90f;
                            break;
                    }
                    // weight: held where it was while sailing, except from a standstill, where the sailor keeps the boat level
                    if (slowStart)
                    {
                        float heelError = _hull.HeelDeg;
                        hikeI = Mathf.Clamp(hikeI - 0.02f * heelError * dt, -1f, 1f);
                        _sailor.hike = Mathf.Clamp(-0.04f * heelError + hikeI, -1f, 1f);
                    }
                    else _sailor.hike = holdHike;

                    minTwa = Mathf.Min(minTwa, twa); maxTwa = Mathf.Max(maxTwa, twa);
                    maxHeel = Mathf.Max(maxHeel, Mathf.Abs(heel));
                    if (float.IsNaN(t90) && twa >= 90f) t90 = t - steadyEnd;
                    endTwa = twa; endSpeed = v.magnitude / Knot;
                }

                if (!moving && t >= settle)
                {
                    sum = sum + m; n++;
                    helmLow = Mathf.Min(helmLow, helm); helmHigh = Mathf.Max(helmHigh, helm);
                    Vector3 com = _tAll.Com;
                    Vector3 fs = _cloth.SailForce;
                    Vector3 ce = _rig.WingActive ? _rig.WingPoint : _cloth.CentreOfEffort;
                    sHeel += heel; sHike += Mathf.Abs(_sailor.hike); sSheet += _rig.sheetMaxAngle; sSpeed += v.magnitude / Knot;
                    sLee += Mathf.Abs(_foils.LeewayDeg); sHelm += helm; sAtt += Mathf.Abs(Mathf.DeltaAngle(0f, _rudder.angleOfAttackDeg));
                    sSide += Vector3.Dot(fs, lee); sDrive += Vector3.Dot(fs, f);
                    sCeF += Vector3.Dot(ce - com, f); sCeL += Vector3.Dot(ce - com, lee);
                    sBoardF += Vector3.Dot(_board.centreOfPressure - com, f); sRudF += Vector3.Dot(_rudder.centreOfPressure - com, f);
                    sStall += RudderStallMoment(com, f); sBend += _rig.BendAft;
                }

                if (!sweep && step++ % 5 == 0)
                    _series.AppendLine(string.Join(",", id.ToString(Inv), F(t - steadyEnd, "F2"), F(twa), F(v.magnitude / Knot, "F2"), F(u / Knot, "F2"), F(yaw),
                        F(heel), F(_sailor.hike, "F2"), F(_rig.sheetMaxAngle), F(helm), F(_rudder.angleOfAttackDeg),
                        F(m.sail, "F0"), F(m.cross, "F0"), F(m.board, "F0"), F(m.rudder, "F0"), F(m.windage, "F0"), F(m.hydro, "F0"), F(m.other, "F0"), F(m.total, "F0"),
                        SeriesDetail(f, lee, trim, hikeI, ease, ws)));

                if (float.IsNaN(_rb.position.y) || t >= end) break;
            }

            // ---------- the case's lines
            Line("");
            Line($"{id}. {c.name}");
            float k = n > 0 ? 1f / n : float.NaN;
            var a = sum.Times(k);
            if (!slowStart)
            {
                Line($"   steady: speed {sSpeed * k:F2} kn, leeway {sLee * k:F1}°, heel {sHeel * k:F1}° (target {c.heel:F0}°), hike {sHike * k:F2}, sheet {sSheet * k:F0}°, " +
                     $"flat {c.flat:F2}, twist {c.twist:F2};  helm {sHelm * k:F1}° (rudder meets the water at {sAtt * k:F1}°)");
                Line($"   sail force: side {sSide * k:F0} N, drive {sDrive * k:F0} N;  centre of effort {sCeF * k:F2} m ahead of and {sCeL * k:F2} m to leeward of the centre of mass;  " +
                     $"board's centre of pressure {sBoardF * k:F2} m ahead, rudder's {sRudF * k:F2} m;  mast bend carries the force {sBend * k * 100f:F0} cm aft");
                Line($"   yaw moments: sail {a.sail:F0}, hull cross-flow {a.cross:F0}, board {a.board:F0}, rudder {a.rudder:F0}, wind drag {a.windage:F0}, " +
                     $"hull hydrodynamics {a.hydro:F0} (its side force and Munk moment {a.hydroOwn:F0}, resistance {a.hydroDrag:F0}), other {a.other:F0};  total {a.total:F0}   (taps against the foils' own forces: {a.tapCheck:F1})");
                Line($"   the rudder's moment at stall (14° to the water) at this speed: {sStall * k:F0} N·m;  the turning moment the rudder holds now: {-a.rudder:F0} N·m");
            }
            if (c.move != Move.None)
            {
                float turned = endTwa - twaAtMove;
                Line($"   {MoveText(c.move)}: from {twaAtMove:F0}° to the wind, {(float.IsNaN(t90) ? "never reached 90°" : $"90° after {t90:F1} s")}, " +
                     $"least {minTwa:F0}°, most {maxTwa:F0}°, after {(slowStart ? slowTime : manoeuvreTime):F0} s {endTwa:F0}° at {endSpeed:F2} kn, largest heel {maxHeel:F0}°");
                moveTurned = turned;
            }
            _table.AppendLine(string.Join(",", id.ToString(Inv), "\"" + c.name + "\"", F(c.twa, "F0"), F(c.heel, "F0"), F(sHeel * k), F(sHike * k, "F2"), F(sSheet * k), F(c.flat, "F2"), F(c.twist, "F2"),
                F(sSpeed * k, "F2"), F(sLee * k), F(sHelm * k), F(sAtt * k), F(sSide * k, "F0"), F(sDrive * k, "F0"), F(sCeF * k, "F2"), F(sCeL * k, "F2"), F(sBoardF * k, "F2"), F(sRudF * k, "F2"), F(sBend * k, "F2"),
                F(a.sail, "F0"), F(a.cross, "F0"), F(a.board, "F0"), F(a.rudder, "F0"), F(a.windage, "F0"), F(a.hydro, "F0"), F(a.hydroOwn, "F0"), F(a.hydroDrag, "F0"), F(a.other, "F0"), F(a.total, "F0"), F(a.tapCheck), F(sStall * k, "F0"),
                c.move.ToString(), F(moveTurned), F(t90), F(minTwa == float.MaxValue ? float.NaN : minTwa), F(maxTwa == float.MinValue ? float.NaN : maxTwa), F(endTwa), F(endSpeed, "F2"), F(maxHeel)));
            if (sweep) summary.Add((c.name.Substring(0, c.name.IndexOf(':')), c.variant, sHelm * k, helmLow, helmHigh, sSpeed * k, sHeel * k, a.sail));
            File.WriteAllText(Path.Combine(dir, tag + "_report.txt"), _rep.ToString());   // so far, in case the run is stopped
        }

        if (sweep)
        {
            Line("");
            Line("SUMMARY: the steady rudder angle with one assumption changed (+ = weather helm); 'swing' = how far it moved while averaged");
            string state = null; float asIs = 0f, low = 0f, high = 0f;
            foreach (var s in summary)
            {
                if (s.name != state)
                {
                    if (state != null) Line($"      range over the changes: {low:F1} to {high:F1}°");
                    state = s.name; asIs = low = high = s.helm;
                    Line($"   {state}");
                }
                low = Mathf.Min(low, s.helm); high = Mathf.Max(high, s.helm);
                Line($"      {s.variant,-32} helm {s.helm,5:F1}°  change {s.helm - asIs,5:F1}°   swing {s.high - s.low,4:F1}°   speed {s.speed:F2} kn, heel {s.heel,4:F1}°, sail moment {s.sail,4:F0} N·m");
            }
            if (state != null) Line($"      range over the changes: {low:F1} to {high:F1}°");
        }

        File.WriteAllText(Path.Combine(dir, tag + "_report.txt"), _rep.ToString());
        File.WriteAllText(Path.Combine(dir, tag + ".csv"), _table.ToString());
        if (!sweep) File.WriteAllText(Path.Combine(dir, tag + "_series.csv"), _series.ToString());
        Debug.Log(_rep.ToString());

        // back to what the editor had
        _weather.SetWind(oSpeed, oDir);
        _hull.flatWater = oFlatHull; _sea.forceFlatSea = oFlatSea; _sea.SnapToWeather(); _rb.isKinematic = oKin;
        if (_windage != null) _windage.apply = oWindage;
        _rig.sheetMaxAngle = oSheet; _sailor.hike = oHike; _sailor.foreAft = oFore; _foils.boardUp = oBoard; _foils.rudderAngle = oRudder;
        _rig.wing.flat = oFlat; _rig.wing.twist = oTwist; _rig.wing.bentRakeDeg = oBend; _hydro.dayYawMoment = oMunk;
        _rig.wing.centreAft = oAft; _foils.downwash = oDownwash; _foils.rudderInflow = oInflow; _foils.rudderAllWet = false;
        if (_mass != null) _mass.inertiaScale = oInertia;
        if (_controls != null) _controls.enabled = oCtl;
        _stage = "Helm probe done: BuoyancyTests/helm_report.txt";
    }

    static string MoveText(Move m) => m switch
    {
        Move.LetGo => "rudder let go",
        Move.BearAway => "rudder 30° to bear away, sheet and weight held",
        Move.BearAwayEase => "rudder 30° to bear away and sheet eased to 60°, weight held",
        Move.Irons => "rudder over to bear away (reversed going backwards), sheet held, boat kept level",
        Move.IronsEased => "sheet let out, rudder over to bear away (reversed going backwards), boat kept level",
        Move.Weathercock => "rudder in the middle, sheet held, boat kept level",
        Move.Recover => "sheet out and rudder over until 60° off the wind, then rudder to the middle and sheet in to 25°, boat kept level",
        _ => ""
    };

    // The yaw moment the rudder would give at the stall angle at this speed: ½ ρ U² A C_L(14°) x its distance from the
    // centre of mass along the hull (U = boat speed along the hull, A = wet area, C_L from the foil's own lift slope).
    float RudderStallMoment(Vector3 com, Vector3 f)
    {
        float U = Mathf.Abs(Vector3.Dot(_rb.GetPointVelocity(_rudder.centreOfPressure), f));
        float area = _rudder.AreaBelow(_rudder.wetFraction);
        float ar = RudderWetAspect();
        float cl = 2f * Mathf.PI * ar / (ar + 2f) * _foils.stallAngle * Mathf.Deg2Rad;
        return 0.5f * _foils.waterDensity * U * U * area * cl * Mathf.Abs(Vector3.Dot(_rudder.centreOfPressure - com, f));
    }

    // effective aspect ratio of the part of the rudder in the water (as FoilForces)
    float RudderWetAspect()
    {
        float span = _rudder.span * _rudder.wetFraction, area = _rudder.AreaBelow(_rudder.wetFraction);
        return Mathf.Max(span * span / Mathf.Max(area, 1e-5f) * _rudder.endPlate, 0.5f);
    }

    // the extra series columns: what the rudder meets, what the sail meets, where the forces act, what the sailor's controllers hold
    string SeriesDetail(Vector3 f, Vector3 lee, float trim, float hikeI, float ease, float ws)
    {
        Vector3 com = _tAll.Com, fs = _cloth.SailForce * _cloth.boatForceScale;
        Vector3 ce = _rig.WingActive ? _rig.WingPoint : _cloth.CentreOfEffort;
        float height = ce.y - _hull.WaterLevel;
        Vector3 apparent = Flat(_weather.WindAt(height) - _rb.GetPointVelocity(ce));   // where it blows to
        float rN = _hydro.ResistanceN;
        // + = to leeward of the centre of mass; resistance points aft, so its moment towards the wind is negative there
        float arm = rN > 1f ? -_hydro.ResistanceYawMoment * ws / rN : float.NaN;
        float downwash = _rudder.flowSpeed > 0.05f ? Mathf.Atan2(_foils.Wake.magnitude, _rudder.flowSpeed) * Mathf.Rad2Deg : float.NaN;
        return string.Join(",", F(_rudder.wetFraction, "F3"), F(_rudder.AreaBelow(_rudder.wetFraction), "F4"), F(RudderWetAspect(), "F2"),
            F(_rudder.flowSpeed, "F2"), F(downwash, "F2"), F(apparent.magnitude, "F2"), F(Vector3.Angle(f, -apparent)), F(_rig.wing.AttackDeg), F(Mathf.Abs(_rig.SignedAngleDeg)),
            F(Vector3.Dot(fs, lee), "F0"), F(Vector3.Dot(fs, f), "F0"), F(Vector3.Dot(ce - com, f), "F3"), F(Vector3.Dot(ce - com, lee), "F3"),
            F(rN, "F0"), F(_hydro.ResistanceYawMoment * ws, "F0"), F(arm, "F3"), F(trim), F(hikeI, "F3"), F(ease), F(Read(ws).tapCheck));
    }

    // upright, heading along the course, already moving (as TackTest)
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
        _rig.ResetState(0f);
    }

    void OnGUI()
    {
        if (string.IsNullOrEmpty(_stage)) return;
        GUI.Label(new Rect(10, Screen.height - 30, 900, 24), _stage);
    }
}

/// <summary>Reads the Rigidbody's torque accumulated so far in this physics step (world, about the centre of mass); the
/// HelmTap* subclasses sit between the force scripts by execution order. Used by HelmProbe only.</summary>
public abstract class HelmTap : MonoBehaviour
{
    public float Yaw { get; private set; }   // N·m about world up
    public Vector3 Force { get; private set; } // force so far in the step (N, world; gravity not included)
    public Vector3 Com { get; private set; } // centre of mass the step's forces act about (world, before the step)
    Rigidbody _rb;
    protected void FixedUpdate()
    {
        if (_rb == null) _rb = GetComponent<Rigidbody>();
        Yaw = _rb.GetAccumulatedTorque(Time.fixedDeltaTime).y;
        Com = _rb.worldCenterOfMass;
        Force = _rb.GetAccumulatedForce(Time.fixedDeltaTime);
    }
}
