using UnityEngine;

/// <summary>
/// Added mass: a body that accelerates in water has to accelerate some of the water too, so it behaves as if it were
/// heavier, and by a different amount in each direction (a flat hull moving up and down drags far more water with it
/// than the same hull sliding forwards).
///
/// Unity's Rigidbody has one mass for every direction, and feeding added mass back as a force (-ma x acceleration of the
/// last step) blows up when the added mass is larger than the boat's own. So the parts of the boat only declare their added
/// mass here each physics step, and after all forces have been applied this component solves the 6 x 6 equation
///     (rigid body mass + added mass) x acceleration = forces + weight
/// and adds the one correction force and torque that make PhysX produce that acceleration. It is stable for any size of
/// added mass. (Weight acts on the real mass only: added mass is inertia, not weight.)
/// </summary>
[DefaultExecutionOrder(10000)] // after everything that applies forces
[RequireComponent(typeof(Rigidbody))]
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Added Mass")]
public class AddedMass : MonoBehaviour
{
    [Header("Read-only")]
    [SerializeField] float correctionForce;   // N, size of the last correction
    [SerializeField] bool forceReadingChecked;

    Rigidbody _rb;
    readonly double[,] _a = new double[6, 6];
    readonly double[,] _m = new double[6, 7];
    readonly double[] _g = new double[6];
    bool _any;

    void Awake() { _rb = GetComponent<Rigidbody>(); }

    /// <summary>Added mass (kg) felt only when the point is accelerated along 'direction'.</summary>
    public void AddAlong(Vector3 worldPoint, Vector3 direction, float mass)
    {
        if (!(mass > 0f)) return;
        Vector3 n = direction.normalized, t = Vector3.Cross(worldPoint - _rb.worldCenterOfMass, n);
        _g[0] = n.x; _g[1] = n.y; _g[2] = n.z; _g[3] = t.x; _g[4] = t.y; _g[5] = t.z;
        Accumulate(mass);
    }

    /// <summary>Added moment of inertia (kg·m²) about a world axis.</summary>
    public void AddAbout(Vector3 axis, float inertia)
    {
        if (!(inertia > 0f)) return;
        Vector3 n = axis.normalized;
        _g[0] = 0; _g[1] = 0; _g[2] = 0; _g[3] = n.x; _g[4] = n.y; _g[5] = n.z;
        Accumulate(inertia);
    }

    void Accumulate(float size)
    {
        for (int i = 0; i < 6; i++)
            for (int j = 0; j < 6; j++) _a[i, j] += size * _g[i] * _g[j];
        _any = true;
    }

    void FixedUpdate()
    {
        if (!_any) return;
        if (_rb.isKinematic) { Clear(); return; }
        if (!forceReadingChecked) CheckForceReading();

        Vector3 force = _rb.GetAccumulatedForce(), torque = _rb.GetAccumulatedTorque();
        Vector3 gravity = _rb.useGravity ? Physics.gravity : Vector3.zero;
        float mass = _rb.mass;
        Quaternion q = _rb.rotation * _rb.inertiaTensorRotation;
        Vector3 ex = q * Vector3.right, ey = q * Vector3.up, ez = q * Vector3.forward, I = _rb.inertiaTensor;

        for (int i = 0; i < 6; i++)
            for (int j = 0; j < 6; j++) _m[i, j] = _a[i, j];
        for (int i = 0; i < 3; i++)
        {
            _m[i, i] += mass;
            for (int j = 0; j < 3; j++) _m[3 + i, 3 + j] += I.x * ex[i] * ex[j] + I.y * ey[i] * ey[j] + I.z * ez[i] * ez[j];
            _m[i, 6] = force[i] + mass * gravity[i];
            _m[3 + i, 6] = torque[i];
        }
        Clear();
        if (!Solve(_m)) return;

        var acc = new Vector3((float)_m[0, 6], (float)_m[1, 6], (float)_m[2, 6]);
        var alpha = new Vector3((float)_m[3, 6], (float)_m[4, 6], (float)_m[5, 6]);
        Vector3 newForce = mass * (acc - gravity);
        Vector3 newTorque = ex * (I.x * Vector3.Dot(ex, alpha)) + ey * (I.y * Vector3.Dot(ey, alpha)) + ez * (I.z * Vector3.Dot(ez, alpha));
        if (!Finite(newForce) || !Finite(newTorque)) return;
        correctionForce = (newForce - force).magnitude;
        _rb.AddForce(newForce - force);
        _rb.AddTorque(newTorque - torque);
    }

    // GetAccumulatedForce must be in newtons for the correction to be right: try it once with a known force.
    void CheckForceReading()
    {
        forceReadingChecked = true;
        Vector3 before = _rb.GetAccumulatedForce();
        _rb.AddForce(Vector3.right * 100f);
        float read = (_rb.GetAccumulatedForce() - before).x;
        _rb.AddForce(Vector3.left * 100f);
        if (Mathf.Abs(read - 100f) > 1f)
        {
            Debug.LogError($"AddedMass: Rigidbody.GetAccumulatedForce reads {read:F2} for a 100 N force; added mass is switched off.", this);
            enabled = false;
        }
        else Debug.Log($"AddedMass: force reading checked ({read:F1} N for 100 N).", this);
    }

    void Clear() { System.Array.Clear(_a, 0, _a.Length); _any = false; }

    // Gauss-Jordan with partial pivoting; the solution ends up in column 6.
    static bool Solve(double[,] m)
    {
        for (int c = 0; c < 6; c++)
        {
            int p = c;
            for (int r = c + 1; r < 6; r++) if (System.Math.Abs(m[r, c]) > System.Math.Abs(m[p, c])) p = r;
            if (System.Math.Abs(m[p, c]) < 1e-9) return false;
            if (p != c) for (int k = 0; k < 7; k++) { double t = m[c, k]; m[c, k] = m[p, k]; m[p, k] = t; }
            double inv = 1.0 / m[c, c];
            for (int k = 0; k < 7; k++) m[c, k] *= inv;
            for (int r = 0; r < 6; r++)
            {
                if (r == c) continue;
                double f = m[r, c];
                if (f == 0.0) continue;
                for (int k = 0; k < 7; k++) m[r, k] -= f * m[c, k];
            }
        }
        return true;
    }

    static bool Finite(Vector3 v) => !float.IsNaN(v.x + v.y + v.z) && !float.IsInfinity(v.x + v.y + v.z);
}
