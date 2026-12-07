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
///
/// Turning (Kirchhoff's equations; switch Turning Terms): the water's momentum is p = M_A·v, and the force on the boat is
/// -dp/dt. The solve above gives -M_A·(world acceleration), which treats the water like extra boat: in a turn it asks for
/// (m + m_sway)·u·r of sideways force to bend the path, as if the entrained water had to be swung round too. But M_A turns
/// with the hull, so the true sideways term is only m_surge·u·r, and the water's sideways momentum is handed into surge
/// instead (+m_sway·v·r: the "glide"). Turning Terms adds the difference, -ω×(M_A V) + M_A·(ω×v), before the solve.
/// The Munk moment (-v×p) is left out here: the hull has Day's and the foils' lift at a quarter chord already contains it.
/// Gyroscopic (switch): the boat's own −ω×Iω, which Unity leaves out, is added to the torque of the same solve.
/// </summary>
[DefaultExecutionOrder(10000)] // after everything that applies forces
[RequireComponent(typeof(Rigidbody))]
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Added Mass")]
public class AddedMass : MonoBehaviour
{
    [Tooltip("Off: the water dragged along is swung round in a turn like part of the boat (the model before 2026-12-07).")]
    public bool turningTerms = true;
    [Tooltip("Euler's gyroscopic term −ω×Iω of the boat's own rotation, which Unity's Rigidbody leaves out (RigidbodyCheck). " +
             "Off: as Unity does it (the model before 2026-12-07).")]
    public bool gyroscopic = true;

    [Header("Read-only")]
    [SerializeField] float correctionForce;   // N, size of the last correction
    [SerializeField] Vector3 turningForce;    // N, world: the turning terms of the last step
    /// <summary>The turning terms' force this step (N, world); zero when off.</summary>
    public Vector3 TurningForce => turningForce;
    [SerializeField] bool forceReadingChecked;

    Rigidbody _rb;
    readonly double[,] _a = new double[6, 6], _b = new double[6, 6];   // all added mass; the part that turns with the boat
    readonly double[,] _m = new double[6, 7];
    readonly double[] _g = new double[6], _p = new double[6], _q = new double[6];
    Vector3 turningTorque;
    bool _any;

    void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        if (GetComponent<RigidbodyCheck>() == null) gameObject.AddComponent<RigidbodyCheck>();   // diagnostic: is Unity only integrating F = m·a?
    }

    /// <summary>Added mass (kg) felt only when the point is accelerated along 'direction'. bodyFixed: the direction turns
    /// with the boat (false for one held to the water surface, which the turning terms leave out).</summary>
    public void AddAlong(Vector3 worldPoint, Vector3 direction, float mass, bool bodyFixed = true)
    {
        if (!(mass > 0f)) return;
        Vector3 n = direction.normalized, t = Vector3.Cross(worldPoint - _rb.worldCenterOfMass, n);
        _g[0] = n.x; _g[1] = n.y; _g[2] = n.z; _g[3] = t.x; _g[4] = t.y; _g[5] = t.z;
        Accumulate(mass, bodyFixed);
    }

    /// <summary>Added moment of inertia (kg·m²) about a world axis.</summary>
    public void AddAbout(Vector3 axis, float inertia)
    {
        if (!(inertia > 0f)) return;
        Vector3 n = axis.normalized;
        _g[0] = 0; _g[1] = 0; _g[2] = 0; _g[3] = n.x; _g[4] = n.y; _g[5] = n.z;
        Accumulate(inertia, true);
    }

    void Accumulate(float size, bool bodyFixed)
    {
        for (int i = 0; i < 6; i++)
            for (int j = 0; j < 6; j++)
            {
                double x = size * _g[i] * _g[j];
                _a[i, j] += x;
                if (bodyFixed) _b[i, j] += x;
            }
        _any = true;
    }

    void FixedUpdate()
    {
        if (_rb.isKinematic) { Clear(); return; }
        if (!_any) { if (gyroscopic) _rb.AddTorque(Gyroscopic()); return; }
        if (!forceReadingChecked) CheckForceReading();

        Vector3 force = _rb.GetAccumulatedForce(), torque = _rb.GetAccumulatedTorque();
        Vector3 gravity = _rb.useGravity ? Physics.gravity : Vector3.zero;
        float mass = _rb.mass;
        Quaternion q = _rb.rotation * _rb.inertiaTensorRotation;
        Vector3 ex = q * Vector3.right, ey = q * Vector3.up, ez = q * Vector3.forward, I = _rb.inertiaTensor;

        turningForce = turningTorque = Vector3.zero;
        if (turningTerms)
        {
            Vector3 v = _rb.linearVelocity, w = _rb.angularVelocity, wv = Vector3.Cross(w, v);
            for (int i = 0; i < 6; i++)
            {
                double p = 0, qq = 0;
                for (int j = 0; j < 3; j++) { p += _b[i, j] * v[j] + _b[i, 3 + j] * w[j]; qq += _b[i, j] * wv[j]; }
                _p[i] = p; _q[i] = qq;
            }
            var pLin = new Vector3((float)_p[0], (float)_p[1], (float)_p[2]);
            var pAng = new Vector3((float)_p[3], (float)_p[4], (float)_p[5]);
            Vector3 f = -Vector3.Cross(w, pLin) + new Vector3((float)_q[0], (float)_q[1], (float)_q[2]);
            Vector3 m = -Vector3.Cross(w, pAng) + new Vector3((float)_q[3], (float)_q[4], (float)_q[5]);
            if (Finite(f) && Finite(m)) { turningForce = f; turningTorque = m; }
        }

        Vector3 gyro = gyroscopic ? Gyroscopic() : Vector3.zero;
        for (int i = 0; i < 6; i++)
            for (int j = 0; j < 6; j++) _m[i, j] = _a[i, j];
        for (int i = 0; i < 3; i++)
        {
            _m[i, i] += mass;
            for (int j = 0; j < 3; j++) _m[3 + i, 3 + j] += I.x * ex[i] * ex[j] + I.y * ey[i] * ey[j] + I.z * ez[i] * ez[j];
            _m[i, 6] = force[i] + mass * gravity[i] + turningForce[i];
            _m[3 + i, 6] = torque[i] + turningTorque[i] + gyro[i];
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

    // −ω × (I ω) with the boat's own inertia (world): what keeps a spinning body's angular momentum, not its spin, constant
    Vector3 Gyroscopic()
    {
        Quaternion q = _rb.rotation * _rb.inertiaTensorRotation;
        Vector3 w = _rb.angularVelocity, b = Quaternion.Inverse(q) * w;
        Vector3 g = -Vector3.Cross(w, q * Vector3.Scale(_rb.inertiaTensor, b));
        return Finite(g) ? g : Vector3.zero;
    }

    void Clear() { System.Array.Clear(_a, 0, _a.Length); System.Array.Clear(_b, 0, _b.Length); _any = false; }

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
