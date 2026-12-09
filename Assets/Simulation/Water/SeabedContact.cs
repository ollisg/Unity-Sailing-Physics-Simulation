using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Grounding: the hull and the foils touching the sea bottom (Seabed).
///
/// The hull mesh's faces and the centreboard's and rudder's faces are contact points, each carrying its face's area. A point
/// that is below the bottom is pushed out along the bottom's normal like a foot in soft sand: a pressure proportional to how
/// deep it is in (stiffness per square metre), plus a damping pressure against its speed into the bottom; it never pulls.
/// Sliding is resisted by Coulomb friction (friction coefficient x the normal force), smoothed below a slip speed so a
/// resting boat does not jitter.
///
/// All numbers are chosen, not measured. The stiffness is far softer than real sand (a real sand bottom is roughly 100 x
/// stiffer) so that the 0.02 s physics step stays stable even with the whole bottom aground; the boat sinks a few cm into it.
/// Nothing is done while the bottom under the boat is more than Reach below it, so in open water this costs nothing and
/// changes nothing.
/// </summary>
[DefaultExecutionOrder(-20)] // after the water forces, before AddedMass (10000)
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public class SeabedContact : MonoBehaviour
{
    [Tooltip("Bottom pressure per metre pushed into it (N/m² per m). Chosen: the boat's weight on 0.5 m² sinks about 3 cm.")]
    [Min(0f)] public float stiffness = 1e5f;
    [Tooltip("Damping pressure per m/s of speed into the bottom (N/m² per m/s). Chosen for a short bounce that dies at once.")]
    [Min(0f)] public float damping = 3000f;
    [Tooltip("Friction coefficient between the hull and the bottom (assumed: glass fibre on wet sand).")]
    [Range(0f, 1.5f)] public float friction = 0.4f;
    [Tooltip("Slip speed (m/s) below which friction fades in linearly instead of switching sides.")]
    [Min(0.01f)] public float slipSpeed = 0.1f;
    [Tooltip("Checks start when the bottom under the boat is less than this far (m) below the boat's origin.")]
    [Min(1f)] public float reach = 4f;

    [Header("Read-only")]
    public bool aground;
    public int pointsInContact;
    public float contactForce;   // N, total normal force
    public int contactPoints;

    struct Point { public Transform t; public Vector3 local; public float area; }
    readonly List<Point> _points = new List<Point>();
    Rigidbody _rb;

    void Start()
    {
        _rb = GetComponent<Rigidbody>();
        var hull = GetComponent<HullBuoyancy>();
        if (hull != null && hull.hull != null) AddFaces(hull.hull);
        var foils = GetComponent<FoilForces>();
        if (foils != null && foils.foils != null)
            foreach (var f in foils.foils)
                if (f != null && f.part != null)
                    foreach (var mf in f.part.GetComponentsInChildren<MeshFilter>(true)) AddFaces(mf);
        contactPoints = _points.Count;
        if (_points.Count == 0) Debug.LogWarning("SeabedContact: no hull or foil mesh found; the boat cannot touch the bottom.", this);
    }

    void AddFaces(MeshFilter mf)
    {
        Mesh m = mf.sharedMesh;
        if (m == null || !m.isReadable) return;
        Vector3[] v = m.vertices;
        int[] tri = m.triangles;
        Vector3 s = mf.transform.lossyScale;
        for (int k = 0; k < tri.Length; k += 3)
        {
            Vector3 a = v[tri[k]], b = v[tri[k + 1]], c = v[tri[k + 2]];
            Vector3 wa = Vector3.Scale(a, s), wb = Vector3.Scale(b, s), wc = Vector3.Scale(c, s);
            float area = 0.5f * Vector3.Cross(wb - wa, wc - wa).magnitude;
            if (area < 1e-6f) continue;
            _points.Add(new Point { t = mf.transform, local = (a + b + c) / 3f, area = area });
        }
    }

    void FixedUpdate()
    {
        aground = false; pointsInContact = 0; contactForce = 0f;
        var sb = Seabed.Active;
        if (sb == null || _rb == null || _rb.isKinematic || _points.Count == 0) return;
        Vector3 o = _rb.position;
        if (o.y - sb.BottomY(o.x, o.z) > reach + 2f) return;   // + 2 m: the hull's length over a sloping bottom

        for (int k = 0; k < _points.Count; k++)
        {
            Point pt = _points[k];
            Vector3 p = pt.t.TransformPoint(pt.local);
            float bottom = sb.BottomY(p.x, p.z);
            if (p.y >= bottom) continue;
            Vector3 n = sb.Normal(p.x, p.z);
            float pen = (bottom - p.y) * n.y;
            Vector3 vel = _rb.GetPointVelocity(p);
            float vn = Vector3.Dot(vel, n);
            float fn = pt.area * (stiffness * pen - damping * vn);
            if (fn <= 0f) continue;
            Vector3 vt = vel - vn * n;
            float slip = vt.magnitude;
            Vector3 ft = slip > 1e-6f ? -vt * (friction * fn / Mathf.Max(slip, slipSpeed)) : Vector3.zero;
            _rb.AddForceAtPosition(fn * n + ft, p);
            pointsInContact++;
            contactForce += fn;
        }
        aground = pointsInContact > 0;
    }
}
