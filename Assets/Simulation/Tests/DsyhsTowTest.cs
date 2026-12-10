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
/// The hull is a new body made at run time from Graphics/Models/DSYHS/Sysser01.obj (tools/dsyhs_hull.py) with only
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
/// Run: Tools > Boat > Tests > Tow DSYHS Sysser 1 (diagnostic), or put a line in TestResults/run_dsyhs.flag and Play.
/// Output: TestResults/dsyhs_tow_report.txt and dsyhs_tow.csv (full size: dsyhs_tow_full_*). Ungraded.
/// </summary>
public class DsyhsTowTest : MonoBehaviour
{
    public const string RequestKey = "Sailing.DsyhsTow";
    const string ObjPath = "Assets/Graphics/Models/DSYHS/Sysser01.obj";
    // model scale; full size multiplies lengths by FullScale
    const float ModelVolume = 0.0376136f, ModelLwl = 1.6f, ModelBwl = 0.5072f, ModelLcb = -0.03664f, ModelTowHeight = 0.255f;
    const float FullScale = 6.25f;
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
        if (req <= 0 && File.Exists(flag)) req = File.ReadAllText(flag).Trim() == "2" ? 2 : 1;
        if (req <= 0) return;
        PlayerPrefs.DeleteKey(RequestKey); PlayerPrefs.Save();
        var go = new GameObject("DSYHS tow test");
        var t = go.AddComponent<DsyhsTowTest>();
        t._lam = req == 2 ? FullScale : 1f;
        t.StartCoroutine(t.Run(flag));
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
        Mesh mesh = ReadObj(Path.Combine(ProjectPaths.Root, ObjPath), _lam);
        if (refs.Count == 0 || mesh == null) { Debug.LogError("DsyhsTowTest: reference CSV or Sysser01.obj missing."); yield break; }

        // put the scene aside: the ILCA, the wind and the waves
        var ilca = FindAnyObjectByType<HullBuoyancy>();
        var weather = WeatherController.Instance;
        var sea = FindAnyObjectByType<GerstnerWaveController>();
        var cam = FindAnyObjectByType<MainCamera>();
        float origWind = weather != null ? weather.windSpeed : 0f, origDir = weather != null ? weather.windDirection : 0f;
        bool origFlat = sea != null && sea.forceFlatSea;
        Rigidbody origTarget = cam != null ? cam.MainTarget : null;
        Vector3 start = ilca != null ? ilca.transform.position : Vector3.zero;
        Material hullMat = null;
        if (ilca != null)
        {
            var r = ilca.hull != null ? ilca.hull.GetComponent<MeshRenderer>() : null;
            foreach (var mr in ilca.GetComponentsInChildren<MeshRenderer>()) if (mr.name == "Hull1") { r = mr; break; }
            hullMat = r != null ? r.sharedMaterial : null;
            ilca.gameObject.SetActive(false);
        }
        if (weather != null) weather.SetWind(0f, origDir);
        if (sea != null) sea.forceFlatSea = true;

        // the towed hull
        var boat = new GameObject(full ? "Sysser01 full size (towed)" : "Sysser01 (towed)");
        // towed south, away from the sample island north of the start
        boat.transform.SetPositionAndRotation(new Vector3(start.x, sea != null ? sea.BaseHeight : 0f, start.z), Quaternion.Euler(0f, 180f, 0f));
        var rb = boat.AddComponent<Rigidbody>();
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
        if (hullMat != null) rend.sharedMaterial = hullMat;
        var hull = boat.AddComponent<HullBuoyancy>();
        hull.flatWater = true;                     // the hull reads the water as the still level, not the waves
        if (cam != null) cam.MainTarget = rb;
        yield return new WaitForSeconds(4f);
        var hydro = boat.GetComponent<HullHydrodynamics>();
        var faces = boat.GetComponent<HullFaceForces>();
        if (hydro == null || !hydro.Ready || faces == null)
        {
            Debug.LogError("DsyhsTowTest: the general hull model did not start on the towed hull (needs Plane buoyancy and General hull model).");
            Restore(); yield break;
        }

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
        Restore();

        void Restore()
        {
            if (ilca != null) ilca.gameObject.SetActive(true);
            if (weather != null) weather.SetWind(origWind, origDir);
            if (sea != null) sea.forceFlatSea = origFlat;
            if (cam != null && origTarget != null) cam.MainTarget = origTarget;
        }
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

    /// <summary>The OBJ written by tools/dsyhs_hull.py, back in Unity's axes (that file negates x and reverses the faces
    /// for importers that flip x).</summary>
    static Mesh ReadObj(string path, float scale)
    {
        if (!File.Exists(path)) return null;
        var verts = new List<Vector3>(); var tris = new List<int>();
        foreach (var line in File.ReadAllLines(path))
        {
            var p = line.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (p.Length < 4) continue;
            if (p[0] == "v") verts.Add(scale * new Vector3(-float.Parse(p[1], Inv), float.Parse(p[2], Inv), float.Parse(p[3], Inv)));
            else if (p[0] == "f") { tris.Add(int.Parse(p[1]) - 1); tris.Add(int.Parse(p[3]) - 1); tris.Add(int.Parse(p[2]) - 1); }
        }
        var mesh = new Mesh { name = "Sysser01" };
        mesh.SetVertices(verts); mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }
}
