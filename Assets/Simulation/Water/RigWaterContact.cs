using UnityEngine;

/// <summary>
/// What happens when the rig touches the water (a capsized or far-over boat): the sail cloth and the mast get
///   - buoyancy: displaced volume x water density x g, up through the middle of the wet part
///   - drag: quadratic drag against the water velocity (flat-plate normal drag for the sail, cylinder drag for the mast)
/// The sail is evaluated per cloth triangle, so a flapping or billowing sail is handled where it really is.
/// The drag is semi-implicit (it can never push harder than what would stop the point in one step), so it stays stable
/// even though a flat sail slamming on the water is a huge force.
/// Added automatically by HullBuoyancy when the boat has a BoomRig.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Rig Water Contact")]
public class RigWaterContact : MonoBehaviour
{
    public bool active = true;

    [Header("Sail")]
    [Tooltip("Effective thickness (m) of water the sail displaces when it lies on the surface (trapped air, cloth, battens). Total sail buoyancy = area x this x water density.")]
    [Min(0f)] public float sailThickness = 0.004f;
    [Tooltip("Drag coefficient of the sail moving across the water (flat plate, normal to the cloth).")]
    [Min(0f)] public float sailNormalDrag = 1.2f;
    [Tooltip("Skin friction coefficient along the cloth.")]
    [Min(0f)] public float sailSkinDrag = 0.01f;
    [Tooltip("Depth (m) over which a cloth triangle goes from dry to fully wet.")]
    [Min(0.005f)] public float sailWetDepth = 0.05f;

    [Header("Mast")]
    [Tooltip("Effective radius (m) of the mast including the sail sleeve.")]
    [Min(0.005f)] public float mastRadius = 0.04f;
    [Tooltip("Drag coefficient of the mast (cylinder).")]
    [Min(0f)] public float mastDrag = 1.0f;
    [Range(4, 40)] public int mastSamples = 16;

    [Header("Solver")]
    [Tooltip("Mass (fraction of the boat's) a drag force is allowed to act on in one step; keeps it stable. Lower = stiffer drag.")]
    [Range(0.02f, 1f)] public float dragMassFraction = 0.25f;

    [Header("Read-only")]
    [SerializeField] float wetSailArea;
    [SerializeField] float wetMastLength;
    [SerializeField] float buoyancyN;
    [SerializeField] float dragN;
    public float BuoyancyN => buoyancyN;
    public float DragN => dragN;

    Rigidbody _rb;
    HullBuoyancy _hull;
    SailCloth _cloth;
    Transform _mastTop;
    Vector3 _mastBaseLocal, _mastTopLocal;
    bool _mastOk;

    struct Pt { public Vector3 pos; public Vector3 n; public float area; public float c; public float vol; public Vector3 vRel; public bool sail; }
    Pt[] _pts = new Pt[0];

    void Start()
    {
        _rb = GetComponent<Rigidbody>();
        _hull = GetComponent<HullBuoyancy>();
        var rig = GetComponentInChildren<BoomRig>(true);
        if (rig != null && rig.sail != null) _cloth = rig.sail.GetComponent<SailCloth>();
        // mast: from the end of the mast mesh that is farthest from the top marker to the top marker
        Transform mast = rig != null ? rig.mast : null;
        if (mast != null)
        {
            _mastTop = mast.Find("MastTop");
            var mf = mast.GetComponent<MeshFilter>();
            if (_mastTop != null && mf != null && mf.sharedMesh != null)
            {
                Vector3 topW = _mastTop.position, bestW = topW; float best = -1f;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    Vector3 w = mast.TransformPoint(v);
                    float d = (w - topW).sqrMagnitude;
                    if (d > best) { best = d; bestW = w; }
                }
                _mastBaseLocal = transform.InverseTransformPoint(bestW);
                _mastTopLocal = transform.InverseTransformPoint(topW);
                _mastOk = (bestW - topW).magnitude > 0.5f;
            }
        }
    }

    void FixedUpdate() { using (PerfMarkers.RigWaterFixed.Auto()) FixedStep(); }

    void FixedStep()
    {
        if (!active || _rb == null || _rb.isKinematic || _hull == null || _hull.waves == null) return;
        float dt = Time.fixedDeltaTime;
        float rho = _hull.WaterDensity, g = Physics.gravity.magnitude;
        int nTri = _cloth != null ? _cloth.TriangleCount : 0;
        int need = nTri + (_mastOk ? mastSamples : 0);
        if (_pts.Length != need) _pts = new Pt[need];
        int n = 0;
        float wetA = 0f, wetL = 0f, buoy = 0f, cSum = 0f;

        // Nothing above the highest the waves can reach is wet, so it needs no water lookup (that is the expensive part:
        // a sail that is clear of the water, which is nearly always, costs next to nothing).
        float ceiling = _hull.flatWater ? _hull.waves.BaseHeight : _hull.waves.SampleCeiling;

        // ---- sail triangles
        for (int i = 0; i < nTri; i++)
        {
            if (!_cloth.GetTriangleWorld(i, out Vector3 a, out Vector3 b, out Vector3 c)) continue;
            if ((a.y + b.y + c.y) / 3f > ceiling) continue;
            Vector3 cr = Vector3.Cross(b - a, c - a);
            float area = 0.5f * cr.magnitude;
            if (area < 1e-6f) continue;
            Vector3 nrm = cr.normalized, cen = (a + b + c) / 3f;
            float depth = WaterAt(cen, out Vector3 wv) - cen.y;
            if (depth <= 0f) continue;
            float f = Mathf.Clamp01(depth / sailWetDepth);
            float up = rho * g * area * sailThickness * f;
            _rb.AddForceAtPosition(Vector3.up * up, cen);
            buoy += up;
            Vector3 vr = _rb.GetPointVelocity(cen) - wv;
            float vn = Vector3.Dot(vr, nrm);
            Vector3 vt = vr - nrm * vn;
            // force = -(k_n |vn| vn_vec + k_t |vt| vt_vec)  ->  coefficient on the velocity: cN, cT
            float cN = 0.5f * rho * sailNormalDrag * area * f * Mathf.Abs(vn);
            float cT = 0.5f * rho * sailSkinDrag * area * f * vt.magnitude;
            _pts[n++] = new Pt { pos = cen, n = nrm, area = area * f, c = cN, vol = cT, vRel = vr, sail = true };
            cSum += cN + cT; wetA += area * f;
        }

        // ---- mast
        if (_mastOk)
        {
            Vector3 b0 = transform.TransformPoint(_mastBaseLocal), t0 = transform.TransformPoint(_mastTopLocal);
            float seg = (t0 - b0).magnitude / mastSamples;
            for (int i = 0; i < mastSamples; i++)
            {
                Vector3 p = Vector3.Lerp(b0, t0, (i + 0.5f) / mastSamples);
                if (p.y - ceiling >= mastRadius) continue;   // dry: depth <= -mastRadius below
                float depth = WaterAt(p, out Vector3 wv) - p.y;
                if (depth <= -mastRadius) continue;
                float f = Mathf.Clamp01((depth + mastRadius) / (2f * mastRadius));
                float up = rho * g * Mathf.PI * mastRadius * mastRadius * seg * f;
                _rb.AddForceAtPosition(Vector3.up * up, p);
                buoy += up;
                Vector3 vr = _rb.GetPointVelocity(p) - wv;
                Vector3 axis = (t0 - b0).normalized;
                Vector3 vperp = vr - axis * Vector3.Dot(vr, axis);
                float cc = 0.5f * rho * mastDrag * (2f * mastRadius * seg) * f * vperp.magnitude;
                _pts[n++] = new Pt { pos = p, n = Vector3.zero, area = 0f, c = cc, vol = 0f, vRel = vperp, sail = false };
                cSum += cc; wetL += seg * f;
            }
        }

        // ---- drag, semi-implicit: F = -c v / (1 + C_total dt / m_eff)
        float mEff = Mathf.Max(_rb.mass * dragMassFraction, 1f);
        float denom = 1f + cSum * dt / mEff;
        float dragSum = 0f;
        for (int i = 0; i < n; i++)
        {
            var q = _pts[i];
            Vector3 F;
            if (q.sail)
            {
                float vn = Vector3.Dot(q.vRel, q.n);
                Vector3 vt = q.vRel - q.n * vn;
                F = -(q.c * vn * q.n + q.vol * vt) / denom;      // c = normal coefficient, vol = tangential coefficient
            }
            else F = -q.c * q.vRel / denom;
            _rb.AddForceAtPosition(F, q.pos);
            dragSum += F.magnitude;
        }
        wetSailArea = wetA; wetMastLength = wetL; buoyancyN = buoy; dragN = dragSum;
    }

    float WaterAt(Vector3 p, out Vector3 vel)
    {
        vel = Vector3.zero;
        if (_hull.flatWater) return _hull.waves.BaseHeight;
        return _hull.waves.SampleWater(p, out vel);
    }
}
