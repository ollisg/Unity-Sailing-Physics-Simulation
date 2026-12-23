using UnityEngine;

/// <summary>
/// Where the water meets the hull as it lies now, heeled and trimmed, for the pictures of spray, splashes and foam. Nothing
/// here pushes on the boat. One per hull, shared by HullSpray, HullSplash and HullWake, so the water is looked up once a frame
/// for all of them.
///
/// The physics hull is cut once into sections: the half-breadth at each station along it and each height from the keel to the
/// deck's edge. For a pose, each side of each section is walked from the deck's edge down to where it goes under the water
/// there. That point, the hull's surface normal and the way up along the surface follow from the section, so they turn with
/// the boat: a heeled hull lies flatter on the water to leeward and stands steeper to windward.
/// </summary>
public sealed class HullWaterline
{
    public const int Stations = 16, Rows = 16;

    public struct Point
    {
        public bool touching, buried;    // the water reaches this side here; it stands above the deck's edge
        public Vector3 at;               // where the surface meets the side (the deck's edge when buried), world
        public Vector3 normal;           // out of the hull, world
        public Vector3 along;            // up and out along the hull's surface, world: the way a sheet of water leaves
        public Vector3 water, hull;      // velocity of the water and of the hull there (m/s)
        public float height;             // the water's surface there, world Y
        public float closing;            // speed of the hull into the water, along the normal (m/s)
        public float sweep;              // speed at which the water's edge runs out along the hull (m/s): closing / sin(angle between
                                         // the hull's surface and the water's), the angle taken as at least 15° (chosen)
    }

    /// <summary>Two per station: 2 i for the side of negative, 2 i + 1 for the side of positive LocalSide. Station 0 is the stern.</summary>
    public readonly Point[] points = new Point[2 * Stations];
    public bool Valid { get; }
    public float X0 { get; }             // hull-local, along LocalForward
    public float X1 { get; }
    public float Z0 { get; }             // along LocalUp
    public float Z1 { get; }
    public float MidSide { get; }
    public float Spacing => (X1 - X0) / Stations;
    public float X(int i) => X0 + (i + 0.5f) * Spacing;
    /// <summary>Half-breadth [station * Rows + row] (m), 0 below the keel and above the deck's edge.</summary>
    public readonly float[] half = new float[Stations * Rows];
    /// <summary>The deck's edge at each station: its row and height (along LocalUp).</summary>
    public readonly int[] topRow = new int[Stations];
    public readonly float[] top = new float[Stations];

    readonly int[] _keel = new int[Stations];
    readonly HullBuoyancy _hull;
    readonly Rigidbody _rb;
    readonly float _level;
    int _frame = -1;
    bool _fixed;

    float RowZ(int j) => Z0 + (j + 0.5f) * (Z1 - Z0) / Rows;

    public HullWaterline(HullBuoyancy hull, Rigidbody rb)
    {
        _hull = hull; _rb = rb;
        Vector3[] v = hull.LocalVertices; int[] t = hull.Triangles;
        if (v == null || t == null || hull.WakeSource == null) return;
        _level = hull.WakeSource.Waterline;
        Vector3 fwd = hull.LocalForward, side = hull.LocalSide, up = hull.LocalUp;
        float x0 = float.MaxValue, x1 = float.MinValue, s0 = x0, s1 = x1, z0 = x0, z1 = x1;
        var q = new Vector3[v.Length];                          // along, side, up
        for (int i = 0; i < v.Length; i++)
        {
            q[i] = new Vector3(Vector3.Dot(v[i], fwd), Vector3.Dot(v[i], side), Vector3.Dot(v[i], up));
            x0 = Mathf.Min(x0, q[i].x); x1 = Mathf.Max(x1, q[i].x);
            s0 = Mathf.Min(s0, q[i].y); s1 = Mathf.Max(s1, q[i].y);
            z0 = Mathf.Min(z0, q[i].z); z1 = Mathf.Max(z1, q[i].z);
        }
        X0 = x0; X1 = x1; Z0 = z0; Z1 = z1; MidSide = 0.5f * (s0 + s1);
        if (x1 - x0 < 0.1f || z1 - z0 < 0.02f) return;

        for (int i = 0; i < Stations; i++)
        {
            float xc = X(i) + 1e-4f;
            for (int k = 0; k + 2 < t.Length; k += 3)
            {
                Vector3 a = q[t[k]], b = q[t[k + 1]], c = q[t[k + 2]];
                int n = 0; Vector3 p0 = default, p1 = default;
                Cut(a, b, xc, ref n, ref p0, ref p1); Cut(b, c, xc, ref n, ref p0, ref p1); Cut(c, a, xc, ref n, ref p0, ref p1);
                if (n < 2) continue;
                for (int j = 0; j < Rows; j++)
                {
                    float z = RowZ(j);
                    if ((p0.z - z) * (p1.z - z) > 0f || p0.z == p1.z) continue;
                    float s = Mathf.Lerp(p0.y, p1.y, (z - p0.z) / (p1.z - p0.z));
                    half[i * Rows + j] = Mathf.Max(half[i * Rows + j], Mathf.Abs(s - MidSide));
                }
            }
            // the deck's edge: the highest row that is still about as wide as the widest; above it the section is deck
            float widest = 0f; int keel = -1, edge = 0;
            for (int j = 0; j < Rows; j++)
            {
                float h = half[i * Rows + j];
                if (h <= 1e-3f) continue;
                if (keel < 0) keel = j;
                if (h >= widest * 0.97f) { widest = Mathf.Max(widest, h); edge = j; }
            }
            for (int j = edge + 1; j < Rows; j++) half[i * Rows + j] = 0f;
            _keel[i] = keel; topRow[i] = edge; top[i] = RowZ(edge) + 0.5f * (z1 - z0) / Rows;
        }
        Valid = true;
    }

    static void Cut(Vector3 a, Vector3 b, float x, ref int n, ref Vector3 p0, ref Vector3 p1)
    {
        if ((a.x > x) == (b.x > x)) return;
        Vector3 p = Vector3.Lerp(a, b, (x - a.x) / (b.x - a.x));
        if (n == 0) p0 = p; else p1 = p;
        n++;
    }

    /// <summary>Works the points out for the pose now, once per rendered frame or physics step.</summary>
    public void Refresh(GerstnerWaveController waves)
    {
        bool inFixed = Time.inFixedTimeStep;
        int stamp = inFixed ? Mathf.RoundToInt(Time.fixedTime / Time.fixedDeltaTime) : Time.frameCount;
        if (!Valid || (stamp == _frame && inFixed == _fixed)) return;
        _frame = stamp; _fixed = inFixed;
        Transform tr = _hull.transform;
        Vector3 f = tr.TransformVector(_hull.LocalForward), s = tr.TransformVector(_hull.LocalSide), u = tr.TransformVector(_hull.LocalUp);
        Vector3 origin = tr.position;
        Vector3 v0 = _rb.linearVelocity, w = _rb.angularVelocity, com = _rb.worldCenterOfMass;
        for (int i = 0; i < Stations; i++)
        {
            if (_keel[i] < 0) { points[2 * i].touching = points[2 * i + 1].touching = false; continue; }
            Vector3 mid = origin + f * X(i) + s * MidSide;
            int ahead = Mathf.Min(i + 1, Stations - 1), aft = Mathf.Max(i - 1, 0);
            for (int k = 0; k < 2; k++)
            {
                float sign = k == 1 ? 1f : -1f;
                ref Point p = ref points[2 * i + k];
                int rest = Mathf.Clamp((int)((_level - Z0) / (Z1 - Z0) * Rows), _keel[i], topRow[i]);
                Vector3 look = mid + s * (sign * half[i * Rows + rest]) + u * _level;
                p.height = waves.SampleWater(look, out p.water);

                // from the deck's edge down to the first row under the water
                int j = topRow[i];
                Vector3 hi = mid + s * (sign * half[i * Rows + j]) + u * RowZ(j), lo = hi;
                p.buried = hi.y <= p.height;
                p.touching = p.buried;
                p.at = hi;
                if (!p.buried)
                    for (j--; j >= _keel[i]; j--)
                    {
                        lo = mid + s * (sign * half[i * Rows + j]) + u * RowZ(j);
                        if (lo.y <= p.height) { p.touching = true; p.at = Vector3.Lerp(lo, hi, (p.height - lo.y) / Mathf.Max(hi.y - lo.y, 1e-4f)); break; }
                        hi = lo;
                    }
                if (!p.touching) { p.closing = p.sweep = 0f; continue; }

                // the surface there, over two rows and to the stations on both sides
                int a = Mathf.Clamp(j - 1, _keel[i], topRow[i]), b = Mathf.Clamp(j + 1, _keel[i], topRow[i]);
                Vector3 rise = s * (sign * (half[i * Rows + b] - half[i * Rows + a])) + u * Mathf.Max(RowZ(b) - RowZ(a), 0.01f);
                int row = Mathf.Clamp(j, 0, Rows - 1);
                Vector3 run = f * (X(ahead) - X(aft)) + s * (sign * (half[ahead * Rows + row] - half[aft * Rows + row]));
                p.along = rise.normalized;
                Vector3 n = Vector3.Cross(rise, run).normalized;
                p.normal = Vector3.Dot(n, s) * sign >= 0f ? n : -n;
                p.hull = v0 + Vector3.Cross(w, p.at - com);
                p.closing = Vector3.Dot(p.hull - p.water, p.normal);
                p.sweep = p.closing / Mathf.Max(Mathf.Abs(p.along.y), 0.26f);
            }
        }
    }
}
