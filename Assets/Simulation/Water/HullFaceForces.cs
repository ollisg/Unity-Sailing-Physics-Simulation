using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// The general hull model: the forces from moving through the water, worked out from the hull mesh alone, so that any hull
/// can be sailed without towing-tank data (switch: SimulationSettings > Hull Model = General; HullBuoyancy adds this).
/// The Laser's tank data (Day and Nixon 2014) are then a test of it, not an input. Buoyancy, added mass and the wave
/// radiation damping stay as they are (HullBuoyancy, HullHydrodynamics). Every term below has its own switch.
///
///   Friction       every wet face is dragged along by the water sliding over it: ½ ρ C_f A |v_t| v_t, with C_f from the
///                  ITTC 1957 line at the hull's Reynolds number (theory) and the face's own sliding velocity v_t.
///   Cross-flow     water crossing the hull's long axis pushes on the faces it meets and sucks on the faces it leaves:
///                  ½ ρ C (v_c·n)² A, push C = 1 (stagnation pressure), suction C = 0.5 (chosen). Only the flow across the
///                  hull counts here (the cross-flow principle of slender bodies): flow along it is the friction's and the
///                  wave-making's. This is the hull's resistance to sliding sideways, turning, rolling, heaving and pitching
///                  at low speed and large angles, and it is where a heeled, lopsided hull gets its own turning moment.
///   Wave-making    Michell's thin-ship integral over the hull shape (ThinShipHull), along the hull at the centre of
///                  the wet faces. Upright hull at its resting waterline; heel, trim and sinkage do not change it.
///   Sinkage, trim  the same thin-ship flow's pressure on the wet hull (ThinShipHull): the suction that sinks a hull at
///                  displacement speed and its own wave system, which puts the stern in a trough at speed. A vertical force
///                  and a bow-up moment, tabled against speed at start, scaled by the wet area against rest.
///   Slender-body   water near the hull moves with it (added mass). A slice of water passing from bow to stern meets a
///   lift           hull section whose added mass and motion change, and the change of its momentum pushes on the hull:
///                  f(x) = U d/dx (m(x) w(x)), m = ρπb²/8 up-down (b = wetted beam), ρπd²/2 sideways (d = draught), w the
///                  section's velocity across the flow (theory: slender-body / momentum theory). Where the flow leaves at
///                  a transom the momentum goes with it: that is planing lift (bow-up trim) and the hull's side force at
///                  leeway. Along the hull it also gives the Munk moment, and damping of pitch and yaw at speed.
///
/// What it does not have yet: the vertical force and pitch moment of the hull's own wave system (sinkage, and the bow-up
/// trim the tank shows at speed), a working planing lift (the vertical slender-body term is off, see its tooltip), spray,
/// and wave-making when heeled or sliding. Slamming (a face hitting the water fast) is only what the cross-flow push gives.
/// </summary>
[DefaultExecutionOrder(-28)] // after HullBuoyancy (-50) and HullHydrodynamics (-30), before AddedMass (10000)
[RequireComponent(typeof(Rigidbody), typeof(HullBuoyancy))]
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Hull Face Forces")]
public class HullFaceForces : MonoBehaviour
{
    [Header("Friction (ITTC 1957 line, per face; theory)")]
    public bool friction = true;
    [Tooltip("Form factor k: friction × (1 + k), the pressure drag a hull's thickness adds. 0 = none (chosen; ships 0.1 to 0.4).")]
    [Range(0f, 0.6f)] public float formFactor = 0f;

    [Header("Cross-flow push and suction (per face)")]
    public bool crossFlow = true;
    [Tooltip("Pressure on a face moving into the water, per ½ρv² of the flow across the hull (1 = stagnation pressure; theory).")]
    [Range(0f, 2f)] public float pushCoefficient = 1f;
    [Tooltip("Suction on a face moving away from the water, per ½ρv² (chosen: the base pressure behind bluff sections is " +
             "about -0.5 to -1.1 of it).")]
    [Range(0f, 2f)] public float suctionCoefficient = 0.5f;

    [Header("Wave-making (Michell's integral over the hull; theory)")]
    public bool waveMaking = true;
    [Range(0f, 2f)] public float waveMakingScale = 1f;
    [Tooltip("Sinkage and trim from the same thin-ship flow: the suction under the hull at displacement speed and the hull's " +
             "own wave system (stern in its trough at speed), as a vertical force and a pitch moment (theory; since 2026-12-08).")]
    public bool waveTrim = true;

    [Header("Slender-body lift (theory)")]
    [Tooltip("Up and down: planing lift, and pitch and heave damping at speed. Off (2026-12-08): with the free surface " +
             "taken as a rigid wall this term's pitch moment is destabilising, and at 15 to 18 kn the boat dived 4 to 5° bow " +
             "down and slowed to 6 kn (docs/hydrodynamics.md, section 7). Planing needs a free-surface version.")]
    public bool verticalLift = false;
    [Tooltip("Sideways: the hull's side force at leeway, the Munk moment, and yaw damping at speed.")]
    public bool sideLift = true;
    [Range(6, 60)] public int strips = 24;

    [Header("Read-only")]
    [SerializeField] int wetFaces;
    [SerializeField] float wettedArea, wetLength, speedAlong, frictionCoeff;
    [SerializeField] float frictionN, waveN, crossFlowN, verticalLiftN, sideLiftN, sideLiftYawNm, resistanceYawNm;
    [Tooltip("Thin-ship vertical force (N, + up) and bow-up moment (N·m) this step.")]
    [SerializeField] float waveLiftN, waveTrimNm;

    /// <summary>Resistance along the hull (N): friction + wave-making + cross-flow, positive against the motion.</summary>
    public float ResistanceN => frictionN + waveN + crossFlowN;
    public float FrictionN => frictionN;
    public float WaveMakingN => waveN;
    /// <summary>Turning moment of the resistance about the centre of mass (N·m, about world up).</summary>
    public float ResistanceYawMoment => resistanceYawNm;
    /// <summary>Slender-body lift along the hull's up axis (N): planing lift.</summary>
    public float VerticalLiftN => verticalLiftN + waveLiftN;
    /// <summary>Turning moment of the slender-body side force (N·m, about world up): the hull at leeway.</summary>
    public float SideLiftYawMoment => sideLiftYawNm;
    public bool Ready { get; private set; }

    Rigidbody _rb;
    HullBuoyancy _hull;
    readonly List<HullBuoyancy.WetFace> _faces = new List<HullBuoyancy.WetFace>(4096);
    float[] _speeds, _wave, _lift, _pitch;
    float _waterline, _restWetted;
    float[] _sMin, _sMax, _dMax, _aSum;
    Vector3[] _cSum;

    void Awake() { _rb = GetComponent<Rigidbody>(); _hull = GetComponent<HullBuoyancy>(); }

    void Start()
    {
        if (_hull.LocalVertices == null) { enabled = false; return; }
        // the resting waterline: the hull's lowest point plus the floating draught, upright
        Vector3 up = _hull.LocalUp;
        float bottom = float.MaxValue;
        foreach (var v in _hull.LocalVertices) bottom = Mathf.Min(bottom, Vector3.Dot(v, up));
        float waterline = bottom + _hull.FloatingDraft;
        _waterline = waterline;
        _speeds = new float[49];
        for (int i = 0; i < _speeds.Length; i++) _speeds[i] = 0.25f * i;
        var t0 = System.Diagnostics.Stopwatch.StartNew();
        var thin = new ThinShipHull(_hull.LocalVertices, _hull.Triangles, _hull.LocalForward, _hull.LocalSide, up, waterline);
        float g = Physics.gravity.magnitude;
        _wave = thin.Michell(_speeds, Physical.WaterDensity, g);
        thin.Pressure(_speeds, Physical.WaterDensity, g, out _lift, out _pitch, out float[] along, out float[] liftRigid, out float[] pitchRigid);
        var log = new StringBuilder($"HullFaceForces (general hull model): thin-ship flow from the hull mesh, {thin.Summary}, {t0.ElapsedMilliseconds} ms.\n");
        var tank = GetComponent<HullHydrodynamics>();
        log.Append("   kn   Michell N   pressure drag N (check)   lift N   bow-up moment N·m   (rigid wall: lift, moment)" +
                   (tank != null ? "   tank residuary N, trim °" : ""));
        foreach (float kn in new[] { 2f, 3f, 4f, 5f, 6f, 7f, 8f, 9f, 12f })
        {
            float u = kn * Physical.Knot;
            log.Append($"\n   {kn,3:F0}   {Table(_wave, u),8:F1}   {-Table(along, u),8:F1}   {Table(_lift, u),8:F1}   {Table(_pitch, u),8:F1}   " +
                       $"({Table(liftRigid, u):F1}, {Table(pitchRigid, u):F1})");
            if (tank != null)
            {
                tank.Resistance(u, _rb.mass / Physical.WaterDensity, Physical.WaterDensity, out _, out float rr);
                log.Append($"   {rr,8:F1}   {HullHydrodynamics.TankTrimDeg(u):F2}");
            }
        }
        Debug.Log(log.ToString(), this);
        _restWetted = thin.WetArea;
        Ready = true;
    }

    float WaveAt(float speed) => Table(_wave, speed);

    // a table over _speeds (0 to 12 m/s in steps of 0.25); beyond it, its last value
    static float Table(float[] t, float speed)
    {
        float u = Mathf.Abs(speed) / 0.25f;
        int i = Mathf.Min((int)u, t.Length - 2);
        return Mathf.Lerp(t[i], t[i + 1], Mathf.Clamp01(u - i));
    }

    void FixedUpdate()
    {
        frictionN = waveN = crossFlowN = verticalLiftN = sideLiftN = sideLiftYawNm = resistanceYawNm = 0f;
        wetFaces = 0; wettedArea = 0f;
        if (!Ready || !_hull.enabled || _rb.isKinematic || !_hull.GeneralHull) return;
        _hull.WetFaces(_faces);
        wetFaces = _faces.Count;
        if (wetFaces == 0) return;

        float rho = Physical.WaterDensity, half = 0.5f * rho;
        Vector3 com = _rb.worldCenterOfMass, omega = _rb.angularVelocity;
        Vector3 vRel = _rb.linearVelocity - _hull.Water.velocity;        // the water's own motion (waves) taken away
        Vector3 xa = _hull.HullForward, ya = _hull.HullSide, za = _hull.HullUp;

        // length of the wet hull and the speed along it
        float x0 = float.MaxValue, x1 = float.MinValue; Vector3 cw = Vector3.zero;
        foreach (var f in _faces)
        {
            float x = Vector3.Dot(f.centre - com, xa);
            x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x);
            cw += f.centre * f.area; wettedArea += f.area;
        }
        cw /= Mathf.Max(wettedArea, 1e-6f);
        wetLength = Mathf.Max(x1 - x0, 0.3f);
        float U = Vector3.Dot(vRel, xa);
        speedAlong = U;
        float re = Mathf.Max(Mathf.Abs(U) * wetLength / Physical.WaterViscosity, 1e5f), lg = Mathf.Log10(re) - 2f;
        frictionCoeff = 0.075f / (lg * lg) * (1f + formFactor);
        float sgn = U >= 0f ? 1f : -1f;

        Vector3 F = Vector3.zero, T = Vector3.zero;
        Vector3 fFric = Vector3.zero, fCross = Vector3.zero;

        // ---- per face: friction and cross-flow
        if (friction || crossFlow)
            foreach (var f in _faces)
            {
                Vector3 r = f.centre - com;
                Vector3 u = vRel + Vector3.Cross(omega, r);
                Vector3 n = f.normal;
                Vector3 force = Vector3.zero;
                if (friction)
                {
                    Vector3 ut = u - Vector3.Dot(u, n) * n;
                    Vector3 ff = -half * frictionCoeff * f.area * ut.magnitude * ut;
                    fFric += ff; force += ff;
                }
                if (crossFlow)
                {
                    Vector3 uc = u - Vector3.Dot(u, xa) * xa;
                    float un = Vector3.Dot(uc, n);
                    Vector3 fc = un > 0f ? -half * pushCoefficient * un * un * f.area * n
                                         : half * suctionCoefficient * un * un * f.area * n;
                    fCross += fc; force += fc;
                }
                F += force; T += Vector3.Cross(r, force);
            }
        frictionN = -Vector3.Dot(fFric, xa) * sgn;
        crossFlowN = -Vector3.Dot(fCross, xa) * sgn;

        // ---- wave-making, along the hull at the centre of the wet faces
        if (waveMaking && Mathf.Abs(U) > 0.05f)
        {
            waveN = WaveAt(U) * waveMakingScale;
            Vector3 fw = -xa * (sgn * waveN);
            F += fw; T += Vector3.Cross(cw - com, fw);
        }
        // ---- sinkage and trim from the same flow (going ahead only), about the hull's origin at its resting waterline
        waveLiftN = waveTrimNm = 0f;
        if (waveTrim && U > 0.1f)
        {
            float share = Mathf.Clamp01(wettedArea / Mathf.Max(_restWetted, 1e-3f));
            waveLiftN = Table(_lift, U) * share; waveTrimNm = Table(_pitch, U) * share;
            Vector3 at = transform.TransformPoint(_hull.LocalUp * _waterline);
            Vector3 fl = za * waveLiftN;
            F += fl; T += Vector3.Cross(at - com, fl) + Vector3.Cross(xa, za) * waveTrimNm;
        }
        Vector3 resistanceForce = -xa * (sgn * (frictionN + waveN));
        resistanceYawNm = Vector3.Dot(Vector3.Cross(cw - com, resistanceForce), Vector3.up);

        // ---- slender-body lift, strip by strip from the upstream end
        if ((verticalLift || sideLift) && Mathf.Abs(U) > 0.1f)
        {
            int n = Mathf.Clamp(strips, 6, 60);
            if (_aSum == null || _aSum.Length != n)
            { _sMin = new float[n]; _sMax = new float[n]; _dMax = new float[n]; _aSum = new float[n]; _cSum = new Vector3[n]; }
            for (int k = 0; k < n; k++) { _sMin[k] = float.MaxValue; _sMax[k] = float.MinValue; _dMax[k] = 0f; _aSum[k] = 0f; _cSum[k] = Vector3.zero; }
            float dx = (x1 - x0) / n;
            if (dx > 1e-4f)
            {
                foreach (var f in _faces)
                {
                    Vector3 r = f.centre - com;
                    int k = Mathf.Clamp((int)((Vector3.Dot(r, xa) - x0) / dx), 0, n - 1);
                    float s = Vector3.Dot(r, ya);
                    _sMin[k] = Mathf.Min(_sMin[k], s); _sMax[k] = Mathf.Max(_sMax[k], s);
                    _dMax[k] = Mathf.Max(_dMax[k], f.depth);
                    _aSum[k] += f.area; _cSum[k] += f.centre * f.area;
                }
                float speed = Mathf.Abs(U);
                // upstream end first: the bow going ahead, the stern going astern
                int first = sgn > 0f ? n - 1 : 0, step = sgn > 0f ? -1 : 1;
                float qz = 0f, qy = 0f;
                for (int k = first; k >= 0 && k < n; k += step)
                {
                    if (_aSum[k] <= 0f) continue;                  // a gap (or past the wet end): the last section's momentum leaves
                    Vector3 c = _cSum[k] / _aSum[k];
                    Vector3 vel = vRel + Vector3.Cross(omega, c - com);
                    float b = Mathf.Max(0f, _sMax[k] - _sMin[k]), d = _dMax[k];
                    float mz = rho * Mathf.PI * b * b / 8f, my = rho * Mathf.PI * d * d / 2f;
                    if (verticalLift)
                    {
                        float q = mz * Vector3.Dot(vel, za), fz = speed * (qz - q);
                        qz = q;
                        Vector3 fv = za * fz;
                        F += fv; T += Vector3.Cross(c - com, fv);
                        verticalLiftN += fz;
                    }
                    if (sideLift)
                    {
                        float q = my * Vector3.Dot(vel, ya), fy = speed * (qy - q);
                        qy = q;
                        Vector3 fs = ya * fy;
                        F += fs; T += Vector3.Cross(c - com, fs);
                        sideLiftN += fy;
                        sideLiftYawNm += Vector3.Dot(Vector3.Cross(c - com, fs), Vector3.up);
                    }
                }
            }
        }

        _rb.AddForce(F);
        _rb.AddTorque(T);
    }
}
