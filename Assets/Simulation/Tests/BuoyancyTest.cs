using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using static SimFormat;

/// <summary>
/// Automatic validation of HullBuoyancy, run in Play mode. On flat, still water it:
///   1. Static   - lets the boat settle and compares the displaced volume with mass / water density.
///   2. Heave    - lifts the boat 2 cm, lets it go, and measures the bounce period and how fast it
///                 dies out; compares the period with the hydrostatic estimate T = 2π √(m / ρ g A).
///   3. Heel     - steps the sailor's hike 0 -> 100 % and records the steady heel at each step, and
///                 compares it with the small-angle estimate tan φ = (side shift of G) / GM.
///   3c. Righting - static righting-arm curve of the hull, and the equilibrium heel it predicts for each hike step.
///   3b. Symmetry - hike +h and -h (model mirrored) must give opposite centre of mass and heel.
///   5. Scorecard - grades the results above against physics laws and against published Laser data (Day 2017);
///                 the overall grade is written to the report and appended to TestResults/history.csv.
///   4. Grid     - repeats the static and full-hike tests with twice as many columns each way, to
///                 show the result doesn't depend on the column grid.
/// Results go to the Console and to CSV files in &lt;project&gt;/TestResults/.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Buoyancy Test")]
public class BuoyancyTest : MonoBehaviour
{
    [Tooltip("Run the tests every time Play starts (Tools > Boat > Run Buoyancy Tests runs them once).")]
    public bool runOnPlay = false;
    public const string RequestKey = "BuoyancyTest.RunOnce";
    [Min(1f)] public float settleTime = 8f;
    [Min(1f)] public float heaveTime = 6f;
    [Tooltip("Drop height for the heave test (m). Small, so the hull stays in its linear range.")]
    [Min(0.005f)] public float smallHeaveLift = 0.02f;
    [Min(1f)] public float heelStepTime = 6f;
    public float[] hikeSteps = { 0f, 0.25f, 0.5f, 0.75f, 1f };
    [Tooltip("Hike steps above this are only read statically (centre of mass + righting curve). Without sail force the boat capsizes there, so a dynamic run measures nothing.")]
    [Range(0f, 1f)] public float dynamicHikeLimit = 0.3f;
    [Tooltip("Hike sizes tried on both sides (+h and -h) in the symmetry check. Empty = skip.")]
    public float[] symmetryHikes = { 0.25f };
    [Tooltip("Hike used for the column-grid comparison (small enough that the boat does not capsize in flat water without sail force).")]
    [Range(0.05f, 0.5f)] public float gridHike = 0.25f;
    public bool gridTest = true;

    [Header("Read-only")]
    [SerializeField] string stage = "idle";

    HullBuoyancy _b;
    Rigidbody _rb;
    SailorPose _sailor;
    BoomRig _rig;
    BoatMassModel _mass;
    readonly StringBuilder _report = new StringBuilder();
    string _dir;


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

    [ContextMenu("Run Tests")]
    public void RunTests() { if (Application.isPlaying) StartCoroutine(Run()); }

    public string Stage => stage;
    public int Passed { get; private set; }
    public int Total { get; private set; }

    /// <summary>The compact settings the test suite uses (the serialized values on the component are replaced, not the scene).</summary>
    public void ApplySuiteProfile()
    {
        settleTime = 6f; heaveTime = 5f; heelStepTime = 6f;
        hikeSteps = new[] { 0f, 0.25f, 0.5f, 0.75f, 1f };
        dynamicHikeLimit = 0.3f;
        symmetryHikes = new[] { 0.25f };
        gridHike = 0.25f; gridTest = true;
    }

    public IEnumerator Run()
    {
        _dir = ProjectPaths.Results;
        Directory.CreateDirectory(_dir);
        _report.Clear();
        _checks.Clear();   // each run scores only its own checks (a second run in the same Play session used to add to the first)
        Line("BUOYANCY TEST  " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        Line($"   buoyancy model: {_b.mode}" + (_b.mode == BuoyancyMode.Plane ? $" (hull mesh cut by a plane fitted to {_b.planeSamplesAlong}x{_b.planeSamplesAcross} water points; mesh volume {_b.MeshVolume:F3} m³)" : $" ({_b.lengthColumns}x{_b.widthColumns} columns)"));

        bool oldFlat = _b.flatWater;
        float oldSheet = _rig != null ? _rig.sheetMaxAngle : 0f;
        float oldHike = _sailor != null ? _sailor.hike : 0f;
        // run on its own this test must also have a flat sea and no wind (the suite sets both before it starts): no waves in the
        // picture, no sail force on the free boat
        var sea = _b.waves != null ? _b.waves : FindAnyObjectByType<GerstnerWaveController>();
        var weather = WeatherController.Instance;
        bool oldFlatSea = sea != null && sea.forceFlatSea;
        float oldWindS = weather != null ? weather.windSpeed : 0f, oldWindD = weather != null ? weather.windDirection : 0f;
        _b.flatWater = true;
        if (sea != null) { sea.forceFlatSea = true; sea.SnapToWeather(); }
        if (weather != null) weather.SetWind(0f, oldWindD);
        if (_rig != null) _rig.sheetMaxAngle = 0f;
        SetHike(0f);
        yield return new WaitForFixedUpdate();

        // ---------- 1. static ----------
        stage = "1/4 static: settling";
        AddTaps();
        yield return Upright(settleTime);   // stopped first: a drift left from the scene start barely decays below 2 kn and brings the hull's low-speed squat force
        var st = Measure(2f);
        yield return st.wait;
        float m = _rb.mass, rho = _b.WaterDensity, g = Physics.gravity.magnitude;
        float vExpected = m / rho;
        var hy = _b.MeasureFlat(_b.waves.BaseHeight);
        float draft = _b.waves.BaseHeight - hy.lowestBottom;
        Line($"1. STATIC   mass {m:F1} kg, water {rho:F0} kg/m³");
        Line($"   displaced volume {st.volume:F4} m³   expected m/ρ {vExpected:F4} m³   error {Pct(st.volume, vExpected)}");
        Line($"   draft {draft * 100f:F1} cm   heel {st.heel:F2}°   pitch {st.pitch:F2}°   drift {Vector3.ProjectOnPlane(_rb.linearVelocity, Vector3.up).magnitude / Physical.Knot:F2} kn   (Day & Nixon 2014: 8.9 cm at 150 kg, 9.4 cm at 160 kg)");
        if (st.up != null)
        {
            // where the boat's weight is carried: each script's vertical force, averaged over the same window (gravity m g left out)
            var sb = new StringBuilder("   vertical forces at rest (N, + up; weight m g = " + (m * g).ToString("F0", Inv) + "):");
            float prev = 0f;
            for (int i = 0; i < st.up.Length; i++) { sb.Append($"  {TapNames[i]} {st.up[i] - prev:+0.0;-0.0;0.0}"); prev = st.up[i]; }
            sb.Append($"   sum {prev:+0.0;-0.0;0.0};   ρ g V of the displaced volume {rho * g * st.volume:F0}");
            Line(sb.ToString());
        }
        if (_mass != null)
        {
            float lat0 = _mass.LateralCentreOfMass;
            Line($"   whole-boat centre of mass from the centreline at hike 0: {lat0 * 100f:+0.0;-0.0;0.0} cm   " +
                 $"{TestGrade.FromError(lat0, 0.01f) * 100f:F0} % (limit 1 cm, about 0.3° of heel per cm)");
        }

        // hydrostatics at rest
        Vector3 G = _rb.worldCenterOfMass, B = hy.centreOfBuoyancy, up = _b.HullUp, side = _b.HullSide;
        float BM = hy.rollInertia / Mathf.Max(hy.volume, 1e-6f);
        float BGup = Vector3.Dot(G - B, up);
        float GM = BM - BGup;
        float BMl = hy.pitchInertia / Mathf.Max(hy.volume, 1e-6f);
        float GMl = BMl - BGup;
        // the same waterplane estimate on a 4x finer column grid: the 10x4 grid is too coarse where the hull bottom is nearly flat at the waterline
        float GMfine = GM;
        {
            int L0 = _b.lengthColumns, W0 = _b.widthColumns;
            _b.lengthColumns = 40; _b.widthColumns = 16; _b.Rebuild();
            var hf = _b.MeasureFlat(_b.waves.BaseHeight);
            _b.lengthColumns = L0; _b.widthColumns = W0; _b.Rebuild();
            if (hf.volume > 1e-6f) GMfine = hf.rollInertia / hf.volume - Vector3.Dot(G - hf.centreOfBuoyancy, up);
        }
        float Tth = 2f * Mathf.PI * Mathf.Sqrt(m / (rho * g * Mathf.Max(hy.waterplaneArea, 1e-6f)));
        Line($"   waterplane area {hy.waterplaneArea:F2} m²   BM {BM:F3} m   G above B {BGup:F3} m   GM (roll) {GM:F3} m   GM (pitch) {GMl:F2} m");

        {   // diagnostic: where do B and G sit relative to the hull's centreline, and does HullForward point at the bow?
            Vector3 cl = _b.CentrelinePointWorld;
            Transform mastT = _rb.transform.Find("Mast") ?? _rb.GetComponentInChildren<Transform>().Find("Mast");
            if (mastT == null) foreach (var t in _rb.GetComponentsInChildren<Transform>()) if (t.name.StartsWith("Mast") && !t.name.Contains("Curve")) { mastT = t; break; }
            string mastInfo = mastT != null ? $"mast is {Vector3.Dot(mastT.position - cl, _b.HullForward):+0.00;-0.00} m along HullForward" : "no mast found";
            Line($"   DIAG  B sideways of centreline {Vector3.Dot(B - cl, side) * 100f:+0.0;-0.0;0.0} cm   G sideways {Vector3.Dot(G - cl, side) * 100f:+0.0;-0.0;0.0} cm   {mastInfo}");
        }

        if (_mass != null)
        {   // diagnostic: where each mass sits along the hull, relative to the centre of buoyancy B (+ = forward of B)
            Vector3 fwd = _b.HullForward;
            float xB = Vector3.Dot(B, fwd), xG = Vector3.Dot(G, fwd);
            float tot = Mathf.Max(_mass.TotalMass, 1e-6f);
            Line($"   MASS  along the hull relative to B (+ = forward): whole boat G {100f * (xG - xB):+0.0;-0.0;0.0} cm   (B at level trim differs by the floating pitch)");
            void Part(string nm, float mass, Vector3 cw) =>
                Line($"      {nm,-22} {mass,6:F1} kg   {100f * (Vector3.Dot(cw, fwd) - xB):+0.0;-0.0;0.0} cm from B   pulls G {100f * mass / tot * (Vector3.Dot(cw, fwd) - xG):+0.0;-0.0;0.0} cm vs the rest");
            foreach (var fp in _mass.fixedParts)
            {
                if (fp.part == null || fp.mass <= 0f) continue;
                var mf = fp.part.GetComponent<MeshFilter>();
                Vector3 c = (mf != null && mf.sharedMesh != null) ? fp.part.TransformPoint(mf.sharedMesh.bounds.center) : fp.part.position;
                Part(fp.part.name, fp.mass, c + _rb.transform.rotation * fp.comOffset);
            }
            if (_mass.fittingsMass > 0f)
                Part("fittings", _mass.fittingsMass, _rb.transform.TransformPoint(_mass.FittingsPositionLocal));
            foreach (var src in _rb.GetComponentsInChildren<MassSource>(true))
            {
                if (src == null || !src.isActiveAndEnabled) continue;
                var acc = new MassAccumulator();
                src.Accumulate(ref acc, _rb.transform.position, _rb.transform.rotation);
                if (acc.mass > 0f) Part(src.GetType().Name, acc.mass, _rb.transform.TransformPoint(acc.CenterOfMass));
            }
        }

        // ---- scorecard: static checks ----
        // Not tested (2026-12-17, the author's call): displaced volume = mass / density and a symmetric boat floating level hold by
        // construction. The numbers are still printed.
        Line($"   displaced volume {st.volume:F4} m³ (mass / density {vExpected:F4}), heel at hike 0 {st.heel:+0.00;-0.00}°");
        // the boat is as specified (assertive: about 100 %). The ILCA 7's own figures; other boats have their own settings.
        var ident = GetComponent<BoatIdentity>();
        if (ident != null && ident.settings != null && ident.settings.Title.StartsWith("ILCA"))
        {
            Add(GSpec, "All-up mass is the specified 167 kg (boat, 80 kg sailor, 5 kg clothing)", _rb.mass, 167f, 0.002f, true, "kg");
            if (_mass != null) Add(GSpec, "The Rigidbody's mass is the mass model's total", _rb.mass, _mass.TotalMass, 0.001f, true, "kg");
            if (_rig != null) Add(GSpec, "Sail area is the ILCA 7's cloth area, 8.35 m²", _rig.sailArea, BoomRig.ClothArea, 0.001f, true, "m²");
        }
        // Trim at rest: Day and Nixon (2014) define the Laser's level trim as the attitude where the transom just touches the
        // water (chosen from sailing experience; no measured trim at rest exists). The target is that attitude at this boat's
        // displaced volume, found on the hull alone (before 2026-12-07 the target was 0°, i.e. the hull mesh's own axes).
        float touchPitch = TransomTouchPitch(vExpected, out float depthFloating);
        if (!float.IsNaN(touchPitch))
        {
            Line($"   trim at rest {st.pitch:+0.00;-0.00}° bow up; the transom just touches the water at {touchPitch:+0.00;-0.00}° (Day & Nixon's level trim); " +
                 $"transom {depthFloating * 100f:+0.0;-0.0} cm below the water as it floats (the rounded corner into the transom spans about 2.5 cm of height, " +
                 "about ±0.5° of trim: the target is no sharper than that)");
            Add(GLaser, "Floats at Day & Nixon's level trim (transom just touching): pitch", st.pitch, touchPitch, 0.5f, false, "°");
        }

        // The Laser data (Day & Nixon 2014, Day 2017) were measured on the hull at LEVEL trim. The boat floats with its centre of buoyancy
        // under its centre of mass, so at its own floating trim the centre of buoyancy only shows where the weights are. Compare the hull
        // itself: the transform is turned level (pitch and heel removed) for these checks and put back at once (no physics step between).
        float lcbFloating = float.NaN;
        if (WaterlineShape(_b.waves.BaseHeight, hy.centreOfBuoyancy, out _, out _, out float lcbFl, out _)) lcbFloating = lcbFl;
        Quaternion qFloat = transform.rotation;
        transform.rotation = Quaternion.FromToRotation(_b.HullUp, Vector3.up) * qFloat;
        float waterL;
        {
            float lo = _b.MeasureFlat(0f, false).lowestBottom, hi = lo + 0.6f;
            for (int i = 0; i < 40; i++) { float mid = 0.5f * (lo + hi); if (_b.MeasureFlat(mid, false).volume < vExpected) lo = mid; else hi = mid; }
            waterL = 0.5f * (lo + hi);
        }
        var hyL = _b.MeasureFlat(waterL);
        float drL = waterL - hyL.lowestBottom;

        // Laser reference (Day & Nixon 2014, Table 1: measured hull at 0.150 / 0.160 / 0.170 m³ displaced, fresh water), interpolated at this boat's
        // displaced VOLUME. The tank was fresh water (about 999 kg/m³) and the sim floats in sea water (1025), so the same mass displaces 2.5 % less
        // here; interpolating by mass would compare the hull at the wrong draught. mRef is the volume in litres, which is the table's 'kg'.
        float mRef = vExpected * 1000f;
        float refLwl = TableAt(mRef, 3.763f, 3.791f, 3.812f);
        float refBwl = TableAt(mRef, 1.095f, 1.103f, 1.111f);
        float refAw = TableAt(mRef, 2.813f, 2.859f, 2.901f);
        float refTc = TableAt(mRef, 0.089f, 0.094f, 0.099f);
        float refLcb = TableAt(mRef, 0.535f, 0.532f, 0.529f);
        if (WaterlineShape(waterL, hyL.centreOfBuoyancy, out float lwl, out float bwl, out float lcb, out float bowU))
        {
            Line($"   hull at the waterline, level trim: length {lwl:F2} m (Day & Nixon: {refLwl:F2})   beam {bwl:F2} m (Day & Nixon: {refBwl:F2})   " +
                 $"centre of buoyancy {lcb * 100f:F1} % from the bow (Day & Nixon: {refLcb * 100f:F1} %)");
            if (!float.IsNaN(lcbFloating))
                Line($"   at the boat's own floating trim ({st.pitch:+0.00;-0.00}° bow up) the centre of buoyancy is {lcbFloating * 100f:F1} % from the bow: it sits under the centre of mass, so it shows where the weights are, not the hull shape");
            Add(GLaser, "Waterline length", lwl, refLwl, 0.05f, true, "m");
            Add(GLaser, "Waterline beam", bwl, refBwl, 0.05f, true, "m");
            Add(GLaser, "Centre of buoyancy, fraction of waterline length from the bow", lcb, refLcb, 0.03f, true, "");

            // Day 2017 Table 2: form coefficients of the same measured hull (level trim), interpolated at this mass
            float Aw = hyL.waterplaneArea, V = hyL.volume;
            float lcf = (bowU - hyL.lcfAlong) / Mathf.Max(lwl, 1e-6f);
            float cp = hyL.maxSectionArea > 1e-6f ? V / (hyL.maxSectionArea * lwl) : float.NaN;
            float cm = hyL.maxSectionArea > 1e-6f && drL > 1e-6f ? hyL.maxSectionArea / (bwl * drL) : float.NaN;
            float lcbLcf = lcf > 1e-6f ? lcb / lcf : float.NaN;
            float refCm = TableAt(mRef, 0.755f, 0.757f, 0.759f);
            // The paper's Cp column is not consistent with its own Cm, beam and draft under the largest-section definition we measure
            // (it implies a midship section about 6 % smaller), so the reference Cp is rebuilt from the same table: V / (Cm Bwl Tc Lwl)
            float refCp = vExpected / Mathf.Max(refCm * refBwl * refTc * refLwl, 1e-6f);
            float refLcbLcf = TableAt(mRef, 0.946f, 0.941f, 0.937f), refV23Aw = TableAt(mRef, 0.100f, 0.103f, 0.106f);
            float refBT = TableAt(mRef, 12.262f, 11.755f, 11.234f), refBL = 0.291f, refV13L = TableAt(mRef, 0.141f, 0.143f, 0.145f);
            Line($"   form coefficients (Day 2017 Table 2, ours vs measured Laser):  Cp {cp:F3} ({refCp:F3})   Cm {cm:F3} ({refCm:F3})   LCB/LCF {lcbLcf:F3} ({refLcbLcf:F3})   " +
                 $"centre of flotation {lcf * 100f:F1} % from the bow");
            Line($"   dimensionless sizes:  ∇^(2/3)/Aw {Mathf.Pow(V, 2f / 3f) / Aw:F3} ({refV23Aw:F3})   Bwl/Tc {bwl / drL:F2} ({refBT:F2})   Bwl/Lwl {bwl / lwl:F3} ({refBL:F3})   ∇^(1/3)/Lwl {Mathf.Pow(V, 1f / 3f) / lwl:F3} ({refV13L:F3})");
            StationReport(waterL, bowU, lwl, lcb);
            if (!float.IsNaN(cp)) Add(GLaser, "Prismatic coefficient Cp (Day 2017 Table 2: fullness of the ends)", cp, refCp, 0.05f, true, "", 1f, "its reference is rebuilt from Cm: the same difference as the next check", TestGrade.Shown);
            if (!float.IsNaN(cm)) Add(GLaser, "Midship section coefficient Cm (Day 2017 Table 2)", cm, refCm, 0.05f, true, "");
            if (!float.IsNaN(lcbLcf)) Add(GLaser, "LCB / LCF from the bow (Day 2017 Table 2)", lcbLcf, refLcbLcf, 0.03f, true, "");
        }
        else Line("   (hull mesh is not readable, waterline shape not checked: enable Read/Write on the hull mesh import)");
        Add(GLaser, "Waterplane area", hyL.waterplaneArea, refAw, 0.05f, true, "m²");
        Add(GLaser, "Draft of the hull at rest", drL, refTc, 0.05f, true, "m");
        transform.rotation = qFloat;   // back to the floating pose
        LaserHullForm();

        // ---------- 2. heave ----------
        // One small drop (the hull stays in its linear range). The old 10 cm drop was not graded and is gone.
        float[] lifts = { smallHeaveLift };
        float tSmall = float.NaN;
        for (int li = 0; li < lifts.Length; li++)
        {
            float lift = lifts[li];
            stage = $"2/4 heave: lift {lift * 100f:F0} cm and release";
            yield return Upright(2f);
            float yEq = _rb.worldCenterOfMass.y;
            _rb.position += Vector3.up * lift;
            _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
            var t = new List<float>(); var y = new List<float>();
            float t0 = Time.fixedTime;
            while (Time.fixedTime - t0 < heaveTime)
            {
                yield return new WaitForFixedUpdate();
                t.Add(Time.fixedTime - t0); y.Add(_rb.worldCenterOfMass.y - yEq);
            }
            HeaveStats(t, y, out float period, out float zeta, out int peaks);
            if (li == 0) tSmall = period;
            var csv = new StringBuilder("time_s,heave_m\n");
            for (int i = 0; i < t.Count; i++) csv.Append(F(t[i])).Append(',').Append(F(y[i])).Append('\n');
            File.WriteAllText(Path.Combine(_dir, li == 0 ? "heave_small.csv" : "heave.csv"), csv.ToString());
            Line($"2{(char)('a' + li)}. HEAVE   lift {lift * 100f:F0} cm   period {period:F3} s   hydrostatic estimate {Tth:F3} s ({Pct(period, Tth)})   " +
                 $"damping ratio ζ ≈ {zeta:F2}   ({peaks} peaks)");
        }
        var hh = _b.useHydrodynamics ? GetComponent<HullHydrodynamics>() : null;
        if (hh != null && hh.Ready)
        {
            // with water moving along (added mass) and wave radiation damping the same spring bounces slower
            float zSet = hh.heaveDampingRatio;
            float Tadded = Tth * Mathf.Sqrt((m + hh.HeaveAddedMass) / m) / Mathf.Sqrt(1f - zSet * zSet);
            Line($"   With {hh.HeaveAddedMass:F0} kg of added mass and damping ratio {zSet:F2} the expected period is {Tadded:F3} s ({Pct(tSmall, Tadded)}).");
            // not tested: the period follows from the formula the model is written from (2026-12-17)
        }
        else
        {
            Line("   The estimate has no added mass (water moving with the hull), so a real hull bounces a bit slower.");
            // not tested: as above
        }

        // ---------- 3. heel ----------
        var heel = new StringBuilder("hike,com_side_shift_m,heel_deg,predicted_heel_deg,righting_moment_Nm\n");
        Line("3. HEEL     hike   G side shift   heel     predicted (small angle)   righting moment");
        float sideRef = 0f;
        var gLocals = new List<Vector3>();   // boat-local centre of mass at each hike step
        var dynHeels = new List<float>();    // measured steady heel at each hike step
        float fullHikeShift = float.NaN;     // whole-boat centre of mass shift from the centreline at full hike
        var settled = new Dictionary<float, (float heel, float lat)>();   // dynamic heel steps, used again by the symmetry check
        for (int k = 0; k < hikeSteps.Length; k++)
        {
            bool dynamic = hikeSteps[k] <= dynamicHikeLimit + 1e-4f;
            bool atRest = hikeSteps[k] <= 1e-4f;                  // hike 0 was settled and measured in step 1
            stage = $"3/4 heel: hike {hikeSteps[k]:P0}" + (dynamic ? "" : " (static only)");
            yield return Upright(dynamic && !atRest ? 3f : 1f);
            SetHike(hikeSteps[k]);
            float hMeasured = float.NaN;
            if (atRest) { hMeasured = st.heel; yield return Settle(0.5f); }
            else if (dynamic)
            {
                yield return Settle(heelStepTime);
                var h = Measure(1.5f);
                yield return h.wait;
                hMeasured = h.heel;
            }
            else yield return Settle(1.5f);   // the sailor's pose and mass catch up (hikeDamp 0.3 s)
            // side shift of G relative to the centre of buoyancy, measured across the (heeled) hull
            Vector3 Gw = _rb.worldCenterOfMass;
            var hk = _b.MeasureFlat(_b.waves.BaseHeight);
            float shift = Vector3.Dot(Gw - hk.centreOfBuoyancy, Vector3.Cross(Vector3.up, _b.HullForward).normalized);
            float gShift = Vector3.Dot(Gw - transform.position, _b.HullSide);
            if (k == 0) sideRef = gShift;
            gLocals.Add(_rb.centerOfMass);
            dynHeels.Add(hMeasured);
            if (dynamic) settled[hikeSteps[k]] = (hMeasured, _mass != null ? _mass.LateralCentreOfMass : 0f);
            if (hikeSteps[k] >= 0.999f && _mass != null) fullHikeShift = Mathf.Abs(_mass.LateralCentreOfMass);
            float dG = gShift - sideRef;                         // how far hiking moved G across the hull
            float pred = -Mathf.Atan2(dG, Mathf.Max(GM, 1e-4f)) * Mathf.Rad2Deg; // HeelDeg is positive toward -HullSide
            if (dynamic)
            {
                float rm = m * g * Mathf.Abs(shift);              // = heeling moment at equilibrium
                Line($"           {hikeSteps[k],4:P0}   {dG * 100f,7:F1} cm   {hMeasured,6:F2}°   {pred,6:F2}°                  {rm,6:F0} N·m");
                heel.Append(F(hikeSteps[k])).Append(',').Append(F(dG)).Append(',').Append(F(hMeasured)).Append(',')
                    .Append(F(pred)).Append(',').Append(F(rm)).Append('\n');
            }
            else
            {
                Line($"           {hikeSteps[k],4:P0}   {dG * 100f,7:F1} cm   (static only: capsizes in flat water without sail force, see the righting curve)");
                heel.Append(F(hikeSteps[k])).Append(',').Append(F(dG)).Append(",,").Append(F(pred)).Append(",\n");
            }
        }
        File.WriteAllText(Path.Combine(_dir, "heel.csv"), heel.ToString());
        Line("   Small-angle prediction should match at low heel; at larger heel the real hull shape takes over.");
        if (!float.IsNaN(fullHikeShift))
        {
            // heeling moment the hiked sailor adds = total weight x sideways shift of the whole-boat centre of mass
            float hikeMoment = fullHikeShift * m * g;
            // Taylor's thesis, Table 6.1: the 712 N·m hiking poses are mostly one subject, 76.7 to 80.5 kg as weighed (clothes
            // included). The moment goes with the sailor's mass, so compare at ours.
            const float taylorMass = 79.4f;
            var who = GetComponentInChildren<SailorMassModel>(true);
            float ourMass = who != null ? who.TotalMass : taylorMass, taylor = 712f * ourMass / taylorMass;
            Line($"   hiking moment at full hike {hikeMoment:F0} N·m with a {ourMass:F0} kg sailor, clothes included (Taylor: 712 ± 38 N·m at about {taylorMass:F1} kg, so {taylor:F0} N·m at ours)");
            Add(GLaser, "Hiking moment at full hike, per sailor mass (Taylor: 712 ± 38 N·m at 79.4 kg)", hikeMoment, taylor, 0.08f, true, "N·m", 1f,
                "same pose family; the subject's height differs", TestGrade.Iterated);   // seat position assumed; not recorded whether it was adjusted to this
        }
        var sailorMass = GetComponentInChildren<SailorMassModel>(true);
        if (sailorMass != null && !float.IsNaN(fullHikeShift))
        {
            // sailor's centre of mass from the centreline at full hike = whole-boat shift x total mass / sailor mass
            float crewArm = fullHikeShift * m / sailorMass.TotalMass;
            const float dayArm = 0.95f * 0.55f * 1.829f;   // Day 2017 section 4: crew CG at most 95 % of the standing CG height (55 % of 1.829 m)
            Line($"   crew centre of mass at full hike {crewArm:F3} m from the centreline (Day 2017 upper limit for a 1.83 m sailor {dayArm:F3} m)");
            Add(GLaser, "Crew lever arm at full hike (Day 2017 limit: 0.95 x 0.55 x 1.829 m)", crewArm, dayArm, 0.10f, true, "m", 1f, "", TestGrade.Iterated);
        }

        // ---------- 3c. righting curve (static) ----------
        // No waiting: the hull is rotated by a given heel angle, the waterline that makes the
        // displaced volume equal mass / density is found (flat water), and the righting arm is the
        // sideways distance between the centre of buoyancy and the centre of mass. Done with the
        // sailor ducked (hike 0), and again with the centre of mass of each hike step, which
        // gives the static equilibrium heel for comparison with the dynamic heel above.
        {
            stage = "3c/4 righting curve";
            yield return Upright(3f);
            Vector3 gl0 = _rb.centerOfMass;
            // the boat may still be swinging after the settle: take the curve's 0° from the exactly upright pose
            // (hull up = world up), not from wherever the roll happens to be
            Quaternion fixUp = Quaternion.FromToRotation(_b.HullUp, Vector3.up);
            Vector3 axis = fixUp * _b.HullForward;
            Quaternion q0 = fixUp * transform.rotation;
            float vTarget = _rb.mass / _b.WaterDensity;
            float sgn = Mathf.Sign(RightingArm(5f, axis, q0, gl0, vTarget));   // restoring = positive at +5°
            const int Step = 2;
            int n = 360 / Step + 1;
            var angles = new float[n];
            for (int i = 0; i < n; i++) angles[i] = -180f + i * Step;

            int curves = 1 + gLocals.Count;
            var gz = new float[curves][];
            for (int c = 0; c < curves; c++)
            {
                gz[c] = new float[n];
            }
            var centres = new Vector3[curves];
            centres[0] = gl0;
            for (int c = 1; c < curves; c++) centres[c] = gLocals[c - 1];
            var arms = new float[curves];
            for (int i = 0; i < n; i++)
            {
                RightingArms(angles[i], axis, q0, centres, vTarget, arms);
                for (int c = 0; c < curves; c++) gz[c][i] = sgn * arms[c];
            }

            float W = _rb.mass * Physics.gravity.magnitude;
            // metacentric height from the curve at a small angle: righting arm / sin φ
            // metacentric height from the slope of the arm through upright (±4°), so a small sideways offset of the
            // centre of buoyancy cannot fake a different GM
            int i0 = 180 / Step, iPlus = i0 + 4 / Step, iMinus = i0 - 4 / Step;
            float gm = (gz[0][iPlus] - gz[0][iMinus]) / (8f * Mathf.Deg2Rad);
            float offArm = gz[0][i0];   // righting arm at exactly upright; should be zero
            float gzMax = 0f, gzMaxAt = 0f, vanish = float.NaN;
            for (int i = 0; i < n; i++)
            {
                if (angles[i] < 0f) continue;
                if (gz[0][i] > gzMax) { gzMax = gz[0][i]; gzMaxAt = angles[i]; }
                if (float.IsNaN(vanish) && angles[i] > 0f && gz[0][i] <= 0f) vanish = angles[i];
            }
            Line("3c. RIGHTING  static hull curve, flat water, no sail force, sailor ducked (hike 0)");
            Line($"   GM from the curve slope (±4°) {gm:F3} m (waterplane estimate in step 1: {GM:F3} m)   max righting arm {gzMax:F3} m " +
                 $"({gzMax * W:F0} N·m) at {gzMaxAt:F0}°   angle of vanishing stability {(float.IsNaN(vanish) ? "none" : vanish.ToString("F0") + "°")}");
            {   // diagnostic: how fast does GM fall with angle? (a hull that is not wall-sided at the waterline loses GM already at a few degrees)
                var gl = new StringBuilder("   GM from the curve slope at ±2° / ±4° / ±6° / ±8°:");
                foreach (int half in new[] { 2, 4, 6, 8 })
                    gl.Append($"  {(gz[0][i0 + half / Step] - gz[0][i0 - half / Step]) / (2f * half * Mathf.Deg2Rad):F3} m");
                gl.Append($"   (waterplane estimate {GM:F3} m)");
                Line(gl.ToString());
            }
            var rl = new StringBuilder("   righting moment N·m at");
            foreach (float a in new[] { 10f, 20f, 30f, 40f, 60f, 90f })
                rl.Append($"  {a:F0}°: {gz[0][(int)((a + 180f) / Step)] * W:F0}");
            Line(rl.ToString());
            Line($"   righting arm at exactly upright {offArm * 100f:+0.0;-0.0;0.0} cm (zero if the buoyancy is laterally centred)");
            float gm2 = (gz[0][i0 + 1] - gz[0][i0 - 1]) / (4f * Mathf.Deg2Rad);   // ±2°: closest to the small-angle definition of GM
            Line($"   initial roll stiffness check: GM from the curve slope at ±2° {gm2:F3} m vs waterplane estimate on the fine 40x16 grid {GMfine:F3} m (coarse 10x4 grid: {GM:F3} m)");
            Add(GSelf, "Initial roll stiffness: GM from the curve slope (±2°) vs GM from the waterplane (fine grid)", gm2, GMfine, 0.05f, true, "m", 2f);
            // hull restoring moment at 7.5° of heel, averaged over both sides so the sideways offset above does not count twice
            float rm75 = W * 0.5f * (ArmAt(gz[0], 7.5f, Step) - ArmAt(gz[0], -7.5f, Step));
            Line($"   hull restoring moment at 7.5° heel {rm75:F0} N·m (Taylor 2021: about 200 N·m for a Laser)");
            // Taylor's introduction gives one rounded figure with no boat mass, crew position or hull condition stated, so it counts for less
            // the one hydrostatics check the model was not built from: the hull lines were fitted to Day's form numbers, not to this.
            // Shown, not graded, since 2026-12-22: a rounded figure with no conditions (weight 0.5 before).
            Add(GPred, "Hull restoring moment at 7.5° of heel (Taylor thesis: about 200 N·m, rough figure, conditions not stated)", rm75, 200f, 0.15f, true, "N·m", 0.5f,
                "single rounded figure, boat mass and crew not stated", TestGrade.Shown);

            Line("   hike   static equilibrium heel   dynamic test heel");
            var rc = new StringBuilder("heel_deg,gz_ducked_m");
            for (int k = 0; k < gLocals.Count; k++) rc.Append(",gz_hike").Append(F(hikeSteps[k])).Append("_m");
            rc.Append('\n');
            for (int k = 0; k < gLocals.Count; k++)
            {
                float eq = float.NaN;   // smallest |heel| where the arm crosses zero from negative to positive
                for (int i = 1; i < n; i++)
                {
                    float a0 = gz[k + 1][i - 1], a1 = gz[k + 1][i];
                    if (a0 < 0f && a1 >= 0f)
                    {
                        float ang = angles[i - 1] + Step * (-a0) / (a1 - a0);
                        if (float.IsNaN(eq) || Mathf.Abs(ang) < Mathf.Abs(eq)) eq = ang;
                    }
                }
                if (!float.IsNaN(eq) && !float.IsNaN(dynHeels[k]) && Mathf.Abs(eq) < 40f)
                    Add(GSelf, $"Settled heel matches the static curve at {hikeSteps[k]:P0} hike", Mathf.Abs(dynHeels[k]), Mathf.Abs(eq), 1.5f, false, "°");
                Line($"   {hikeSteps[k],4:P0}   {(float.IsNaN(eq) ? "none" : Mathf.Abs(eq).ToString("F1") + "°"),20}   {(float.IsNaN(dynHeels[k]) ? "not run" : Mathf.Abs(dynHeels[k]).ToString("F1") + "°"),12}");
            }
            for (int i = 0; i < n; i++)
            {
                rc.Append(F(angles[i]));
                for (int c = 0; c < curves; c++) rc.Append(',').Append(F(gz[c][i]));
                rc.Append('\n');
            }
            File.WriteAllText(Path.Combine(_dir, "righting.csv"), rc.ToString());
            Line("   Static equilibrium = where the hull's righting arm balances the sailor's shifted weight. If it matches the dynamic heel,");
            Line("   the hull's static curve alone explains the result; if not, something dynamic (drag, settling) does.");
        }

        // ---------- 3b. symmetry ----------
        if (symmetryHikes != null && symmetryHikes.Length > 0)
        {
            Line("3b. SYMMETRY the model is mirrored for negative hike, so +h and -h must give opposite results");
            Line("           hike ±h   G from centreline +h / -h    heel +h / -h        grade");
            var sym = new StringBuilder("hike,lateral_pos_m,lateral_neg_m,heel_pos_deg,heel_neg_deg\n");
            foreach (float hs in symmetryHikes)
            {
                stage = $"3b/4 symmetry: hike ±{hs:P0}";
                float heelP, latP;
                if (settled.TryGetValue(hs, out var done)) { heelP = done.heel; latP = done.lat; }   // measured in step 3
                else
                {
                    yield return Upright(3f);
                    SetHike(hs);
                    yield return Settle(heelStepTime);
                    var hp = Measure(1.5f);
                    yield return hp.wait;
                    heelP = hp.heel; latP = _mass != null ? _mass.LateralCentreOfMass : 0f;
                }
                yield return Upright(3f);
                SetHike(-hs);
                yield return Settle(heelStepTime);
                var hn = Measure(1.5f);
                yield return hn.wait;
                float latN = _mass != null ? _mass.LateralCentreOfMass : 0f;
                float grade = Mathf.Min(TestGrade.FromError(latP + latN, 0.01f), TestGrade.FromError(heelP + hn.heel, 1f));
                Add(GSelf, $"Mirror symmetry at ±{hs:P0} hike: centre of mass", Mathf.Abs(latP + latN) * 100f, 0f, 1f, false, "cm");
                if (Mathf.Abs(heelP) < 30f && Mathf.Abs(hn.heel) < 30f)   // steeper than that the curve is too sensitive to compare
                    Add(GSelf, $"Mirror symmetry at ±{hs:P0} hike: heel", Mathf.Abs(heelP + hn.heel), 0f, 1f, false, "°");
                Line($"           {hs,6:P0}   {latP * 100f,6:F1} / {latN * 100f,6:F1} cm      {heelP,6:F2} / {hn.heel,6:F2}°   {grade * 100f,3:F0} %");
                sym.Append(F(hs)).Append(',').Append(F(latP)).Append(',').Append(F(latN)).Append(',')
                   .Append(F(heelP)).Append(',').Append(F(hn.heel)).Append('\n');
            }
            File.WriteAllText(Path.Combine(_dir, "symmetry.csv"), sym.ToString());
            Line("   grade: the worse of centre of mass (limit 1 cm) and heel (limit 1°) against exactly opposite.");
            SetHike(0f);
        }

        // ---------- 4. grid ----------
        if (gridTest && _b.mode == BuoyancyMode.Plane)
            Line("4. GRID     skipped: plane mode has no column grid (the volume is exact for the hull mesh)");
        if (gridTest && _b.mode == BuoyancyMode.Columns)
        {
            stage = "4/4 grid: fine columns";
            int L = _b.lengthColumns, W = _b.widthColumns;
            float heelCoarse = 0f;
            { yield return Upright(2f); SetHike(gridHike); yield return Settle(heelStepTime); var h = Measure(1.5f); yield return h.wait; heelCoarse = h.heel; }
            yield return Upright(4f);
            _b.lengthColumns = L * 2; _b.widthColumns = W * 2; _b.Rebuild();
            yield return Settle(settleTime);
            var s2 = Measure(2f); yield return s2.wait;
            yield return Upright(2f); SetHike(gridHike); yield return Settle(heelStepTime);
            var h2 = Measure(1.5f); yield return h2.wait;
            Line($"4. GRID     {L}x{W} -> {L * 2}x{W * 2} columns");
            Line($"   volume {st.volume:F4} -> {s2.volume:F4} m³ ({Pct(s2.volume, st.volume)})   heel at {gridHike:P0} hike {heelCoarse:F2}° -> {h2.heel:F2}°");
            Add(GSelf, $"Column grid independence: heel at {gridHike:P0} hike, {L}x{W} vs {L * 2}x{W * 2} columns", Mathf.Abs(heelCoarse), Mathf.Abs(h2.heel), 0.03f, true, "°");
            _b.lengthColumns = L; _b.widthColumns = W; _b.Rebuild();
        }

        Scorecard();

        // restore
        _b.flatWater = oldFlat;
        if (sea != null) { sea.forceFlatSea = oldFlatSea; sea.SnapToWeather(); }
        if (weather != null) weather.SetWind(oldWindS, oldWindD);
        if (_rig != null) _rig.sheetMaxAngle = oldSheet;
        SetHike(oldHike);
        File.WriteAllText(Path.Combine(_dir, "report.txt"), _report.ToString());
        stage = "done: " + _dir;
        Debug.Log(_report.ToString(), this);
    }

    // ---------- helpers ----------

    void SetHike(float h) { if (_sailor != null) _sailor.hike = h; }

    IEnumerator Settle(float seconds) { yield return new WaitForSeconds(seconds); }

    // Rights the boat (zero heel and pitch, same heading, rotated about its centre of mass), sets
    // hike 0 and stops it, so a capsized step cannot leak into the next one (an upside-down hull
    // floats just as stably).
    IEnumerator Upright(float settleSeconds)
    {
        SetHike(0f);
        Vector3 com = _rb.worldCenterOfMass;
        Quaternion q = Quaternion.FromToRotation(_b.HullUp, Vector3.up);
        _rb.rotation = q * _rb.rotation;
        _rb.position = com + q * (_rb.position - com);
        _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
        yield return Settle(settleSeconds);
    }


    // Righting arm (m, sideways distance between centre of buoyancy and centre of mass) of the hull
    // rotated by heelDeg about its length axis, in flat water, with the centre of mass at
    // gLocal (boat-local) and the waterline set so the displaced volume is vTarget. The boat's
    // transform is rotated for the calculation and put back at once (no physics step in between).
    float RightingArm(float heelDeg, Vector3 axisW, Quaternion q0, Vector3 gLocal, float vTarget)
    {
        var arm = new float[1];
        RightingArms(heelDeg, axisW, q0, new[] { gLocal }, vTarget, arm);
        return arm[0];
    }

    // Several centres of mass at one heel angle: the waterline and the centre of buoyancy depend only on the hull's pose,
    // so the (slow) cutting of the hull mesh is done once and every centre of mass is read against it.
    void RightingArms(float heelDeg, Vector3 axisW, Quaternion q0, Vector3[] gLocals, float vTarget, float[] arms)
    {
        Quaternion saved = transform.rotation;
        transform.rotation = Quaternion.AngleAxis(heelDeg, axisW) * q0;
        float lo = _b.MeasureFlat(0f, false).lowestBottom, hi = lo + 3f;
        for (int i = 0; i < 24; i++)                      // 3 m halved 24 times: the waterline to well under a micrometre
        {
            float mid = 0.5f * (lo + hi);
            if (_b.MeasureFlat(mid, false).volume < vTarget) lo = mid; else hi = mid;
        }
        var hy = _b.MeasureFlat(0.5f * (lo + hi));
        Vector3 sideH = Vector3.Cross(Vector3.up, axisW).normalized;
        for (int c = 0; c < gLocals.Length; c++)
            arms[c] = Vector3.Dot(hy.centreOfBuoyancy - transform.TransformPoint(gLocals[c]), sideH);
        transform.rotation = saved;
    }

    // ---------- scorecard ----------
    // One graded check: see TestGrade. `tol` is the allowed error.
    class Check
    {
        public string group, name, unit, note;
        public float measured, reference, tol, weight;
        public string data;     // derivative checks: what we did with the data (TestGrade.Untouched / Iterated / Tuned / Replays)
        public bool relative;   // error as a fraction of the reference (true) or as an absolute difference in `unit` (false)
        public float Error => float.IsNaN(measured) || float.IsNaN(reference) ? float.PositiveInfinity
            : relative ? Mathf.Abs(measured - reference) / Mathf.Max(Mathf.Abs(reference), 1e-9f)
                       : Mathf.Abs(measured - reference);
        public float Score => TestGrade.FromError(Error, tol);
    }

    readonly List<Check> _checks = new List<Check>();
    // Groups (2026-12-17, the author's two kinds, TestGrade.Book). Assertive: GSpec (the boat is as specified) and GSelf (two ways of
    // computing one thing agree). Derivative, against data: GPred (Taylor's restoring moment, untouched), GLaser and GHull (published
    // Laser numbers; the hull lines were fitted to them, so "tuned to"), each check's `data` note overriding the group's.
    const string GSpec = "ASSERTIVE: the boat is as specified (should be about 100 %)";
    const string GPred = "DERIVATIVE: a hull quantity the model was not built from (Taylor 2021)";
    const string GLaser = "DERIVATIVE: the boat against published Laser numbers (Day & Nixon 2014, Day 2017, Taylor 2021)";
    const string GHull = "DERIVATIVE: Laser hull form at the paper's displacements and trims (Day & Nixon 2014 Tables 1-2; the hull lines were fitted to these)";
    const string GSelf = "ASSERTIVE: two ways of computing the same thing agree";
    /// <summary>The two kinds of check for the suite: tallies and the derivative ones by note.</summary>
    public readonly TestGrade.Book Book = new TestGrade.Book();
    /// <summary>The derivative checks' grade (per cent); Passed and Total count them.</summary>
    public float LastScore { get; private set; }
    /// <summary>The assertive checks' grade (per cent).</summary>
    public float AssertiveScore { get; private set; }
    public int AssertivePassed { get; private set; }
    public int AssertiveTotal { get; private set; }

    // Derivative checks all use the one limit, 5 % of the reference (TestGrade.DerivativeLimit, the author's rule 2026-12-17), or 1° when in degrees (2026-12-22); the tol given
    // at each call (3 to 15 %, or an absolute number) is kept only for the assertive checks.
    void Add(string group, string name, float measured, float reference, float tol, bool relative, string unit, float weight = 1f, string note = "", string data = null)
    {
        bool derivative = group.StartsWith("DERIVATIVE"), degrees = derivative && unit == "°", ofReference = derivative && !degrees;
        _checks.Add(new Check { group = group, name = name, measured = measured, reference = reference,
                                tol = degrees ? TestGrade.DerivativeLimitDegrees : derivative ? TestGrade.DerivativeLimit : tol, relative = ofReference || (relative && !degrees),
                                unit = ofReference ? (relative ? unit : unit + " (read against the reference)") : unit, weight = weight, note = note, data = data });
    }

    // linear table lookup between the three displacements (150, 160, 170 kg) in Day 2017 Table 2, extrapolated outside
    static float TableAt(float massKg, float a150, float a160, float a170)
        => massKg <= 160f ? Mathf.LerpUnclamped(a150, a160, (massKg - 150f) / 10f)
                          : Mathf.LerpUnclamped(a160, a170, (massKg - 160f) / 10f);

    // Waterline length and beam from the hull mesh cut by the water plane (not from the column grid, which is too coarse),
    // and the centre of buoyancy as a fraction of the waterline length measured from the bow (HullForward = bow).
    float _bowAlongHull;
    bool WaterlineShape(float waterY, Vector3 centreOfBuoyancy, out float length, out float beam, out float lcbFromBow, out float bowCoord)
    {
        length = beam = lcbFromBow = bowCoord = float.NaN;
        var mf = _b.hull;
        if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) return false;
        var mesh = mf.sharedMesh;
        var v = mesh.vertices; var tri = mesh.triangles;
        Matrix4x4 M = mf.transform.localToWorldMatrix;
        Vector3 f = _b.HullForward; f.y = 0f; f.Normalize();
        Vector3 sd = _b.HullSide; sd.y = 0f; sd.Normalize();
        Vector3 hf = _b.HullForward.normalized; float hMax = float.MinValue;   // the bow along the hull's own axis, the axis Hydro.lcfAlong is measured on
        var w = new Vector3[v.Length];
        for (int i = 0; i < v.Length; i++) w[i] = M.MultiplyPoint3x4(v[i]);
        float fMin = float.MaxValue, fMax = float.MinValue, sMin = float.MaxValue, sMax = float.MinValue;
        bool any = false;
        void Cut(Vector3 p, Vector3 q)
        {
            if ((p.y - waterY) * (q.y - waterY) >= 0f) return;
            Vector3 x = p + (q - p) * ((waterY - p.y) / (q.y - p.y));
            float a = Vector3.Dot(x, f), b = Vector3.Dot(x, sd);
            float h = Vector3.Dot(x, hf); if (h > hMax) hMax = h;
            if (a < fMin) fMin = a; if (a > fMax) fMax = a;
            if (b < sMin) sMin = b; if (b > sMax) sMax = b;
            any = true;
        }
        for (int t = 0; t + 2 < tri.Length; t += 3)
        {
            Vector3 a = w[tri[t]], b = w[tri[t + 1]], c = w[tri[t + 2]];
            Cut(a, b); Cut(b, c); Cut(c, a);
        }
        if (!any) return false;
        _bowAlongHull = hMax;
        length = fMax - fMin; beam = sMax - sMin; bowCoord = fMax;
        lcbFromBow = (fMax - Vector3.Dot(centreOfBuoyancy, f)) / Mathf.Max(length, 1e-6f);
        return true;
    }


    // ---------- Laser hull form at the paper's own displacements and trims (Day & Nixon 2014, Tables 1 and 2) ----------
    // The tables are the measured hull at a displaced VOLUME (0.150 / 0.160 / 0.170 m³ of fresh water, 15 °C), so the hull is compared at
    // those volumes whatever the boat's mass or the sim's water density is. For the three trim rows the paper gives no pitch angle: the hull
    // is pitched until its waterline length equals the paper's, and the other numbers of the row are then independent checks of the
    // bow and stern shape that the level-trim checks cannot see. (The paper's Cp and Cm do not agree with its own beam, draft and
    // length for the trimmed rows, so those two are shown but not graded.)
    struct FormRow { public string name; public float vol, lwl, bwl, tc, sc, aw, lcb, lcf; }
    static readonly FormRow[] LaserLevelRows =
    {
        new FormRow { name = "150 L level", vol = 0.150f, lwl = 3.763f, bwl = 1.095f, tc = 0.089f, sc = 2.904f, aw = 2.813f, lcb = 0.535f, lcf = 0.565f },
        new FormRow { name = "160 L level", vol = 0.160f, lwl = 3.791f, bwl = 1.103f, tc = 0.094f, sc = 2.959f, aw = 2.859f, lcb = 0.532f, lcf = 0.565f },
        new FormRow { name = "170 L level", vol = 0.170f, lwl = 3.812f, bwl = 1.111f, tc = 0.099f, sc = 3.012f, aw = 2.901f, lcb = 0.529f, lcf = 0.565f },
    };
    static readonly FormRow[] LaserTrimRows =
    {
        new FormRow { name = "160 L bow-down trim",         vol = 0.160f, lwl = 3.455f, bwl = 1.076f, tc = 0.117f, sc = 2.711f, aw = 2.572f, lcb = 0.513f, lcf = 0.570f },
        new FormRow { name = "160 L extreme bow-down trim", vol = 0.160f, lwl = 3.379f, bwl = 1.066f, tc = 0.124f, sc = 2.653f, aw = 2.504f, lcb = 0.509f, lcf = 0.571f },
        new FormRow { name = "160 L stern-down trim",       vol = 0.160f, lwl = 3.603f, bwl = 1.116f, tc = 0.094f, sc = 2.910f, aw = 2.827f, lcb = 0.592f, lcf = 0.582f },
    };

    class FormMeas { public float waterY, lwl = float.NaN, bwl = float.NaN, tc = float.NaN, sc = float.NaN, aw = float.NaN, lcb = float.NaN, lcf = float.NaN, cp = float.NaN, cm = float.NaN; }

    // world height of the still water that makes the hull (in its present pose) displace vol
    float WaterForVolume(float vol)
    {
        float lo = _b.MeasureFlat(0f, false).lowestBottom, hi = lo + 0.6f;
        for (int i = 0; i < 40; i++) { float mid = 0.5f * (lo + hi); if (_b.MeasureFlat(mid, false).volume < vol) lo = mid; else hi = mid; }
        return 0.5f * (lo + hi);
    }

    bool MeasureForm(float vol, bool full, out FormMeas f)
    {
        f = new FormMeas { waterY = WaterForVolume(vol) };
        var hy = _b.MeasureFlat(f.waterY, full);
        if (!WaterlineShape(f.waterY, hy.centreOfBuoyancy, out f.lwl, out f.bwl, out f.lcb, out float bowU)) return false;
        f.tc = f.waterY - hy.lowestBottom; f.aw = hy.waterplaneArea;
        f.sc = hy.wettedArea > 1e-6f ? hy.wettedArea : float.NaN;     // columns mode has no skin area
        f.lcf = (_bowAlongHull - hy.lcfAlong) / Mathf.Max(f.lwl, 1e-6f);   // both on the hull's own axis, so it stays right when the hull is pitched
        if (full && hy.maxSectionArea > 1e-6f)
        {
            f.cp = vol / (hy.maxSectionArea * f.lwl);
            f.cm = hy.maxSectionArea / (f.bwl * Mathf.Max(f.tc, 1e-6f));
        }
        return true;
    }

    // pitch in degrees (positive = in the direction of `sign`) at which the waterline length at volume vol equals target; NaN if not reached within 15°
    // Depth (m, + = under water) of the transom's bottom edge on the centreline when the hull, in its current pose, is sunk in
    // flat water to vol (m³). The edge is found in the hull's own axes: of the vertices within 2 cm of the centreline and in
    // the aft 30 cm, those in the lower half of that region's height range are the bottom and the face's lower part; the
    // aftmost of them is on the face (the aftmost vertices of all are the deck's overhanging lip), and the lowest vertex
    // within 2 cm forward of it is where the bottom turns up into the transom.
    int _transomVertex = -1;
    float TransomDepth(float vol)
    {
        if (_b.hull == null || _b.hull.sharedMesh == null || !_b.hull.sharedMesh.isReadable) return float.NaN;
        var verts = _b.hull.sharedMesh.vertices;
        Transform t = _b.hull.transform;
        if (_transomVertex < 0)
        {
            Vector3 fwd = _b.HullForward.normalized, upH = _b.HullUp.normalized, side = _b.HullSide.normalized, o = transform.position;
            float aft = float.MaxValue;
            foreach (var v in verts) aft = Mathf.Min(aft, Vector3.Dot(t.TransformPoint(v) - o, fwd));
            float hLo = float.MaxValue, hHi = float.MinValue, cLo = float.MaxValue, cHi = float.MinValue;
            foreach (var v in verts)
            {
                Vector3 w = t.TransformPoint(v) - o;
                if (Vector3.Dot(w, fwd) > aft + 0.3f) continue;
                float hv = Vector3.Dot(w, upH); hLo = Mathf.Min(hLo, hv); hHi = Mathf.Max(hHi, hv);
                float c = Vector3.Dot(w, side); cLo = Mathf.Min(cLo, c); cHi = Mathf.Max(cHi, c);
            }
            float mid = 0.5f * (hLo + hHi), centre = 0.5f * (cLo + cHi), best = float.MaxValue;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 w = t.TransformPoint(verts[i]) - o;
                float along = Vector3.Dot(w, fwd);
                if (along > aft + 0.3f || Mathf.Abs(Vector3.Dot(w, side) - centre) > 0.02f || Vector3.Dot(w, upH) > mid) continue;
                if (along < best) { best = along; _transomVertex = i; }
            }
            if (_transomVertex < 0) return float.NaN;
            // the face is raked and meets the bottom in a rounded corner about 2 cm long: the water first touches the transom at
            // the lowest centreline vertex within 2 cm forward of the face
            float lowest = float.MaxValue;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 w = t.TransformPoint(verts[i]) - o;
                float along = Vector3.Dot(w, fwd), hv = Vector3.Dot(w, upH);
                if (along > best + 0.02f || Mathf.Abs(Vector3.Dot(w, side) - centre) > 0.02f) continue;
                if (hv < lowest) { lowest = hv; _transomVertex = i; }
            }
        }
        float lo = _b.MeasureFlat(0f, false).lowestBottom, hi = lo + 0.6f;
        for (int i = 0; i < 40; i++) { float m = 0.5f * (lo + hi); if (_b.MeasureFlat(m, false).volume < vol) lo = m; else hi = m; }
        return 0.5f * (lo + hi) - t.TransformPoint(verts[_transomVertex]).y;
    }

    // Pitch (°, + bow up, as HullBuoyancy.PitchDeg) at which the transom's lowest point just touches the water at volume vol;
    // also the transom's depth in the floating pose. The transform is turned for the calculation and put back at once.
    float TransomTouchPitch(float vol, out float depthFloating)
    {
        Quaternion saved = transform.rotation;
        depthFloating = TransomDepth(vol);
        float result = float.NaN;
        if (!float.IsNaN(depthFloating))
        {
            Quaternion level = Quaternion.FromToRotation(_b.HullUp, Vector3.up) * saved;
            transform.rotation = level;
            Vector3 axis = _b.HullSide.normalized;
            float up = (Quaternion.AngleAxis(1f, axis) * _b.HullForward).y > 0f ? 1f : -1f;   // sign that lifts the bow
            float Depth(float deg) { transform.rotation = Quaternion.AngleAxis(up * deg, axis) * level; return TransomDepth(vol); }
            float lo = -5f, hi = 5f;                           // the depth grows as the bow lifts
            if (Depth(lo) < 0f && Depth(hi) > 0f)
            {
                for (int i = 0; i < 20; i++) { float mid = 0.5f * (lo + hi); if (Depth(mid) < 0f) lo = mid; else hi = mid; }
                result = 0.5f * (lo + hi);
            }
        }
        transform.rotation = saved;
        return result;
    }

    float SolveTrim(Quaternion level, Vector3 axis, float sign, float vol, float target)
    {
        float Lw(float deg)
        {
            transform.rotation = Quaternion.AngleAxis(sign * deg, axis) * level;
            return MeasureForm(vol, false, out var m) ? m.lwl : float.NaN;
        }
        if (!(Lw(0f) > target)) return float.NaN;
        float prev = 0f;
        for (float d = 1.5f; d <= 15.01f; d += 1.5f)
        {
            float l = Lw(d);
            if (float.IsNaN(l)) return float.NaN;
            if (l <= target)
            {
                float lo = prev, hi = d;
                for (int i = 0; i < 12; i++) { float mid = 0.5f * (lo + hi); if (Lw(mid) > target) lo = mid; else hi = mid; }
                return 0.5f * (lo + hi);
            }
            prev = d;
        }
        return float.NaN;
    }

    // Runs inside one frame with the hull turned: no physics step happens in between, and the floating pose is put back at the end.
    void LaserHullForm()
    {
        Line("");
        Line("1b. LASER HULL FORM at the paper's displacements and trims (Day & Nixon 2014 Tables 1-2; hull only, level or pitched, flat water, same volume as the paper)");
        Quaternion saved = transform.rotation;
        var csv = new StringBuilder("condition,quantity,measured,reference,error_pct\n");
        void Row(string cond, string q, float meas, float refv) =>
            csv.Append(cond).Append(',').Append(q).Append(',').Append(F(meas)).Append(',').Append(F(refv)).Append(',')
               .Append(float.IsNaN(meas) ? "" : F((meas - refv) / refv * 100f)).Append('\n');
        void Graded(string cond, FormRow r, FormMeas f, bool trimmed)
        {
            float tolTc = trimmed ? 0.10f : 0.05f, tolAw = trimmed ? 0.08f : 0.05f, tolLcb = trimmed ? 0.04f : 0.03f, tolLcf = trimmed ? 0.04f : 0.03f;
            const float w = 0.5f;
            if (!trimmed) Add(GHull, $"{cond}: waterline length", f.lwl, r.lwl, 0.05f, true, "m", w);
            Add(GHull, $"{cond}: waterline beam", f.bwl, r.bwl, 0.05f, true, "m", w);
            Add(GHull, $"{cond}: waterplane area", f.aw, r.aw, tolAw, true, "m²", w);
            Add(GHull, $"{cond}: hull draught", f.tc, r.tc, tolTc, true, "m", w);
            if (!float.IsNaN(f.sc)) Add(GHull, $"{cond}: wetted area", f.sc, r.sc, 0.05f, true, "m²", 1f, "sets the friction drag");
            Add(GHull, $"{cond}: centre of buoyancy from the bow / Lwl", f.lcb, r.lcb, tolLcb, true, "", w);
            Add(GHull, $"{cond}: centre of flotation from the bow / Lwl", f.lcf, r.lcf, tolLcf, true, "", w);
            Row(cond, "Lwl_m", f.lwl, r.lwl); Row(cond, "Bwl_m", f.bwl, r.bwl); Row(cond, "Aw_m2", f.aw, r.aw); Row(cond, "Tc_m", f.tc, r.tc);
            Row(cond, "Sc_m2", f.sc, r.sc); Row(cond, "LCB_over_Lwl", f.lcb, r.lcb); Row(cond, "LCF_over_Lwl", f.lcf, r.lcf);
        }
        try
        {
            // ---- displacement sweep, hull level ----
            transform.rotation = Quaternion.FromToRotation(_b.HullUp, Vector3.up) * saved;
            Quaternion level = transform.rotation;
            var lv = new FormMeas[LaserLevelRows.Length];
            bool skin = true;
            for (int i = 0; i < LaserLevelRows.Length; i++)
            {
                var r = LaserLevelRows[i];
                if (!MeasureForm(r.vol, true, out var f)) { Line("   (hull mesh is not readable, hull form not checked)"); return; }
                lv[i] = f; skin &= !float.IsNaN(f.sc);
                Line($"   {r.name,-28} Lwl {f.lwl:F3} ({r.lwl:F3})   Bwl {f.bwl:F3} ({r.bwl:F3})   Aw {f.aw:F3} ({r.aw:F3})   draught {f.tc:F3} ({r.tc:F3})   " +
                     $"wetted {(float.IsNaN(f.sc) ? "n/a (plane mode only)" : f.sc.ToString("F3", Inv))} ({r.sc:F3})   LCB {f.lcb:F3} ({r.lcb:F3})   LCF {f.lcf:F3} ({r.lcf:F3})");
                Graded(r.name, r, f, false);
            }
            // how much the hull grows between 150 and 170 L, as a percentage of its size at 160 L (the sensitivity to crew weight)
            float G(float a, float b, float c) => (c - a) / b * 100f;
            var l0 = LaserLevelRows[0]; var l1 = LaserLevelRows[1]; var l2 = LaserLevelRows[2];
            float gLwl = G(lv[0].lwl, lv[1].lwl, lv[2].lwl), gAw = G(lv[0].aw, lv[1].aw, lv[2].aw);
            Line($"   growth 150 -> 170 L, % of the 160 L value:  waterline length {gLwl:F2} % (paper {G(l0.lwl, l1.lwl, l2.lwl):F2} %)   waterplane area {gAw:F2} % (paper {G(l0.aw, l1.aw, l2.aw):F2} %)" +
                 (skin ? $"   wetted area {G(lv[0].sc, lv[1].sc, lv[2].sc):F2} % (paper {G(l0.sc, l1.sc, l2.sc):F2} %)" : ""));
            const string small = "a small difference of two large numbers, each graded directly";
            Add(GHull, "Hull growth 150 -> 170 L: waterline length (% of the 160 L value)", gLwl, G(l0.lwl, l1.lwl, l2.lwl), 0.5f, false, "pp", 1f, small, TestGrade.Shown);
            Add(GHull, "Hull growth 150 -> 170 L: waterplane area (% of the 160 L value)", gAw, G(l0.aw, l1.aw, l2.aw), 1f, false, "pp", 1f, small, TestGrade.Shown);
            if (skin) Add(GHull, "Hull growth 150 -> 170 L: wetted area (% of the 160 L value)", G(lv[0].sc, lv[1].sc, lv[2].sc), G(l0.sc, l1.sc, l2.sc), 1f, false, "pp", 1f, small, TestGrade.Shown);

            // ---- trims at 160 L ----
            transform.rotation = level;
            Vector3 axis = _b.HullSide.normalized;
            float bowDown = (Quaternion.AngleAxis(1f, axis) * _b.HullForward).y < 0f ? 1f : -1f;
            for (int i = 0; i < LaserTrimRows.Length; i++)
            {
                var r = LaserTrimRows[i];
                bool stern = r.name.Contains("stern");
                float deg = SolveTrim(level, axis, stern ? -bowDown : bowDown, r.vol, r.lwl);
                if (float.IsNaN(deg)) { Line($"   {r.name,-28} the waterline length {r.lwl:F3} m is not reached within 15° of pitch: not checked"); continue; }
                transform.rotation = Quaternion.AngleAxis((stern ? -bowDown : bowDown) * deg, axis) * level;
                if (!MeasureForm(r.vol, true, out var f)) continue;
                string dir = stern ? "stern down" : "bow down";
                Line($"   {r.name,-28} pitch {deg:F1}° {dir} (set so that Lwl = {r.lwl:F3} m)   Bwl {f.bwl:F3} ({r.bwl:F3})   Aw {f.aw:F3} ({r.aw:F3})   draught {f.tc:F3} ({r.tc:F3})   " +
                     $"wetted {(float.IsNaN(f.sc) ? "n/a" : f.sc.ToString("F3", Inv))} ({r.sc:F3})   LCB {f.lcb:F3} ({r.lcb:F3})   LCF {f.lcf:F3} ({r.lcf:F3})   [Cp {f.cp:F3}, Cm {f.cm:F3}: not graded]");
                Graded(r.name, r, f, true);
                Row(r.name, "pitch_deg_found", deg, deg);
                if (!float.IsNaN(f.sc) && !float.IsNaN(lv[1].sc))
                {
                    float dm = (f.sc / lv[1].sc - 1f) * 100f, dr = (r.sc / l1.sc - 1f) * 100f;
                    Line($"      wetted area against level at 160 L: {dm:+0.0;-0.0} % (paper {dr:+0.0;-0.0} %)");
                    Add(GHull, $"{r.name}: wetted area change against level (%)", dm, dr, 2f, false, "pp", 1f, "a small difference of two large numbers, each graded directly", TestGrade.Shown);
                }
            }
        }
        finally { transform.rotation = saved; }
        File.WriteAllText(Path.Combine(_dir, "laser_form.csv"), csv.ToString());
    }

    // Where along the hull the underwater volume sits (diagnostic, not scored): 40 stations from bow to stern on a fine column grid.
    void StationReport(float waterY, float bowU, float lwl, float lcb)
    {
        int L = _b.lengthColumns, W = _b.widthColumns;
        _b.lengthColumns = 40; _b.widthColumns = 16; _b.Rebuild();
        var st = _b.Stations(waterY);
        _b.lengthColumns = L; _b.widthColumns = W; _b.Rebuild();
        if (st.Count == 0) return;
        st.Sort((a, b) => b.u.CompareTo(a.u));    // bow first
        var csv = new StringBuilder("from_bow_pct,area_cm2,waterline_width_cm,depth_cm,volume_share_pct\n");
        float cell = st.Count > 1 ? Mathf.Abs(st[0].u - st[1].u) : 0.1f;
        float total = 0f; foreach (var s in st) total += s.area * cell;
        Line("   UNDERWATER VOLUME ALONG THE HULL (bow first, 40 stations; 100 % = displaced volume)");
        Line("     from bow   section area   waterline width   deepest point   share of volume");
        float fore = 0f, mid = 0f, aft = 0f; int k = 0;
        for (int i = 0; i < st.Count; i++)
        {
            var s = st[i];
            float pos = (bowU - s.u) / Mathf.Max(lwl, 1e-6f) * 100f;
            float share = s.area * cell / Mathf.Max(total, 1e-9f) * 100f;
            if (pos < 33.3f) fore += share; else if (pos < 66.7f) mid += share; else aft += share;
            csv.AppendLine(string.Format(Inv, "{0:F1},{1:F1},{2:F1},{3:F2},{4:F2}", pos, s.area * 1e4f, s.beam * 100f, s.depth * 100f, share));
            if (i % 3 == 0) Line($"     {pos,6:F1} %   {s.area * 1e4f,8:F0} cm²   {s.beam * 100f,9:F0} cm   {s.depth * 100f,9:F1} cm   {share,9:F1} %");
            k++;
        }
        Line($"     volume in the bow third {fore:F1} %   middle third {mid:F1} %   stern third {aft:F1} %   (centre of buoyancy {lcb * 100f:F1} % from the bow; real Laser 53.3 %)");
        System.IO.File.WriteAllText(System.IO.Path.Combine(_dir, "hull_stations.csv"), csv.ToString());
    }

    // righting arm at any heel angle, linearly interpolated on the curve's grid (angles run -180 .. 180 in `step` degrees)
    static float ArmAt(float[] arm, float angleDeg, int step)
    {
        float f = (angleDeg + 180f) / step;
        int i = Mathf.Clamp(Mathf.FloorToInt(f), 0, arm.Length - 2);
        return Mathf.Lerp(arm[i], arm[i + 1], Mathf.Clamp01(f - i));
    }

    static string N(float v) => float.IsNaN(v) ? "n/a" : v.ToString("0.###", Inv);

    void Scorecard()
    {
        Line("");
        Line("SCORECARD   each check: 100 % exactly on the reference, 75 % at the limit, 0 % at 4 x the limit; weights 0.5, 1 or 2");
        Line("   ASSERTIVE: the answer is known (a spec, a symmetry, two ways of computing one thing); about 100 % or a bug.");
        Line("   DERIVATIVE: the answer comes from published data through the model; [note] says what we did with that data. Never averaged together.");
        Book.Clear();
        var csv = new StringBuilder("group,check,measured,reference,error,limit,unit,relative,score,weight,data\n");
        foreach (string grp in new[] { GSpec, GSelf, GPred, GLaser, GHull })
        {
            bool assertive = grp == GSpec || grp == GSelf;
            string groupNote = grp == GPred ? TestGrade.Untouched : TestGrade.Tuned;
            float gw = 0f, gs = 0f; int gp = 0, gn = 0;
            Line("  " + grp);
            foreach (var c in _checks)
            {
                if (c.group != grp) continue;
                bool ok = c.Error <= c.tol; float sc = c.Score;
                string note = assertive ? null : (c.data ?? groupNote);
                bool shown = note == TestGrade.Shown;
                if (!shown) { gw += c.weight; gs += sc * c.weight; gn++; if (ok) gp++; }
                if (assertive) { sc = ok ? 1f : 0f; Book.Assert(ok, c.weight); } else if (!shown) Book.Derive(sc, ok, note, c.weight);   // assertive: pass or fail
                string err = c.relative ? (c.Error * 100f).ToString("0.0", Inv) + " %" : N(c.Error) + " " + c.unit;
                string lim = "≤ " + (c.relative ? (c.tol * 100f).ToString("0.#", Inv) + " %" : N(c.tol) + " " + c.unit);
                Line(assertive ? $"  {(ok ? "pass" : "FAIL")}  {c.name}" : $"  {(shown ? TestGrade.ShownTag : TestGrade.Tag(sc, ok))}  {c.name}   [{note}]");
                Line($"                measured {N(c.measured)}   reference {N(c.reference)} {c.unit}   error {err}   limit {lim}{(c.note.Length > 0 ? "   " + c.note : "")}");
                csv.Append('"').Append(grp).Append("\",\"").Append(c.name).Append("\",").Append(F(c.measured)).Append(',').Append(F(c.reference)).Append(',')
                   .Append(F(c.Error)).Append(',').Append(F(c.tol)).Append(',').Append(c.unit).Append(',').Append(c.relative ? 1 : 0).Append(',')
                   .Append(F(sc)).Append(',').Append(F(c.weight)).Append(',').Append(note ?? "assertive").Append('\n');
            }
            Line(gn == 0 ? "    -> nothing graded" : assertive ? $"    -> {gp}/{gn} pass" : $"    -> grade {(gw > 0f ? gs / gw * 100f : 0f):F1} %  ({gp}/{gn} checks within limit)");
        }
        var pred = Book.derivative; var self = Book.assertive;
        LastScore = pred.Any ? pred.Grade * 100f : float.NaN; Passed = pred.within; Total = pred.n;
        AssertiveScore = self.Any ? self.Grade * 100f : float.NaN; AssertivePassed = self.within; AssertiveTotal = self.n;
        Line($"  HYDROSTATICS   ASSERTIVE {TestGrade.Percent(self.Grade)} ({self.within}/{self.n})   DERIVATIVE {TestGrade.Percent(pred.Grade)} ({pred.within}/{pred.n}: {Book.NoteText()})");
        Line("  Not graded yet because there is no reference number in the thesis folder: the shape of the righting curve beyond 10°,");
        Line("  heave damping and added mass (estimates, no measurement of an ILCA), wave response. Towing resistance and trim: hydro_report.txt.");
        File.WriteAllText(Path.Combine(_dir, "scorecard.csv"), csv.ToString());
        // history.csv (overall, laws, laser, hull) ended on 2026-12-17: its columns meant something else
        string hist = Path.Combine(_dir, "hydrostatics_history.csv");
        TestGrade.AppendHistory(hist, "time,assertive_pct,assertive_within,assertive_checks,derivative_pct,derivative_within,derivative_checks",
            $"{System.DateTime.Now:yyyy-MM-dd HH:mm},{F(AssertiveScore)},{self.within},{self.n},{F(LastScore)},{pred.within},{pred.n}");
    }

    class Sample { public float volume, heel, pitch; public float[] up; public IEnumerator wait; }

    // Vertical force (N, + up, gravity not included) so far in the step after each force script, read by the taps below.
    HelmTap[] _taps;
    static readonly string[] TapNames = { "boom and sail", "mass model", "hull buoyancy", "centreboard and rudder", "wind drag",
                                          "hull hydrodynamics", "added mass" };
    T Tap<T>() where T : HelmTap { var t = GetComponent<T>(); return t != null ? t : gameObject.AddComponent<T>(); }
    void AddTaps()
    {
        if (_taps == null)
            _taps = new HelmTap[] { Tap<HelmTapAfterRig>(), Tap<HelmTapAfterMass>(), Tap<HelmTapAfterHull>(), Tap<HelmTapAfterFoils>(),
                                    Tap<HelmTapAfterWindage>(), Tap<HelmTapAfterHydro>(), Tap<HelmTapAfterAll>() };
    }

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
        s.up = _taps != null ? new float[_taps.Length] : null;
        float t0 = Time.fixedTime;
        while (Time.fixedTime - t0 < seconds)
        {
            yield return new WaitForFixedUpdate();
            v += _b.MeasureFlat(_b.waves.BaseHeight, false).volume; he += _b.HeelDeg; pi += _b.PitchDeg; n++;
            if (s.up != null) for (int i = 0; i < _taps.Length; i++) s.up[i] += _taps[i].Force.y;
        }
        n = Mathf.Max(n, 1);
        if (s.up != null) for (int i = 0; i < s.up.Length; i++) s.up[i] /= n;
        s.volume = v / n; s.heel = he / n; s.pitch = pi / n;
    }

    // period from upward zero crossings, damping from the log decrement of successive peaks
    static void HeaveStats(List<float> t, List<float> y, out float period, out float zeta, out int peakCount)
    {
        var ups = new List<float>();
        bool wentDown = false;   // a crossing only counts after a real swing below, so the noise left when it has died out doesn't
        for (int i = 1; i < y.Count; i++)
        {
            if (y[i] < -2e-4f) wentDown = true;
            if (wentDown && y[i - 1] < 0f && y[i] >= 0f)
            {
                ups.Add(t[i - 1] + (t[i] - t[i - 1]) * (-y[i - 1]) / (y[i] - y[i - 1]));
                wentDown = false;
            }
        }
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
        if (stage == "idle" || stage.StartsWith("done")) return;
        GUI.Box(new Rect(10, 84, 420, 24), GUIContent.none);
        GUI.Label(new Rect(18, 87, 410, 20), "Buoyancy test: " + stage);
    }
}
