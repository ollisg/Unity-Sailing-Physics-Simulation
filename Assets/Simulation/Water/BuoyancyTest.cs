using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Automatic validation of HullBuoyancy, run in Play mode. On flat, still water it:
///   1. Static   - lets the boat settle and compares the displaced volume with mass / water density.
///   2. Heave    - lifts the boat 10 cm, lets it go, and measures the bounce period and how fast it
///                 dies out; compares the period with the hydrostatic estimate T = 2π √(m / ρ g A).
///   3. Heel     - steps the sailor's hike 0 -> 100 % and records the steady heel at each step, and
///                 compares it with the small-angle estimate tan φ = (side shift of G) / GM.
///   4. Grid     - repeats the static and full-hike tests with twice as many columns each way, to
///                 show the result doesn't depend on the column grid.
/// Results go to the Console and to CSV files in <project>/BuoyancyTests/.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Buoyancy Test")]
public class BuoyancyTest : MonoBehaviour
{
    [Tooltip("Run the tests every time Play starts (Tools > Boat > Run Buoyancy Tests runs them once).")]
    public bool runOnPlay = false;
    public const string RequestKey = "BuoyancyTest.RunOnce";
    [Min(1f)] public float settleTime = 8f;
    [Min(1f)] public float heaveTime = 8f;
    [Min(0.01f)] public float heaveLift = 0.10f;
    [Min(1f)] public float heelStepTime = 6f;
    public float[] hikeSteps = { 0f, 0.25f, 0.5f, 0.75f, 1f };
    public bool gridTest = true;

    [Header("Read-only")]
    [SerializeField] string stage = "idle";

    HullBuoyancy _b;
    Rigidbody _rb;
    SailorPose _sailor;
    BoomRig _rig;
    readonly StringBuilder _report = new StringBuilder();
    string _dir;

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    void Start()
    {
        _b = GetComponent<HullBuoyancy>();
        _rb = GetComponent<Rigidbody>();
        _sailor = GetComponentInChildren<SailorPose>(true);
        _rig = GetComponentInChildren<BoomRig>(true);
        bool requested = PlayerPrefs.GetInt(RequestKey, 0) == 1;
        if (requested) { PlayerPrefs.DeleteKey(RequestKey); PlayerPrefs.Save(); }
        if ((runOnPlay || requested) && _b != null) StartCoroutine(Run());
    }

    [ContextMenu("Run Tests")]
    public void RunTests() { if (Application.isPlaying) StartCoroutine(Run()); }

    IEnumerator Run()
    {
        _dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "BuoyancyTests"));
        Directory.CreateDirectory(_dir);
        _report.Clear();
        Line("BUOYANCY TEST  " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"));

        bool oldFlat = _b.flatWater;
        float oldSheet = _rig != null ? _rig.sheetMaxAngle : 0f;
        float oldHike = _sailor != null ? _sailor.hike : 0f;
        _b.flatWater = true;
        if (_rig != null) _rig.sheetMaxAngle = 0f;
        SetHike(0f);
        yield return new WaitForFixedUpdate();

        // ---------- 1. static ----------
        stage = "1/4 static: settling";
        yield return Settle(settleTime);
        var st = Measure(2f);
        yield return st.wait;
        float m = _rb.mass, rho = _b.WaterDensity, g = Physics.gravity.magnitude;
        float vExpected = m / rho;
        var hy = _b.MeasureFlat(_b.waves.BaseHeight);
        float draft = _b.waves.BaseHeight - hy.lowestBottom;
        Line($"1. STATIC   mass {m:F1} kg, water {rho:F0} kg/m³");
        Line($"   displaced volume {st.volume:F4} m³   expected m/ρ {vExpected:F4} m³   error {Pct(st.volume, vExpected)}");
        Line($"   draft {draft * 100f:F1} cm   heel {st.heel:F2}°   pitch {st.pitch:F2}°   (ILCA published hull draft ≈ 10 cm)");

        // hydrostatics at rest
        Vector3 G = _rb.worldCenterOfMass, B = hy.centreOfBuoyancy, up = _b.HullUp, side = _b.HullSide;
        float BM = hy.rollInertia / Mathf.Max(hy.volume, 1e-6f);
        float BGup = Vector3.Dot(G - B, up);
        float GM = BM - BGup;
        float BMl = hy.pitchInertia / Mathf.Max(hy.volume, 1e-6f);
        float GMl = BMl - BGup;
        float Tth = 2f * Mathf.PI * Mathf.Sqrt(m / (rho * g * Mathf.Max(hy.waterplaneArea, 1e-6f)));
        Line($"   waterplane area {hy.waterplaneArea:F2} m²   BM {BM:F3} m   G above B {BGup:F3} m   GM (roll) {GM:F3} m   GM (pitch) {GMl:F2} m");

        // ---------- 2. heave ----------
        stage = "2/4 heave: lift and release";
        float yEq = _rb.worldCenterOfMass.y;
        _rb.position += Vector3.up * heaveLift;
        _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
        var t = new List<float>(); var y = new List<float>();
        float t0 = Time.fixedTime;
        while (Time.fixedTime - t0 < heaveTime)
        {
            yield return new WaitForFixedUpdate();
            t.Add(Time.fixedTime - t0); y.Add(_rb.worldCenterOfMass.y - yEq);
        }
        HeaveStats(t, y, out float period, out float zeta, out int peaks);
        var csv = new StringBuilder("time_s,heave_m\n");
        for (int i = 0; i < t.Count; i++) csv.Append(F(t[i])).Append(',').Append(F(y[i])).Append('\n');
        File.WriteAllText(Path.Combine(_dir, "heave.csv"), csv.ToString());
        Line($"2. HEAVE    lift {heaveLift * 100f:F0} cm   period {period:F3} s   hydrostatic estimate {Tth:F3} s (no added mass)   " +
             $"damping ratio ζ ≈ {zeta:F2}   ({peaks} peaks)");
        Line("   Real hulls bounce a bit slower than the estimate (the water moved with the hull adds mass).");

        // ---------- 3. heel ----------
        var heel = new StringBuilder("hike,com_side_shift_m,heel_deg,predicted_heel_deg,righting_moment_Nm\n");
        Line("3. HEEL     hike   G side shift   heel     predicted (small angle)   righting moment");
        float sideRef = 0f;
        for (int k = 0; k < hikeSteps.Length; k++)
        {
            stage = $"3/4 heel: hike {hikeSteps[k]:P0}";
            SetHike(hikeSteps[k]);
            yield return Settle(heelStepTime);
            var h = Measure(1.5f);
            yield return h.wait;
            // side shift of G relative to the centre of buoyancy, measured across the (heeled) hull
            Vector3 Gw = _rb.worldCenterOfMass;
            var hk = _b.MeasureFlat(_b.waves.BaseHeight);
            float shift = Vector3.Dot(Gw - hk.centreOfBuoyancy, Vector3.Cross(Vector3.up, _b.HullForward).normalized);
            float gShift = Vector3.Dot(Gw - transform.position, _b.HullSide);
            if (k == 0) sideRef = gShift;
            float dG = gShift - sideRef;                         // how far hiking moved G across the hull
            float pred = Mathf.Atan2(dG, Mathf.Max(GM, 1e-4f)) * Mathf.Rad2Deg;
            float rm = m * g * Mathf.Abs(shift);                  // = heeling moment at equilibrium
            Line($"           {hikeSteps[k],4:P0}   {dG * 100f,7:F1} cm   {h.heel,6:F2}°   {pred,6:F2}°                  {rm,6:F0} N·m");
            heel.Append(F(hikeSteps[k])).Append(',').Append(F(dG)).Append(',').Append(F(h.heel)).Append(',')
                .Append(F(pred)).Append(',').Append(F(rm)).Append('\n');
        }
        File.WriteAllText(Path.Combine(_dir, "heel.csv"), heel.ToString());
        Line("   Small-angle prediction should match at low heel; at larger heel the real hull shape takes over.");

        // ---------- 4. grid ----------
        if (gridTest)
        {
            stage = "4/4 grid: fine columns";
            int L = _b.lengthColumns, W = _b.widthColumns;
            float heelCoarse = 0f;
            { SetHike(1f); yield return Settle(2f); var h = Measure(1f); yield return h.wait; heelCoarse = h.heel; }
            SetHike(0f); yield return Settle(4f);
            _b.lengthColumns = L * 2; _b.widthColumns = W * 2; _b.Rebuild();
            yield return Settle(settleTime);
            var s2 = Measure(2f); yield return s2.wait;
            SetHike(1f); yield return Settle(heelStepTime);
            var h2 = Measure(1.5f); yield return h2.wait;
            Line($"4. GRID     {L}x{W} -> {L * 2}x{W * 2} columns");
            Line($"   volume {st.volume:F4} -> {s2.volume:F4} m³ ({Pct(s2.volume, st.volume)})   full-hike heel {heelCoarse:F2}° -> {h2.heel:F2}°");
            _b.lengthColumns = L; _b.widthColumns = W; _b.Rebuild();
        }

        // restore
        _b.flatWater = oldFlat;
        if (_rig != null) _rig.sheetMaxAngle = oldSheet;
        SetHike(oldHike);
        File.WriteAllText(Path.Combine(_dir, "report.txt"), _report.ToString());
        stage = "done: " + _dir;
        Debug.Log(_report.ToString(), this);
    }

    // ---------- helpers ----------

    void SetHike(float h) { if (_sailor != null) _sailor.hike = h; }

    IEnumerator Settle(float seconds) { yield return new WaitForSeconds(seconds); }

    class Sample { public float volume, heel, pitch; public IEnumerator wait; }

    // averages over a window
    Sample Measure(float seconds)
    {
        var s = new Sample();
        s.wait = Avg(seconds, s);
        return s;
    }

    IEnumerator Avg(float seconds, Sample s)
    {
        int n = 0; float v = 0, he = 0, pi = 0;
        float t0 = Time.fixedTime;
        while (Time.fixedTime - t0 < seconds)
        {
            yield return new WaitForFixedUpdate();
            v += _b.MeasureFlat(_b.waves.BaseHeight).volume; he += _b.HeelDeg; pi += _b.PitchDeg; n++;
        }
        n = Mathf.Max(n, 1);
        s.volume = v / n; s.heel = he / n; s.pitch = pi / n;
    }

    // period from upward zero crossings, damping from the log decrement of successive peaks
    static void HeaveStats(List<float> t, List<float> y, out float period, out float zeta, out int peakCount)
    {
        var ups = new List<float>();
        for (int i = 1; i < y.Count; i++)
            if (y[i - 1] < 0f && y[i] >= 0f)
                ups.Add(t[i - 1] + (t[i] - t[i - 1]) * (-y[i - 1]) / (y[i] - y[i - 1]));
        period = ups.Count >= 2 ? (ups[ups.Count - 1] - ups[0]) / (ups.Count - 1) : float.NaN;

        var peaks = new List<float>();
        for (int i = 1; i < y.Count - 1; i++)
            if (y[i] > y[i - 1] && y[i] >= y[i + 1] && y[i] > 1e-4f) peaks.Add(y[i]);
        peakCount = peaks.Count;
        if (peaks.Count >= 2)
        {
            float delta = Mathf.Log(peaks[0] / peaks[1]);
            zeta = delta / Mathf.Sqrt(4f * Mathf.PI * Mathf.PI + delta * delta);
        }
        else zeta = 1f; // no second peak: (over)damped
    }

    void Line(string s) { _report.AppendLine(s); }
    static string F(float v) => v.ToString("0.#####", Inv);
    static string Pct(float a, float b) => b != 0f ? ((a - b) / b * 100f).ToString("+0.0;-0.0", Inv) + " %" : "n/a";

    void OnGUI()
    {
        if (stage == "idle") return;
        GUI.Box(new Rect(10, 84, 420, 24), GUIContent.none);
        GUI.Label(new Rect(18, 87, 410, 20), "Buoyancy test: " + stage);
    }
}
