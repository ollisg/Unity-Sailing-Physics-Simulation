using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Wave-making resistance of a hull from its shape alone: Michell's thin-ship integral (Michell 1898; form as in Tuck 1989).
/// A hull moving at speed U pushes the water aside along its length; the waves that this makes carry energy away, and that
/// energy flow is the wave-making resistance:
///
///   R(U) = 4 ρ g² / (π U²) ∫₁^∞ |P(λ) + i Q(λ)|² λ² / √(λ² − 1) dλ
///   P + i Q = ∫∫ ∂y/∂x · exp(λ² k₀ z) · exp(i λ k₀ x) dx dz,     k₀ = g / U²
///
/// with y(x, z) the hull's half-breadth on the centre plane (x along the hull, z ≤ 0 below the still waterline). λ runs over
/// the directions of the waves the hull makes (λ = 1 straight behind it). Theory, no fitted number. It assumes a thin
/// hull (beam small against length), deep water, the hull upright at its resting waterline, and no change of trim or
/// sinkage with speed; for a hull as beamy as a dinghy it is known to over-predict the resistance hump. The half-breadth
/// is cut from the mesh on a grid; each cell's slope ∂y/∂x is constant and the exponentials are integrated exactly per cell.
/// </summary>
public static class MichellResistance
{
    /// <summary>Resistance (N) at each speed (m/s) for the hull mesh (root-local vertices and triangles, root-local hull axes)
    /// floating with its still waterline at 'waterlineUp' along 'up'. Also returns a one-line summary of the cut hull.</summary>
    public static float[] Table(Vector3[] verts, int[] tris, Vector3 fwd, Vector3 side, Vector3 up, float waterlineUp,
                                float[] speeds, float density, float g, out string summary,
                                int cellsAlong = 160, int cellsDown = 20)
    {
        int nv = verts.Length;
        var X = new float[nv]; var S = new float[nv]; var Z = new float[nv];
        float xmin = float.MaxValue, xmax = float.MinValue, zmin = 0f;
        for (int i = 0; i < nv; i++)
        {
            X[i] = Vector3.Dot(verts[i], fwd); S[i] = Vector3.Dot(verts[i], side); Z[i] = Vector3.Dot(verts[i], up) - waterlineUp;
            if (Z[i] <= 0f) { xmin = Mathf.Min(xmin, X[i]); xmax = Mathf.Max(xmax, X[i]); zmin = Mathf.Min(zmin, Z[i]); }
        }
        var table = new float[speeds.Length];
        if (xmax <= xmin || zmin >= 0f) { summary = "no hull below the waterline"; return table; }

        int nx = cellsAlong, nz = cellsDown;
        double dx = (xmax - xmin) / nx, dz = -zmin / nz;
        var y = new double[nx + 1, nz];      // half-breadth at node i, cell-middle depth j
        var segs = new List<Vector4>();      // (s1, z1, s2, z2) of the mesh cut by the plane x = node
        double maxBeam = 0, area = 0;
        for (int i = 0; i <= nx; i++)
        {
            float xc = (float)(xmin + i * dx);
            if (i == 0) xc += 1e-4f; else if (i == nx) xc -= 1e-4f;
            segs.Clear();
            for (int t = 0; t < tris.Length; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                float da = X[a] - xc, db = X[b] - xc, dc = X[c] - xc;
                if ((da > 0f && db > 0f && dc > 0f) || (da < 0f && db < 0f && dc < 0f)) continue;
                int k = 0; float s0 = 0f, z0 = 0f, s1 = 0f, z1 = 0f;
                void Edge(int p, int q, float dp, float dq)
                {
                    if ((dp > 0f) == (dq > 0f) || dp == dq) return;
                    float f = dp / (dp - dq);
                    float s = S[p] + (S[q] - S[p]) * f, z = Z[p] + (Z[q] - Z[p]) * f;
                    if (k == 0) { s0 = s; z0 = z; } else { s1 = s; z1 = z; }
                    k++;
                }
                Edge(a, b, da, db); Edge(b, c, db, dc); Edge(c, a, dc, da);
                if (k >= 2) segs.Add(new Vector4(s0, z0, s1, z1));
            }
            for (int j = 0; j < nz; j++)
            {
                float zm = (float)(zmin + (j + 0.5) * dz);
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (var sg in segs)
                {
                    if ((sg.y - zm) * (sg.w - zm) > 0f || sg.y == sg.w) continue;
                    float s = sg.x + (sg.z - sg.x) * (zm - sg.y) / (sg.w - sg.y);
                    lo = Mathf.Min(lo, s); hi = Mathf.Max(hi, s);
                }
                y[i, j] = hi > lo ? 0.5 * (hi - lo) : 0.0;
                maxBeam = System.Math.Max(maxBeam, 2.0 * y[i, j]);
                area += 2.0 * y[i, j] * dz * dx;
            }
        }
        // slope of each cell, and the cell edges
        var fx = new double[nx, nz];
        for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) fx[i, j] = (y[i + 1, j] - y[i, j]) / dx;
        var xe = new double[nx + 1]; for (int i = 0; i <= nx; i++) xe[i] = i * dx;
        var ze = new double[nz + 1]; for (int j = 0; j <= nz; j++) ze[j] = zmin + j * dz;
        summary = $"cut on {nx} x {nz} cells: length {xmax - xmin:F2} m, depth {-zmin * 100f:F1} cm, largest beam " +
                  $"{maxBeam:F2} m, displaced volume {area:F3} m³ (from the cut)";

        const int Nt = 500; const double LambdaMax = 25.0;
        double tmax = System.Math.Log(LambdaMax + System.Math.Sqrt(LambdaMax * LambdaMax - 1.0)), ht = tmax / Nt;
        var ez = new double[nz];
        for (int s = 0; s < speeds.Length; s++)
        {
            double U = speeds[s];
            if (U < 0.05) { table[s] = 0f; continue; }
            double k0 = g / (U * U), sum = 0;
            for (int it = 0; it <= Nt; it++)
            {
                double tt = it * ht, lam = System.Math.Cosh(tt), a = lam * lam * k0, b = lam * k0;
                for (int j = 0; j < nz; j++) ez[j] = (System.Math.Exp(a * ze[j + 1]) - System.Math.Exp(a * ze[j])) / a;
                double P = 0, Q = 0, sinPrev = 0, cosPrev = 1;
                for (int i = 0; i < nx; i++)
                {
                    double col = 0;
                    for (int j = 0; j < nz; j++) col += fx[i, j] * ez[j];
                    double th = b * xe[i + 1], sn = System.Math.Sin(th), cs = System.Math.Cos(th);
                    // ∫ exp(i b x) dx over the cell = (exp(i b x₂) − exp(i b x₁)) / (i b)
                    P += col * (sn - sinPrev) / b;
                    Q += col * -(cs - cosPrev) / b;
                    sinPrev = sn; cosPrev = cs;
                }
                double f = lam * lam * (P * P + Q * Q);          // dλ / √(λ² − 1) = dt
                sum += (it == 0 || it == Nt ? 0.5 : 1.0) * f;
            }
            table[s] = (float)(4.0 * density * g * g / (System.Math.PI * U * U) * sum * ht);
        }
        return table;
    }
}
