using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using static SimFormat;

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
/// At a boat's size (the start menu's runs, "full size" menu items, "2" or "4" in the flag): the boat's prefab (the Delft
/// Sysser 1's: the OBJ hull × 6.25, a 10 m waterline, 9.4 t) is put on the water and towed; its physics hull is the same
/// OBJ at the prefab's size (its length over the OBJ's), on an invisible child. The tank runs are Froude-scaled to that
/// size here (speed × √λ; residuary part × λ³; ITTC 1957 friction recomputed at that size's Reynolds number; side force
/// × λ³, moments × λ⁴, lengths × λ); at 6.25 the bare runs equal ReferenceData/dsyhs_sysser01_full_scale.csv.
/// Lengths, mass, inertia, tow point and the holds' gains scale with it; the times to settle and average grow with √λ.
///
/// With keel and rudder ("3" in the flag at model scale, "4" at the boat's size): the DSYHS standard keel and
/// rudder (the series' appendage table: chords, span, sweep; leading edges where the tank put them) made as blades under the
/// hull and given to FoilForces with the ILCA's foil settings, then towed as the tank did: upright at its speeds, and
/// heeled 0 to 30° at leeway, heel and yaw held, free to heave and pitch, with the tank's trimming moment and extra
/// weight. Tow force, side force and where it acts (from the holds, as the tank's two guides) against
/// ReferenceData/dsyhs_sysser01_appended.csv (tools/dsyhs_appended.py). Sweep is read as the quarter-chord line's (assumed).
/// Not independent in one part: FoilForces' hull carry-over (Keuning and Verwerft) was fitted to Delft series keels.
///
/// Run: the start menu (Delft Sysser 1 > Tests: at the boat's size), Tools > Boat > Tests > Tow DSYHS Sysser 1 ... (diagnostic),
/// or put a line in TestResults/run_dsyhs.flag and Play: 1 bare at model scale, 2 bare at full size, 3 with keel and
/// rudder at model scale, 4 with keel and rudder at full size (full size: the first boat that lists the full-size tow).
/// Output: TestResults/dsyhs_tow_report.txt and dsyhs_tow.csv (full size: dsyhs_tow_full_*; with keel and rudder:
/// dsyhs_appended_*, at full size dsyhs_appended_full_*). Ungraded.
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
    BoatSettings _boat;
    /// <summary>Diagnostic (flag 5 model scale, 6 full size; with keel and rudder): the hull's slender-body side force and its Munk
    /// moment (HullFaceForces.sideLift) switched off, to see whether it doubles what the keel does. Outputs get "_nosidelift".</summary>
    bool _noHullSideLift;
    HullSpec _spec = HullSpec.Sysser1;
    float _heel;   // degrees the bare tow holds the hull heeled (0 = upright); the series' heeled runs
    float Volume => _spec.volume * _lam * _lam * _lam;
    float Lwl => _spec.lwl * _lam;
    float Bwl => _spec.bwl * _lam;
    float LcbFromMid => _spec.lcb * _lam;
    float TowHeight => _spec.towHeight * _lam;

    /// <summary>One Delft series hull at model scale: its mesh, its tank data and what the tank rig and the hydrostatics say
    /// about it. Read from the "# spec:" line of ReferenceData/dsyhs_sysserNN_bare_hull.csv (tools/dsyhs_reference.py).</summary>
    public sealed class HullSpec
    {
        public int number = 1;
        public float lwl = ModelLwl, bwl = ModelBwl, volume = ModelVolume, lcb = ModelLcb, wetted = 0.642534f, towHeight = ModelTowHeight;
        public string ObjPath => number == 1 ? DsyhsTowTest.ObjPath : $"Assets/Graphics/Models/DSYHS/Sysser{number:00}.obj";
        public string RefFile => $"dsyhs_sysser{number:00}_bare_hull.csv";
        public string MeshName => $"Sysser{number:00}";
        public string Suffix => number == 1 ? "" : $"_h{number}";
        public static HullSpec Sysser1 => new HullSpec();

        public static HullSpec Load(int number)
        {
            var h = new HullSpec { number = number };
            string path = Path.Combine(ProjectPaths.Reference, h.RefFile);
            if (!File.Exists(path)) return h;
            foreach (var line in File.ReadAllLines(path))
            {
                if (!line.StartsWith("# spec:")) continue;
                string body = line.Substring(7); int k = body.IndexOf('('); if (k >= 0) body = body.Substring(0, k);
                foreach (var kv in body.Split(','))
                {
                    var p = kv.Trim().Split('=');
                    if (p.Length != 2 || !float.TryParse(p[1].Trim(), NumberStyles.Float, Inv, out float v)) continue;
                    switch (p[0].Trim()) { case "lwl": h.lwl = v; break; case "bwl": h.bwl = v; break; case "volume": h.volume = v; break;
                                           case "lcb": h.lcb = v; break; case "wetted": h.wetted = v; break; case "towheight": h.towHeight = v; break; }
                }
                break;
            }
            return h;
        }
    }

    /// <summary>One tank speed of a bare tow: what the sim gave against the tank (model scale).</summary>
    public struct TowRow { public float fn, simN, tankN, diffPct, simTrim, tankTrim; }
    /// <summary>The rows of the last bare tow (Run), for the series grade.</summary>
    public readonly List<TowRow> Rows = new List<TowRow>();


    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        string flag = Path.Combine(ProjectPaths.Results, "run_dsyhs.flag");
        int req = PlayerPrefs.GetInt(RequestKey, 0);
        if (req <= 0 && File.Exists(flag)) { string f = File.ReadAllText(flag).Trim(); req = f == "2" ? 2 : f == "3" ? 3 : f == "4" ? 4 : f == "5" ? 5 : f == "6" ? 6 : f == "7" ? 7 : 1; }
        if (req <= 0) return;
        PlayerPrefs.DeleteKey(RequestKey); PlayerPrefs.Save();
        if (req == 7) { LaunchSeries(); return; }
        Launch(req == 2 || req == 4 || req == 6 ? DelftBoat() : null, req >= 3, req >= 5);
    }

    /// <summary>Starts a tow now, in Play (the start menu uses this): with the boat's prefab at its size, or with no boat
    /// the tank's own 1.6 m model; bare, or with the standard keel and rudder.</summary>
    public static DsyhsTowTest Launch(BoatSettings boat, bool keelAndRudder, bool noHullSideLift = false)
    {
        if (boat != null && boat.prefab == null) Debug.LogWarning($"DsyhsTowTest: {boat.Title} has no prefab; towing the tank model.");
        var go = new GameObject(keelAndRudder ? "DSYHS tow test, keel and rudder" : "DSYHS tow test");
        var t = go.AddComponent<DsyhsTowTest>();
        t._boat = boat != null && boat.prefab != null ? boat : null;
        t._noHullSideLift = noHullSideLift;
        string flag = Path.Combine(ProjectPaths.Results, "run_dsyhs.flag");
        t.StartCoroutine(t.ThenDone(keelAndRudder ? t.RunAppended(flag) : t.Run(flag)));
        return t;
    }

    // ---------- the series: dinghy-like Delft hulls, graded, independent ----------

    /// <summary>The Delft hulls towed and graded, nearest the ILCA's slenderness and beam-to-draught first (tools/dsyhs_hull.py).</summary>
    public static readonly int[] SeriesHulls = { 26, 33, 24, 28 };
    /// <summary>Shown beside them, not graded: the deep, beamy parent hull the General model is known to over-predict.</summary>
    public const int SeriesReferenceHull = 1;
    // Limits: 15 % and 0.5° were fixed before the first run (2026-12-17); the author then set one rule for every derivative check, 5 % of the
    // reference (same day, after the first run: the grades are not comparable with the first run's). Trim passes through zero, so its 5 % is of the
    // tank's largest trim in the band, per hull (SeriesTrimShare).
    public const float SeriesForceLimit = 5f, SeriesTrimShare = 0.05f, SeriesFnLow = 0.25f, SeriesFnHigh = 0.76f;
    /// <summary>The heeled bare-hull tows (the tank's runs are all at 20°; added the same day, the limit again set before the first run):
    /// tow force within SeriesForceLimit over Fn SeriesFnLow to SeriesHeelFnHigh.</summary>
    public const float SeriesHeel = 20f, SeriesHeelFnHigh = 0.55f;
    static bool HasRows(string refFile, float heel) => ReadReference(refFile, heel).Count > 0;
    public float SeriesGrade { get; private set; } = float.NaN;
    public int SeriesPassed { get; private set; }
    public int SeriesTotal { get; private set; }

    /// <summary>Starts the series now, in Play: bare tows of each hull in SeriesHulls at the tank's speeds, graded, then the parent hull.</summary>
    public static DsyhsTowTest LaunchSeries()
    {
        var go = new GameObject("DSYHS series tow test");
        var t = go.AddComponent<DsyhsTowTest>();
        string flag = Path.Combine(ProjectPaths.Results, "run_dsyhs.flag");
        t.StartCoroutine(t.ThenDone(t.RunSeries(flag)));
        return t;
    }

    IEnumerator RunSeries(string flag)
    {
        var all = new List<int>(SeriesHulls) { SeriesReferenceHull };
        var rep = new StringBuilder();
        var csv = new StringBuilder("hull,graded,Fn,sim_N,tank_N,diff_pct,sim_trim_deg_bow_up,tank_trim_deg_bow_up,trim_error_deg\n");
        var checks = new StringBuilder();
        var tables = new StringBuilder();
        float sum = 0f; int pass = 0, total = 0;
        foreach (int n in all)
        {
            _spec = HullSpec.Load(n);
            _lam = 1f; _boat = null;
            _heel = 0f;
            yield return Run(flag);
            var upRows = new List<TowRow>(Rows);
            var heelRows = new List<TowRow>();
            if (HasRows(_spec.RefFile, SeriesHeel))
            {
                _heel = SeriesHeel;
                yield return Run(flag);
                heelRows.AddRange(Rows);
                _heel = 0f;
            }
            bool graded = n != SeriesReferenceHull;
            float worstF = 0f, worstT = 0f, peakT = 0f, worstHi = 0f, maxFn = 0f, worstHeel = 0f; int inBand = 0, inHi = 0, inHeel = 0;
            tables.AppendLine($"   Sysser {n}  (Lwl {_spec.lwl:0.##} m, Bwl {_spec.bwl:0.###} m, {_spec.volume * 1000f:F1} L, tank towing point {_spec.towHeight * 100f:F1} cm up)" + (graded ? "" : "   reference case, not graded"));
            tables.AppendLine("      Fn     sim N   tank N    diff    trim°  tank°   trim err");
            foreach (var r in upRows)
            {
                float te = r.simTrim - r.tankTrim;
                maxFn = Mathf.Max(maxFn, r.fn);
                bool band = r.fn >= SeriesFnLow && r.fn <= SeriesFnHigh, hi = r.fn > SeriesFnHigh;
                if (band) { worstF = Mathf.Max(worstF, Mathf.Abs(r.diffPct)); worstT = Mathf.Max(worstT, Mathf.Abs(te)); peakT = Mathf.Max(peakT, Mathf.Abs(r.tankTrim)); inBand++; }
                if (hi) { worstHi = Mathf.Max(worstHi, Mathf.Abs(r.diffPct)); inHi++; }
                tables.AppendLine($"      {r.fn,5:F3}  {r.simN,7:F2}  {r.tankN,7:F2}  {r.diffPct,6:F1} %  {r.simTrim,5:F2}  {r.tankTrim,5:F2}  {te,6:F2}{(band ? "" : hi ? "  (above the band)" : "  (below the band)")}");
                csv.AppendLine(string.Join(",", n.ToString(), graded ? "1" : "0", F3(r.fn), F3(r.simN), F3(r.tankN), F3(r.diffPct), F3(r.simTrim), F3(r.tankTrim), F3(te)));
            }
            tables.AppendLine();
            if (heelRows.Count > 0)
            {
                tables.AppendLine($"   Sysser {n} held heeled {SeriesHeel:0}°");
                tables.AppendLine("      Fn     sim N   tank N    diff    trim°  tank°");
                foreach (var r in heelRows)
                {
                    bool band = r.fn >= SeriesFnLow && r.fn <= SeriesHeelFnHigh;
                    if (band) { worstHeel = Mathf.Max(worstHeel, Mathf.Abs(r.diffPct)); inHeel++; }
                    tables.AppendLine($"      {r.fn,5:F3}  {r.simN,7:F2}  {r.tankN,7:F2}  {r.diffPct,6:F1} %  {r.simTrim,5:F2}  {r.tankTrim,5:F2}{(band ? "" : "  (outside the band)")}");
                    csv.AppendLine(string.Join(",", n + "_heel" + SeriesHeel.ToString("0"), graded ? "1" : "0", F3(r.fn), F3(r.simN), F3(r.tankN), F3(r.diffPct), F3(r.simTrim), F3(r.tankTrim), F3(r.simTrim - r.tankTrim)));
                }
                tables.AppendLine();
            }
            if (inBand == 0) { checks.AppendLine($"           Sysser {n}: no tank speeds in the band (run failed?)"); continue; }
            if (!graded)
            {
                checks.AppendLine($"    -  not graded  Sysser {n} (parent hull, beamy and deep): tow force worst {worstF:F1} %, trim worst {worstT:F2}° over Fn {SeriesFnLow:0.00} to {SeriesFnHigh:0.00}" + (inHeel > 0 ? $"; heeled {SeriesHeel:0}° force worst {worstHeel:F1} %" : ""));
                continue;
            }
            void Check(string what, float err, float limit, string detail)
            {
                float g = TestGrade.FromError(err, limit); bool ok = g >= 0.75f;
                checks.AppendLine($"   {TestGrade.Tag(g, ok)}  derivative [{TestGrade.Untouched}]  Sysser {n}: {what}   {detail}");
                sum += g; total++; if (ok) pass++;
            }
            Check($"tow force within {SeriesForceLimit:0} % of the tank, Fn {SeriesFnLow:0.00} to {SeriesFnHigh:0.00}", worstF, SeriesForceLimit, $"worst {worstF:F1} %");
            Check($"trim within {SeriesTrimShare * 100f:0} % of the tank's largest trim ({SeriesTrimShare * peakT:F2}° of {peakT:F2}°), Fn {SeriesFnLow:0.00} to {SeriesFnHigh:0.00}", worstT, SeriesTrimShare * peakT, $"worst {worstT:F2}°");
            if (inHi > 0) Check($"tow force within {SeriesForceLimit:0} % of the tank, Fn above {SeriesFnHigh:0.00} to {maxFn:0.00}", worstHi, SeriesForceLimit, $"worst {worstHi:F1} %");
            if (inHeel > 0) Check($"heeled {SeriesHeel:0}°: tow force within {SeriesForceLimit:0} % of the tank, Fn {SeriesFnLow:0.00} to {SeriesHeelFnHigh:0.00}", worstHeel, SeriesForceLimit, $"worst {worstHeel:F1} %");
        }
        SeriesPassed = pass; SeriesTotal = total; SeriesGrade = total > 0 ? sum / total : float.NaN;

        rep.AppendLine("DSYHS SERIES TOW  " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        rep.AppendLine("   Dinghy-like hulls of the Delft Systematic Yacht Hull Series (model scale, 2 m waterline), towed upright, free to heave and pitch,");
        rep.AppendLine("   yaw and sway held, at the tank's speeds, flat water, no wind. Tank data: TU Delft (CC0) in sea water with ITTC 1957 friction.");
        rep.AppendLine("   DERIVATIVE, data untouched: nothing in the sim was built or fitted from these hulls (the General hull model takes the mesh and the volume only).");
        rep.AppendLine($"   Limits: 5 % of the tank's value for every check (the author's one rule, set 2026-12-17 after the first run at 15 % and 0.5°): tow force {SeriesForceLimit:0} %, trim {SeriesTrimShare * 100f:0} % of the largest tank trim, heeled {SeriesHeel:0}° runs force {SeriesForceLimit:0} %. Hulls chosen as nearest the ILCA (slenderness, beam over draught); the rest of the series is a hold-out.");
        rep.AppendLine("   26 (B/T 12.9), 33 (10.9), 24 (11.0, tank to Fn 1.15), 28 (6.8, to Fn 1.10). Meshes from the IGES surfaces, volume within 1 to 3 % of the hydrostatics.");
        rep.AppendLine();
        rep.Append(checks);
        rep.AppendLine();
        rep.AppendLine($"RESULT  grade {TestGrade.Percent(SeriesGrade)}  ({pass}/{total} checks within limit)");
        rep.AppendLine();
        rep.Append(tables);
        string dir = ProjectPaths.Results;
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "dsyhs_series_report.txt"), rep.ToString());
        File.WriteAllText(Path.Combine(dir, "dsyhs_series.csv"), csv.ToString());
        TestGrade.AppendHistory(Path.Combine(dir, "dsyhs_series_history.csv"), "time,grade_pct,pass,total",
            $"{System.DateTime.Now:yyyy-MM-dd HH:mm},{(SeriesGrade * 100f).ToString("0.0", Inv)},{pass},{total}");
        Debug.Log(rep.ToString());
    }

    /// <summary>The tow has ended: its report is written, or it could not start.</summary>
    public bool Done { get; private set; }
    System.Collections.IEnumerator ThenDone(System.Collections.IEnumerator run)
    {
        yield return run;
        Done = true;
    }

    /// <summary>The boat the full-size flags and menu items tow: the first in the menu that lists the full-size tow.</summary>
    public static BoatSettings DelftBoat()
    {
        var all = new List<BoatSettings>(Resources.LoadAll<BoatSettings>("Boats"));   // BoatCatalog.Folder (the menu's assembly)
        all.Sort((a, b) => a.menuOrder.CompareTo(b.menuOrder));
        foreach (var b in all)
            if (b.tests != null && b.tests.Contains(BoatTest.DelftTowFullSize) && b.prefab != null) return b;
        Debug.LogWarning("DsyhsTowTest: no boat lists the full-size tow; towing the tank model.");
        return null;
    }

    /// <summary>Puts the boat's prefab in the scene and sets the scale λ from its length over the OBJ's (1 and null with
    /// no boat: the tank model, built from the OBJ alone).</summary>
    GameObject Picture()
    {
        _lam = 1f;
        if (_boat == null) return null;
        Mesh model = ObjMesh.Read(Path.Combine(ProjectPaths.Root, DsyhsTowTest.ObjPath), 1f, "Sysser01");
        var go = Instantiate(_boat.prefab, Vector3.zero, Quaternion.identity);
        go.name = _boat.Title + " (towed)";
        var rs = go.GetComponentsInChildren<Renderer>();
        if (model == null || rs.Length == 0) { Debug.LogWarning("DsyhsTowTest: the prefab has no picture to measure; scale × " + FullScale); _lam = FullScale; return go; }
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        _lam = b.size.z / model.bounds.size.z;
        return go;
    }

    // ---------- the tank's runs Froude-scaled to the towed size ----------

    // wetted area and length for ITTC 1957 friction (model scale): the canoe body; the keel and rudder on their mean chords
    static readonly Vector2[] BareParts = { new Vector2(0.642534f, ModelLwl) };
    static readonly Vector2[] AppendedParts =
    {
        new Vector2(0.642534f, ModelLwl), new Vector2(0.1539f, 0.5f * (KeelRoot + KeelTip)), new Vector2(0.055f, 0.5f * (RudderRoot + RudderTip))
    };

    /// <summary>ITTC 1957 friction in sea water at speed v (at the scaled size) on the parts scaled by lam.</summary>
    static float Friction(Vector2[] parts, float v, float lam)
    {
        float f = 0f;
        foreach (var part in parts)
        {
            float re = Mathf.Max(v * part.y * lam / Physical.WaterViscosity, 1e3f), lg = Mathf.Log10(re) - 2f;
            f += 0.5f * Physical.WaterDensity * v * v * part.x * lam * lam * 0.075f / (lg * lg);
        }
        return f;
    }

    /// <summary>A model-scale sea-water resistance at model speed vm, Froude-scaled: residuary × λ³, friction at the new size.</summary>
    static float ResistanceAt(float rt, float vm, float lam, Vector2[] parts) =>
        lam == 1f ? rt : (rt - Friction(parts, vm, 1f)) * lam * lam * lam + Friction(parts, vm * Mathf.Sqrt(lam), lam);

    struct Ref { public float v, rt, sinkDown, trimBowUp; }

    IEnumerator Run(string flag)
    {
        yield return null;   // the race and other boot code saw the flag; now it can go
        if (File.Exists(flag)) File.Delete(flag);

        var picture = Picture();
        bool full = _lam > 1.01f;
        float sq = Mathf.Sqrt(_lam), l3 = _lam * _lam * _lam, l4 = l3 * _lam;
        float settleT = settle * sq, averageT = average * sq;
        var refs = Scaled(ReadReference(_spec.RefFile, _heel));
        Mesh mesh = ObjMesh.Read(Path.Combine(ProjectPaths.Root, _spec.ObjPath), _lam, _spec.MeshName);
        if (refs.Count == 0 || mesh == null) { Debug.LogError($"DsyhsTowTest: {_spec.RefFile} or {_spec.ObjPath} missing."); if (picture != null) Destroy(picture); yield break; }
        Rows.Clear();
        float maxRt = 0f; foreach (var q in refs) maxRt = Mathf.Max(maxRt, q.rt);

        var stage = Stage.Aside();
        var boat = MakeHull(stage, mesh, picture, full ? "Sysser01 full size (towed)" : $"{_spec.MeshName} (towed)", out var rb, out var hull);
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
        rep.AppendLine($"   Sysser {_spec.number} bare hull, {SizeText()}: Lwl {Lwl:0.###} m, {mass:F2} kg in sea water ({Volume:0.####} m³), {(_heel > 0f ? $"held heeled {_heel:0}° (roll spring and damper)" : "upright")}, free to heave and pitch.");
        rep.AppendLine($"   Mesh {mesh.triangles.Length / 3} triangles; hull model {hull.hullModel}, buoyancy {hull.mode}; floating trim {pitch0:F2}° (bow up +).");
        rep.AppendLine(full ? $"   Reference: TU Delft towing tank (DSYHS, CC0) in sea water, Froude-scaled here × {_lam:0.###} (residuary × λ³, ITTC 1957 friction at this size); settle " + $"{settleT:F0} s, average {averageT:F0} s."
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
                float cap = Mathf.Max(80f * l3, 1.6f * maxRt);
                integral = Mathf.Clamp(integral + 40f * l3 / sq * e * Time.fixedDeltaTime, -cap, cap);
                float force = Mathf.Clamp(60f * l3 * e + integral, -cap, cap);
                Vector3 at = rb.worldCenterOfMass; at.y = pos0.y + TowHeight;
                rb.AddForceAtPosition(fwd * force, at);
                rb.AddForce(side * (-400f * l3 / sq * Vector3.Dot(v, side)));
                float off = Vector3.SignedAngle(Vector3.ProjectOnPlane(hull.HullForward, Vector3.up), fwd, Vector3.up) * Mathf.Deg2Rad;
                // stiff, as the tank's guide: the hull's own turning moment (Munk) is about 40 kg × U² per radian
                rb.AddTorque(Vector3.up * (2000f * l4 * off - 200f * l4 * sq * rb.angularVelocity.y));
                yawMax = Mathf.Max(yawMax, Mathf.Abs(off) * Mathf.Rad2Deg);
                // roll held upright, as in the tank; or at the heel asked for (a stiff spring: the hull's own righting moment is under 10 N·m at 20°)
                float rollK = _heel > 0f ? 25f : 2f;
                rb.AddTorque(hull.HullForward * (-rollK * l4 * (hull.HeelDeg - _heel) - 1.5f * l4 * sq * Vector3.Dot(rb.angularVelocity, hull.HullForward)));
                if (Time.fixedTime - t0 < settleT) continue;
                n++; sV += Vector3.Dot(v, fwd); sF += force; sFr += faces.FrictionN; sW += faces.WaveMakingN; sC += faces.ResistanceN - faces.FrictionN - faces.WaveMakingN;
                float trim = hull.PitchDeg - pitch0;
                sRise += rb.worldCenterOfMass.y - y0; sTrim += trim; sTrim2 += trim * trim;
            }
            float V = (float)(sV / n), F = (float)(sF / n), rise = (float)(sRise / n), tr = (float)(sTrim / n);
            float sd = Mathf.Sqrt(Mathf.Max(0f, (float)(sTrim2 / n) - tr * tr));
            float fn = r.v / Mathf.Sqrt(9.81f * Lwl), diff = (F - r.rt) / r.rt * 100f;
            rep.AppendLine($"   {r.v,5:F3}  {V,5:F3}  {fn,5:F3}  {F,7:F2}  {r.rt,7:F2}  {diff,6:F1} %  {sFr / n,6:F2}  {sW / n,6:F2}  {sC / n,6:F2}  {-rise * 1000f,6:F1}  {r.sinkDown,6:F1}  {tr,6:F2}  {r.trimBowUp,6:F2}   yaw ≤ {yawMax:F1}°");
            Rows.Add(new TowRow { fn = fn, simN = F, tankN = r.rt, diffPct = diff, simTrim = tr, tankTrim = r.trimBowUp });
            csv.AppendLine(string.Join(",", F3(r.v), F3(V), F3(fn), F3(F), F3(r.rt), F3(diff), F3((float)(sFr / n)), F3((float)(sW / n)), F3((float)(sC / n)),
                                       F3(-rise * 1000f), F3(r.sinkDown), F3(tr), F3(r.trimBowUp), F3(sd), F3(yawMax)));
        }
        string dir = ProjectPaths.Results;
        Directory.CreateDirectory(dir);
        string name = (full ? "dsyhs_tow_full" : "dsyhs_tow") + _spec.Suffix + (_heel > 0f ? $"_heel{_heel:0}" : "");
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
        float _wind, _dir, _zoom = 1f;
        bool _flat;
        /// <summary>The scene boat's waterline length (m), to frame a towed hull of another size alike.</summary>
        public float sceneLwl = 3.79f;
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
            if (s.cam != null) s._zoom = s.cam.Zoom;
            s.start = s.ilca != null ? s.ilca.transform.position : Vector3.zero;
            s.seaLevel = s._sea != null ? s._sea.BaseHeight : 0f;
            if (s.ilca != null)
            {
                var hydro = s.ilca.GetComponent<HullHydrodynamics>();
                if (hydro != null) s.sceneLwl = hydro.waterlineLength;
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
            if (cam != null) cam.Zoom = _zoom;
        }
    }

    /// <summary>The towed hull: its own Rigidbody (mass from the displaced volume, centre of mass over the centre of
    /// buoyancy on the waterline, assumed radii of gyration) with HullBuoyancy, heading south from the ILCA's spot.</summary>
    GameObject MakeHull(Stage stage, Mesh mesh, GameObject picture, string name, out Rigidbody rb, out HullBuoyancy hull)
    {
        var boat = picture != null ? picture : new GameObject(name);
        // towed south, away from the sample island north of the start
        boat.transform.SetPositionAndRotation(new Vector3(stage.start.x, stage.seaLevel, stage.start.z), Quaternion.Euler(0f, 180f, 0f));
        rb = boat.GetComponent<Rigidbody>();
        if (rb == null) rb = boat.AddComponent<Rigidbody>();
        float mass = Physical.WaterDensity * Volume;
        rb.mass = mass;
        rb.automaticCenterOfMass = false; rb.automaticInertiaTensor = false;
        rb.centerOfMass = new Vector3(0f, 0f, LcbFromMid);
        float kPitch = 0.25f * Lwl, kRoll = 0.4f * Bwl;
        rb.inertiaTensor = new Vector3(mass * kPitch * kPitch, mass * kPitch * kPitch, mass * kRoll * kRoll);
        rb.inertiaTensorRotation = Quaternion.identity;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        // the water reads this mesh; with a prefab it is invisible under the prefab's own picture
        var hullGo = new GameObject("Hull1");
        hullGo.transform.SetParent(boat.transform, false);
        hullGo.AddComponent<MeshFilter>().sharedMesh = mesh;
        if (picture == null)
        {
            var rend = hullGo.AddComponent<MeshRenderer>();
            if (stage.hullMat != null) rend.sharedMaterial = stage.hullMat;
        }
        hull = boat.AddComponent<HullBuoyancy>();
        hull.flatWater = true;                     // the hull reads the water as the still level, not the waves
        if (_boat != null && _boat.useHullForceTable) hull.hullForceTable = _boat.hullForceTable;   // the full-size boat's table, if it has one (Michell otherwise)
        if (stage.cam != null)
        {
            stage.cam.MainTarget = rb;
            stage.cam.Zoom = Lwl / Mathf.Max(stage.sceneLwl, 0.5f);   // framed as the scene boat is: the 1.6 m model closer, a 10 m hull further
        }
        return boat;
    }

    static bool Started(GameObject boat)
    {
        var hydro = boat.GetComponent<HullHydrodynamics>();
        if (hydro != null && hydro.Ready && boat.GetComponent<HullFaceForces>() != null) return true;
        Debug.LogError("DsyhsTowTest: the general hull model did not start on the towed hull (needs Plane buoyancy and General hull model).");
        return false;
    }

    // ---------- with the standard keel and rudder ----------

    // DSYHS appendage table and the tank's positions (model scale, m; × λ at other sizes): leading edges forward of ordinate 0, the aft end
    // of the waterline (the side force guides sit 0.5 m either side of its middle, so ordinate 0 is at -Lwl/2 here)
    const float KeelRoot = 0.414f, KeelTip = 0.262f, KeelSpan = 0.219f, KeelSweep = 45f, KeelThick = 0.15f, KeelLeFromAft = 1.083f;
    const float RudderRoot = 0.124f, RudderTip = 0.096f, RudderSpan = 0.096f, RudderSweep = 5.4f, RudderThick = 0.12f, RudderLeFromAft = 0.124f;
    const float ExtraWeightFromAft = 1.12f;
    [Min(1f)] public float settleSameSpeed = 3f;

    struct Case { public bool yawed; public float heel, v, vm, leeway, mTheta, extraWeight, rt, side, clr; public bool hasClr; }

    string SizeText() => _lam > 1.01f ? $"{(_boat != null ? _boat.Title + ", " : "")}model × {_lam:0.###}" : "model scale";

    /// <summary>The bare runs at the towed size.</summary>
    List<Ref> Scaled(List<Ref> refs)
    {
        float sq = Mathf.Sqrt(_lam);
        for (int i = 0; i < refs.Count; i++)
        {
            var r = refs[i];
            r.rt = ResistanceAt(r.rt, r.v, _lam, BareParts); r.v *= sq; r.sinkDown *= _lam;
            refs[i] = r;
        }
        return refs;
    }

    IEnumerator RunAppended(string flag)
    {
        yield return null;
        if (File.Exists(flag)) File.Delete(flag);
        var picture = Picture();
        float lam = _lam, sq = Mathf.Sqrt(lam), l2 = lam * lam, l3 = l2 * lam, l4 = l3 * lam;
        bool full = lam > 1.01f;
        var cases = ReadAppended("dsyhs_sysser01_appended.csv");
        var bare = Scaled(ReadReference("dsyhs_sysser01_bare_hull.csv"));
        Mesh mesh = ObjMesh.Read(Path.Combine(ProjectPaths.Root, ObjPath), lam, "Sysser01");
        if (cases.Count == 0 || mesh == null) { Debug.LogError("DsyhsTowTest: dsyhs_sysser01_appended.csv or Sysser01.obj missing."); if (picture != null) Destroy(picture); yield break; }
        // upright first, then each heel; within it by speed, then leeway: the hull is put back only when speed or heel changes
        cases.Sort((a, b) =>
        {
            int c = a.yawed.CompareTo(b.yawed); if (c != 0) return c;
            c = a.heel.CompareTo(b.heel); if (c != 0) return c;
            c = Mathf.RoundToInt(a.vm * 10f).CompareTo(Mathf.RoundToInt(b.vm * 10f)); if (c != 0) return c;
            return a.leeway.CompareTo(b.leeway);
        });
        // the tank's runs at this size (Froude scaling)
        for (int i = 0; i < cases.Count; i++)
        {
            var c = cases[i];
            c.rt = ResistanceAt(c.rt, c.vm, lam, AppendedParts); c.v = c.vm * sq;
            c.side *= l3; c.clr *= lam; c.mTheta *= l4; c.extraWeight *= l3;
            cases[i] = c;
        }

        var stage = Stage.Aside();
        var cam = stage.cam;
        Material bladeMat = stage.hullMat;
        if (picture != null) { var pr = picture.GetComponentInChildren<Renderer>(); if (pr != null && pr.sharedMaterial != null) bladeMat = pr.sharedMaterial; }
        var boat = MakeHull(stage, mesh, picture, "Sysser01 with keel and rudder (towed)", out var rb, out var hull);
        float aft = -0.5f * Lwl;
        float keelLe = aft + KeelLeFromAft * lam, rudderLe = aft + RudderLeFromAft * lam;
        float keelTop = HullBottomY(mesh, keelLe - 0.5f * KeelRoot * lam), rudderTop = HullBottomY(mesh, rudderLe - 0.5f * RudderRoot * lam);
        // the keel reaches 3 cm (model scale) into the hull (FoilForces cuts it at the hull's bottom); the rudder starts at the bottom
        var keel = Blade(boat.transform, "Keel", keelLe, keelTop, KeelRoot * lam, KeelTip * lam, KeelSpan * lam, KeelSweep, KeelThick, 0.03f * lam, bladeMat);
        var rudder = Blade(boat.transform, "Rudder", rudderLe, rudderTop, RudderRoot * lam, RudderTip * lam, RudderSpan * lam, RudderSweep, RudderThick, 0f, bladeMat);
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
        if (_noHullSideLift) boat.GetComponent<HullFaceForces>().sideLift = false;
        var kf = foils.foils[0]; var rf = foils.foils[1];
        if (!kf.ready || !rf.ready) { Debug.LogError("DsyhsTowTest: FoilForces did not take the keel or the rudder."); Destroy(boat); stage.Restore(); yield break; }
        float settleNew = settle * sq, settleSame = settleSameSpeed * sq, averageT = average * sq;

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
        rep.AppendLine($"   Sysser 1, {SizeText()}: Lwl {Lwl:0.###} m, {mass:F2} kg in sea water (canoe body; the keel's volume and weight left out, as the tank's model floated at its lines).");
        rep.AppendLine($"   Hull model {hull.hullModel}, buoyancy {hull.mode}; floating trim {pitch0:F2}° (bow up +).");
        rep.AppendLine($"   Keel (DSYHS standard): root {KeelRoot * lam:0.###} m, tip {KeelTip * lam:0.###} m, span {KeelSpan * lam:0.###} m, sweep {KeelSweep}° (quarter chord, assumed), leading edge {KeelLeFromAft * lam:0.###} m forward of the aft end of the waterline.");
        rep.AppendLine($"      FoilForces reads: span {kf.span:F3} m, mean chord {kf.chord:F3} m, area {kf.area:F4} m², effective aspect ratio {kf.aspectRatio:F2} (end plate {kf.endPlate:g}); hull carry-over {(foils.hullCarryOver ? $"× {1f + 1.8f * hull.FloatingDraft / Mathf.Max(kf.span, 0.05f):F2} (1 + 1.8 × draft {hull.FloatingDraft:F3} m / span)" : "off")}.");
        rep.AppendLine($"   Rudder (DSYHS standard): root {RudderRoot * lam:0.###} m, tip {RudderTip * lam:0.###} m, span {RudderSpan * lam:0.###} m, sweep {RudderSweep}°, leading edge {RudderLeFromAft * lam:0.###} m forward of the aft end.");
        rep.AppendLine($"      FoilForces reads: span {rf.span:F3} m, mean chord {rf.chord:F3} m, area {rf.area:F4} m², effective aspect ratio {rf.aspectRatio:F2} (end plate {rf.endPlate:g}); rudder at 0°.");
        rep.AppendLine($"   Foil settings copied from the ILCA: {(own != null ? "yes" : "no (component defaults)")}; section max lift {foils.sectionMaxLift:g}, zero-lift drag {foils.zeroLiftDrag:g}, downwash {foils.downwash:g}, dynamic stall {foils.dynamicStall}, lift lag {foils.liftLag}.");
        rep.AppendLine("   Reference: TU Delft towing tank (DSYHS, CC0), fresh water converted to sea water (tools/dsyhs_appended.py)" +
                       (full ? $", Froude-scaled here × {lam:0.###} (residuary × λ³ with ITTC 1957 friction on hull, keel and rudder at this size; side force × λ³, moments × λ⁴); settle {settleNew:F0} s ({settleSame:F1} s at the same speed), average {averageT:F1} s." : "."));
        rep.AppendLine($"   As the tank: heel and yaw held, free to heave and pitch; towed level at a point on the hull's centre plane {TowHeight:0.###} m above the waterline; the");
        rep.AppendLine($"   tank's trimming moment (bow down) and extra weight (at {ExtraWeightFromAft * lam:0.###} m from the aft end) applied. Side force and its centre (+ forward of the centre of");
        rep.AppendLine("   gravity) from the forces holding sway and yaw, as the tank's two guides; the tow's own yaw moment when heeled is in both.");
        rep.AppendLine("   Heeled to starboard, the hull sliding to leeward (the sheet gives both angles positive to starboard; read as a sailing pair).");
        rep.AppendLine(full && _boat != null && _boat.useHullForceTable
            ? "   Not independent: the hull forces come from this boat's hull table, corrected to this tank; the keel's hull carry-over was fitted by Keuning and Verwerft to Delft series keels."
            : "   Independent except the keel's hull carry-over, fitted by Keuning and Verwerft to Delft series keels.");
        rep.AppendLine();
        rep.AppendLine("   heel  V m/s  leeway   tow N   tank N   diff    side N  tank N   diff    centre m  tank m    keel N  rudder N  hull N   keel α  rudder α  trim°");

        float integral = 0f, rollInt = 0f, yawInt = 0f, heelTarget = 0f, yawSign = 0f;
        Vector3 windward = -side;
        string group = null; float groupHeel = float.NaN;
        var sumRt = new List<float>(); var sumSide = new Dictionary<float, List<float>>(); var sumClr = new List<float>();
        var sumUpright = new List<float>(); var sumYawed = new List<float>();   // graded tow force differences (SMS checks)
        foreach (var c in cases)
        {
            string g = $"{c.yawed}/{c.heel:F0}/{Mathf.RoundToInt(c.vm * 10f)}";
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
            float settleT = fresh ? settleNew : settleSame;
            double sV = 0, sF = 0, sSide = 0, sYaw = 0, sLee = 0, sHeel = 0, sKs = 0, sRs = 0, sKd = 0, sRd = 0, sKa = 0, sRa = 0, sRise = 0, sTrim = 0; int n = 0;
            float t0 = Time.fixedTime;
            while (Time.fixedTime - t0 < settleT + averageT)
            {
                yield return new WaitForFixedUpdate();
                Vector3 v = rb.linearVelocity;
                float e = c.v - Vector3.Dot(v, fwd);
                // the holds' gains scale so the hull moves as the tank model would, √λ slower (forces λ³, moments λ⁴)
                float cap = 80f * l3;
                integral = Mathf.Clamp(integral + 40f * l2 * e * dt, -cap, cap);
                float force = Mathf.Clamp(60f * l2 * sq * e + integral, -cap, cap);
                rb.AddForceAtPosition(fwd * force, boat.transform.TransformPoint(new Vector3(0f, TowHeight, LcbFromMid)));
                // the guides: sway held by a spring and damper on the centre of mass, yaw by a stiff spring to the case's heading
                Vector3 guide = side * -(1000f * l2 * Vector3.Dot(rb.worldCenterOfMass - pos0, side) + 400f * l2 * sq * Vector3.Dot(v, side));
                rb.AddForce(guide);
                Vector3 head = Vector3.ProjectOnPlane(hull.HullForward, up).normalized;
                float off = Vector3.SignedAngle(head, want, up) * Mathf.Deg2Rad;
                // with an integral, so the hull's own turning moment does not add to the leeway (it did by 0.1 to 0.5°)
                yawInt = Mathf.Clamp(yawInt + 4000f * l4 / sq * off * dt, -60f * l4, 60f * l4);
                float yawT = 2000f * l4 * off - 200f * l4 * sq * rb.angularVelocity.y + yawInt;
                rb.AddTorque(up * yawT);
                // heel held about the level tow line (no yaw from it): spring, damper and integral
                float he = hull.HeelDeg - heelTarget;
                rollInt = Mathf.Clamp(rollInt + 20f * l4 / sq * he * dt, -150f * l4, 150f * l4);
                rb.AddTorque(head * -(20f * l4 * he + 40f * l4 * sq * Vector3.Dot(rb.angularVelocity, head) + rollInt));
                // the tank's trimming moment (bow down) and extra weight
                if (c.mTheta != 0f) rb.AddTorque(Vector3.Cross(up, head) * c.mTheta);
                if (c.extraWeight != 0f) rb.AddForceAtPosition(-up * c.extraWeight, boat.transform.TransformPoint(new Vector3(0f, 0f, aft + ExtraWeightFromAft * lam)));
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
            float clr = Mathf.Abs(S) > 0.5f * l3 ? M / S : float.NaN;
            float diff = (F - c.rt) / c.rt * 100f;
            float sideDiff = c.side > 0.5f * l3 ? (S - c.side) / c.side * 100f : float.NaN;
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
            if (!c.yawed) { if (c.v <= 3.76f) sumUpright.Add(diff); } else sumYawed.Add(diff);
            if (c.side > 2f * l3)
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
            rep.AppendLine($"   side force at {kv.Key:F0}° heel: sim / tank {Mean(kv.Value):F2} on average ({kv.Value.Count} runs with over {2f * l3:0.#} N in the tank)");
        if (sumClr.Count > 0)
            rep.AppendLine($"   centre of the side force: sim {Mean(sumClr) * 1000f:F0} mm from the tank's on average (+ = sim further forward), largest {MaxAbs(sumClr) * 1000f:F0} mm; Lwl {Lwl * 1000f:F0} mm");
        if (full) GradeAppended(rep, sumUpright, sumYawed, sumSide, sumClr);
        string dir = ProjectPaths.Results;
        Directory.CreateDirectory(dir);
        string name = (full ? "dsyhs_appended_full" : "dsyhs_appended") + (_noHullSideLift ? "_nosidelift" : "");
        File.WriteAllText(Path.Combine(dir, name + "_report.txt"), rep.ToString());
        File.WriteAllText(Path.Combine(dir, name + ".csv"), csv.ToString());
        Debug.Log(rep.ToString());
        Destroy(boat);
        stage.Restore();
    }

    /// <summary>The SMS's derivative checks (limits fixed 2026-12-17 before this was written, docs/evidence-ledger.md): the Delft tank's appended runs at
    /// full size with the hull force table on. Every one is iterated against (the numbers were seen and the carry-over span, the CFD side force and couple were
    /// set afterwards); the tow force with heel and leeway is tuned to (the carry-over span was chosen to fix its drag).</summary>
    public readonly TestGrade.Book AppendedBook = new TestGrade.Book();

    void GradeAppended(StringBuilder rep, List<float> upright, List<float> yawed, Dictionary<float, List<float>> side, List<float> clr)
    {
        AppendedBook.Clear();
        rep.AppendLine();
        rep.AppendLine("GRADED  SMS hull with the standard keel and rudder against the Delft tank (derivative; limits fixed before coding, docs/evidence-ledger.md)");
        void Judge(string what, float err, float limit, string unit, string data, string detail)
        {
            float g = TestGrade.FromError(err, limit); bool ok = Mathf.Abs(err) <= limit;
            AppendedBook.Derive(g, ok, data);
            rep.AppendLine($"   {TestGrade.Tag(g, ok)}  derivative [{data}]  {what}: {detail}  (limit {limit:0.##} {unit})");
        }
        if (upright.Count > 0) Judge("upright tow force, no leeway, Fn 0.13 to 0.38, worst difference", Mathf.Abs(MaxAbs(upright)), 5f, "%", TestGrade.Iterated, $"{MaxAbs(upright):+0.0;-0.0} % ({upright.Count} runs)");
        if (yawed.Count > 0)
        {
            float s2 = 0f; foreach (var d in yawed) s2 += d * d;
            float rms = Mathf.Sqrt(s2 / yawed.Count);
            Judge("tow force with heel and leeway, rms difference", rms, 5f, "%", TestGrade.Tuned, $"{rms:F1} % rms, mean {Mean(yawed):+0.0;-0.0} % ({yawed.Count} runs)");
        }
        var heels = new List<float>(side.Keys); heels.Sort();
        foreach (float h in heels)
            Judge($"side force at {h:F0}° heel, mean sim / tank", Mean(side[h]) - 1f, 0.05f, "of the tank's", TestGrade.Iterated, $"{Mean(side[h]):F2} ({side[h].Count} runs)");
        if (clr.Count > 0)
        {
            float sa = 0f; foreach (var d in clr) sa += Mathf.Abs(d);
            Judge("centre of the side force, mean absolute difference", sa / clr.Count, 0.05f * 10f /* 5 % of Lwl 10 m */, "m", TestGrade.Iterated, $"{sa / clr.Count:F2} m ({clr.Count} runs; Lwl 10 m)");
        }
        rep.AppendLine($"RESULT  DERIVATIVE {TestGrade.Percent(AppendedBook.derivative.Grade)} ({AppendedBook.derivative.within}/{AppendedBook.derivative.n} within limit; {AppendedBook.NoteText()})");
        TestGrade.AppendHistory(Path.Combine(ProjectPaths.Results, "dsyhs_appended_full_history.csv"), "time,derivative_pct,within,checks",
            string.Format(CultureInfo.InvariantCulture, "{0:yyyy-MM-dd HH:mm},{1:F1},{2},{3}", System.DateTime.Now, AppendedBook.derivative.Grade * 100f, AppendedBook.derivative.within, AppendedBook.derivative.n));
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
                yawed = p[0] == "yawed", heel = Col("heel_deg"), v = Col("V_m_s"), vm = Col("V_m_s"), leeway = Col("leeway_deg"),
                mTheta = Col("Mtheta_sea_Nm"), extraWeight = Col("FHsinphi_sea_N"), rt = Col("Rt_sea_N"), side = Col("side_sea_N"),
                hasClr = clr.Length > 0, clr = clr.Length > 0 ? float.Parse(clr, Inv) : 0f
            });
        }
        return list;
    }

    static string F3(float x) => x.ToString("0.###", Inv);

    static List<Ref> ReadReference(string file, float heel = 0f)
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
            float Col(string name) => float.Parse(p[System.Array.IndexOf(head, name)], Inv);
            if (heel <= 0f ? p[0] != "upright" : p[0] != "heeled" || Mathf.Abs(Col("heel_deg") - heel) > 0.5f) continue;
            // tank z is written "+ down" but rises with speed where a displacement hull sinks: read negative as down
            float z = System.Array.IndexOf(head, "z_tank_mm_down") >= 0 ? Col("z_tank_mm_down") : Col("z_mm_down");
            list.Add(new Ref { v = Col("V_m_s"), rt = Col("Rt_sea_N"), sinkDown = -z, trimBowUp = -Col("theta_tank_deg_bow_down") });
        }
        return list;
    }
}
