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
    // BuoyancyTests/run_probe.flag: "<1 waves | 2 flat> [verticalDrag, -1 = keep] [columns|plane] [wind m/s] [from deg] [sheet deg] [old|new hydrodynamics] [gradient|uniform wind] [wing|cloth sail] [hold|trim sheet]"
    static float[] _case = null;
    static bool _oldModel, _uniformWind, _clothSail, _trimSheet;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        int req = PlayerPrefs.GetInt(RequestKey, 0);
        string flag = Path.Combine(Application.dataPath, "..", "BuoyancyTests", "run_probe.flag");
        if (req <= 0 && File.Exists(flag)) { var parts = File.ReadAllText(flag).Trim().Split(' '); int.TryParse(parts[0], out req); if (parts.Length > 1) float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out _vdOverride); if (parts.Length > 2) _modeOverride = parts[2].ToLowerInvariant();
            if (parts.Length > 5) _case = new[] { float.Parse(parts[3], CultureInfo.InvariantCulture), float.Parse(parts[4], CultureInfo.InvariantCulture), float.Parse(parts[5], CultureInfo.InvariantCulture) };
            _oldModel = parts.Length > 6 && parts[6].ToLowerInvariant() == "old";
            _uniformWind = parts.Length > 7 && parts[7].ToLowerInvariant() == "uniform";
            _clothSail = parts.Length > 8 && parts[8].ToLowerInvariant() == "cloth";
            _trimSheet = parts.Length > 9 && parts[9].ToLowerInvariant() == "trim"; File.Delete(flag); }
        if (req <= 0) return;
        PlayerPrefs.DeleteKey(RequestKey); PlayerPrefs.Save();
        var h = FindAnyObjectByType<HullBuoyancy>(FindObjectsInactive.Include);
        if (h == null) return;
        var p = h.GetComponent<SailingProbe>(); if (p == null) p = h.gameObject.AddComponent<SailingProbe>();
        p.flatSea = req == 2;
        if (_case != null) { p.windSpeed = _case[0]; p.windFromDeg = _case[1]; p.sheetDeg = _case[2]; }
        if (_oldModel) h.useHydrodynamics = false;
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
        bool oldWing = rig.wing.useWingModel;
        if (_clothSail) rig.wing.useWingModel = false;
        float eased = sheetDeg, sumSheet = 0f;
        var weather = WeatherController.Instance;
        bool oldGradient = weather.windGradient;
        if (_uniformWind) weather.windGradient = false;
        var sea = FindAnyObjectByType<GerstnerWaveController>();
        var controls = hull.GetComponent<BoatControls>(); bool ctlWas = controls != null && controls.enabled; if (controls != null) controls.enabled = false;
        bool oldForce = sea != null && sea.forceFlatSea;
        if (flatSea && sea != null) { sea.forceFlatSea = true; sea.SnapToWeather(); }
        var frameMs = new System.Collections.Generic.List<float>(); var rudWet = new System.Collections.Generic.List<float>(); var trims = new System.Collections.Generic.List<float>();
        float sumSpeed = 0f, sumHeel2 = 0f;
        float sumSide = 0f, sumFactor = 0f, maxHeel = 0f, capsizedAt = -1f;

        Vector3 fwd = Vector3.ProjectOnPlane(hull.HullForward, Vector3.up).normalized;
        Vector3 from = Quaternion.AngleAxis(windFromDeg, Vector3.up) * fwd;
        Vector3 wind = -from;
        weather.SetWind(windSpeed, Mathf.Atan2(wind.z, wind.x) * Mathf.Rad2Deg);
        rig.sheetMaxAngle = sheetDeg;
        if (!flatSea && sea != null) sea.SnapToWeather();   // the sea at full strength from the start, the same in every run
        float headTarget = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;

        var csv = new StringBuilder("t,speed_kn,trim_deg_bow_up,heel_deg,rudder_wet,board_wet,rudder_fy_N,board_fy_N,sail_force_N,sail_h_m,wave_h_cm,heading_err_deg,awa_deg,boom_deg,drive_N,leeway_deg\n");
        float sumErr = 0f, sumDrive = 0f;
        float lastVy = rb.linearVelocity.y, sumAcc2 = 0f, maxSpeed = 0f;
        float t0 = Time.time, nextLog = 0f, minTrim = 99, maxTrim = -99, minWet = 1, sumTrim = 0; int n = 0; float hikeI = 0;
        FoilForces.Foil ru = null, cb = null;
        foreach (var f in foils.foils) { if (f == null) continue; if (f.isRudder) ru = f; else cb = f; }
        while (Time.time - t0 < duration)
        {
            yield return new WaitForFixedUpdate();
            float t = Time.time - t0;
            float accUp = (rb.linearVelocity.y - lastVy) / Time.fixedDeltaTime; lastVy = rb.linearVelocity.y;
            if (t > 8f) { sumAcc2 += accUp * accUp; maxSpeed = Mathf.Max(maxSpeed, rb.linearVelocity.magnitude); }
            Vector3 f3 = Vector3.ProjectOnPlane(hull.HullForward, Vector3.up).normalized;
            float head = Mathf.Atan2(f3.x, f3.z) * Mathf.Rad2Deg;
            float err = Mathf.DeltaAngle(head, headTarget);
            // err = target - heading, and positive rudder turns to starboard (heading increases), so the rudder follows err;
            // the yaw-rate term opposes the turn
            foils.rudderAngle = Mathf.Clamp(0.8f * err - 0.05f * rb.angularVelocity.y * Mathf.Rad2Deg, -20f, 20f);
            // apparent wind angle at the height of the sail's centre of effort: between the bow and where it comes from, + = from starboard
            float ceHeight = (cloth != null ? cloth.CentreOfEffort.y : rb.worldCenterOfMass.y + 2f) - hull.WaterLevel;
            Vector3 apparent = weather.WindAt(ceHeight) - Vector3.ProjectOnPlane(rb.linearVelocity, Vector3.up);
            float awa = Vector3.SignedAngle(f3, -apparent, Vector3.up);
            float drive = cloth != null ? Vector3.Dot(cloth.SailForce, f3) : 0f;
            float heel = hull.HeelDeg;
            maxHeel = Mathf.Max(maxHeel, Mathf.Abs(heel));
            if (capsizedAt < 0f && Mathf.Abs(heel) > 70f) capsizedAt = t;
            if (sailor != null) { hikeI = Mathf.Clamp(hikeI - 0.0004f * heel, -1f, 1f); sailor.hike = Mathf.Clamp(-0.04f * heel + hikeI, -1f, 1f); }
            // "trim": ease the sheet when the heel passes 10 degrees and pull it back as the boat flattens, no faster
            // than the keyboard can (30 degrees per second)
            if (_trimSheet)
            {
                float want = sheetDeg + Mathf.Clamp(1.5f * (Mathf.Abs(heel) - 10f), 0f, 60f);
                eased = Mathf.MoveTowards(eased, Mathf.Min(want, 90f), 30f * Time.fixedDeltaTime);
                rig.sheetMaxAngle = eased;
            }
            float trim = Mathf.Asin(Mathf.Clamp(hull.HullForward.y, -1f, 1f)) * Mathf.Rad2Deg;
            if (t > 8f)
            {
                minTrim = Mathf.Min(minTrim, trim); maxTrim = Mathf.Max(maxTrim, trim); sumTrim += trim; n++; trims.Add(trim);
                if (ru != null) { minWet = Mathf.Min(minWet, ru.wetFraction); rudWet.Add(ru.wetFraction); }
                sumErr += Mathf.Abs(err); sumDrive += drive;
                sumSheet += rig.sheetMaxAngle;
                sumSide += cloth != null ? Mathf.Abs(Vector3.Dot(cloth.SailForce, hull.HullSide)) : 0f; sumFactor += weather.SpeedFactor(ceHeight);
                frameMs.Add(Time.unscaledDeltaTime * 1000f); sumSpeed += rb.linearVelocity.magnitude; sumHeel2 += heel * heel;
            }
            if (t >= nextLog)
            {
                nextLog += 0.25f;
                float kn = rb.linearVelocity.magnitude * 1.94384f;
                csv.AppendLine(string.Format(Inv, "{0:F2},{1:F2},{2:F2},{3:F1},{4:F2},{5:F2},{6:F1},{7:F1},{8:F1},{9:F2},{10:F1},{11:F1},{12:F1},{13:F1},{14:F1},{15:F1}",
                    t, kn, trim, heel, ru != null ? ru.wetFraction : 0, cb != null ? cb.wetFraction : 0,
                    ru != null ? ru.lift.y + ru.drag.y : 0, cb != null ? cb.lift.y + cb.drag.y : 0,
                    cloth != null ? cloth.SailForce.magnitude : 0, cloth != null ? cloth.CentreOfEffort.y - rb.worldCenterOfMass.y : 0,
                    sea != null ? sea.LiveWaveHeight * 100f : 0, err, awa, rig.SignedAngleDeg, drive, foils.LeewayDeg));
            }
        }
        string dir = Path.Combine(Application.dataPath, "..", "BuoyancyTests");
        Directory.CreateDirectory(dir);
        string tag = (flatSea ? "_flat" : "") + (_modeOverride != null ? "_" + _modeOverride : "") + (_case != null ? "_wind" + windSpeed.ToString("0", Inv) : "") + (_oldModel ? "_old" : "") + (_uniformWind ? "_uniform" : "") + (_clothSail ? "_cloth" : "") + (_trimSheet ? "_trim" : "") +
                     (_case != null ? "_from" + windFromDeg.ToString("0", Inv) : "");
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
                     $"mean speed {sumSpeed / Mathf.Max(n, 1) * 1.94384f:F2} kn; heel rms {Mathf.Sqrt(sumHeel2 / Mathf.Max(n, 1)):F1}°; mean heading error {sumErr / Mathf.Max(n, 1):F1}°; mean sail drive {sumDrive / Mathf.Max(n, 1):F0} N; frame time mean {meanMs:F1} ms, 95th percentile {p95:F1} ms";
        sum += $"; max speed {maxSpeed * 1.94384f:F2} kn; vertical acceleration rms {Mathf.Sqrt(sumAcc2 / Mathf.Max(n, 1)):F2} m/s²; hydrodynamics {(hull.useHydrodynamics ? "on" : "off (earlier model)")}";
        sum += $"\n   wind {(weather.windGradient ? "weaker towards the water" : "uniform over height")}, share of the set speed at the centre of effort {sumFactor / Mathf.Max(n, 1):F2}; " +
               $"mean sail side force {sumSide / Mathf.Max(n, 1):F0} N; max heel {maxHeel:F0}°; {(capsizedAt < 0f ? "did not capsize" : "CAPSIZED (past 70°) at " + capsizedAt.ToString("F1", Inv) + " s")}" +
               $"\n   sail force from {(rig.wing.useWingModel ? "the wing model" : "the cloth (earlier model)")}; sheet {(_trimSheet ? "eased by heel" : "held")}, mean {sumSheet / Mathf.Max(n, 1):F0}°";
        rep += sum;
        File.WriteAllText(Path.Combine(dir, "sailing_probe_report" + tag + ".txt"), rep);
        File.AppendAllText(Path.Combine(dir, "sailing_probe_modes.csv"), (File.Exists(Path.Combine(dir, "sailing_probe_modes.csv")) ? "" : "time,mode,sea,trim_mean_deg,trim_sd_deg,trim_min_deg,trim_max_deg,rudder_wet_mean,rudder_wet_min,rudder_dry_pct,speed_kn,heel_rms_deg,frame_ms_mean,frame_ms_p95\n") +
            string.Format(Inv, "{0:yyyy-MM-dd HH:mm},{1},{2},{3:F2},{4:F2},{5:F2},{6:F2},{7:F2},{8:F2},{9:F1},{10:F2},{11:F1},{12:F1},{13:F1}\n",
                System.DateTime.Now, hull.mode, flatSea ? "flat" : "waves", meanTrim, sdTrim, minTrim, maxTrim, meanWet, minWet, pctDry, sumSpeed / Mathf.Max(n, 1) * 1.94384f, Mathf.Sqrt(sumHeel2 / Mathf.Max(n, 1)), meanMs, p95));
        Debug.Log(rep);
        weather.windGradient = oldGradient;
        rig.wing.useWingModel = oldWing; rig.sheetMaxAngle = sheetDeg;
        foils.rudderAngle = 0f; if (sea != null) sea.forceFlatSea = oldForce; if (controls != null) controls.enabled = ctlWas;
    }
}
// 1796121666
