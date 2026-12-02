using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Recreates the zero-wind capsize filmed in "0windilca7fall.gif" and logs how the boat heels over time, so
/// it can be compared with the video. Flat water, no wind. The boat starts heeled and is released; two runs:
///   passive  - the sailor stays ducked in the middle (hike 0) the whole time
///   tracked  - a controller moves the sailor's weight sideways (hike, -1..1) so the boat follows the heel angle
///              measured from the video; the hike it needs shows what the sailor's weight would have to do
/// Results: Console + BuoyancyTests/capsize_sim.csv  (heel in degrees, + = the side the boat started heeled to).
/// Tools > Boat > Run Capsize Drill runs it once.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Capsize Drill")]
public class CapsizeDrill : MonoBehaviour
{
    public const string RequestKey = "CapsizeDrill.RunOnce";
    public bool runOnPlay = false;
    [Min(2f)] public float duration = 9f;
    [Tooltip("Heel (degrees) the boat is released from.")]
    [Range(0f, 60f)] public float startHeel = 18f;
    [Tooltip("Controller gain: hike per degree of heel error.")]
    [Min(0f)] public float kp = 0.03f;
    [Tooltip("Controller gain: hike per degree/second of heel-rate error.")]
    [Min(0f)] public float kd = 0.006f;
    [Tooltip("Mainsheet limit (degrees): the sail is let right out, as in the video.")]
    [Range(0f, 90f)] public float sheetAngle = 60f;
    [SerializeField] string stage = "idle";

    // heel measured from the video (0windilca7fall.gif): image-plane sail angle, every 0.25 s; + = mast leaning the way the boat starts
    static readonly float[] VideoHeel = {
        20.5f, 20.9f, 21.3f, 21.4f, 23.7f, 27.2f, 31.8f, 38.2f, 44.1f, 47.0f, 58.4f, 66.8f, 63.1f, 56.7f, 56.9f, 40.3f, 24.0f, 9.4f,
        -4.7f, -18.1f, -25.0f, -28.5f, -29.1f, -36.1f, -41.6f, -63.6f, -70.0f, -73.3f, -82.1f, -81.0f, -79.9f, -80.4f, -87.5f, -99.4f, -105.5f };
    const float VideoStep = 0.25f;
    static float KeyAt(float[] kt, float[] kv, float t)
    {
        if (t <= kt[0]) return kv[0];
        for (int i = 1; i < kt.Length; i++)
            if (t <= kt[i]) return Mathf.Lerp(kv[i - 1], kv[i], (t - kt[i - 1]) / Mathf.Max(kt[i] - kt[i - 1], 1e-4f));
        return kv[kv.Length - 1];
    }
    static float VideoAt(float t)
    {
        float x = Mathf.Clamp(t / VideoStep, 0f, VideoHeel.Length - 1.001f);
        int i = (int)x; return Mathf.Lerp(VideoHeel[i], VideoHeel[i + 1], x - i);
    }

    HullBuoyancy _b;
    Rigidbody _rb;
    SailorPose _sailor;
    BoomRig _rig;
    BoatMassModel _mass;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    void Start()
    {
        _b = GetComponent<HullBuoyancy>();
        _rb = GetComponent<Rigidbody>();
        _sailor = GetComponentInChildren<SailorPose>(true);
        _rig = GetComponentInChildren<BoomRig>(true);
        _mass = GetComponent<BoatMassModel>();
        bool requested = PlayerPrefs.GetInt(RequestKey, 0) == 1;
        if (requested) { PlayerPrefs.DeleteKey(RequestKey); PlayerPrefs.Save(); }
        if ((runOnPlay || requested) && _b != null) StartCoroutine(Run());
    }

    [ContextMenu("Run Drill")]
    public void RunDrill() { if (Application.isPlaying) StartCoroutine(Run()); }

    void SetHike(float h) { if (_sailor != null) _sailor.hike = h; }

    IEnumerator Place(float heel)
    {
        SetHike(0f);
        Vector3 com = _rb.worldCenterOfMass;
        Quaternion q = Quaternion.FromToRotation(_b.HullUp, Vector3.up);
        _rb.rotation = q * _rb.rotation;
        _rb.position = com + q * (_rb.position - com);
        _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
        yield return new WaitForSeconds(4f);            // settle upright
        Vector3 pivot = _b.CentrelinePointWorld; pivot.y = _b.waves.BaseHeight;
        Quaternion r = Quaternion.AngleAxis(heel, _b.HullForward);
        _rb.position = pivot + r * (_rb.position - pivot);
        _rb.rotation = r * _rb.rotation;
        _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
        yield return new WaitForFixedUpdate();
    }

    IEnumerator Run()
    {
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "BuoyancyTests"));
        Directory.CreateDirectory(dir);

        bool oldFlat = _b.flatWater;
        float oldSheet = _rig != null ? _rig.sheetMaxAngle : 0f;
        _b.flatWater = true;
        if (_rig != null) _rig.sheetMaxAngle = sheetAngle;
        if (WeatherController.Instance != null) WeatherController.Instance.SetWind(0f, 0f);
        yield return new WaitForSeconds(0.5f);

        // which hike sign puts the sailor on the HIGH side (opposite to the way the mast leans for + heel)?
        stage = "finding the high side";
        SetHike(0.6f);
        yield return new WaitForSeconds(1.2f);
        float lat = _mass != null ? _mass.LateralCentreOfMass : 0f;      // along HullSide
        SetHike(0f);
        yield return new WaitForSeconds(1.0f);
        Vector3 mastLean = Vector3.Cross(_b.HullForward, _b.HullUp);     // + heel moves the mast top this way
        float highSideAlongHullSide = -Mathf.Sign(Vector3.Dot(mastLean, _b.HullSide));
        float hs = Mathf.Sign(lat * highSideAlongHullSide);
        if (Mathf.Abs(lat) < 1e-4f) hs = 1f;
        Debug.Log($"CapsizeDrill: hike +0.6 moves the centre of mass {lat * 100f:+0.0;-0.0} cm sideways; high side = hike sign {hs:+0;-0}");

        // Smooth open-loop runs: the sailor's weight (+ = low side, the way the boat starts heeled) is linearly interpolated
        // between keyframes (time, value); no feedback. The switch to the high side happens at a different time in each run.
        string[] names = { "lerp_late", "lerp_mid", "lerp_early" };
        bool[] tracked = { false, false, false };
        float[] scales = { 1f, 1f, 1f };
        float[][] keyT = {
            new[] { 0f, 0.5f, 2.5f, 3.2f, 3.7f, 9.0f },
            new[] { 0f, 0.5f, 2.2f, 2.8f, 3.3f, 9.0f },
            new[] { 0f, 0.5f, 1.9f, 2.4f, 2.9f, 9.0f } };
        float[][] keyV = {
            new[] { 0.15f, 0.33f, 0.40f, -0.45f, -1f, -1f },
            new[] { 0.15f, 0.33f, 0.40f, -0.45f, -1f, -1f },
            new[] { 0.15f, 0.33f, 0.40f, -0.45f, -1f, -1f } };
        int nv = names.Length;
        var heel = new List<float>[nv]; var rate = new List<float>[nv]; var hk = new List<float>[nv]; var vid = new List<float>();
        var times = new List<float>();
        for (int v = 0; v < nv; v++)
        {
            stage = $"run {v + 1}/{nv} ({names[v]}): placing";
            if (_mass != null) _mass.inertiaScale = scales[v];
            yield return Place(startHeel);
            heel[v] = new List<float>(); rate[v] = new List<float>(); hk[v] = new List<float>();
            stage = $"run {v + 1}/{nv} ({names[v]})";
            float windNow = WeatherController.Instance != null ? WeatherController.Instance.WindSpeed : -1f;
            Debug.Log($"CapsizeDrill {names[v]}: wind {windNow:F2} m/s, rotational inertia x{scales[v]:F1}");
            float t = 0f, prev = _b.HeelDeg, unwrapped = prev;
            while (t <= duration)
            {
                float target = 0f;
                if (!tracked[v] && keyT != null) target = -hs * KeyAt(keyT[v], keyV[v], t);
                if (tracked[v])
                {
                    float e = VideoAt(t) - unwrapped;
                    float ed = (VideoAt(t + 0.1f) - VideoAt(t - 0.1f)) / 0.2f - Vector3.Dot(_rb.angularVelocity, _b.HullForward) * Mathf.Rad2Deg;
                    float u = Mathf.Clamp(kp * e + kd * ed, -1f, 1f);       // + = more heel the way the mast leans = weight to the low side
                    target = -hs * u;
                }
                SetHike(target);
                float h = _b.HeelDeg;
                float d = Mathf.DeltaAngle(prev, h);
                unwrapped += d; prev = h;
                if (v == 0) { times.Add(t); vid.Add(VideoAt(t)); }
                heel[v].Add(unwrapped);
                rate[v].Add(Vector3.Dot(_rb.angularVelocity, _b.HullForward) * Mathf.Rad2Deg);
                hk[v].Add(target);
                t += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }
            SetHike(0f);
        }
        if (_mass != null) _mass.inertiaScale = 1f;

        var sb = new StringBuilder();
        sb.Append("t,heel_video");
        for (int v = 0; v < nv; v++) sb.Append($",heel_{names[v]},rate_{names[v]},hike_{names[v]}");
        sb.AppendLine();
        int n = times.Count; for (int v = 0; v < nv; v++) n = Mathf.Min(n, heel[v].Count);
        for (int i = 0; i < n; i++)
        {
            sb.Append(string.Format(Inv, "{0:F3},{1:F2}", times[i], vid[i]));
            for (int v = 0; v < nv; v++) sb.Append(string.Format(Inv, ",{0:F2},{1:F1},{2:F3}", heel[v][i], rate[v][i], hk[v][i]));
            sb.AppendLine();
        }
        File.WriteAllText(Path.Combine(dir, "capsize_sim_lerp.csv"), sb.ToString());
        for (int v = 0; v < nv; v++)
        {
            float pk = float.MinValue, tpk = 0, mn = float.MaxValue, tmn = 0;
            for (int i = 0; i < n; i++) { if (heel[v][i] > pk) { pk = heel[v][i]; tpk = times[i]; } if (heel[v][i] < mn) { mn = heel[v][i]; tmn = times[i]; } }
            Debug.Log($"CapsizeDrill {names[v]}: max heel {pk:F1}° at {tpk:F1} s, min heel {mn:F1}° at {tmn:F1} s, final {heel[v][n - 1]:F1}°");
        }
        _b.flatWater = oldFlat;
        if (_rig != null) _rig.sheetMaxAngle = oldSheet;
        stage = "done";
    }
}
