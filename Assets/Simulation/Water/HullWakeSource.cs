using UnityEngine;

/// <summary>
/// The hull as the hull wave map sees it (GerstnerWaveController, Hull Wave Model = Linear): a pressure head under the
/// moving hull. Visual only: nothing here pushes on the boat.
///
/// The head is the hull's cross-section area at each station, each depth weighted by e^{k₀ z} (k₀ = g / U², z below the
/// waterline), the same depth weighting the thin-ship sources get in Michell's integral (ThinShipHull): water pushed
/// aside deep under a slow hull makes almost no surface wave, so at low speed only the top few centimetres count.
///     volume per station = Δx · Σ_rows 2 y(x, z) e^{k₀ z} Δz          (m³)
/// Each station becomes a round Gaussian blob of that volume, as wide as the waterline there. The wave map then solves
/// the linear free-surface equation under that pressure (a moving pressure patch makes a Kelvin wake), so the waves
/// come from the head moving across the water, not from pushes chosen per point.
///
/// Theory, no fitted number. Assumed: the hull upright at its resting waterline (no heel, trim, sinkage or planing lift),
/// and that a pressure patch of the hull's depth-weighted displacement makes the same waves as the thin-ship source sheet
/// (true for the far field of slender hulls, approximate near a beamy dinghy).
/// </summary>
public sealed class HullWakeSource
{
    readonly float[] _x;          // station centre along the hull (hull-local, along LocalForward, m)
    readonly float[] _beam;       // waterline half-breadth at the station (m)
    readonly float[,] _y;         // half-breadth [station, row] (m)
    readonly float[] _z;          // row middle below the waterline (m, negative)
    readonly float _dz, _dx;
    public float Waterline { get; }       // hull-local height of the resting waterline (along LocalUp)
    public float RestVolume { get; }      // displaced volume of the cut (m³), a check against the boat's weight
    public bool Valid { get; }
    public int Stations => _x.Length;

    public HullWakeSource(Vector3[] verts, int[] tris, Vector3 fwd, Vector3 side, Vector3 up, float waterlineUp, int stations = 32, int rows = 12)
    {
        Waterline = waterlineUp;
        var thin = new ThinShipHull(verts, tris, fwd, side, up, waterlineUp, stations, rows);
        int nodes = thin.CutNodes;
        if (nodes < 2 || thin.CutRows < 1)
        {
            _x = new float[0]; _beam = new float[0]; _y = new float[0, 0]; _z = new float[0];
            return;
        }
        int n = nodes - 1, nz = thin.CutRows;
        _x = new float[n]; _beam = new float[n]; _y = new float[n, nz]; _z = new float[nz];
        _dz = thin.CutRowHeight;
        _dx = thin.CutNodeX(1) - thin.CutNodeX(0);
        for (int j = 0; j < nz; j++) _z[j] = thin.CutRowZ(j);
        float vol = 0f;
        for (int i = 0; i < n; i++)
        {
            _x[i] = 0.5f * (thin.CutNodeX(i) + thin.CutNodeX(i + 1));
            for (int j = 0; j < nz; j++)
            {
                _y[i, j] = 0.5f * (thin.HalfBreadth(i, j) + thin.HalfBreadth(i + 1, j));   // station = middle of two cuts
                vol += 2f * _y[i, j] * _dz * _dx;
            }
            _beam[i] = _y[i, nz - 1];   // rows run from the keel (j = 0) up to the waterline (j = nz − 1)
        }
        RestVolume = vol;
        Valid = vol > 0f;
    }

    /// <summary>Append the head blobs (x = world X, y = world Z, z = radius in m, w = volume in m³) for a hull at this
    /// pose moving at 'speed' (m/s, through the water). 'scale' multiplies the volumes (1 = theory).</summary>
    public int Collect(Vector4[] dst, int count, Matrix4x4 localToWorld, Vector3 localFwd, Vector3 localUp, Vector3 shift,
                       float speed, float g, float scale)
    {
        if (!Valid) return count;
        float u = Mathf.Max(speed, 0.25f);            // below 0.25 m/s the head is under a millimetre anyway
        float k0 = g / (u * u);
        for (int i = 0; i < _x.Length && count < dst.Length; i++)
        {
            float a = 0f;
            for (int j = 0; j < _z.Length; j++) a += 2f * _y[i, j] * Mathf.Exp(k0 * _z[j]);
            float v = a * _dz * _dx * scale;
            if (v < 1e-7f) continue;
            Vector3 p = localToWorld.MultiplyPoint3x4(localFwd * _x[i] + localUp * Waterline) + shift;
            dst[count++] = new Vector4(p.x, p.z, Mathf.Max(_beam[i], 0.05f), v);
        }
        return count;
    }

    /// <summary>Waterline station i: position along the hull (m), half-breadth (m) and its slope along the hull
    /// (d half-breadth / d x, + where the hull widens towards the bow), for the spray.</summary>
    public void WaterlineStation(int i, out float x, out float halfBreadth, out float slope)
    {
        x = _x[i]; halfBreadth = _beam[i];
        int a = Mathf.Max(i - 1, 0), b = Mathf.Min(i + 1, _x.Length - 1);
        slope = b > a ? (_beam[b] - _beam[a]) / (_x[b] - _x[a]) : 0f;
    }

    /// <summary>Lowest point of station i below the waterline (m, negative): the deepest row with any breadth.</summary>
    public float Keel(int i)
    {
        for (int j = 0; j < _z.Length; j++) if (_y[i, j] > 1e-3f) return _z[j] - 0.5f * _dz;   // rows run up from the keel
        return 0f;
    }
}
