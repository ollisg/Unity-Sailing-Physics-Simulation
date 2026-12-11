using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Tows a Delft Systematic Yacht Hull Series hull (Sysser 1, model scale: 1.6 m waterline, 38.6 kg in sea water) in
/// flat water, upright, free to heave and pitch, at the tank's speeds, and compares tow force, sinkage and trim with
/// the TU Delft measurements (ReferenceData/dsyhs_sysser01_bare_hull.csv, converted to sea water). Nothing in the sim
/// was built from this hull: an independent test of the general hull model (HullFaceForces) on a yacht hull.
///
/// The hull is a new body made at run time from Graphics/Models/DSYHS/Sysser01.obj (tools/dsyhs_hull.py, read by ObjMesh) with only
/// HullBuoyancy (and what it adds: HullHydrodynamics, HullFaceForces); the ILCA is hidden meanwhile, the wind set to 0
/// and the sea flat, and all put back after. Mass from the DSYHS displaced volume; centre of mass over the centre of
/// buoyancy, on the waterline (assumed); radii of gyration 0.25 Lwl in pitch and yaw, 0.4 Bwl in roll (assumed).
/// Yaw and sway are held stiffly, as by the tank's guides (the hull alone is unstable in yaw). The tow force is level, at the centre of mass along the hull and 0.255 m above the waterline (the tank's towing
/// point), so it trims the hull bow down as in the tank.
///
/// Full size (menu item "full size", or "2" in the flag): the same mesh scaled 6.25 times (10 m waterline, 9.4 t), towed
/// at the Froude-scaled speeds against ReferenceData/dsyhs_sysser01_full_scale.csv (the tank runs scaled up: residuary
/// part by the cube of the scale, friction recomputed at full-size Reynolds number). Lengths, mass, inertia, tow point and
/// the tow's gains scale with it; the times to settle and average grow with the square root of the scale.
///
/// With keel and rudder (menu item "with keel and rudder", or "3" in the flag; model scale): the DSYHS standard keel and
/// rudder (the series' appendage table: chords, span, sweep; leading edges where the tank put them) made as blades under the
/// hull and given to FoilForces with the ILCA's foil settings, then towed as the tank did: upright at its speeds, and
/// heeled 0 to 30° at leeway, heel and yaw held, free to heave and pitch, with the tank's trimming moment and extra
/// weight. Tow force, side force and where it acts (from the holds, as the tank's two guides) against
/// ReferenceData/dsyhs_sysser01_appended.csv (tools/dsyhs_appended.py). Sweep is read as the quarter-chord line's (assumed).
/// Not independent in one part: FoilForces' hull carry-over (Keuning and Verwerft) was fitted to Delft series keels.
///
/// Run: the start menu (Delft Sysser 1 > Tests), Tools > Boat > Tests > Tow DSYHS Sysser 1 (diagnostic), or put a line in
/// TestResults/run_dsyhs.flag and Play.
/// Output: TestResults/dsyhs_tow_report.txt and dsyhs_tow.csv (full size: dsyhs_tow_full_*; with keel and rudder:
/// dsyhs_appended_*). Ungraded.
/// </summary>
public class DsyhsTowTest : MonoBehaviour
{
    public const string RequestKey = "Sailing.DsyhsTow";
    /// <summary>The hull mesh, relative to the project folder (tools/dsyhs_hull.py).</summary>
    public const string ObjPath = "Assets/Graphics/Models/DSYHS/Sysser01.obj";
    // model scale; full size multiplies lengths by FullScale
    public const float ModelVolume = 0.0376136f, ModelLwl = 1.6f, ModelBwl = 0.5072f;
    const float ModelLcb = -0.03664f, ModelTowHeight = 0.255f;
    public const float FullScale = 6.25f;
    [Min(2f)] public float settle = 6f;
    [Min(1f)] public float average = 3f;
    float _lam = 1f;
    float Volume => ModelVolume * _lam * _lam * _lam;
    float Lwl => ModelLwl * _lam;
    float Bwl => ModelBwl * _lam;
    float LcbFromMid => ModelLcb * _lam;
    float TowHeight => ModelTowHeight * _lam;

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        string flag = Path.Combine(ProjectPaths.Results, "run_dsyhs.flag");
        int req = PlayerPrefs.GetInt(RequestKey, 0);
        if (req <= 0 && File.Exists(flag)) { string f = File.ReadAllText(flag).Trim(); req = f == "2" ? 2 : f == "3" ? 3 : 1; }
        if (req <= 0) return;
        PlayerPrefs.DeleteKey(RequestKey); PlayerPrefs.Save();
        if (req == 3) LaunchAppended(); else Launch(req == 2);
    }

    /// <summary>Starts the tow now, in Play (the start menu uses this): at model scale or full size.</summary>
    public static DsyhsTowTest Launch(bool fullSize)
    {
        var go = new GameObject("DSYHS tow test");
        var t = go.AddComponent<DsyhsTowTest>();
        t._lam = fullSize ? FullScale : 1f;
        t.StartCoroutine(t.Run(Path.Combine(ProjectPaths.Results, "run_dsyhs.flag")));
        return t;
    }

    /// <summary>Starts the tow with the standard keel and rudder now, in Play (model scale).</summary>
    public static DsyhsTowTest LaunchAppended()
    {
        var go = new GameObject("DSYHS tow test, keel and rudder");
        var t = go.AddComponent<DsyhsTowTest>();
        t._lam = 1f;
        t.StartCoroutine(t.RunAppended(Path.Combine(ProjectPaths.Results, "run_dsyhs.flag")));
        return t;
    }

    struct Ref { public float v, rt, sinkDown, trimBowUp; }

    IEnumerator Run(string flag)
    {
        yield return null;   // the race and other boot code saw the flag; now it can go
        if (File.Exists(flag)) File.Delete(flag);

        bool full = _lam > 1f;
        float sq = Mathf.Sqrt(_lam), l3 = _lam * _lam * _lam, l4 = l3 * _lam;
        float settleT = settle * sq, averageT = average * sq;
        var refs = ReadReference(full ? "dsyhs_sysser01_full_scale.csv" : "dsyhs_sysser01_bare_hull.csv");
        Mesh mesh = ObjMesh.Read(Path.Combine(ProjectPaths.Root, ObjPath), _lam, "Sysser01");
        if (refs.Count == 0 || mesh == null) { Debug.LogError("DsyhsTowTest: reference CSV or Sysser01.obj missing."); yield break; }

        var stage = Stage.Aside();
        var boat = MakeHull(stage, mesh, full ? "Sysser01 full size (towed)" : "Sysser01 (towed)", out var rb, out var hull);
        float mass = rb.mass;
        var cam = stage.cam;
        yield return new WaitForSeconds(4f);
        var faces = boat.GetComponent<HullFaceForces>();
        if (!Started(boat)) { stage.Restore(); yield break; }

        Vector3 pos0 = rb.position; Quaternion rot0 = rb.rotation;
        Vector3 fwd = Vector3.ProjectOnPlane(hull.HullForward, Vector3.up).normalized, side = Vector3.Cross(Vector3.up, fwd);
        float pitch0 = hull.PitchDeg, y0 = rb.worldCenterOfMass.y;

        var rep = new StringBuilder();
        var csv = new StringBuilder("V_m_s,V_reached_m_s,Fn,tow_N,tank_sea_N,diff_pct,friction_N,wave_N,crossflow_N,sink_mm_down,tank_sink_mm_down,trim_deg_bow_up,tank_trim_deg_bow_up,pitch_sd_deg,yaw_max_deg\n");
        rep.AppendLine("DSYHS TOW  " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        rep.AppendLine($"   Sysser 1 bare hull, {(full ? $"full size (model × {_lam:g})" : "model scale")}: Lwl {Lwl:g} m, {mass:F2} kg in sea water ({Volume} m³), upright, free to heave and pitch.");
        rep.AppendLine($"   Mesh {mesh.triangles.Length / 3} triangles; hull model {hull.hullModel}, buoyancy {hull.mode}; floating trim {pitch0:F2}° (bow up +).");
        rep.AppendLine(full ? "   Reference: TU Delft towing tank (DSYHS, CC0) Froude-scaled to full size in sea water (ITTC 1957 friction); settle " + $"{settleT:F0} s, average {averageT:F0} s."
                            : "   Reference: TU Delft towing tank (DSYHS, CC0), fresh water converted to sea water with ITTC 1957 friction.");
        rep.AppendLine("   Independent: nothing in the sim was fitted to this hull. Tank sinkage read as negative = down (matches the sim at low speed; results-log.md).");
        rep.AppendLine("   V m/s  reached  Fn     tow N    tank N    diff    friction  wave   cross   sink mm  tank   trim°   tank°");

        float integral = 0f;
        foreach (var r in refs)
        {
            rb.position = pos0; rb.rotation = rot0; boat.transform.SetPositionAndRotation(pos0, rot0);
            rb.linearVelocity = fwd * r.v; rb.angularVelocity = Vector3.zero;
            if (cam != null) cam.Snap();
            float yawMax = 0f;
            double sV = 0, sF = 0, sFr = 0, sW = 0, sC = 0, sRise = 0, sTrim = 0, sTrim2 = 0; int n = 0;
            float t0 = Time.fixedTime;
            while (Time.fixedTime - t0 < settleT + averageT)
            {
                yield return new WaitForFixedUpdate();
                Vector3 v = rb.linearVelocity;
                float e = r.v - Vector3.Dot(v, fwd);
                // gains scale with the mass (l³) and the slower motions (√l); the limit with the force (l³)
                float cap = 80f * l3;
                integral = Mathf.Clamp(integral + 40f * l3 / sq * e * Time.fixedDeltaTime, -cap, cap);
                float force = Mathf.Clamp(60f * l3 * e + integral, -cap, cap);
                Vector3 at = rb.worldCenterOfMass; at.y = pos0.y + TowHeight;
                rb.AddForceAtPosition(fwd * force, at);
                rb.AddForce(side * (-400f * l3 / sq * Vector3.Dot(v, side)));
                float off = Vector3.SignedAngle(Vector3.ProjectOnPlane(hull.HullForward, Vector3.up), fwd, Vector3.up) * Mathf.Deg2Rad;
                // stiff, as the tank's guide: the hull's own turning moment (Munk) is about 40 kg × U² per radian
                rb.AddTorque(Vector3.up * (2000f * l4 * off - 200f * l4 * sq * rb.angularVelocity.y));
                yawMax = Mathf.Max(yawMax, Mathf.Abs(off) * Mathf.Rad2Deg);
                // roll held upright, as in the tank
                rb.AddTorque(hull.HullForward * (-2f * l4 * hull.HeelDeg - 1.5f * l4 * sq * Vector3.Dot(rb.angularVelocity, hull.HullForward)));
                if (Time.fixedTime - t0 < settleT) continue;
                n++; sV += Vector3.Dot(v, fwd); sF += force; sFr += faces.FrictionN; sW += faces.WaveMakingN; sC += faces.ResistanceN - faces.FrictionN - faces.WaveMakingN;
                float trim = hull.PitchDeg - pitch0;
                sRise += rb.worldCenterOfMass.y - y0; sTrim += trim; sTrim2 += trim * trim;
            }
            float V = (float)(sV / n), F = (float)(sF / n), rise = (float)(sRise / n), tr = (float)(sTrim / n);
            float sd = Mathf.Sqrt(Mathf.Max(0f, (float)(sTrim2 / n) - tr * tr));
            float fn = r.v / Mathf.Sqrt(9.81f * Lwl), diff = (F - r.rt) / r.rt * 100f;
            rep.AppendLine($"   {r.v,5:F3}  {V,5:F3}  {fn,5:F3}  {F,7:F2}  {r.rt,7:F2}  {diff,6:F1} %  {sFr / n,6:F2}  {sW / n,6:F2}  {sC / n,6:F2}  {-rise * 1000f,6:F1}  {r.sinkDown,6:F1}  {tr,6:F2}  {r.trimBowUp,6:F2}   yaw ≤ {yawMax:F1}°");
            csv.AppendLine(string.Join(",", F3(r.v), F3(V), F3(fn), F3(F), F3(r.rt), F3(diff), F3((float)(sFr / n)), F3((float)(sW / n)), F3((float)(sC / n)),
                                       F3(-rise * 1000f), F3(r.sinkDown), F3(tr), F3(r.trimBowUp), F3(sd), F3(yawMax)));
        }
        string dir = ProjectPaths.Results;
        Directory.CreateDirectory(dir);
        string name = full ? "dsyhs_tow_full" : "dsyhs_tow";
        File.WriteAllText(Path.Combine(dir, name + "_report.txt"), rep.ToString());
        File.WriteAllText(Path.Combine(dir, name + ".csv"), csv.ToString());
        Debug.Log(rep.ToString());
        Destroy(boat);
        stage.Restore();
    }

    /// <summary>The scene put aside for a tow (the ILCA hidden, no wind, a flat sea) and put back after.</summary>
    sealed class Stage
    {
        public HullBuoyancy ilca;
        public MainCamera cam;
        public Material hullMat;
        public Vector3 start;
        public float seaLevel;
        WeatherController _weather;
        GerstnerWaveController _sea;
        float _wind, _dir;
        bool _flat;
        Rigidbody _target;

        public static Stage Aside()
        {
            var s = new Stage
            {
                ilca = FindAnyObjectByType<HullBuoyancy>(), _weather = WeatherController.Instance,
                _sea = FindAnyObjectByType<GerstnerWaveController>(), cam = FindAnyObjectByType<MainCamera>()
            };
            s._wind = s._weather != null ? s._weather.windSpeed : 0f; s._dir = s._weather != null ? s._weather.windDirection : 0f;
            s._flat = s._sea != null && s._sea.forceFlatSea;
            s._target = s.cam != null ? s.cam.MainTarget : null;
            s.start = s.ilca != null ? s.ilca.transform.position : Vector3.zero;
            s.seaLevel = s._sea != null ? s._sea.BaseHeight : 0f;
            if (s.ilca != null)
            {
                var r = s.ilca.hull != null ? s.ilca.hull.GetComponent<MeshRenderer>() : null;
                foreach (var mr in s.ilca.GetComponentsInChildren<MeshRenderer>()) if (mr.name == "Hull1") { r = mr; break; }
                s.hullMat = r != null ? r.sharedMaterial : null;
                s.ilca.gameObject.SetActive(false);
            }
            if (s._weather != null) s._weather.SetWind(0f, s._dir);
            if (s._sea != null) s._sea.forceFlatSea = true;
            return s;
        }

        public void Restore()
        {
            if (ilca != null) ilca.gameObject.SetActive(true);
            if (_weather != null) _weather.SetWind(_wind, _dir);
            if (_sea != null) _sea.forceFlatSea = _flat;
            if (cam != null && _target != null) cam.MainTarget = _target;
        }
    }

    /// <summary>The towed hull: its own Rigidbody (mass from the displaced volume, centre of mass over the centre of
    /// buoyancy on the waterline, assumed radii of gyration) with HullBuoyancy, heading south from the ILCA's spot.</summary>
    GameObject MakeHull(Stage stage, Mesh mesh, string name, out Rigidbody rb, out HullBuoyancy hull)
    {
        var boat = new GameObject(name);
        // towed south, away from the sample island north of the start
        boat.transform.SetPositionAndRotation(new Vector3(stage.start.x, stage.seaLevel, stage.start.z), Quaternion.Euler(0f, 180f, 0f));
        rb = boat.AddComponent<Rigidbody>();
        float mass = Physical.WaterDensity * Volume;
        rb.mass = mass;
        rb.automaticCenterOfMass = false; rb.automaticInertiaTensor = false;
        rb.centerOfMass = new Vector3(0f, 0f, LcbFromMid);
        float kPitch = 0.25f * Lwl, kRoll = 0.4f * Bwl;
        rb.inertiaTensor = new Vector3(mass * kPitch * kPitch, mass * kPitch * kPitch, mass * kRoll * kRoll);
        rb.inertiaTensorRotation = Quaternion.identity;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        var hullGo = new GameObject("Hull1");
        hullGo.transform.SetParent(boat.transform, false);
        hullGo.AddComponent<MeshFilter>().sharedMesh = mesh;
        var rend = hullGo.AddComponent<MeshRenderer>();
        if (stage.hullMat != null) rend.sharedMaterial = stage.hullMat;
        hull = boat.AddComponent<HullBuoyancy>();
        hull.flatWater = true;                     // the hull reads the water as the still level, not the waves
        if (stage.cam != null) stage.cam.MainTarget = rb;
        return boat;
    }

    static bool Started(GameObject boat)
    {
        var hydro = boat.GetComponent<HullHydrodynamics>();
        if (hydro != null && hydro.Ready && boat.GetComponent<HullFaceForces>() != null) return true;
        Debug.LogError("DsyhsTowTest: the general hull model did not start on the towed hull (needs Plane buoyancy and General hull model).");
        return false;
    }

    // ---------- with the standard keel and rudder (model scale) ----------

    // DSYHS appendage table and the tank's positions (model scale, m): leading edges forward of ordinate 0, the aft end
    // of the waterline (the side force guides sit 0.5 m either side of its middle, so ordinate 0 is at -Lwl/2 here)
    const float KeelRoot = 0.414f, KeelTip = 0.262f, KeelSpan = 0.219f, KeelSweep = 45f, KeelThick = 0.15f, KeelLeFromAft = 1.083f;
    const float RudderRoot = 0.124f, RudderTip = 0.096f, RudderSpan = 0.096f, RudderSweep = 5.4f, RudderThick = 0.12f, RudderLeFromAft = 0.124f;
    const float ExtraWeightFromAft = 1.12f;
    [Min(1f)] public float settleSameSpeed = 3f;

    struct Case { public bool yawed; public float heel, v, leeway, mTheta, extraWeight, rt, side, clr; public bool hasClr; }

    IEnumerator RunAppended(string flag)
    {
        yield return null;
        if (File.Exists(flag)) File.Delete(flag);
        var cases = ReadAppended("dsyhs_sysser01_appended.csv");
        var bare = ReadReference("dsyhs_sysser01_bare_hull.csv");
        Mesh mesh = ObjMesh.Read(Path.Combine(ProjectPaths.Root, ObjPath), 1f, "Sysser01");
        if (cases.Count == 0 || mesh == null) { Debug.LogError("DsyhsTowTest: dsyhs_sysser01_appended.csv or Sysser01.obj missing."); yield break; }
        // upright first, then each heel; within it by speed, then leeway: the hull is put back only when speed or heel changes
        cases.Sort((a, b) =>
        {
            int c = a.yawed.CompareTo(b.yawed); if (c != 0) return c;
            c = a.heel.CompareTo(b.heel); if (c != 0) return c;
            c = Mathf.RoundToInt(a.v * 10f).CompareTo(Mathf.RoundToInt(b.v * 10f)); if (c != 0) return c;
            return a.leeway.CompareTo(b.leeway);
        });

        var stage = Stage.Aside();
        var cam = stage.cam;
        var boat = MakeHull(stage, mesh, "Sysser01 with keel and rudder (towed)", out var rb, out var hull);
        float aft = -0.5f * ModelLwl;
        float keelLe = aft + KeelLeFromAft, rudderLe = aft + RudderLeFromAft;
        float keelTop = HullBottomY(mesh, keelLe - 0.5f * KeelRoot), rudderTop = HullBottomY(mesh, rudderLe - 0.5f * RudderRoot);
        // the keel reaches 3 cm into the hull (FoilForces cuts it at the hull's bottom); the rudder starts at the bottom
        var keel = Blade(boat.transform, "Keel", keelLe, keelTop, KeelRoot, KeelTip, KeelSpan, KeelSweep, KeelThick, 0.03f, stage.hullMat);
        var rudder = Blade(boat.transform, "Rudder", rudderLe, rudderTop, RudderRoot, RudderTip, RudderSpan, RudderSweep, RudderThick, 0f, stage.hullMat);
        var foils = boat.AddComponent<FoilForces>();
        var own = stage.ilca != null ? stage.ilca.GetComponent<FoilForces>() : null;
        float plateKeel = 1.6f, plateRudder = 1.3f;
        if (own != null)
        {
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(own), foils);   // the ILCA's foil settings
            if (own.foils != null) foreach (var f in own.foils) if (f != null) { if (f.isRudder) plateRudder = f.endPlate; else plateKeel = f.endPlate; }
        }
        foils.foils = new[]
        {
            new FoilForces.Foil { name = "Keel", part = keel, endPlate = plateKeel },
            new FoilForces.Foil { name = "Rudder", part = rudder, isRudder = true, endPlate = plateRudder },
        };
        foils.rudderAngle = 0f; foils.boardUp = 0f;
        yield return new WaitForSeconds(4f);
        if (!Started(boat)) { stage.Restore(); yield break; }
        var kf = foils.foils[0]; var rf = foils.foils[1];
        if (!kf.ready || !rf.ready) { Debug.LogError("DsyhsTowTest: FoilForces did not take the keel or the rudder."); Destroy(boat); stage.Restore(); yield break; }

        Vector3 pos0 = rb.position; Quaternion rot0 = rb.rotation;
        Vector3 up = Vector3.up;
        Vector3 fwd = Vector3.ProjectOnPlane(hull.HullForward, up).normalized, side = Vector3.Cross(up, fwd);
        float pitch0 = hull.PitchDeg, y0 = rb.worldCenterOfMass.y, mass = rb.mass;
        float dt = Time.fixedDeltaTime;

        var rep = new StringBuilder();
        var csv = new StringBuilder("condition,heel_deg,V_m_s,V_reached_m_s,leeway_deg,leeway_reached_deg,heel_reached_deg,tow_N,tank_N,diff_pct," +
                                    "side_N,tank_side_N,side_diff_pct,clr_m,tank_clr_m,keel_side_N,rudder_side_N,hull_side_N,keel_drag_N,rudder_drag_N," +
                                    "keel_attack_deg,rudder_attack_deg,tank_appendage_N,sim_foil_drag_N,sink_mm_down,trim_deg_bow_up\n");
        rep.AppendLine("DSYHS TOW WITH KEEL AND RUDDER  " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        rep.AppendLine($"   Sysser 1, model scale: Lwl {Lwl:g} m, {mass:F2} kg in sea water (canoe body; the keel's volume and weight left out, as the tank's model floated at its lines).");
        rep.AppendLine($"   Hull model {hull.hullModel}, buoyancy {hull.mode}; floating trim {pitch0:F2}° (bow up +).");
        rep.AppendLine($"   Keel (DSYHS standard): root {KeelRoot} m, tip {KeelTip} m, span {KeelSpan} m, sweep {KeelSweep}° (quarter chord, assumed), leading edge {KeelLeFromAft} m forward of the aft end of the waterline.");
        rep.AppendLine($"      FoilForces reads: span {kf.span:F3} m, mean chord {kf.chord:F3} m, area {kf.area:F4} m², effective aspect ratio {kf.aspectRatio:F2} (end plate {kf.endPlate:g}); hull carry-over {(foils.hullCarryOver ? $"× {1f + 1.8f * hull.FloatingDraft / Mathf.Max(kf.span, 0.05f):F2} (1 + 1.8 × draft {hull.FloatingDraft:F3} m / span)" : "off")}.");
        rep.AppendLine($"   Rudder (DSYHS standard): root {RudderRoot} m, tip {RudderTip} m, span {RudderSpan} m, sweep {RudderSweep}°, leading edge {RudderLeFromAft} m forward of the aft end.");
        rep.AppendLine($"      FoilForces reads: span {rf.span:F3} m, mean chord {rf.chord:F3} m, area {rf.area:F4} m², effective aspect ratio {rf.aspectRatio:F2} (end plate {rf.endPlate:g}); rudder at 0°.");
        rep.AppendLine($"   Foil settings copied from the ILCA: {(own != null ? "yes" : "no (component defaults)")}; section max lift {foils.sectionMaxLift:g}, zero-lift drag {foils.zeroLiftDrag:g}, downwash {foils.downwash:g}, dynamic stall {foils.dynamicStall}, lift lag {foils.liftLag}.");
        rep.AppendLine("   Reference: TU Delft towing tank (DSYHS, CC0), fresh water converted to sea water (tools/dsyhs_appended.py).");
        rep.AppendLine("   As the tank: heel and yaw held, free to heave and pitch; towed level at a point on the hull's centre plane 0.255 m above the waterline; the");
        rep.AppendLine("   tank's trimming moment (bow down) and extra weight (at 1.12 m from the aft end) applied. Side force and its centre (+ forward of the centre of");
        rep.AppendLine("   gravity) from the forces holding sway and yaw, as the tank's two guides; the tow's own yaw moment when heeled is in both.");
        rep.AppendLine("   Heeled to starboard, the hull sliding to leeward (the sheet gives both angles positive to starboard; read as a sailing pair).");
        rep.AppendLine("   Independent except the keel's hull carry-over, fitted by Keuning and Verwerft to Delft series keels.");
        rep.AppendLine();
        rep.AppendLine("   heel  V m/s  leeway   tow N   tank N   diff    side N  tank N   diff    centre m  tank m    keel N  rudder N  hull N   keel α  rudder α  trim°");

        float integral = 0f, rollInt = 0f, yawInt = 0f, heelTarget = 0f, yawSign = 0f;
        Vector3 windward = -side;
        string group = null; float groupHeel = float.NaN;
        var sumRt = new List<float>(); var sumSide = new Dictionary<float, List<float>>(); var sumClr = new List<float>();
        foreach (var c in cases)
        {
            string g = $"{c.yawed}/{c.heel:F0}/{Mathf.RoundToInt(c.v * 10f)}";
            bool fresh = g != group;
            group = g;
            if (fresh)
            {
                // heeled to starboard about the tow line, the bow turned to windward by the leeway
                Quaternion heelQ = Quaternion.AngleAxis(-c.heel, fwd);
                Vector3 right = heelQ * (rot0 * Vector3.right);
                windward = c.heel > 0.1f && right.y > 0f ? side : -side;   // the high side
                yawSign = Mathf.Sign(Vector3.Dot(side, windward));          // + yaw (about up) moves the bow towards 'side'
                Quaternion rot = Quaternion.AngleAxis(yawSign * c.leeway, up) * heelQ * rot0;
                rb.position = pos0; rb.rotation = rot; boat.transform.SetPositionAndRotation(pos0, rot);
                rb.linearVelocity = fwd * c.v; rb.angularVelocity = Vector3.zero;
                if (!(Mathf.Abs(c.heel - groupHeel) < 0.1f)) rollInt = 0f;
                groupHeel = c.heel;
                heelTarget = hull.HeelDeg;
                if (cam != null) cam.Snap();
            }
            Vector3 want = Quaternion.AngleAxis(yawSign * c.leeway, up) * fwd;
            float settleT = fresh ? settle : settleSameSpeed;
            double sV = 0, sF = 0, sSide = 0, sYaw = 0, sLee = 0, sHeel = 0, sKs = 0, sRs = 0, sKd = 0, sRd = 0, sKa = 0, sRa = 0, sRise = 0, sTrim = 0; int n = 0;
            float t0 = Time.fixedTime;
            while (Time.fixedTime - t0 < settleT + average)
            {
                yield return new WaitForFixedUpdate();
                Vector3 v = rb.linearVelocity;
                float e = c.v - Vector3.Dot(v, fwd);
                const float cap = 80f;
                integral = Mathf.Clamp(integral + 40f * e * dt, -cap, cap);
                float force = Mathf.Clamp(60f * e + integral, -cap, cap);
                rb.AddForceAtPosition(fwd * force, boat.transform.TransformPoint(new Vector3(0f, TowHeight, LcbFromMid)));
                // the guides: sway held by a spring and damper on the centre of mass, yaw by a stiff spring to the case's heading
                Vector3 guide = side * -(1000f * Vector3.Dot(rb.worldCenterOfMass - pos0, side) + 400f * Vector3.Dot(v, side));
                rb.AddForce(guide);
                Vector3 head = Vector3.ProjectOnPlane(hull.HullForward, up).normalized;
                float off = Vector3.SignedAngle(head, want, up) * Mathf.Deg2Rad;
                // with an integral, so the hull's own turning moment does not add to the leeway (it did by 0.1 to 0.5°)
                yawInt = Mathf.Clamp(yawInt + 4000f * off * dt, -60f, 60f);
                float yawT = 2000f * off - 200f * rb.angularVelocity.y + yawInt;
                rb.AddTorque(up * yawT);
                // heel held about the level tow line (no yaw from it): spring, damper and integral
                float he = hull.HeelDeg - heelTarget;
                rollInt = Mathf.Clamp(rollInt + 20f * he * dt, -150f, 150f);
                rb.AddTorque(head * -(20f * he + 40f * Vector3.Dot(rb.angularVelocity, head) + rollInt));
                // the tank's trimming moment (bow down) and extra weight
                if (c.mTheta != 0f) rb.AddTorque(Vector3.Cross(up, head) * c.mTheta);
                if (c.extraWeight != 0f) rb.AddForceAtPosition(-up * c.extraWeight, boat.transform.TransformPoint(new Vector3(0f, 0f, aft + ExtraWeightFromAft)));
                if (Time.fixedTime - t0 < settleT) continue;
                n++; sV += Vector3.Dot(v, fwd); sF += force;
                sSide += -Vector3.Dot(guide, windward); sYaw += -yawT * yawSign;
                sLee += Vector3.Angle(head, fwd); sHeel += Mathf.Abs(hull.HeelDeg);
                Vector3 kF = kf.lift + kf.drag, rF = rf.lift + rf.drag;
                sKs += Vector3.Dot(kF, windward); sRs += Vector3.Dot(rF, windward);
                sKd += -Vector3.Dot(kF, fwd); sRd += -Vector3.Dot(rF, fwd);
                sKa += Mathf.Abs(kf.angleOfAttackDeg); sRa += Mathf.Abs(rf.angleOfAttackDeg);
                sRise += rb.worldCenterOfMass.y - y0; sTrim += hull.PitchDeg - pitch0;
            }
            float V = (float)(sV / n), F = (float)(sF / n), S = (float)(sSide / n), M = (float)(sYaw / n);
            float ks = (float)(sKs / n), rs = (float)(sRs / n), kd = (float)(sKd / n), rd = (float)(sRd / n);
            float clr = Mathf.Abs(S) > 0.5f ? M / S : float.NaN;
            float diff = (F - c.rt) / c.rt * 100f;
            float sideDiff = c.side > 0.5f ? (S - c.side) / c.side * 100f : float.NaN;
            // the tank's appendage share: with appendages less the bare hull at the same speed (upright only)
            float tankApp = !c.yawed ? c.rt - Interp(bare, c.v) : float.NaN;
            rep.AppendLine($"   {c.heel,4:F0}  {c.v,5:F3}  {c.leeway,5:F2}°  {F,6:F2}  {c.rt,6:F2}  {diff,6:F1} %  {S,6:F2}  {c.side,6:F2}  {(float.IsNaN(sideDiff) ? "     " : $"{sideDiff,5:F0} %")}  " +
                           $"{(float.IsNaN(clr) ? "        " : $"{clr,7:F3}")}  {(c.hasClr ? $"{c.clr,7:F3}" : "       ")}   {ks,6:F2}  {rs,6:F2}  {S - ks - rs,6:F2}   {sKa / n,5:F1}°  {sRa / n,5:F1}°  {sTrim / n,5:F2}" +
                           (c.yawed ? "" : $"   appendages: tank {tankApp:F2} N, sim foil drag {kd + rd:F2} N"));
            csv.AppendLine(string.Join(",", c.yawed ? "yawed" : "upright", F3(c.heel), F3(c.v), F3(V), F3(c.leeway), F3((float)(sLee / n)), F3((float)(sHeel / n)),
                                       F3(F), F3(c.rt), F3(diff), F3(S), F3(c.side), float.IsNaN(sideDiff) ? "" : F3(sideDiff),
                                       float.IsNaN(clr) ? "" : F3(clr), c.hasClr ? F3(c.clr) : "", F3(ks), F3(rs), F3(S - ks - rs), F3(kd), F3(rd),
                                       F3((float)(sKa / n)), F3((float)(sRa / n)), float.IsNaN(tankApp) ? "" : F3(tankApp), F3(kd + rd),
                                       F3((float)(-sRise / n * 1000.0)), F3((float)(sTrim / n))));
            sumRt.Add(diff);
            if (c.side > 2f)
            {
                if (!sumSide.TryGetValue(c.heel, out var l)) sumSide[c.heel] = l = new List<float>();
                l.Add(S / c.side);
                if (c.hasClr && !float.IsNaN(clr)) sumClr.Add(clr - c.clr);
            }
        }
        rep.AppendLine();
        rep.AppendLine("SUMMARY");
        rep.AppendLine($"   tow force: mean difference {Mean(sumRt):F1} %, largest {MaxAbs(sumRt):F1} % ({sumRt.Count} runs)");
        foreach (var kv in sumSide)
            rep.AppendLine($"   side force at {kv.Key:F0}° heel: sim / tank {Mean(kv.Value):F2} on average ({kv.Value.Count} runs with over 2 N in the tank)");
        if (sumClr.Count > 0)
            rep.AppendLine($"   centre of the side force: sim {Mean(sumClr) * 1000f:F0} mm from the tank's on average (+ = sim further forward), largest {MaxAbs(sumClr) * 1000f:F0} mm; Lwl {ModelLwl * 1000f:F0} mm");
        string dir = ProjectPaths.Results;
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "dsyhs_appended_report.txt"), rep.ToString());
        File.WriteAllText(Path.Combine(dir, "dsyhs_appended.csv"), csv.ToString());
        Debug.Log(rep.ToString());
        Destroy(boat);
        stage.Restore();
    }

    static float Mean(List<float> l) { if (l.Count == 0) return float.NaN; float s = 0f; foreach (var x in l) s += x; return s / l.Count; }
    static float MaxAbs(List<float> l) { float m = 0f; foreach (var x in l) if (Mathf.Abs(x) > Mathf.Abs(m)) m = x; return m; }

    static float Interp(List<Ref> refs, float v)
    {
        if (refs.Count == 0) return float.NaN;
        for (int i = 1; i < refs.Count; i++)
            if (refs[i].v >= v) return Mathf.Lerp(refs[i - 1].rt, refs[i].rt, Mathf.InverseLerp(refs[i - 1].v, refs[i].v, v));
        return refs[refs.Count - 1].rt;
    }

    /// <summary>The lowest point of the mesh on its centre line at z (mesh space), from the triangles seen from below.</summary>
    static float HullBottomY(Mesh mesh, float z)
    {
        Vector3[] v = mesh.vertices; int[] t = mesh.triangles;
        float x = 1e-3f, low = float.MaxValue;
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3 a = v[t[i]], b = v[t[i + 1]], d = v[t[i + 2]];
            float den = (b.z - d.z) * (a.x - d.x) + (d.x - b.x) * (a.z - d.z);
            if (Mathf.Abs(den) < 1e-12f) continue;
            float l1 = ((b.z - d.z) * (x - d.x) + (d.x - b.x) * (z - d.z)) / den;
            float l2 = ((d.z - a.z) * (x - d.x) + (a.x - d.x) * (z - d.z)) / den;
            float l3 = 1f - l1 - l2;
            if (l1 < -1e-5f || l2 < -1e-5f || l3 < -1e-5f) continue;
            low = Mathf.Min(low, l1 * a.y + l2 * b.y + l3 * d.y);
        }
        return low < float.MaxValue ? low : 0f;
    }

    /// <summary>A tapered, swept blade under the hull (boat space, + z forward): root chord at the top, its leading edge at
    /// leRootZ, the quarter-chord line swept aft by 'sweepDeg'; a diamond section of thickness 'tc' of the chord at 30 %
    /// of it. 'upInto' carries the outline on up into the hull by that much (m).</summary>
    static Transform Blade(Transform boat, string name, float leRootZ, float rootY, float cr, float ct, float span, float sweepDeg,
                           float tc, float upInto, Material mat)
    {
        float qcRoot = leRootZ - 0.25f * cr, qcTip = qcRoot - span * Mathf.Tan(sweepDeg * Mathf.Deg2Rad);
        float leTip = qcTip + 0.25f * ct, k = upInto / span;
        float leTop = leRootZ + (leRootZ - leTip) * k, cTop = cr + (cr - ct) * k;
        float yTop = rootY + upInto, yTip = rootY - span;
        var v = new List<Vector3>();
        void Section(float le, float c, float y)
        {
            float h = 0.5f * tc * c;
            v.Add(new Vector3(0f, y, le)); v.Add(new Vector3(h, y, le - 0.3f * c)); v.Add(new Vector3(0f, y, le - c)); v.Add(new Vector3(-h, y, le - 0.3f * c));
        }
        Section(leTop, cTop, yTop); Section(leTip, ct, yTip);
        var tris = new List<int>();
        Vector3 mid = Vector3.zero; foreach (var p in v) mid += p; mid /= v.Count;
        void Tri(int a, int b, int c)
        {
            // outward: the face's normal (Cross(b - a, c - a)) points away from the blade's middle
            if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), (v[a] + v[b] + v[c]) / 3f - mid) < 0f) { int s = b; b = c; c = s; }
            tris.Add(a); tris.Add(b); tris.Add(c);
        }
        for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; Tri(i, j, 4 + j); Tri(i, 4 + j, 4 + i); }
        Tri(0, 1, 2); Tri(0, 2, 3); Tri(4, 5, 6); Tri(4, 6, 7);
        var mesh = new Mesh { name = name };
        mesh.SetVertices(v); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var go = new GameObject(name);
        go.transform.SetParent(boat, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        if (mat != null) r.sharedMaterial = mat;
        return go.transform;
    }

    static List<Case> ReadAppended(string file)
    {
        var list = new List<Case>();
        string path = Path.Combine(ProjectPaths.Reference, file);
        if (!File.Exists(path)) return list;
        string[] head = null;
        foreach (var line in File.ReadAllLines(path))
        {
            if (line.StartsWith("#") || line.Trim().Length == 0) continue;
            var p = line.Split(',');
            if (head == null) { head = p; continue; }
            string Cell(string name) => p[System.Array.IndexOf(head, name)];
            float Col(string name) => float.Parse(Cell(name), Inv);
            string clr = Cell("clr_m_fwd_of_cog");
            list.Add(new Case
            {
                yawed = p[0] == "yawed", heel = Col("heel_deg"), v = Col("V_m_s"), leeway = Col("leeway_deg"),
                mTheta = Col("Mtheta_sea_Nm"), extraWeight = Col("FHsinphi_sea_N"), rt = Col("Rt_sea_N"), side = Col("side_sea_N"),
                hasClr = clr.Length > 0, clr = clr.Length > 0 ? float.Parse(clr, Inv) : 0f
            });
        }
        return list;
    }

    static string F3(float x) => x.ToString("0.###", Inv);

    static List<Ref> ReadReference(string file)
    {
        var list = new List<Ref>();
        string path = Path.Combine(ProjectPaths.Reference, file);
        if (!File.Exists(path)) return list;
        string[] head = null;
        foreach (var line in File.ReadAllLines(path))
        {
            if (line.StartsWith("#") || line.Trim().Length == 0) continue;
            var p = line.Split(',');
            if (head == null) { head = p; continue; }
            if (p[0] != "upright") continue;
            float Col(string name) => float.Parse(p[System.Array.IndexOf(head, name)], Inv);
            // tank z is written "+ down" but rises with speed where a displacement hull sinks: read negative as down
            float z = System.Array.IndexOf(head, "z_tank_mm_down") >= 0 ? Col("z_tank_mm_down") : Col("z_mm_down");
            list.Add(new Ref { v = Col("V_m_s"), rt = Col("Rt_sea_N"), sinkDown = -z, trimBowUp = -Col("theta_tank_deg_bow_down") });
        }
        return list;
    }
}
