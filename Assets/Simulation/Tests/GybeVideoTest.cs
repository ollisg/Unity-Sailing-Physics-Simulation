using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using static SimFormat;

/// <summary>
/// One filmed leeward mark rounding with its gybe: Pavlos Kontides (CYP), Laser medal race, London 2012, 36:37 to 36:51 of the broadcast. First seen from the
/// helicopter, then, from 5.55 s, from a camera on the shore (TackVideoView changes the camera's place and angle there). Run by BoatTestSuite (flag 11). Not graded:
/// a comparison in the manner of the video tack (TackTest.video).
///
/// Time zero is when the bow starts to turn from the run, 36:40.8.
///
/// What is copied from the video, because it is what the sailor does (inputs): the bow's heading, followed with the rudder; how far the sheet lets the boom out;
/// the sailor's crossing. What is left to the physics (results): the speed all the way, the path, the moment the sail comes across, the heel.
/// The boat is put on the course 24 s before the turn and never held or moved after.
///
/// Read 2026-12-23 from 42 stills 0.2 s apart and 11 of the shore camera (ReferenceData/london2012_gybe_video.csv, with the margins). The hull's 4.23 m and its
/// heading gave the camera (39° down, ± 1.3); the moored mark gave the path and the speed over the ground from 0.8 s; before it, the hull's motion over the foam, plus the
/// foam's own drift, which was measured against the mark (0.3 m/s to leeward). The shore camera's speed is separate: hull lengths sailed past the mark.
/// Wind direction: 155° from the picture's right, ± 10; from the close-hauled heading after the turn (45° off), the wave crests (12° to the right of that) and the boom, which agree.
///
/// Assumed, fixed before the first run: wind 16 kn (a news report's figure for the whole race), 80 kg sailor, board 30 % up on the run and down by time zero, the sheet let out
/// to 90° on the run (the sail is seen even further out), the sail full on the run and flattened to 0.60 while sheeting in, the waves of the other clip of the
/// same race (TackVideoWaves): their size and direction fit, but the crests are not where they were here. Two more sailings show what the waves' place and size change.
/// Output: TestResults/gybe_video_report.txt, gybe_video_series.csv, gybe_video_summary.csv; pictures in Logs/gybe_video.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Gybe Video Test")]
public class GybeVideoTest : MonoBehaviour
{
    const float Knot = Physical.Knot, WindKnots = 16f, Settle = 24f, SideCut = 5.55f, End = 10.1f, After = 1f;

    // ---- read from the video: (s from time zero, value) ----
    // bow off the wind (degrees, wind on the port side), smoothed over 0.25 s; steady after the last one
    static readonly Vector2[] Bow =
    {
        new Vector2(-3f, 169f), new Vector2(-0.6f, 167f), new Vector2(0f, 163f), new Vector2(0.3f, 159f), new Vector2(0.6f, 154f), new Vector2(0.9f, 148f), new Vector2(1.2f, 141f),
        new Vector2(1.5f, 135f), new Vector2(1.8f, 129f), new Vector2(2.1f, 122f), new Vector2(2.4f, 113f), new Vector2(2.7f, 103f), new Vector2(3f, 96f), new Vector2(3.3f, 92f),
        new Vector2(3.6f, 84f), new Vector2(3.9f, 74f), new Vector2(4.2f, 65f), new Vector2(4.5f, 58f), new Vector2(4.8f, 53f), new Vector2(5.1f, 49f), new Vector2(5.4f, 45f),
    };
    // the boom off the centreline, either side (degrees): taken as how far the sheet lets it. Before 0.8 s assumed.
    static readonly Vector2[] Sheet =
    {
        new Vector2(0.8f, 90f), new Vector2(1.4f, 81f), new Vector2(1.8f, 69f), new Vector2(2.2f, 55f), new Vector2(2.6f, 41f), new Vector2(3.2f, 44f), new Vector2(3.6f, 59f),
        new Vector2(4.2f, 49f), new Vector2(4.8f, 38f), new Vector2(5.4f, 25f),
    };
    // the sailor: 0 in the middle, 1 hiked out on the port side, the new windward side; times ± 0.2 s, sizes ± 0.2
    static readonly Vector2[] Crossing = { new Vector2(2.4f, 0f), new Vector2(2.8f, 0.5f), new Vector2(3f, 0.9f), new Vector2(3.4f, 0.9f), new Vector2(3.8f, 0.7f), new Vector2(4.4f, 0.6f), new Vector2(5f, 0.8f), new Vector2(5.4f, 0.9f) };
    // compared with the boat. Margins: 95 % of 4000 draws of the readings' errors (camera angle, hull length, points read 2 px off, foam's drift); the
    // sail's by the stills' spacing; the shore camera's by judgement (the boat's leeway against the slanted view 8 %, the mark swaying)
    const float VideoRun = 4.20f, VideoRunMargin = 0.35f, VideoSail = 2.85f, VideoSailMargin = 0.15f, VideoWay = 14.4f, VideoWayMargin = 0.9f, VideoExit = 1.79f, VideoExitMargin = 0.2f;
    const float WayFrom = 1f, WayTo = 5.4f, ExitFrom = 6.1f, ExitTo = 10.1f;
    // where the mark lay from the hull's middle at 1.0 s: degrees clockwise from where the wind comes from, metres
    const float MarkAngle = 104.5f, MarkAway = 9.73f;

    const float ShoreWindFromLeft = 90f;

    static TackVideoView.Take Helicopter => new TackVideoView.Take
    {
        until = SideCut, lookDown = 38.9f, roll = 0f, windFromLeft = 65f, distance = 200f,      // the distance is assumed
        shots = new[] { new Vector4(-3f, 18.3f, 0.561f, 0.669f), new Vector4(-2.2f, 18.3f, 0.528f, 0.648f), new Vector4(-0.6f, 18.3f, 0.549f, 0.644f), new Vector4(0.2f, 18.3f, 0.537f, 0.639f),
                        new Vector4(1f, 18.3f, 0.556f, 0.597f), new Vector4(2f, 18.3f, 0.613f, 0.587f), new Vector4(3f, 18.3f, 0.601f, 0.564f), new Vector4(5f, 18.3f, 0.581f, 0.518f), new Vector4(5.4f, 18.3f, 0.575f, 0.543f) }
    };
    // the shore camera: its direction from the hull's shortening (seen at 0.69 of its length for a 1.28 m wide mark), ± 12; the boat passing behind the mark
    // gives 20° less. First set 10° less, between the two, and moved 2026-12-23 when the simulated hull looked a third too long: only the picture changes;
    // the width from the mark's 1.28 m; looking 6° down and 100 m away are assumed
    static TackVideoView.Take Shore => new TackVideoView.Take
    {
        lookDown = 6f, roll = 0f, windFromLeft = ShoreWindFromLeft, distance = 100f,
        shots = new[] { new Vector4(5.7f, 7.6f, 0.737f, 0.58f), new Vector4(6.1f, 7.6f, 0.704f, 0.58f), new Vector4(6.9f, 7.6f, 0.62f, 0.58f), new Vector4(7.7f, 7.6f, 0.54f, 0.58f),
                        new Vector4(8.5f, 7.6f, 0.494f, 0.58f), new Vector4(9.3f, 7.6f, 0.408f, 0.57f), new Vector4(10.1f, 7.6f, 0.302f, 0.56f) }
    };
    static TackVideoView.Scene Film => new TackVideoView.Scene { film = "london2012_gybe", turnAt = 2200.8, filmFrom = -3.1f, filmTo = End, takes = new[] { Helicopter, Shore } };
    static readonly float[] Stills = { -2f, 0f, 1f, 2f, 2.6f, 3f, 3.6f, 4.4f, 5.2f, 6.1f, 7.7f, 9.3f };

    static readonly string[] Seas = { "the waves of the other clip", "the same waves moved half a wave", "flat water" };

    public string Stage { get; private set; } = "";
    public string Summary { get; private set; } = "";

    HullBuoyancy _hull; Rigidbody _rb; BoomRig _rig; SailCloth _cloth; SailorPose _sailor; FoilForces _foils; WeatherController _weather; GerstnerWaveController _sea;
    float _oldRudder, _oldSheet, _oldHike, _oldBoard, _oldFlat, _oldTwist; bool _begun;
    TackVideoView _view; GameObject _marks, _nearMark; string _dir;
    readonly StringBuilder _rep = new StringBuilder(), _series = new StringBuilder(), _csv = new StringBuilder();
    struct Step { public float t, twa, heel, boom, speed, want; public Vector3 at, v; }
    class Outcome { public float run, sail, way, exit, low, gybeSpeed, clear, off, heelMin, heelMax, side; }
    readonly System.Collections.Generic.List<Outcome> _out = new System.Collections.Generic.List<Outcome>();

    void Line(string s) => _rep.AppendLine(s);
    static string F(float v, string fmt = "F2") => float.IsNaN(v) ? "" : v.ToString(fmt, Inv);

    static float Read(Vector2[] p, float t)
    {
        if (t <= p[0].x) return p[0].y;
        for (int i = 1; i < p.Length; i++) if (t <= p[i].x) return Mathf.Lerp(p[i - 1].y, p[i].y, (t - p[i - 1].x) / (p[i].x - p[i - 1].x));
        return p[p.Length - 1].y;
    }

    public bool Begin()
    {
        _hull = GetComponent<HullBuoyancy>(); _rb = GetComponent<Rigidbody>(); _rig = GetComponentInChildren<BoomRig>(true); _cloth = GetComponentInChildren<SailCloth>(true);
        _sailor = GetComponentInChildren<SailorPose>(true); _foils = GetComponent<FoilForces>(); _weather = WeatherController.Instance;
        _dir = ProjectPaths.Results; _rep.Clear(); _series.Clear(); _csv.Clear(); _out.Clear(); Summary = "";
        Line("VIDEO GYBE (London 2012 Laser medal race, Kontides rounds the leeward mark, 36:37-36:51)  " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "   (a comparison, nothing is graded)");
        if (_rig == null || _cloth == null || _sailor == null || _foils == null) { Line("   cannot run: the boat lacks a rig, sail, sailor or foils"); Summary = "could not run"; return false; }
        _oldRudder = _foils.rudderAngle; _oldSheet = _rig.sheetMaxAngle; _oldHike = _sailor.hike; _oldBoard = _foils.boardUp; _oldFlat = _rig.wing.flat; _oldTwist = _rig.wing.twist; _begun = true;
        Line($"   copied from the video (what the sailor does): the bow's heading, the sheet, the sailor's crossing. Left to the physics: speed, path, when the sail comes across, heel.");
        Line($"   ASSUMED, fixed before the first run: wind {WindKnots:F0} kn, 80 kg sailor, board 30 % up on the run, sheet out to 90° there, waves of the race's other clip.");
        _series.AppendLine("case,t,twa_deg,bow_wanted_deg,speed_ms,heel_to_port_deg,boom_deg,sheet_deg,hike,rudder_deg,x_m,z_m");
        return true;
    }

    public void Restore()
    {
        if (_view != null) { _view.Close(); _view = null; }
        if (_marks != null) { Destroy(_marks); _marks = null; }
        if (_sea != null) _sea.ReleaseWaves();
        if (!_begun) return;
        _begun = false;
        _foils.rudderAngle = _oldRudder; _foils.boardUp = _oldBoard; _rig.sheetMaxAngle = _oldSheet; _rig.wing.flat = _oldFlat; _rig.wing.twist = _oldTwist; _sailor.hike = _oldHike;
    }

    void PutOnCourse(Vector3 course, float speed)
    {
        Vector3 com = _rb.worldCenterOfMass;
        Quaternion level = Quaternion.FromToRotation(_hull.HullUp, Vector3.up);
        Quaternion q = Quaternion.AngleAxis(Vector3.SignedAngle(Flat(level * _hull.HullForward).normalized, course, Vector3.up), Vector3.up) * level;
        _rb.rotation = q * _rb.rotation; _rb.position = com + q * (_rb.position - com);
        transform.SetPositionAndRotation(_rb.position, _rb.rotation); Physics.SyncTransforms();
        _hull.PlaceAtWaterline();
        _rb.linearVelocity = course * speed; _rb.angularVelocity = Vector3.zero;
    }

    // the red mark and the one behind it in the shore camera's view: pictures only, the boat goes through them
    void PlaceMarks(Vector3 at, Vector3 windFrom)
    {
        if (_marks != null) Destroy(_marks);
        _marks = new GameObject("Gybe video marks");
        var lit = Shader.Find("Universal Render Pipeline/Lit"); if (lit == null) return;
        var red = new Material(lit); red.SetColor("_BaseColor", new Color(0.72f, 0.07f, 0.08f)); red.SetFloat("_Smoothness", 0.35f);
        Vector3 nearer = -(Quaternion.AngleAxis(ShoreWindFromLeft, Vector3.up) * windFrom) * 12f;   // 12 m towards the shore camera, assumed
        foreach (Vector3 p in new[] { at, at + nearer })
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(_marks.transform); g.transform.position = new Vector3(p.x, _sea.BaseHeight + 0.5f, p.z);
            g.transform.localScale = new Vector3(1.28f, 0.95f, 1.28f); g.GetComponent<MeshRenderer>().sharedMaterial = red;
            if (p != at) { _nearMark = g; g.SetActive(false); }                                 // out of the helicopter's picture, so shown after the cut only
        }
    }

    public IEnumerator Run(GerstnerWaveController sea)
    {
        _sea = sea;
        for (int c = 0; c < Seas.Length; c++)
        {
            Stage = $"{Seas[c]}: running before the wind";
            Vector3 now = Flat(_hull.HullForward).normalized;
            Vector3 from = Quaternion.AngleAxis(-Bow[0].y, Vector3.up) * now;                   // bow = the wind's direction turned clockwise by Bow
            float tws = WindKnots * Knot; _weather.SetWind(tws, Mathf.Atan2(-from.z, -from.x) * Mathf.Rad2Deg);
            _sailor.hike = 0f; _foils.rudderAngle = 0f; _foils.boardUp = 0.3f; _rig.sheetMaxAngle = 90f; _rig.wing.flat = 1f; _rig.wing.twist = 0f;
            PutOnCourse(now, VideoRun);
            _rig.ResetState(85f * Mathf.Deg2Rad); if (_rig.SignedAngleDeg < 0f) _rig.ResetState(-85f * Mathf.Deg2Rad);   // out to port, + in BoomRig's sign
            _cloth.ResetShape();
            float t0 = Time.fixedTime + Settle;
            var waves = (GerstnerWaveController.HeldWave[])TackVideoWaves.Waves.Clone();
            if (c == 1) for (int i = 0; i < waves.Length; i++) waves[i].phase += Mathf.PI;
            sea.ReleaseWaves(); sea.HoldWaves(waves, from, _rb.position + now * (VideoRun * Settle), t0, c == 2 ? 0.001f : 1f);
            if (_view == null) _view = TackVideoView.Open(_hull.transform, sea, Film);
            if (_view != null) { _view.seenAfter = 0f; _view.time = -100f; _view.Aim(from, sea.BaseHeight); }
            if (_marks != null) { Destroy(_marks); _marks = null; }

            var sailor = new AutoSailor(); sailor.Reset(_hull.HeelDeg, ease: 5f);
            var steps = new System.Collections.Generic.List<Step>(); int still = 0, count = 0; Vector3 mark = Vector3.zero; bool marked = false; float trim = 0f;
            while (true)
            {
                yield return new WaitForFixedUpdate();
                float dt = Time.fixedDeltaTime, t = Time.fixedTime - t0;
                Vector3 f = Flat(_hull.HullForward).normalized, v = Flat(_rb.linearVelocity), at = _hull.CentrelinePointWorld;
                float twa = Vector3.SignedAngle(from, f, Vector3.up); if (twa < -90f) twa += 360f;
                float yaw = _rb.angularVelocity.y * Mathf.Rad2Deg;
                float toPort = Mathf.Asin(Mathf.Clamp(Vector3.Dot(_hull.HullUp, -Vector3.Cross(Vector3.up, f).normalized), -1f, 1f)) * Mathf.Rad2Deg;
                sailor.TrackRoll(_hull.HeelDeg, dt);
                if (_nearMark != null && t >= SideCut && !_nearMark.activeSelf) _nearMark.SetActive(true);
                if (_view != null)
                {
                    _view.time = t;
                    if (c == 0 && still < Stills.Length && t >= Stills[still])
                    {
                        string folder = Path.Combine(ProjectPaths.Root, "Logs", "gybe_video"); Directory.CreateDirectory(folder);
                        _view.SaveNext(Path.Combine(folder, $"{still:00}_{Stills[still].ToString("+0.0;-0.0", Inv)}s.png")); still++;
                    }
                }
                if (!marked && t >= WayFrom) { marked = true; mark = Flat(at) + Quaternion.AngleAxis(MarkAngle, Vector3.up) * from * MarkAway; if (_view != null) PlaceMarks(mark, from); }

                // ---------- the sailor: the rudder follows the video's heading (gains chosen, they see the heading only) ----------
                float want = Read(Bow, t), wantRate = (Read(Bow, t + 0.1f) - Read(Bow, t - 0.1f)) / 0.2f, err = Read(Bow, t + 0.1f) - twa;
                if (Mathf.Abs(err) < 10f) trim = Mathf.Clamp(trim + 1f * err * dt, -12f, 12f);
                float rudder = Mathf.Clamp(2f * err + 0.3f * (wantRate - yaw) + trim, -45f, 45f);
                _foils.rudderAngle = Mathf.MoveTowards(_foils.rudderAngle, rudder, 90f * dt);
                _foils.boardUp = Mathf.Lerp(0.3f, 0f, (t + 1f) / 1f);
                float lee = twa > 0f && t > Crossing[0].x ? -toPort : 0f;                         // heel to leeward once the wind side is the port side in earnest
                float depower = sailor.EaseFor(t > 5.4f ? lee : 0f, 8f, dt, 60f);
                _rig.sheetMaxAngle = t < 5.4f ? Read(Sheet, t) : Mathf.MoveTowards(_rig.sheetMaxAngle, Mathf.Min(20f + depower + AutoSailor.Overshoot(lee, 8f), 90f), 30f * dt);
                _rig.wing.flat = Mathf.Lerp(1f, SailWing.MinFlat, (t - 3.6f) / 1.8f); _rig.wing.twist = Mathf.Lerp(0f, AutoSailor.AutoTwist, (t - 3.6f) / 1.8f);
                float ahead = t + _sailor.hikeDamp;
                if (ahead >= Crossing[0].x && t < 5.4f) { _sailor.hike = Read(Crossing, ahead); sailor.HikeSum = _sailor.hike; }
                else _sailor.hike = sailor.Hike(_sailor.hike, _hull.HeelDeg, dt, AutoSailor.HikeGains.Gentle);

                if (t >= -4f)
                {
                    steps.Add(new Step { t = t, twa = twa, heel = toPort, boom = _rig.SignedAngleDeg, speed = v.magnitude, want = want, at = Flat(at), v = v });
                    if (count++ % 5 == 0)
                    {
                        Vector3 d = marked ? Flat(at) - mark : Vector3.zero; Vector3 up = from, right = Vector3.Cross(Vector3.up, from);
                        _series.AppendLine(string.Join(",", (c + 1).ToString(Inv), F(t), F(twa, "F1"), F(want, "F1"), F(v.magnitude), F(toPort, "F1"), F(_rig.SignedAngleDeg, "F1"), F(_rig.sheetMaxAngle, "F1"), F(_sailor.Smoothed),
                                                       F(_foils.rudderAngle, "F1"), marked ? F(Vector3.Dot(d, right)) : "", marked ? F(Vector3.Dot(d, up)) : ""));
                    }
                }
                Stage = $"{Seas[c]}: {(t < 0f ? "running before the wind" : t < WayTo ? "rounding the mark" : "sailing upwind")}";
                if (float.IsNaN(_rb.position.y) || t > End + After) break;
            }
            Conclude(c, steps, mark);
        }
    }

    void Conclude(int c, System.Collections.Generic.List<Step> steps, Vector3 mark)
    {
        var o = new Outcome { sail = float.NaN, low = float.MaxValue, clear = float.MaxValue, heelMin = float.MaxValue, heelMax = float.MinValue };
        float Mean(float a, float b) { Vector3 way = Vector3.zero; Vector3? first = null; float t1 = a, t2 = a; foreach (var s in steps) if (s.t >= a && s.t <= b) { if (first == null) { first = s.at; t1 = s.t; } way = s.at - first.Value; t2 = s.t; } return way.magnitude / Mathf.Max(t2 - t1, 0.01f); }
        double sq = 0; int n = 0; float side = 0f;
        foreach (var s in steps)
        {
            if (s.t < 0f) side = Mathf.Sign(s.boom);
            if (s.t >= 0f && float.IsNaN(o.sail) && s.boom * side < 0f) o.sail = s.t;
            if (s.t >= WayFrom && s.t <= WayTo) o.way += s.speed * 0.02f;
            if (s.t >= WayFrom) { o.low = Mathf.Min(o.low, s.speed); float away = (s.at - mark).magnitude; if (s.t <= 8f) o.clear = Mathf.Min(o.clear, away); }
            if (s.t >= 0f && s.t <= End) { sq += (s.twa - s.want) * (s.twa - s.want); n++; o.heelMin = Mathf.Min(o.heelMin, s.heel); o.heelMax = Mathf.Max(o.heelMax, s.heel); }
        }
        o.run = Mean(-3f, 0.7f); o.exit = Mean(ExitFrom, ExitTo); o.gybeSpeed = Mean(2.6f, 3.1f); o.off = Mathf.Sqrt((float)(sq / Mathf.Max(n, 1))); _out.Add(o);
        Line(""); Line($"   {c + 1}: {Seas[c]}");
        Line($"      speed on the run {F(o.run)} m/s, at the gybe {F(o.gybeSpeed)}, lowest {F(o.low)}, after the rounding {F(o.exit)};  sail across {(float.IsNaN(o.sail) ? "never" : F(o.sail) + " s")};  sailed {F(o.way, "F1")} m from {WayFrom:F1} to {WayTo:F1} s");
        Line($"      closest to the mark, hull's middle to its middle {F(o.clear, "F1")} m (video 2.7){(o.clear < 1.2f ? ": a boat this slow, steered so, would have hit it" : "")};  heel {-o.heelMin:F0}° to starboard to {o.heelMax:F0}° to port;  bow off the video's heading {F(o.off, "F1")}° rms (the input followed)");
    }

    public void Finish()
    {
        if (_out.Count > 0)
        {
            Line(""); Line("SUMMARY  (the few numbers that show the rounding best; accuracy = 100 % less the error as a share of the measured value; times from the bow starting to turn)");
            _csv.AppendLine("tack,measure,sim,measured,margin,unit,accuracy_pct,within");
            int inside = 0;
            for (int c = 0; c < _out.Count; c++)
            {
                var o = _out[c]; Line($"   {Seas[c]}{(c > 0 ? " (shows only what the waves change)" : "")}:");
                void Row(string measure, float sim, float measured, float margin, string unit)
                {
                    float accuracy = float.IsNaN(sim) ? 0f : 100f * Mathf.Max(0f, 1f - Mathf.Abs(sim - measured) / measured); bool ok = Mathf.Abs(sim - measured) <= margin; if (c == 0 && ok) inside++;
                    Line($"      {measure,-36} sim {D(sim, "F2"),5} {unit,-4} measured {measured:F2} ± {margin:F2}   accuracy {accuracy,3:F0} %   {(ok ? "within" : "OUTSIDE")}");
                    _csv.AppendLine(string.Join(",", Seas[c], measure, F(sim, "F3"), F(measured, "F3"), F(margin, "F3"), unit, F(accuracy, "F1"), ok ? "1" : "0"));
                }
                Row("speed on the run, before the turn", o.run, VideoRun, VideoRunMargin, "m/s");
                Row("sail comes across after", o.sail, VideoSail, VideoSailMargin, "s");
                Row("distance sailed in the turn (4.4 s)", o.way, VideoWay, VideoWayMargin, "m");
                Row("speed after the rounding, upwind", o.exit, VideoExit, VideoExitMargin, "m/s");
            }
            Summary = $"{inside}/4 within the video's margins";
            Line("   The first three come from the helicopter's shot, the last from the shore camera's.");
        }
        if (_view != null && _view.HasFilm) Debug.Log($"Gybe video view: the film was at most {_view.WorstFilmOffset:F2} s from the simulation's clock.");
        Line(""); Line("RESULT  " + Summary);
        File.WriteAllText(Path.Combine(_dir, "gybe_video_report.txt"), _rep.ToString());
        File.WriteAllText(Path.Combine(_dir, "gybe_video_series.csv"), _series.ToString());
        File.WriteAllText(Path.Combine(_dir, "gybe_video_summary.csv"), _csv.ToString());
        _weather.SetWind(0f, _weather.windDirection); _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
        Debug.Log(_rep.ToString()); Restore(); Stage = "";
    }
}
