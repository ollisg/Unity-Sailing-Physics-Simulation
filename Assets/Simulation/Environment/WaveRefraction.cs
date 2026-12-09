using System;
using System.Collections.Generic;

/// <summary>
/// Refraction of the sea's waves over a seabed: where each wave's crests are, which way it travels and how its height
/// changes because the crests bend (docs/seabed.md).
///
/// A wave's crests are lines of equal phase S. In water of depth h the crests are 2 pi / k(h) apart, k from the dispersion
/// relation w^2 = g k tanh(k h) with the wave's fixed frequency, so S obeys |grad S| = k(h) (the eikonal equation of
/// geometric optics). Entering from the open sea as a plane wave, the part of a crest in shallower water slows down and
/// the crest swings round to face the shallows. S is solved on a grid with the fast marching method (first arrival, so
/// behind an island the wave that wraps round its ends wins; diffraction is not modelled).
///
/// The wave travels along grad S. Where neighbouring rays spread apart the same energy covers a wider crest and the wave
/// gets lower; where they converge it gets higher: refraction factor Kr = sqrt(b0 / b) for ray spacing b, with
/// d(ln b)/ds = div n along the ray (n = unit direction). It is integrated along the rays in the order the front reached
/// each cell, limited to 0..MaxKr (a caustic would make it infinite), then lightly smoothed (chosen: stands in for the
/// diffraction that keeps real wave heights finite at a focus).
///
/// Pure C#, no Unity calls: runs on a worker thread.
/// </summary>
public sealed class WaveRefraction
{
    /// <summary>Largest refraction height factor (chosen; caustics are cut here and the breaking cap still applies).</summary>
    public const float MaxKr = 2.5f;
    /// <summary>Water shallower than this (m) counts as land: waves do not cross it.</summary>
    public const float LandDepth = 0.05f;

    public readonly int N;                 // grid nodes per side
    public readonly float X0, Z0, Dx, Dz;  // world XZ of node (0, 0) and node spacing (m)
    public readonly float[] Depth;         // m, N * N, row-major [j * N + i]
    public readonly float[] EdgeBlend;     // 0 at the grid's edge .. 1 inside the edge band

    public WaveRefraction(int n, float x0, float z0, float dx, float dz, float[] depth, float[] edgeBlend)
    {
        N = n; X0 = x0; Z0 = z0; Dx = dx; Dz = dz; Depth = depth; EdgeBlend = edgeBlend;
    }

    // ---------- k(h) / k0 as a function of k0 h (dispersion relation), tabulated once ----------
    const int RatioSteps = 2048;
    const float RatioMax = 12f;  // k0 h above this: deep water, ratio 1
    static float[] _ratio;

    static float KRatio(float x0)
    {
        if (x0 >= RatioMax) return 1f;
        if (_ratio == null)
        {
            var t = new float[RatioSteps + 1];
            for (int s = 0; s <= RatioSteps; s++)
            {
                double a = RatioMax * s / RatioSteps;
                if (a < 1e-9) { t[s] = float.PositiveInfinity; continue; }
                double x = a / Math.Sqrt(Math.Tanh(a));
                for (int it = 0; it < 8; it++) { double th = Math.Tanh(x); x -= (x * th - a) / (th + x * (1.0 - th * th)); }
                t[s] = (float)(x / a);
            }
            _ratio = t;
        }
        float u = x0 / RatioMax * RatioSteps;
        int k = (int)u;
        if (k <= 0)
        {
            // shallow-water limit: k h = sqrt(k0 h), ratio = 1 / sqrt(k0 h)
            return 1f / (float)Math.Sqrt(Math.Max(x0, 1e-9f));
        }
        float f = u - k;
        return _ratio[k] + (_ratio[k + 1] - _ratio[k]) * f;
    }

    /// <summary>One wave's result: per node (phase offset from the open-sea plane wave, local wavevector x, z, Kr).</summary>
    public float[] Solve(float k0, float dirX, float dirZ)
    {
        int nn = N * N;
        var S = new float[nn];
        var slow = new float[nn];
        var state = new byte[nn];   // 0 far, 1 trial, 2 known, 3 land
        var order = new int[nn];
        int nOrder = 0;
        var fixedSrc = new bool[nn];
        for (int c = 0; c < nn; c++)
        {
            S[c] = float.PositiveInfinity;
            float h = Depth[c];
            if (h <= LandDepth) { state[c] = 3; continue; }
            slow[c] = k0 * KRatio(k0 * h);
        }

        var heap = new MinHeap(nn / 4 + 16);
        // the open-sea plane wave enters through the edges it travels in through (the edge band is deep water)
        void Seed(int i, int j)
        {
            int c = j * N + i;
            if (state[c] == 3 || fixedSrc[c]) return;
            S[c] = k0 * (dirX * i * Dx + dirZ * j * Dz);
            fixedSrc[c] = true; state[c] = 1;
            heap.Push(S[c], c);
        }
        const float enter = 1e-3f;
        for (int t = 0; t < N; t++)
        {
            if (dirX > enter) Seed(0, t);
            if (dirX < -enter) Seed(N - 1, t);
            if (dirZ > enter) Seed(t, 0);
            if (dirZ < -enter) Seed(t, N - 1);
        }

        float idx2 = 1f / (Dx * Dx), idz2 = 1f / (Dz * Dz);
        while (heap.Count > 0)
        {
            heap.Pop(out float v, out int c);
            if (state[c] == 2 || v > S[c]) continue;
            state[c] = 2;
            order[nOrder++] = c;
            int i = c % N, j = c / N;
            if (i > 0) Relax(c - 1);
            if (i < N - 1) Relax(c + 1);
            if (j > 0) Relax(c - N);
            if (j < N - 1) Relax(c + N);
        }

        void Relax(int c)
        {
            if (state[c] >= 2 || fixedSrc[c]) return;
            int i = c % N, j = c / N;
            float a = float.PositiveInfinity, b = float.PositiveInfinity;
            if (i > 0 && state[c - 1] == 2) a = S[c - 1];
            if (i < N - 1 && state[c + 1] == 2) a = Math.Min(a, S[c + 1]);
            if (j > 0 && state[c - N] == 2) b = S[c - N];
            if (j < N - 1 && state[c + N] == 2) b = Math.Min(b, S[c + N]);
            float f = slow[c], T;
            if (float.IsInfinity(a) && float.IsInfinity(b)) return;
            if (float.IsInfinity(a)) T = b + f * Dz;
            else if (float.IsInfinity(b)) T = a + f * Dx;
            else
            {
                // (T - a)^2 / dx^2 + (T - b)^2 / dz^2 = f^2
                float A = idx2 + idz2, B = -2f * (a * idx2 + b * idz2), C = a * a * idx2 + b * b * idz2 - f * f;
                float disc = B * B - 4f * A * C;
                T = disc >= 0f ? (-B + (float)Math.Sqrt(disc)) / (2f * A) : float.NaN;
                if (float.IsNaN(T) || T < Math.Max(a, b)) T = Math.Min(a + f * Dx, b + f * Dz);
            }
            if (T < S[c]) { S[c] = T; state[c] = 1; heap.Push(T, c); }
        }

        // local wavevector = grad S, direction n = grad S / |grad S|
        var kx = new float[nn]; var kz = new float[nn];
        var nx = new float[nn]; var nz = new float[nn];
        bool Ok(int c) => state[c] == 2;
        for (int j = 0; j < N; j++)
        for (int i = 0; i < N; i++)
        {
            int c = j * N + i;
            if (!Ok(c)) { kx[c] = k0 * dirX; kz[c] = k0 * dirZ; nx[c] = dirX; nz[c] = dirZ; continue; }
            float gx = Grad(c, i, 1, N, Dx, i > 0 && Ok(c - 1), i < N - 1 && Ok(c + 1));
            float gz = Grad(c, j, N, N, Dz, j > 0 && Ok(c - N), j < N - 1 && Ok(c + N));
            if (float.IsNaN(gx)) gx = k0 * dirX;
            if (float.IsNaN(gz)) gz = k0 * dirZ;
            float len = (float)Math.Sqrt(gx * gx + gz * gz);
            if (len < 1e-6f) { nx[c] = dirX; nz[c] = dirZ; } else { nx[c] = gx / len; nz[c] = gz / len; }
            // length from the dispersion relation, direction from the phase: where the fronts from two sides of an island
            // meet, the phase has a kink and its finite-difference slope is not the local wavenumber
            kx[c] = nx[c] * slow[c]; kz[c] = nz[c] * slow[c];
        }

        float Grad(int c, int t, int step, int n, float d, bool lo, bool hi)
        {
            if (lo && hi) return (S[c + step] - S[c - step]) / (2f * d);
            if (hi) return (S[c + step] - S[c]) / d;
            if (lo) return (S[c] - S[c - step]) / d;
            return float.NaN;
        }

        // ray-tube spreading: L = ln(b / b0), dL/ds = div n, integrated in arrival order; Kr = exp(-L / 2)
        var L = new float[nn];
        float ds = Math.Min(Dx, Dz);
        for (int q = 0; q < nOrder; q++)
        {
            int c = order[q];
            if (fixedSrc[c]) { L[c] = 0f; continue; }
            int i = c % N, j = c / N;
            float dnx = (i > 0 && i < N - 1 && Ok(c - 1) && Ok(c + 1)) ? (nx[c + 1] - nx[c - 1]) / (2f * Dx) : 0f;
            float dnz = (j > 0 && j < N - 1 && Ok(c - N) && Ok(c + N)) ? (nz[c + N] - nz[c - N]) / (2f * Dz) : 0f;
            float div = dnx + dnz;
            // value one step back along the ray (bilinear over nodes the front has already passed)
            float pi = i - nx[c] * ds / Dx, pj = j - nz[c] * ds / Dz;
            float up = Upstream(pi, pj, c, out bool any);
            L[c] = (any ? up : 0f) + div * ds;
        }

        // (the node itself is skipped: its own value is what is being worked out)
        float Upstream(float pi, float pj, int self, out bool any)
        {
            int i0 = (int)Math.Floor(pi), j0 = (int)Math.Floor(pj);
            float fx = pi - i0, fz = pj - j0, sw = 0f, sv = 0f;
            for (int dj = 0; dj <= 1; dj++)
            for (int di = 0; di <= 1; di++)
            {
                int ii = i0 + di, jj = j0 + dj;
                if (ii < 0 || jj < 0 || ii >= N || jj >= N) continue;
                int c = jj * N + ii;
                if (state[c] != 2 || c == self) continue;
                float w = (di == 1 ? fx : 1f - fx) * (dj == 1 ? fz : 1f - fz);
                sw += w; sv += w * L[c];
            }
            any = sw > 1e-4f;
            return any ? sv / sw : 0f;
        }

        var kr = new float[nn];
        float lMin = -2f * (float)Math.Log(MaxKr);
        for (int c = 0; c < nn; c++)
            kr[c] = Ok(c) ? (float)Math.Exp(-0.5f * Math.Max(L[c], lMin)) : 0f;
        // light smoothing over water nodes (two passes, 3 x 3)
        var tmp = new float[nn];
        for (int pass = 0; pass < 2; pass++)
        {
            for (int j = 0; j < N; j++)
            for (int i = 0; i < N; i++)
            {
                int c = j * N + i;
                if (!Ok(c)) { tmp[c] = 0f; continue; }
                float s = 0f; int m = 0;
                for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    int ii = i + di, jj = j + dj;
                    if (ii < 0 || jj < 0 || ii >= N || jj >= N) continue;
                    int cc = jj * N + ii;
                    if (!Ok(cc)) continue;
                    s += kr[cc]; m++;
                }
                tmp[c] = s / m;
            }
            Array.Copy(tmp, kr, nn);
        }

        // pack, blending to the open-sea plane wave in the edge band
        var outp = new float[nn * 4];
        for (int j = 0; j < N; j++)
        for (int i = 0; i < N; i++)
        {
            int c = j * N + i;
            float e = EdgeBlend[c];
            float psi = Ok(c) ? S[c] - k0 * (dirX * i * Dx + dirZ * j * Dz) : 0f;
            float pkx = k0 * dirX + (kx[c] - k0 * dirX) * e;
            float pkz = k0 * dirZ + (kz[c] - k0 * dirZ) * e;
            float pkr = state[c] == 3 ? 0f : 1f + (Math.Min(kr[c], MaxKr) - 1f) * e;
            outp[c * 4] = psi * e; outp[c * 4 + 1] = pkx; outp[c * 4 + 2] = pkz; outp[c * 4 + 3] = pkr;
        }
        return outp;
    }

    /// <summary>Binary min-heap of (value, index); stale entries are skipped by the caller.</summary>
    sealed class MinHeap
    {
        float[] _v; int[] _i; public int Count;
        public MinHeap(int cap) { _v = new float[cap]; _i = new int[cap]; }
        public void Push(float v, int i)
        {
            if (Count == _v.Length) { Array.Resize(ref _v, Count * 2); Array.Resize(ref _i, Count * 2); }
            int k = Count++;
            while (k > 0)
            {
                int p = (k - 1) >> 1;
                if (_v[p] <= v) break;
                _v[k] = _v[p]; _i[k] = _i[p]; k = p;
            }
            _v[k] = v; _i[k] = i;
        }
        public void Pop(out float v, out int i)
        {
            v = _v[0]; i = _i[0];
            float lv = _v[--Count]; int li = _i[Count];
            int k = 0;
            while (true)
            {
                int a = 2 * k + 1;
                if (a >= Count) break;
                if (a + 1 < Count && _v[a + 1] < _v[a]) a++;
                if (_v[a] >= lv) break;
                _v[k] = _v[a]; _i[k] = _i[a]; k = a;
            }
            _v[k] = lv; _i[k] = li;
        }
    }
}
