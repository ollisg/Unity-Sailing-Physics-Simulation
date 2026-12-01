using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Diagnostic, not a pass/fail test: sails the boat on its own (rudder holds heading, hike holds heel level) on a
/// beam reach and logs trim, heel, speed, rudder and centreboard immersion and the vertical force on the rudder,
/// to find out why the stern lifts. Output: BuoyancyTests/sailing_probe.csv and sailing_probe_report.txt.
/// Tools > Boat > Tests > Run Sailing Probe.
/// </summary>
[DisallowMultipleComponent]
public class SailingProbe : MonoBehaviour
{
    public const string RequestKey = "SailingProbe.RunOnce";
    public float windSpeed = 6f, windFromDeg = 100f, duration = 40f, sheetDeg = 45f;
    public bool flatSea = false;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    string _stage = "idle";
    static float _vdOverride = -1f;
    static string _modeOverride = null;   // third word of the flag: columns or plane

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        int req = PlayerPrefs.GetInt(RequestKey, 0);
        string flag = Path.Combine(Application.dataPath, "..", "BuoyancyTests", "run_probe.flag");
        if (req <= 0 && File.Exists(flag)) { var parts = File.ReadAllText(flag).Trim().Split(' '); int.TryParse(parts[0], out req); if (parts.Length > 1) float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out _vdOverride); if (parts.Length > 2) _modeOverride = parts[2].ToLowerInvariant(); File.Delete(flag); }
        if (req <= 0) return;
        PlayerPrefs.DeleteKey(RequestKey); PlayerPrefs.Save();
        var h = FindAnyObjectByType<HullBuoyancy>(FindObjectsInactive.Include);
        if (h == null) return;
        var p = h.GetComponent<SailingProbe>(); if (p == null) p = h.gameObject.AddComponent<SailingProbe>();
        p.flatSea = req == 2;
        if (_vdOverride > 0f) h.verticalDrag = _vdOverride;
        if (_modeOverride == "plane") h.mode = BuoyancyMode.Plane; else if (_modeOverride == "columns") h.mode = BuoyancyMode.Columns;
        p.StartCoroutine(p.Run(h));
    }

    IEnumerator Run(HullBuoyancy hull)
    {
        yield return new WaitForSeconds(0.5f);
        var rb = hull.GetComponent<Rigidbody>();
        var foils = hull.GetComponent<FoilForces>();
        var rig = hull.GetComponent<BoomRig>() ?? hull.GetComponentInChildren<BoomRig>();
        var sailor = hull.GetComponentInChildren<SailorPose>();
        var cloth = hull.GetComponentInChildren<SailCloth>();
        var weather = WeatherController.Instance;
        var sea = FindAnyObjectByType<GerstnerWaveController>();
        var controls = hull.GetComponent<BoatControls>(); bool ctlWas = controls != null && controls.enabled; if (controls != null) controls.enabled = false;
        bool oldForce = sea != null && sea.forceFlatSea;
        if (flatSea && sea != null) { sea.forceFlatSea = true; sea.SnapToWeather(); }
        var frameMs = new System.Collections.Generic.List<float>(); var rudWet = new System.Collections.Generic.List<float>(); var trims = new System.Collections.Generic.List<float>();
        float sumSpeed = 0f, sumHeel2 = 0f;

        Vector3 fwd = Vector3.ProjectOnPlane(hull.HullForward, Vector3.up).normalized;
        Vector3 from = Quaternion.AngleAxis(windFromDeg, Vector3.up) * fwd;
        Vector3 wind = -from;
        weather.SetWind(windSpeed, Mathf.Atan2(wind.z, wind.x) * Mathf.Rad2Deg);
        rig.sheetMaxAngle = sheetDeg;
        if (!flatSea && sea != null) sea.SnapToWeather();   // the sea at full strength from the start, the same in every run
        float headTarget = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;

        var csv = new StringBuilder("t,speed_kn,trim_deg_bow_up,heel_deg,rudder_wet,board_wet,rudder_fy_N,board_fy_N,sail_drive_N,sail_h_m,wave_h_cm\n");
        float t0 = Time.time, nextLog = 0f, minTrim = 99, maxTrim = -99, minWet = 1, sumTrim = 0; int n = 0; float hikeI = 0;
        FoilForces.Foil ru = null, cb = null;
        foreach (var f in foils.foils) { if (f == null) continue; if (f.isRudder) ru = f; else cb = f; }
        while (Time.time - t0 < duration)
        {
            yield return new WaitForFixedUpdate();
            float t = Time.time - t0;
            Vector3 f3 = Vector3.ProjectOnPlane(hull.HullForward, Vector3.up).normalized;
            float head = Mathf.Atan2(f3.x, f3.z) * Mathf.Rad2Deg;
            float err = Mathf.DeltaAngle(head, headTarget);
            foils.rudderAngle = Mathf.Clamp(-0.8f * err - 0.5f * rb.angularVelocity.y * Mathf.Rad2Deg * 0.1f, -20f, 20f);
            float heel = hull.HeelDeg;
            if (sailor != null) { hikeI = Mathf.Clamp(hikeI - 0.0004f * heel, -1f, 1f); sailor.hike = Mathf.Clamp(-0.04f * heel + hikeI, -1f, 1f); }
            float trim = Mathf.Asin(Mathf.Clamp(hull.HullForward.y, -1f, 1f)) * Mathf.Rad2Deg;
            if (t > 8f)
            {
                minTrim = Mathf.Min(minTrim, trim); maxTrim = Mathf.Max(maxTrim, trim); sumTrim += trim; n++; trims.Add(trim);
                if (ru != null) { minWet = Mathf.Min(minWet, ru.wetFraction); rudWet.Add(ru.wetFraction); }
                frameMs.Add(Time.unscaledDeltaTime * 1000f); sumSpeed += rb.linearVelocity.magnitude; sumHeel2 += heel * heel;
            }
            if (t >= nextLog)
            {
                nextLog += 0.25f;
                float kn = rb.linearVelocity.magnitude * 1.94384f;
                csv.AppendLine(string.Format(Inv, "{0:F2},{1:F2},{2:F2},{3:F1},{4:F2},{5:F2},{6:F1},{7:F1},{8:F1},{9:F2},{10:F1}",
                    t, kn, trim, heel, ru != null ? ru.wetFraction : 0, cb != null ? cb.wetFraction : 0,
                    ru != null ? ru.lift.y + ru.drag.y : 0, cb != null ? cb.lift.y + cb.drag.y : 0,
                    cloth != null ? cloth.SailForce.magnitude : 0, cloth != null ? cloth.CentreOfEffort.y - rb.worldCenterOfMass.y : 0,
                    sea != null ? sea.LiveWaveHeight * 100f : 0));
            }
        }
        string dir = Path.Combine(Application.dataPath, "..", "BuoyancyTests");
        Directory.CreateDirectory(dir);
        string tag = (flatSea ? "_flat" : "") + (_modeOverride != null ? "_" + _modeOverride : "");
        File.WriteAllText(Path.Combine(dir, "sailing_probe" + tag + ".csv"), csv.ToString());
        string rep = $"verticalDrag {hull.verticalDrag:F0}  " + $"SAILING PROBE {(flatSea ? "flat sea" : "sea as set")}, wind {windSpeed} m/s from {windFromDeg}°, sheet {sheetDeg}°: trim (bow up +) mean {sumTrim / Mathf.Max(n, 1):F2}°, range {minTrim:F2}..{maxTrim:F2}°, lowest rudder wet fraction {minWet:F2}";
        // summary for the mode comparison: how much the stern lifts and how unsteady the trim is
        float meanTrim = sumTrim / Mathf.Max(n, 1), varTrim = 0f; foreach (var x in trims) varTrim += (x - meanTrim) * (x - meanTrim);
        float sdTrim = Mathf.Sqrt(varTrim / Mathf.Max(n, 1));
        int dry = 0; foreach (var x in rudWet) if (x < 0.5f) dry++;
        float pctDry = 100f * dry / Mathf.Max(rudWet.Count, 1), meanWet = 0f; foreach (var x in rudWet) meanWet += x; meanWet /= Mathf.Max(rudWet.Count, 1);
        frameMs.Sort(); float meanMs = 0f; foreach (var x in frameMs) meanMs += x; meanMs /= Mathf.Max(frameMs.Count, 1);
        float p95 = frameMs.Count > 0 ? frameMs[Mathf.Min(frameMs.Count - 1, (int)(frameMs.Count * 0.95f))] : 0f;
        string sum = $"\n   buoyancy mode {hull.mode}; trim std dev {sdTrim:F2}°; rudder wet fraction mean {meanWet:F2}, below 0.5 for {pctDry:F1} % of the time; " +
                     $"mean speed {sumSpeed / Mathf.Max(n, 1) * 1.94384f:F2} kn; heel rms {Mathf.Sqrt(sumHeel2 / Mathf.Max(n, 1)):F1}°; frame time mean {meanMs:F1} ms, 95th percentile {p95:F1} ms";
        rep += sum;
        File.WriteAllText(Path.Combine(dir, "sailing_probe_report" + tag + ".txt"), rep);
        File.AppendAllText(Path.Combine(dir, "sailing_probe_modes.csv"), (File.Exists(Path.Combine(dir, "sailing_probe_modes.csv")) ? "" : "time,mode,sea,trim_mean_deg,trim_sd_deg,trim_min_deg,trim_max_deg,rudder_wet_mean,rudder_wet_min,rudder_dry_pct,speed_kn,heel_rms_deg,frame_ms_mean,frame_ms_p95\n") +
            string.Format(Inv, "{0:yyyy-MM-dd HH:mm},{1},{2},{3:F2},{4:F2},{5:F2},{6:F2},{7:F2},{8:F2},{9:F1},{10:F2},{11:F1},{12:F1},{13:F1}\n",
                System.DateTime.Now, hull.mode, flatSea ? "flat" : "waves", meanTrim, sdTrim, minTrim, maxTrim, meanWet, minWet, pctDry, sumSpeed / Mathf.Max(n, 1) * 1.94384f, Mathf.Sqrt(sumHeel2 / Mathf.Max(n, 1)), meanMs, p95));
        Debug.Log(rep);
        foils.rudderAngle = 0f; if (sea != null) sea.forceFlatSea = oldForce; if (controls != null) controls.enabled = ctlWas;
    }
}
// 1796121666
