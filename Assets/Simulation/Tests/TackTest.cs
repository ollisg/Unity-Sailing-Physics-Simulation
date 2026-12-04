using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// What happens in a tack, and what takes the speed away. Run by BoatTestSuite (Tools > Boat > Tests > Run Tack Test); not
/// part of Run All. A diagnostic: there is no measured tack to compare with, so nothing is graded.
///
/// An automatic sailor sails close-hauled on starboard tack until settled, then puts the rudder over at the keyboard's rate
/// to a fixed angle and holds it until the bow is nearly on the new course. On the way up it moves the weight in to keep the
/// boat level; past head to wind it crosses to the new side and hikes only as far as the heel asks for, easing the sheet if
/// the heel gets large. The sheet is otherwise left where it was, or pulled in while turning up and eased on the way out. If
/// the boat starts going backwards the rudder is reversed. One case leaves the weight hiked out until head to wind. Cases:
/// several rudder angles on flat water, then in the waves of the same wind. The weight moves no faster than with the keyboard.
///
/// A tack is "clean" when the bow gets onto the new course and the heel stays below the knockdown angle until the end.
///
/// Reported from the moment the rudder moves until head to wind (or until the boat stops going forward):
///   speed lost to each force   the force along the boat's velocity, summed over time and divided by the mass (plus the surge
///                              added mass). "other" is what is left of the observed change: the hull's side forces, waves,
///                              and the water's added mass in sway.
///   yaw moments                of rudder, centreboard and sail about the centre of mass, + = helping the turn.
///
/// Output: BuoyancyTests/tack_report.txt, tack.csv (one line per case), tack_series.csv.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Tack Test")]
public class TackTest : MonoBehaviour
{
    class Case
    {
        public float rudder;        // degrees held through the turn
        public bool trimSheet;      // pull the sheet in while turning up, ease on the way out
        public bool weightLeft;     // leave the weight hiked out on the old side until head to wind
        public bool waves;
        public float extraSettle;   // in waves: a different moment gives different waves
    }

    [Tooltip("Wind at 10 m (knots).")]
    [Min(3f)] public float windKnots = 16f;
    [Tooltip("Close-hauled course, degrees off the true wind.")]
    [Range(35f, 60f)] public float closeHauled = 45f;
    [Min(5f)] public float settle = 16f;
    [Tooltip("Time allowed for the bow to get onto the new tack (s).")]
    [Min(5f)] public float tackTimeout = 20f;
    [Tooltip("Time sailed after the turn before the exit speed is read (s).")]
    [Min(2f)] public float afterTime = 8f;
    [Tooltip("Rudder and hiking rates, as the keyboard gives them (Boat Controls).")]
    [Min(1f)] public float rudderRate = 60f;
    [Min(0.1f)] public float hikeRate = 0.7f;
    [Tooltip("Sheet angle the automatic sailor starts from close-hauled; it eases further to hold the heel limit.")]
    [Range(5f, 40f)] public float closeHauledSheet = 20f;
    [Tooltip("Sheet angle pulled in to while turning up, in the cases that trim.")]
    [Range(0f, 30f)] public float turnSheet = 10f;
    [Range(0f, 25f)] public float heelLimit = 8f;
    [Tooltip("Sail trim held through every case, as a sailor sets it before tacking in this wind: Flat (1 = full) and Twist.")]
    [Range(SailWing.MinFlat, 1f)] public float sailFlat = 0.7f;
    [Range(0f, SailWing.MaxTwist)] public float sailTwist = SpeedTest.AutoTwist;
    [Tooltip("Heel (either way) counted as a knockdown.")]
    [Range(30f, 90f)] public float knockdownDeg = 60f;

    public string Stage { get; private set; } = "";
    public string Summary { get; private set; } = "";

    const float Knot = 0.514444f;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    static readonly Case[] Cases =
    {
        new Case { rudder = 30f },
        new Case { rudder = 20f },
        new Case { rudder = 15f },
        new Case { rudder = 15f, trimSheet = true },
        new Case { rudder = 30f, weightLeft = true },
        new Case { rudder = 30f, waves = true },
        new Case { rudder = 15f, waves = true },
        new Case { rudder = 30f, waves = true, extraSettle = 3.7f },
        new Case { rudder = 15f, waves = true, extraSettle = 3.7f },
    };

    HullBuoyancy _hull; Rigidbody _rb; BoomRig _rig; SailCloth _cloth; SailorPose _sailor; FoilForces _foils;
    WeatherController _weather; HullHydrodynamics _hydro;
    FoilForces.Foil _rudder, _board;
    readonly StringBuilder _rep = new StringBuilder(), _table = new StringBuilder(), _series = new StringBuilder();
    string _dir;
    float _oldRudder, _oldSheet, _oldHike, _oldBoard, _oldFlat, _oldTwist;
    int _flatDone, _flatTotal, _wavesDone, _wavesTotal;
    bool _begun;

    void Line(string s) { _rep.AppendLine(s); }
    static string F(float v, string fmt = "F2") => float.IsNaN(v) ? "" : v.ToString(fmt, Inv);
    static string D(float v, string fmt = "F1") => float.IsNaN(v) ? "-" : v.ToString(fmt, Inv);
    static Vector3 Flat(Vector3 v) => Vector3.ProjectOnPlane(v, Vector3.up);

    /// <summary>Finds the parts of the boat; false (with a note in the report) if something is missing.</summary>
    public bool Begin()
    {
        _hull = GetComponent<HullBuoyancy>(); _rb = GetComponent<Rigidbody>();
        _rig = GetComponentInChildren<BoomRig>(true); _cloth = GetComponentInChildren<SailCloth>(true);
        _sailor = GetComponentInChildren<SailorPose>(true); _foils = GetComponent<FoilForces>();
        _weather = WeatherController.Instance; _hydro = GetComponent<HullHydrodynamics>();
        _dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "BuoyancyTests"));
        Directory.CreateDirectory(_dir);
        _rep.Clear(); _table.Clear(); _series.Clear(); Summary = "";
        _flatDone = _flatTotal = _wavesDone = _wavesTotal = 0;
        _rudder = _board = null;
        if (_foils != null && _foils.foils != null)
            foreach (var f in _foils.foils) if (f != null) { if (f.isRudder) _rudder = f; else _board = f; }
        Line("TACK TEST  " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "   (diagnostic, nothing is graded)");
        if (_rig == null || _cloth == null || _sailor == null || _rudder == null || _board == null || _hydro == null)
        {
            Line("   cannot run: the boat lacks a rig, sail, sailor, hull hydrodynamics, rudder or centreboard");
            File.WriteAllText(Path.Combine(_dir, "tack_report.txt"), _rep.ToString());
            Summary = "could not run";
            return false;
        }
        _oldRudder = _foils.rudderAngle; _oldSheet = _rig.sheetMaxAngle; _oldHike = _sailor.hike; _oldBoard = _foils.boardUp;
        _oldFlat = _rig.wing.flat; _oldTwist = _rig.wing.twist;
        _rig.wing.flat = sailFlat; _rig.wing.twist = sailTwist;
        _begun = true;
        Line($"   wind {windKnots:F0} kn at 10 m{(_weather.windGradient ? ", weaker towards the water" : "")}, boat {_rb.mass:F0} kg, close-hauled {closeHauled:F0}° off the wind, board down");
        Line($"   sail held flat {sailFlat:F2}, twist {sailTwist:F2} (set before the tack; 1.00 and 0 = the sail as full as before)");
        Line($"   rudder to the case's angle at {rudderRate:F0}°/s and held; weight across at {hikeRate:F1}/s; rudder reversed if the boat goes backwards");
        Line($"   completed = bow reaches {closeHauled - 10f:F0}° off the wind on the new tack within {tackTimeout:F0} s");
        Line($"   knockdown = heel past {knockdownDeg:F0}°; clean = new course reached and no knockdown up to {afterTime:F0} s after the turn");
        _table.AppendLine("case,sea,rudder_deg,sheet,weight,clean,through_wind,new_course,knockdown,t_knockdown_s,went_backwards,t_head_to_wind_s,t_new_course_s,speed_start_kn,speed_head_to_wind_kn,speed_lowest_forward_kn," +
                          "speed_after_kn,max_heel_to_head_wind_deg,max_heel_deg,peak_yaw_rate_deg_s,furthest_deg,rudder_attack_first2s_deg,window_s,lost_total_kn,lost_hull_kn,lost_rudder_kn,lost_board_kn,lost_sail_kn,lost_other_kn," +
                          "moment_rudder_Nm,moment_board_Nm,moment_sail_Nm");
        _series.AppendLine("case,t,twa_deg,speed_kn,forward_kn,yaw_rate_deg_s,rudder_deg,rudder_attack_deg,heel_deg,hike,sheet_deg,hull_N,rudder_N,board_N,sail_N,rudder_Nm,board_Nm,sail_Nm");
        return true;
    }

    public void Restore()
    {
        if (!_begun) return;
        _begun = false;
        if (_foils != null) { _foils.rudderAngle = _oldRudder; _foils.boardUp = _oldBoard; }
        if (_rig != null) { _rig.sheetMaxAngle = _oldSheet; _rig.wing.flat = _oldFlat; _rig.wing.twist = _oldTwist; }
        if (_sailor != null) _sailor.hike = _oldHike;
    }

    public void Finish()
    {
        Line("");
        Summary = $"{_flatDone}/{_flatTotal} clean tacks on flat water, {_wavesDone}/{_wavesTotal} in waves";
        Line("RESULT  " + Summary);
        File.WriteAllText(Path.Combine(_dir, "tack_report.txt"), _rep.ToString());
        File.WriteAllText(Path.Combine(_dir, "tack.csv"), _table.ToString());
        File.WriteAllText(Path.Combine(_dir, "tack_series.csv"), _series.ToString());
        _weather.SetWind(0f, _weather.windDirection);
        _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
        Debug.Log(_rep.ToString());
        Restore();
        Stage = "";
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

    class Mean
    {
        int _n; double _s;
        public void Add(float x) { _n++; _s += x; }
        public float Value => _n == 0 ? float.NaN : (float)(_s / _n);
    }

    /// <summary>Runs the flat-water cases or the cases in waves; the caller has set the sea.</summary>
    public IEnumerator RunCases(GerstnerWaveController sea, bool waves)
    {
        float tws = windKnots * Knot;
        Line("");
        Line(waves ? "IN THE WAVES OF THIS WIND" : "FLAT WATER");
        for (int index = 0; index < Cases.Length; index++)
        {
            Case c = Cases[index];
            if (c.waves != waves) continue;
            int id = index + 1;
            string name = $"{id}: rudder {c.rudder:F0}°, sheet {(c.trimSheet ? "trimmed" : "held")}{(c.weightLeft ? ", weight left out" : "")}{(c.extraSettle > 0f ? ", other waves" : "")}";
            Stage = $"case {id}/{Cases.Length}: rudder {c.rudder:F0}°{(waves ? " in waves" : "")}, settling";

            // the same layout whatever heading the boat has: the wind comes from 'closeHauled' to starboard of where it points now
            Vector3 now = Flat(_hull.HullForward).normalized;
            Vector3 from = Quaternion.AngleAxis(closeHauled, Vector3.up) * now;
            _weather.SetWind(tws, Mathf.Atan2(-from.z, -from.x) * Mathf.Rad2Deg);
            if (waves) { sea.SnapToWeather(); sea.ResetPhases(); }
            Vector3 oldCourse = Quaternion.AngleAxis(-closeHauled, Vector3.up) * from;   // wind on the starboard side
            Vector3 newCourse = Quaternion.AngleAxis(closeHauled, Vector3.up) * from;    // wind on the port side
            _sailor.hike = 0f; _foils.rudderAngle = 0f; _foils.boardUp = 0f;
            _rig.sheetMaxAngle = closeHauledSheet + 5f;
            PutOnCourse(oldCourse, 5f * Knot);

            float comp = 0f, rudderTrim = 0f, hikeI = 0f, ease = 5f;
            float t0 = Time.fixedTime, start = settle + c.extraSettle;

            // the turn
            bool turning = false, across = false, done = false, backwards = false, windowOpen = false;
            float tTurn = 0f, tAcross = float.NaN, tDone = float.NaN, tEnd = float.NaN;
            float speedStart = float.NaN, speedAcross = float.NaN, lowest = float.MaxValue, speedAfter = float.NaN;
            float maxHeel = 0f, maxHeelUp = 0f, peakYaw = 0f, furthest = -closeHauled, oldSide = 1f, heldSheet = 0f, oldHike = 0f;
            float tDown = float.NaN, heelPrev = _hull.HeelDeg, heelRate = 0f;
            bool downToWindward = false;
            var attack = new Mean(); var mRudder = new Mean(); var mBoard = new Mean(); var mSail = new Mean();
            double iHull = 0, iRudder = 0, iBoard = 0, iSail = 0;
            float window = 0f, windowEndSpeed = float.NaN;
            Vector3 vPrev = Flat(_rb.linearVelocity);
            int step = 0;

            while (true)
            {
                yield return new WaitForFixedUpdate();
                float dt = Time.fixedDeltaTime, t = Time.fixedTime - t0;
                Vector3 f = Flat(_hull.HullForward).normalized, v = Flat(_rb.linearVelocity);
                float u = Vector3.Dot(v, f), kn = v.magnitude / Knot;
                float twa = Vector3.SignedAngle(from, f, Vector3.up);          // - starboard tack, 0 head to wind, + port tack
                float yaw = _rb.angularVelocity.y * Mathf.Rad2Deg;
                Vector3 lee = Vector3.Cross(Vector3.up, f).normalized;
                if (Vector3.Dot(lee, -from) < 0f) lee = -lee;
                float heel = Mathf.Asin(Mathf.Clamp(Vector3.Dot(_hull.HullUp, lee), -1f, 1f)) * Mathf.Rad2Deg;   // + to leeward

                if (!turning && t >= start)
                {
                    turning = windowOpen = true; tTurn = t; speedStart = kn;
                    oldHike = _sailor.hike; oldSide = oldHike >= 0f ? 1f : -1f; heldSheet = _rig.sheetMaxAngle;
                    Stage = $"case {id}/{Cases.Length}: rudder {c.rudder:F0}°{(waves ? " in waves" : "")}, tacking";
                }

                // what acted during the step just taken (along the velocity it started with) and about the centre of mass
                Vector3 along = vPrev.sqrMagnitude > 0.04f ? vPrev.normalized : f;
                Vector3 com = _rb.worldCenterOfMass;
                Vector3 fRudder = _rudder.lift + _rudder.drag, fBoard = _board.lift + _board.drag, fSail = _cloth.SailForce * _cloth.boatForceScale;
                Vector3 sailPoint = _rig.WingActive ? _rig.WingPoint : _cloth.CentreOfEffort;
                float hullN = -Vector3.Dot(f, along) * Mathf.Sign(u) * _hydro.ResistanceN;
                float rudderN = Vector3.Dot(fRudder, along), boardN = Vector3.Dot(fBoard, along), sailN = Vector3.Dot(fSail, along);
                float rudderM = fRudder == Vector3.zero ? 0f : Vector3.Cross(_rudder.centreOfPressure - com, fRudder).y;
                float boardM = fBoard == Vector3.zero ? 0f : Vector3.Cross(_board.centreOfPressure - com, fBoard).y;
                float sailM = Vector3.Cross(sailPoint - com, fSail).y;
                vPrev = v;
                heelRate = Mathf.Lerp(heelRate, (_hull.HeelDeg - heelPrev) / dt, 0.2f);
                heelPrev = _hull.HeelDeg;

                if (turning)
                {
                    maxHeel = Mathf.Max(maxHeel, Mathf.Abs(_hull.HeelDeg));
                    if (u < -0.1f) backwards = true;
                    if (float.IsNaN(tDown) && Mathf.Abs(_hull.HeelDeg) > knockdownDeg) { tDown = t - tTurn; downToWindward = heel < 0f; }
                }

                if (turning && !done)
                {
                    float since = t - tTurn;
                    if (!across) maxHeelUp = Mathf.Max(maxHeelUp, Mathf.Abs(_hull.HeelDeg));
                    peakYaw = Mathf.Max(peakYaw, yaw);
                    furthest = Mathf.Max(furthest, twa);
                    lowest = Mathf.Min(lowest, u / Knot);
                    if (since <= 2f) attack.Add(Mathf.Abs(Mathf.DeltaAngle(0f, _rudder.angleOfAttackDeg)));
                    if (windowOpen)
                    {
                        iHull += hullN * dt; iRudder += rudderN * dt; iBoard += boardN * dt; iSail += sailN * dt;
                        mRudder.Add(rudderM); mBoard.Add(boardM); mSail.Add(sailM);
                        window += dt; windowEndSpeed = kn;
                        if ((!across && twa >= 0f) || u <= 0f) windowOpen = false;
                    }
                    if (!across && twa >= 0f) { across = true; tAcross = since; speedAcross = kn; }
                    if (across && twa >= closeHauled - 10f) { done = true; tDone = since; tEnd = t; comp = rudderTrim = 0f; hikeI = -0.2f * oldSide; }
                    else if (since >= tackTimeout) { done = true; tEnd = t; comp = rudderTrim = 0f; hikeI = 0f; }
                }

                // ---------- the sailor ----------
                Vector3 course = across || (done && !float.IsNaN(tDone)) ? newCourse : oldCourse;
                bool inTurn = turning && !done;
                if (inTurn)
                {
                    float want = u < -0.15f ? -c.rudder : c.rudder;
                    _foils.rudderAngle = Mathf.MoveTowards(_foils.rudderAngle, want, rudderRate * dt);
                    // weight: balance the boat on the way up; once through the wind cross to the new side and hike as the heel asks
                    float balance = -0.08f * _hull.HeelDeg - 0.03f * heelRate;
                    float hikeWant = across ? Mathf.Clamp(-oldSide * 0.15f + balance, -1f, 1f)
                                   : c.weightLeft ? oldHike : Mathf.Clamp(balance, -1f, 1f);
                    _sailor.hike = Mathf.MoveTowards(_sailor.hike, hikeWant, hikeRate * dt);
                    float sheetTurn = !c.trimSheet ? heldSheet : across ? heldSheet + 12f : turnSheet;
                    if (across) sheetTurn += 2f * Mathf.Max(0f, heel - heelLimit);      // ease if the new tack heels the boat
                    _rig.sheetMaxAngle = Mathf.MoveTowards(_rig.sheetMaxAngle, Mathf.Min(sheetTurn, 90f), 30f * dt);
                }
                else
                {
                    // sailing a course (before the turn, and after it): as the speed test's sailor does
                    float off = Vector3.SignedAngle(v, course, Vector3.up);
                    if (v.magnitude > 0.8f && Mathf.Abs(off) < 15f) comp = Mathf.Clamp(comp + 0.4f * off * dt, -20f, 20f);
                    float err = Vector3.SignedAngle(f, Quaternion.AngleAxis(comp, Vector3.up) * course, Vector3.up);
                    if (Mathf.Abs(err) < 15f) rudderTrim = Mathf.Clamp(rudderTrim + 0.5f * err * dt, -12f, 12f);
                    float steer = Mathf.Clamp(0.8f * err + rudderTrim - 0.05f * yaw, -20f, 20f);
                    if (u < -0.15f) steer = -steer;
                    _foils.rudderAngle = Mathf.MoveTowards(_foils.rudderAngle, steer, rudderRate * dt);
                    hikeI = Mathf.Clamp(hikeI - 0.02f * _hull.HeelDeg * dt, -1f, 1f);
                    float hikeWant = turning ? Mathf.Clamp(-0.08f * _hull.HeelDeg - 0.03f * heelRate + hikeI, -1f, 1f)
                                             : Mathf.Clamp(-0.04f * _hull.HeelDeg + hikeI, -1f, 1f);
                    _sailor.hike = turning ? Mathf.MoveTowards(_sailor.hike, hikeWant, hikeRate * dt) : hikeWant;
                    ease = Mathf.Clamp(ease + 1.2f * (heel - heelLimit) * dt, 0f, 60f);
                    float sheetWant = Mathf.Min(closeHauledSheet + ease + Mathf.Max(0f, heel - heelLimit - 6f), 90f);
                    _rig.sheetMaxAngle = Mathf.MoveTowards(_rig.sheetMaxAngle, sheetWant, 30f * dt);
                }

                if (step++ % 5 == 0 && t >= start - 1f)
                    _series.AppendLine(string.Join(",", id.ToString(Inv), F(t - start), F(twa, "F1"), F(kn), F(u / Knot), F(yaw, "F1"), F(_foils.rudderAngle, "F1"),
                                                   F(_rudder.angleOfAttackDeg, "F1"), F(heel, "F1"), F(_sailor.hike), F(_rig.sheetMaxAngle, "F1"),
                                                   F(hullN, "F0"), F(rudderN, "F0"), F(boardN, "F0"), F(sailN, "F0"), F(rudderM, "F0"), F(boardM, "F0"), F(sailM, "F0")));

                if (float.IsNaN(_rb.position.y)) break;
                if (done && t - tEnd >= afterTime) { speedAfter = kn; break; }
            }

            bool onCourse = !float.IsNaN(tDone), knocked = !float.IsNaN(tDown), clean = onCourse && !knocked;
            if (waves) { _wavesTotal++; if (clean) _wavesDone++; } else { _flatTotal++; if (clean) _flatDone++; }
            double mass = _rb.mass * (1f + (_hydro.addedMass ? _hydro.surgeAddedMassFraction : 0f));
            float Lost(double impulse) => (float)(-impulse / mass) / Knot;
            float total = speedStart - windowEndSpeed;
            float lHull = Lost(iHull), lRudder = Lost(iRudder), lBoard = Lost(iBoard), lSail = Lost(iSail);
            float other = total - lHull - lRudder - lBoard - lSail;

            Line("");
            string outcome = clean ? "CLEAN TACK" : !across ? "DID NOT GET THROUGH THE WIND" : onCourse ? "onto the new course" : "through the wind but not onto the new course";
            if (knocked) outcome += $", KNOCKED DOWN {(downToWindward ? "to windward" : "to leeward")} {tDown:F1} s after the rudder moved{(float.IsNaN(tAcross) || tDown < tAcross ? " (before head to wind)" : "")}";
            Line($"   {name}:  {outcome}{(backwards ? ", went backwards" : "")}");
            Line($"      head to wind after {D(tAcross)} s, new course after {D(tDone)} s, furthest {furthest:F0}° (0 = head to wind), peak turn rate {peakYaw:F0}°/s");
            Line($"      speed {D(speedStart, "F2")} kn at the start, {D(speedAcross, "F2")} head to wind, lowest forward {D(lowest, "F2")}, " +
                 $"{D(speedAfter, "F2")} {afterTime:F0} s after the turn;   largest heel {maxHeelUp:F0}° up to head to wind, {maxHeel:F0}° in all, rudder meets the water at {D(attack.Value, "F0")}° (first 2 s)");
            Line($"      speed lost in the first {window:F1} s: {total:F2} kn = hull {lHull:F2} + rudder {lRudder:F2} + centreboard {lBoard:F2} + sail {lSail:F2} + other {other:F2}");
            Line($"      mean yaw moment then (+ helps the turn): rudder {D(mRudder.Value, "F0")}, centreboard {D(mBoard.Value, "F0")}, sail {D(mSail.Value, "F0")} N·m");
            _table.AppendLine(string.Join(",", id.ToString(Inv), waves ? "waves" : "flat", F(c.rudder, "F0"), c.trimSheet ? "trimmed" : "held",
                                          c.weightLeft ? "left_out" : "moved", clean ? "1" : "0", across ? "1" : "0", onCourse ? "1" : "0",
                                          knocked ? (downToWindward ? "windward" : "leeward") : "", F(tDown), backwards ? "1" : "0", F(tAcross), F(tDone), F(speedStart), F(speedAcross), F(lowest), F(speedAfter),
                                          F(maxHeelUp, "F1"), F(maxHeel, "F1"), F(peakYaw, "F1"), F(furthest, "F1"), F(attack.Value, "F1"), F(window), F(total), F(lHull), F(lRudder), F(lBoard), F(lSail), F(other),
                                          F(mRudder.Value, "F0"), F(mBoard.Value, "F0"), F(mSail.Value, "F0")));
        }
    }
}
