using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Linear thin-ship theory for a hull, from its mesh alone (general hull model). A hull moving at speed U pushes the water
/// aside; the theory replaces the hull by a sheet of sources on its centre plane, of strength 2 U ∂y/∂x per area (y the
/// half-breadth), under a free surface that obeys the linear steady wave condition U² φ_xx + g φ_z = 0 (deep water, waves
/// only behind the hull). Two things come out of the same sources:
///
///   Wave-making resistance, Michell's integral (Michell 1898; form as in Tuck 1989):
///     R(U) = 4 ρ g² / (π U²) ∫₁^∞ |P + i Q|² λ² / √(λ² − 1) dλ,   P + i Q = ∫∫ ∂y/∂x e^{λ² k₀ z} e^{i λ k₀ x} dx dz,  k₀ = g/U²
///
///   Sinkage and trim: the pressure the flow puts on the hull, p = −ρ U φ_x, summed over the wet faces at rest, gives a
///   vertical force and a pitch moment. φ is split into the double-body flow (free surface as a rigid wall: the suction
///   that makes a hull sink at displacement speed; summed directly) and the free-surface part (the hull's own waves, which
///   put the stern in a trough at speed; as a Fourier integral, the wave pole taken as principal value plus the half
///   residue that sends the waves behind the hull). The free-surface part, in polar wavenumbers (κ, θ):
///     φ_x = (1/4π²) 2 Re ∫_{−π/2}^{π/2} dθ ∫₀^∞ κ dκ · (iκ cos θ) e^{iκ(x cos θ + y sin θ) + κz} · H(κ, θ) / (κ − k₀ sec²θ)
///     H = Σ sources q e^{κζ − iκ ξ cos θ}
///   Check: the same pressure along the hull should give back Michell's resistance (it is logged at start).
///
/// Theory, no fitted number. It assumes a thin hull (beam small against length; a dinghy is not), deep water, small
/// disturbances, the hull upright at its resting waterline, and no change of the flow with trim, sinkage or heel. The
/// half-breadths are cut from the mesh on a grid; tables against speed are worked out once, at start.
/// </summary>
public sealed class ThinShipHull
{
    readonly int _nx, _nz;
    readonly double _dx, _dz, _xmin, _zmin;
    readonly double[,] _fx;            // ∂y/∂X per cell (X forward)
    public string Summary { get; }
    /// <summary>Wetted area of the hull at rest (m²), from the cut.</summary>
    public float WetArea { get; }
    public bool Valid { get; }

    // wet faces at rest, binned (hull-local, X forward, S side, Z up from the waterline)
    readonly List<Vector3> _tPos = new List<Vector3>();
    readonly List<Vector3> _tNA = new List<Vector3>();   // Σ n A: (X, S, Z) components

    public ThinShipHull(Vector3[] verts, int[] tris, Vector3 fwd, Vector3 side, Vector3 up, float waterlineUp,
                        int cellsAlong = 160, int cellsDown = 20, bool closeEnds = false)
    {
        int nv = verts.Length;
        var X = new float[nv]; var S = new float[nv]; var Z = new float[nv];
        float xmin = float.MaxValue, xmax = float.MinValue, zmin = 0f;
        for (int i = 0; i < nv; i++)
        {
            X[i] = Vector3.Dot(verts[i], fwd); S[i] = Vector3.Dot(verts[i], side); Z[i] = Vector3.Dot(verts[i], up) - waterlineUp;
            if (Z[i] <= 0f) { xmin = Mathf.Min(xmin, X[i]); xmax = Mathf.Max(xmax, X[i]); zmin = Mathf.Min(zmin, Z[i]); }
        }
        _nx = cellsAlong; _nz = cellsDown;
        if (xmax <= xmin || zmin >= 0f) { Summary = "no hull below the waterline"; _fx = new double[1, 1]; return; }
        _xmin = xmin; _zmin = zmin;
        _dx = (xmax - xmin) / _nx; _dz = -zmin / _nz;

        // half-breadth y at node i (along X), cell-middle depth j: the mesh cut by the plane X = node
        var y = new double[_nx + 1, _nz];
        var segs = new List<Vector4>();
        double maxBeam = 0, vol = 0;
        for (int i = 0; i <= _nx; i++)
        {
            float xc = (float)(xmin + i * _dx);
            if (i == 0) xc += 1e-4f; else if (i == _nx) xc -= 1e-4f;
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
            for (int j = 0; j < _nz; j++)
            {
                float zm = (float)(zmin + (j + 0.5) * _dz);
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (var sg in segs)
                {
                    if ((sg.y - zm) * (sg.w - zm) > 0f || sg.y == sg.w) continue;
                    float s = sg.x + (sg.z - sg.x) * (zm - sg.y) / (sg.w - sg.y);
                    lo = Mathf.Min(lo, s); hi = Mathf.Max(hi, s);
                }
                y[i, j] = hi > lo ? 0.5 * (hi - lo) : 0.0;
                maxBeam = System.Math.Max(maxBeam, 2.0 * y[i, j]);
                vol += 2.0 * y[i, j] * _dz * _dx;
            }
        }
        // closeEnds: one more cell beyond each end where the half-breadth goes to zero, so a wet transom does not leave the
        // source sheet with a net outflow (water leaving the hull for ever). Tried with the trimmed tables on 2026-12-08
        // and not kept (docs/hydrodynamics.md, section 7). Off: the sheet ends at the transom (a dry transom).
        if (!closeEnds)
        {
            _fx = new double[_nx, _nz];
            for (int i = 0; i < _nx; i++) for (int j = 0; j < _nz; j++) _fx[i, j] = (y[i + 1, j] - y[i, j]) / _dx;
        }
        else
        {
        _nx += 2; _xmin -= _dx;
        _fx = new double[_nx, _nz];
        for (int j = 0; j < _nz; j++)
        {
            _fx[0, j] = (y[0, j] - 0.0) / _dx;                                    // stern closure
            for (int i = 1; i < _nx - 1; i++) _fx[i, j] = (y[i, j] - y[i - 1, j]) / _dx;
            _fx[_nx - 1, j] = (0.0 - y[_nx - 2, j]) / _dx;                        // bow closure
        }
        }

        // the wet faces at rest (below Z = 0), binned along and across the hull
        const int BX = 60, BS = 8;
        var nA = new Vector3[BX, BS]; var pc = new Vector3[BX, BS]; var aw = new float[BX, BS];
        float smax = 1e-3f; for (int i = 0; i < nv; i++) if (Z[i] <= 0f) smax = Mathf.Max(smax, Mathf.Abs(S[i]));
        var poly = new Vector3[4]; var tp = new Vector3[3];
        float wet = 0f;
        for (int t = 0; t < tris.Length; t += 3)
        {
            tp[0] = new Vector3(X[tris[t]], S[tris[t]], Z[tris[t]]);
            tp[1] = new Vector3(X[tris[t + 1]], S[tris[t + 1]], Z[tris[t + 1]]);
            tp[2] = new Vector3(X[tris[t + 2]], S[tris[t + 2]], Z[tris[t + 2]]);
            int np = 0;
            for (int k = 0; k < 3; k++)
            {
                Vector3 cur = tp[k], nxt = tp[(k + 1) % 3];
                bool cin = cur.z <= 0f, nin = nxt.z <= 0f;
                if (cin) poly[np++] = cur;
                if (cin != nin) poly[np++] = cur + (nxt - cur) * (cur.z / (cur.z - nxt.z));
            }
            for (int k = 1; k + 1 < np; k++)
            {
                Vector3 av = 0.5f * Vector3.Cross(poly[k] - poly[0], poly[k + 1] - poly[0]);
                float ar = av.magnitude; if (ar < 1e-10f) continue;
                Vector3 cen = (poly[0] + poly[k] + poly[k + 1]) / 3f;
                wet += ar;
                int bx = Mathf.Clamp((int)((cen.x - xmin) / (xmax - xmin) * BX), 0, BX - 1);
                int bs = Mathf.Clamp((int)((cen.y / smax * 0.5f + 0.5f) * BS), 0, BS - 1);
                nA[bx, bs] += av; pc[bx, bs] += cen * ar; aw[bx, bs] += ar;
            }
        }
        // the triangles' winding (and the axes' handedness) decide whether av points out of the hull. The wet surface and
        // the waterplane together close the volume, so their outward n A add to zero: the wet surface's sum points down
        Vector3 total = Vector3.zero; foreach (var v in nA) total += v;
        float sign = total.z <= 0f ? 1f : -1f;
        for (int bx = 0; bx < BX; bx++) for (int bs = 0; bs < BS; bs++)
            if (aw[bx, bs] > 0f) { _tPos.Add(pc[bx, bs] / aw[bx, bs]); _tNA.Add(nA[bx, bs] * sign); }

        Valid = true;
        WetArea = wet;
        Summary = $"cut on {_nx} x {_nz} cells: length {xmax - xmin:F2} m, depth {-zmin * 100f:F1} cm, largest beam {maxBeam:F2} m, " +
                  $"displaced volume {vol:F3} m³ (from the cut), {_tPos.Count} pressure panels";
    }

    /// <summary>The hull's vertices turned bow up by 'deg' about the point 'pivotUp' along 'up' (hull-local; the axes stay
    /// level, so the hull is trimmed against them).</summary>
    public static Vector3[] Trimmed(Vector3[] verts, Vector3 fwd, Vector3 side, Vector3 up, float pivotUp, float deg)
    {
        float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
        var o = new Vector3[verts.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            float X = Vector3.Dot(verts[i], fwd), S = Vector3.Dot(verts[i], side), Z = Vector3.Dot(verts[i], up) - pivotUp;
            o[i] = fwd * (X * c - Z * s) + side * S + up * (X * s + Z * c + pivotUp);
        }
        return o;
    }

    /// <summary>Volume (m³) of the closed mesh below the level plane at 'waterlineUp' along 'up'.</summary>
    public static float VolumeBelow(Vector3[] verts, int[] tris, Vector3 up, float waterlineUp)
    {
        double vol = 0;
        var poly = new Vector3[4]; var tp = new Vector3[3];
        Vector3 r = up * waterlineUp;
        for (int t = 0; t < tris.Length; t += 3)
        {
            tp[0] = verts[tris[t]]; tp[1] = verts[tris[t + 1]]; tp[2] = verts[tris[t + 2]];
            int np = 0;
            for (int k = 0; k < 3; k++)
            {
                Vector3 cur = tp[k], nxt = tp[(k + 1) % 3];
                float dc = Vector3.Dot(cur, up) - waterlineUp, dn = Vector3.Dot(nxt, up) - waterlineUp;
                if (dc <= 0f) poly[np++] = cur;
                if ((dc <= 0f) != (dn <= 0f)) poly[np++] = cur + (nxt - cur) * (dc / (dc - dn));
            }
            for (int k = 1; k + 1 < np; k++)
                vol += Vector3.Dot(poly[0] - r, Vector3.Cross(poly[k] - r, poly[k + 1] - r)) / 6.0;
        }
        return Mathf.Abs((float)vol);
    }

    /// <summary>The level waterline (along 'up') at which the mesh displaces 'volume'.</summary>
    public static float WaterlineFor(Vector3[] verts, int[] tris, Vector3 up, float volume)
    {
        float lo = float.MaxValue, hi = float.MinValue;
        foreach (var v in verts) { float h = Vector3.Dot(v, up); lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); }
        for (int i = 0; i < 40; i++)
        {
            float mid = 0.5f * (lo + hi);
            if (VolumeBelow(verts, tris, up, mid) < volume) lo = mid; else hi = mid;
        }
        return 0.5f * (lo + hi);
    }

    /// <summary>Michell's wave-making resistance (N) at each speed (m/s).</summary>
    public float[] Michell(float[] speeds, float density, float g)
    {
        var table = new float[speeds.Length];
        if (!Valid) return table;
        int nx = _nx, nz = _nz;
        var xe = new double[nx + 1]; for (int i = 0; i <= nx; i++) xe[i] = i * _dx;
        var ze = new double[nz + 1]; for (int j = 0; j <= nz; j++) ze[j] = _zmin + j * _dz;
        const int Nt = 500; const double LambdaMax = 25.0;
        double tmax = System.Math.Log(LambdaMax + System.Math.Sqrt(LambdaMax * LambdaMax - 1.0)), ht = tmax / Nt;
        var ez = new double[nz];
        for (int s = 0; s < speeds.Length; s++)
        {
            double U = speeds[s];
            if (U < 0.05) continue;
            double k0 = g / (U * U), sum = 0;
            for (int it = 0; it <= Nt; it++)
            {
                double lam = System.Math.Cosh(it * ht), a = lam * lam * k0, b = lam * k0;
                for (int j = 0; j < nz; j++) ez[j] = (System.Math.Exp(a * ze[j + 1]) - System.Math.Exp(a * ze[j])) / a;
                double P = 0, Q = 0, sinPrev = 0, cosPrev = 1;
                for (int i = 0; i < nx; i++)
                {
                    double col = 0;
                    for (int j = 0; j < nz; j++) col += _fx[i, j] * ez[j];
                    double th = b * xe[i + 1], sn = System.Math.Sin(th), cs = System.Math.Cos(th);
                    P += col * (sn - sinPrev) / b;           // ∫ e^{ibx} dx over the cell = (e^{ibx₂} − e^{ibx₁}) / (ib)
                    Q += col * -(cs - cosPrev) / b;
                    sinPrev = sn; cosPrev = cs;
                }
                sum += (it == 0 || it == Nt ? 0.5 : 1.0) * lam * lam * (P * P + Q * Q);     // dλ / √(λ² − 1) = dt
            }
            table[s] = (float)(4.0 * density * g * g / (System.Math.PI * U * U) * sum * ht);
        }
        return table;
    }

    /// <summary>The flow's pressure on the wet hull at each speed (m/s): vertical force (N, + up), bow-up pitch moment about
    /// the hull's origin (N·m; X forward, Z up from the waterline), and the force along the hull (N, + forward; a check:
    /// minus Michell's resistance). Also the same three with the free surface as a rigid wall (double body).</summary>
    public void Pressure(float[] speeds, float density, float g, out float[] lift, out float[] pitch, out float[] along,
                         out float[] liftRigid, out float[] pitchRigid, float refX = 0f, float refZ = 0f)
    {
        int ns = speeds.Length;
        lift = new float[ns]; pitch = new float[ns]; along = new float[ns]; liftRigid = new float[ns]; pitchRigid = new float[ns];
        if (!Valid) return;

        // sources per unit speed, in stream coordinates x = −X (the water flows towards +x, from bow to stern), coarser
        // than the half-breadth grid: every 2 x 2 cells
        int cx = Mathf.Max(1, _nx / 80), cz = Mathf.Max(1, _nz / 10);
        int mx = _nx / cx, mz = _nz / cz;
        var sx = new double[mx]; var sz = new double[mz]; var q = new double[mx, mz];
        double ddx = _dx * cx, ddz = _dz * cz;
        for (int i = 0; i < mx; i++) sx[i] = -(_xmin + (i + 0.5) * ddx);
        for (int j = 0; j < mz; j++) sz[j] = _zmin + (j + 0.5) * ddz;
        for (int i = 0; i < mx; i++) for (int j = 0; j < mz; j++)
        {
            double f = 0; for (int a = 0; a < cx; a++) for (int b = 0; b < cz; b++) f += _fx[i * cx + a, j * cz + b];
            f /= cx * cz;
            q[i, j] = 2.0 * -f * ddx * ddz;             // flux of the source per unit U: 2 ∂y/∂x dA, with ∂/∂x = −∂/∂X
        }

        // weights of the three sums (per panel): f = ρ U² φ_x1 (n A)
        int nt = _tPos.Count;
        var tx = new double[nt]; var ty = new double[nt]; var tz = new double[nt];
        var wZ = new double[nt]; var wM = new double[nt]; var wX = new double[nt];
        for (int t = 0; t < nt; t++)
        {
            Vector3 p = _tPos[t], na = _tNA[t];
            tx[t] = -p.x; ty[t] = p.y; tz[t] = Mathf.Min(p.z, 0f);
            wZ[t] = na.z; wX[t] = na.x;
            wM[t] = (p.x - refX) * na.z - (p.z - refZ) * na.x;   // bow-up moment about (refX, refZ): X f_Z − Z f_X
        }

        // ---- double body (rigid wall): direct sum of the sources and their images above the surface
        double eps2 = 0.25 * (ddx * ddx + ddz * ddz);
        double dbZ = 0, dbM = 0, dbX = 0;
        for (int t = 0; t < nt; t++)
        {
            double phx = 0;
            for (int i = 0; i < mx; i++)
                for (int j = 0; j < mz; j++)
                {
                    double rx = tx[t] - sx[i], ry = ty[t], rz1 = tz[t] - sz[j], rz2 = tz[t] + sz[j];
                    double r1 = rx * rx + ry * ry + rz1 * rz1 + eps2, r2 = rx * rx + ry * ry + rz2 * rz2 + eps2;
                    phx += q[i, j] * rx * (1.0 / (r1 * System.Math.Sqrt(r1)) + 1.0 / (r2 * System.Math.Sqrt(r2)));
                }
            phx /= 4.0 * System.Math.PI;
            dbZ += phx * wZ[t]; dbM += phx * wM[t]; dbX += phx * wX[t];
        }

        // ---- free-surface part: H(κ, θ) and the panels' transforms on one grid, then the wave pole per speed
        const int Nk = 600, Nth = 120;
        double kmax = System.Math.Min(System.Math.PI / ddx, 150.0), dk = kmax / Nk, dth = System.Math.PI / Nth;
        var Hre = new double[Nk + 1, Nth]; var Him = new double[Nk + 1, Nth];
        var TZr = new double[Nk + 1, Nth]; var TZi = new double[Nk + 1, Nth];
        var TMr = new double[Nk + 1, Nth]; var TMi = new double[Nk + 1, Nth];
        var TXr = new double[Nk + 1, Nth]; var TXi = new double[Nk + 1, Nth];
        var col = new double[mx]; var ezt = new double[nt];
        for (int ik = 1; ik <= Nk; ik++)
        {
            double k = ik * dk;
            for (int i = 0; i < mx; i++) { double s = 0; for (int j = 0; j < mz; j++) s += q[i, j] * System.Math.Exp(k * sz[j]); col[i] = s; }
            for (int t = 0; t < nt; t++) ezt[t] = System.Math.Exp(k * tz[t]);
            for (int it = 0; it < Nth; it++)
            {
                double th = -0.5 * System.Math.PI + (it + 0.5) * dth, c = System.Math.Cos(th), sn = System.Math.Sin(th);
                double hr = 0, hi = 0;
                for (int i = 0; i < mx; i++) { double a = -k * c * sx[i]; hr += col[i] * System.Math.Cos(a); hi += col[i] * System.Math.Sin(a); }
                Hre[ik, it] = hr; Him[ik, it] = hi;
                // T = Σ w (iκc) e^{iκ(cx + sy)} e^{κz}
                double zr = 0, zi = 0, mr = 0, mi = 0, xr = 0, xi = 0;
                for (int t = 0; t < nt; t++)
                {
                    double a = k * (c * tx[t] + sn * ty[t]), e = ezt[t];
                    double er = -k * c * e * System.Math.Sin(a), ei = k * c * e * System.Math.Cos(a);   // iκc e^{ia} e
                    zr += wZ[t] * er; zi += wZ[t] * ei; mr += wM[t] * er; mi += wM[t] * ei; xr += wX[t] * er; xi += wX[t] * ei;
                }
                TZr[ik, it] = zr; TZi[ik, it] = zi; TMr[ik, it] = mr; TMi[ik, it] = mi; TXr[ik, it] = xr; TXi[ik, it] = xi;
            }
        }

        var gr = new double[Nk + 1]; var gi = new double[Nk + 1];
        for (int s = 0; s < ns; s++)
        {
            double U = speeds[s];
            if (U < 0.05) continue;
            double k0 = g / (U * U);
            double outZ = 0, outM = 0, outX = 0;
            for (int w = 0; w < 3; w++)
            {
                var Tr = w == 0 ? TZr : w == 1 ? TMr : TXr; var Ti = w == 0 ? TZi : w == 1 ? TMi : TXi;
                double total = 0;
                for (int it = 0; it < Nth; it++)
                {
                    double th = -0.5 * System.Math.PI + (it + 0.5) * dth, c = System.Math.Cos(th);
                    double kp = k0 / (c * c);
                    // G = κ T H
                    for (int ik = 0; ik <= Nk; ik++)
                    {
                        double k = ik * dk;
                        gr[ik] = k * (Tr[ik, it] * Hre[ik, it] - Ti[ik, it] * Him[ik, it]);
                        gi[ik] = k * (Tr[ik, it] * Him[ik, it] + Ti[ik, it] * Hre[ik, it]);
                    }
                    double re;
                    if (kp < kmax - dk)
                    {
                        double u = kp / dk; int i0 = (int)u; double f = u - i0;
                        double gpr = gr[i0] * (1 - f) + gr[i0 + 1] * f, gpi = gi[i0] * (1 - f) + gi[i0 + 1] * f;
                        double pv = 0;
                        for (int ik = 0; ik <= Nk; ik++)
                        {
                            double d = ik * dk - kp;
                            if (System.Math.Abs(d) < 1e-9) continue;
                            pv += (ik == 0 || ik == Nk ? 0.5 : 1.0) * (gr[ik] - gpr) / d * dk;
                        }
                        pv += gpr * System.Math.Log((kmax - kp) / kp);
                        // + iπ G(κp): the wave pole, waves behind the hull; only the real part is kept
                        re = pv - System.Math.PI * gpi;
                    }
                    else
                    {
                        re = 0;
                        for (int ik = 0; ik <= Nk; ik++) re += (ik == 0 || ik == Nk ? 0.5 : 1.0) * gr[ik] / (ik * dk - kp) * dk;
                    }
                    total += re * dth;
                }
                double phSum = 2.0 * total / (4.0 * System.Math.PI * System.Math.PI);
                if (w == 0) outZ = phSum; else if (w == 1) outM = phSum; else outX = phSum;
            }
            double scale = density * U * U;
            lift[s] = (float)(scale * (dbZ + outZ)); pitch[s] = (float)(scale * (dbM + outM)); along[s] = (float)(scale * (dbX + outX));
            liftRigid[s] = (float)(scale * dbZ); pitchRigid[s] = (float)(scale * dbM);
        }
    }
}
