using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Does Unity's Rigidbody do anything besides F = m·a? Diagnostic, applies no force, on while the boat is dynamic.
/// After every script has pushed the boat (order 10003, so after AddedMass) it reads the total force and torque PhysX
/// will integrate, the velocity, spin and inertia; at the start of the next step (RigidbodyCheckStart, order -1000,
/// before the mass model changes anything) it reads the new velocity and spin and compares:
///   hidden force  = m·(v₁ − v₀)/dt − (F + m·g)           (zero if Unity only integrates our forces)
///   hidden torque = I·(ω₁ − ω₀)/dt − τ                    (Unity's own gyroscopic term −ω×Iω would show here)
///   energy        = ½m v² + ½ ω·Iω;  imbalance = change of energy − work of our forces (exact for this integrator)
/// Steps where something set the velocity from outside (a test placing the boat) show as a huge hidden force and are
/// counted as resets, not averaged. Output: BuoyancyTests/rigidbody_check.csv (one row a second) and
/// rigidbody_check.txt (totals, written when Play stops or the component is switched off).
/// </summary>
[DefaultExecutionOrder(10003)]
[RequireComponent(typeof(Rigidbody))]
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Rigidbody Check")]
public class RigidbodyCheck : MonoBehaviour
{
    public bool record = true;
    [Tooltip("A hidden force above this (N) is taken as the boat being placed from outside and left out.")]
    [Min(1f)] public float resetForce = 100f;

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    Rigidbody _rb;
    bool _have; Vector3 _f, _tau, _v0, _w0, _g; float _m, _dt; Quaternion _q; Vector3 _I;

    // totals
    int _steps, _resets; double _time, _hiddenAlongV, _hiddenMag, _hiddenYaw, _gyroYaw, _work, _imbalance, _absImbalance, _speed;
    float _maxHidden, _maxHiddenTorque;
    // one-second rows
    int _n; double _sAlong, _sMag, _sYaw, _sGyro, _sWork, _sImb, _sSpeed, _sYawRate;
    readonly StringBuilder _csv = new StringBuilder();

    void Start()
    {
        _rb = GetComponent<Rigidbody>();
        if (GetComponent<RigidbodyCheckStart>() == null) gameObject.AddComponent<RigidbodyCheckStart>();
        _csv.AppendLine("t_s,speed_kn,yaw_rate_deg_s,hidden_force_along_velocity_N,hidden_force_N,hidden_yaw_torque_Nm,gyroscopic_yaw_Nm,power_of_forces_W,energy_imbalance_W,steps");
    }

    void FixedUpdate()
    {
        _have = false;
        if (!record || _rb == null || _rb.isKinematic) return;
        _f = _rb.GetAccumulatedForce(); _tau = _rb.GetAccumulatedTorque();
        _v0 = _rb.linearVelocity; _w0 = _rb.angularVelocity; _m = _rb.mass; _dt = Time.fixedDeltaTime;
        _g = _rb.useGravity ? Physics.gravity : Vector3.zero;
        _q = _rb.rotation * _rb.inertiaTensorRotation; _I = _rb.inertiaTensor;
        _have = true;
    }

    Vector3 Iw(Vector3 w) { Vector3 b = Quaternion.Inverse(_q) * w; return _q * Vector3.Scale(_I, b); }

    /// <summary>Called by RigidbodyCheckStart at the start of the next step.</summary>
    public void After()
    {
        if (!_have || _rb == null || _rb.isKinematic) { _have = false; return; }
        _have = false;
        Vector3 v1 = _rb.linearVelocity, w1 = _rb.angularVelocity;
        Vector3 hidden = _m * (v1 - _v0) / _dt - (_f + _m * _g);
        Vector3 hiddenT = Iw(w1 - _w0) / _dt - _tau;
        if (hidden.magnitude > resetForce) { _resets++; return; }
        Vector3 gyro = -Vector3.Cross(_w0, Iw(_w0));
        float e0 = 0.5f * _m * _v0.sqrMagnitude + 0.5f * Vector3.Dot(_w0, Iw(_w0));
        float e1 = 0.5f * _m * v1.sqrMagnitude + 0.5f * Vector3.Dot(w1, Iw(w1));
        float work = (Vector3.Dot(_f + _m * _g, 0.5f * (_v0 + v1)) + Vector3.Dot(_tau, 0.5f * (_w0 + w1))) * _dt;
        float imb = e1 - e0 - work;
        Vector3 vh = Vector3.ProjectOnPlane(_v0, Vector3.up);
        float along = vh.sqrMagnitude > 1e-4f ? Vector3.Dot(hidden, vh.normalized) : 0f;

        _steps++; _time += _dt; _hiddenAlongV += along * _dt; _hiddenMag += hidden.magnitude * _dt; _hiddenYaw += hiddenT.y * _dt;
        _gyroYaw += Mathf.Abs(gyro.y) * _dt; _work += work; _imbalance += imb; _absImbalance += Mathf.Abs(imb); _speed += vh.magnitude * _dt;
        _maxHidden = Mathf.Max(_maxHidden, hidden.magnitude); _maxHiddenTorque = Mathf.Max(_maxHiddenTorque, hiddenT.magnitude);

        _n++; _sAlong += along; _sMag += hidden.magnitude; _sYaw += hiddenT.y; _sGyro += gyro.y; _sWork += work / _dt; _sImb += imb / _dt;
        _sSpeed += vh.magnitude; _sYawRate += _w0.y * Mathf.Rad2Deg;
        if (_n >= Mathf.RoundToInt(1f / _dt))
        {
            _csv.AppendLine(string.Join(",", F(Time.fixedTime), F(_sSpeed / _n / 0.514444f), F(_sYawRate / _n), F(_sAlong / _n), F(_sMag / _n),
                                        F(_sYaw / _n), F(_sGyro / _n), F(_sWork / _n), F(_sImb / _n), _n.ToString(Inv)));
            _n = 0; _sAlong = _sMag = _sYaw = _sGyro = _sWork = _sImb = _sSpeed = _sYawRate = 0;
        }
    }

    void OnDisable()
    {
        if (_steps == 0) return;
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "BuoyancyTests"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "rigidbody_check.csv"), _csv.ToString());
        double T = System.Math.Max(_time, 1e-6);
        string s =
            $"RIGIDBODY CHECK  {System.DateTime.Now:yyyy-MM-dd HH:mm}   ({_steps} steps, {T:F0} s of dynamic boat, {_resets} steps skipped where the boat was placed from outside)\n" +
            $"   Unity's own force on the boat, beyond the scripts' forces and weight (zero = it only integrates F = m·a):\n" +
            $"      mean along the boat's velocity {_hiddenAlongV / T:F3} N (negative would hold the boat back), mean size {_hiddenMag / T:F3} N, largest {_maxHidden:F2} N\n" +
            $"      mean yaw torque {_hiddenYaw / T:F3} N·m, largest torque {_maxHiddenTorque:F2} N·m;  for scale, the gyroscopic yaw term −ω×Iω averages {_gyroYaw / T:F3} N·m\n" +
            $"   energy: work of the scripts' forces {_work:F0} J; kinetic energy changed by that plus {_imbalance:F1} J (mean {_imbalance / T:F3} W, mean size {_absImbalance / T:F3} W)\n" +
            $"   mean speed {_speed / T / 0.514444:F2} kn\n";
        File.WriteAllText(Path.Combine(dir, "rigidbody_check.txt"), s);
        Debug.Log(s, this);
    }

    static string F(double x) => x.ToString("F3", Inv);
}
