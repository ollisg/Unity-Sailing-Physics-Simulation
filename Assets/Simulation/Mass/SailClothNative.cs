using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

/// <summary>
/// The two heavy loops of SailCloth as Burst-compiled jobs, with the same maths as the managed code in SailCloth:
///   - Substeps: the position-based solver (integrate, then distance constraints, every substep) that runs every physics step
///   - Draw: the drawn mesh (point normals, then a Phong-tessellated position and a normal for every fine vertex), which
///     runs every rendered frame so the cloth can be drawn between two physics steps
/// They run on the calling thread (Run), so there is no scheduling cost and nothing is left in flight.
/// Per particle data is copied in and out as plain arrays (a few hundred points: microseconds).
/// </summary>
public sealed class SailClothNative : System.IDisposable
{
    NativeArray<float3> _x, _xPrev, _acc, _force, _pinPrev, _pinNow;   // solver state (copied in/out each step)
    NativeArray<float> _invMass, _cRest, _cK;
    NativeArray<int> _cA, _cB;

    NativeArray<int> _tri, _fA, _fB, _fC;
    NativeArray<float> _fU, _fV, _fW;
    NativeArray<float3> _dx, _pNrm, _pos, _nrm;                          // drawn mesh work arrays

    public SailClothNative(int particleCount, int[] tri, int[] cA, int[] cB, float[] cRest, float[] cK, float[] invMass,
                           int[] fA, int[] fB, int[] fC, float[] fU, float[] fV, float[] fW)
    {
        const Allocator A = Allocator.Persistent;
        int n = particleCount;
        _x = new NativeArray<float3>(n, A); _xPrev = new NativeArray<float3>(n, A); _acc = new NativeArray<float3>(n, A);
        _force = new NativeArray<float3>(n, A); _pinPrev = new NativeArray<float3>(n, A); _pinNow = new NativeArray<float3>(n, A);
        _invMass = new NativeArray<float>(invMass, A);
        _cA = new NativeArray<int>(cA, A); _cB = new NativeArray<int>(cB, A);
        _cRest = new NativeArray<float>(cRest, A); _cK = new NativeArray<float>(cK, A);

        _tri = new NativeArray<int>(tri, A);
        _fA = new NativeArray<int>(fA, A); _fB = new NativeArray<int>(fB, A); _fC = new NativeArray<int>(fC, A);
        _fU = new NativeArray<float>(fU, A); _fV = new NativeArray<float>(fV, A); _fW = new NativeArray<float>(fW, A);
        _dx = new NativeArray<float3>(n, A); _pNrm = new NativeArray<float3>(n, A);
        _pos = new NativeArray<float3>(fA.Length, A); _nrm = new NativeArray<float3>(fA.Length, A);
    }

    public void Dispose()
    {
        Free(ref _x); Free(ref _xPrev); Free(ref _acc); Free(ref _force); Free(ref _pinPrev); Free(ref _pinNow);
        Free(ref _invMass); Free(ref _cRest); Free(ref _cK); Free(ref _cA); Free(ref _cB);
        Free(ref _tri); Free(ref _fA); Free(ref _fB); Free(ref _fC); Free(ref _fU); Free(ref _fV); Free(ref _fW);
        Free(ref _dx); Free(ref _pNrm); Free(ref _pos); Free(ref _nrm);
    }

    static void Free<T>(ref NativeArray<T> a) where T : struct { if (a.IsCreated) a.Dispose(); }

    static void CopyIn(NativeArray<float3> dst, Vector3[] src) => dst.Reinterpret<Vector3>().CopyFrom(src);
    static void CopyOut(Vector3[] dst, NativeArray<float3> src) => src.Reinterpret<Vector3>().CopyTo(dst);

    // ------------------------------------------------------------------ solver

    /// <summary>Runs all substeps of one physics step. x and xPrev come back updated; the other arrays are inputs.</summary>
    public void Substeps(Vector3[] x, Vector3[] xPrev, Vector3[] acc, Vector3[] force, Vector3[] pinPrev, Vector3[] pinNow,
                         int subs, int iterations, float h, float keep, float stretchStiffness, float bendStiffness)
    {
        CopyIn(_x, x); CopyIn(_xPrev, xPrev); CopyIn(_acc, acc); CopyIn(_force, force); CopyIn(_pinPrev, pinPrev); CopyIn(_pinNow, pinNow);
        new SubstepsJob
        {
            subs = subs, iterations = iterations, h = h, keep = keep, stretchStiffness = stretchStiffness, bendStiffness = bendStiffness,
            invMass = _invMass, pinPrev = _pinPrev, pinNow = _pinNow, acc = _acc, force = _force,
            cA = _cA, cB = _cB, cRest = _cRest, cK = _cK, x = _x, xPrev = _xPrev,
        }.Run();
        CopyOut(x, _x); CopyOut(xPrev, _xPrev);
    }

    // Strict: no fused multiply-adds or reordering, so the result is what the plain C# solver gives, step for step
    [BurstCompile(FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.High)]
    struct SubstepsJob : IJob
    {
        public int subs, iterations;
        public float h, keep, stretchStiffness, bendStiffness;
        [ReadOnly] public NativeArray<float> invMass, cRest, cK;
        [ReadOnly] public NativeArray<float3> pinPrev, pinNow, acc, force;
        [ReadOnly] public NativeArray<int> cA, cB;
        public NativeArray<float3> x, xPrev;

        public void Execute()
        {
            int n = x.Length;
            for (int s = 0; s < subs; s++)
            {
                float alpha = (s + 1f) / subs;
                for (int i = 0; i < n; i++)
                {
                    if (invMass[i] == 0f)   // pinned (every free particle has a positive inverse mass)
                    {
                        xPrev[i] = x[i];
                        x[i] = pinPrev[i] + (pinNow[i] - pinPrev[i]) * alpha;
                        continue;
                    }
                    float3 vel = (x[i] - xPrev[i]) * keep;
                    xPrev[i] = x[i];
                    x[i] = x[i] + (vel + (acc[i] + force[i] * invMass[i]) * (h * h));
                }

                for (int it = 0; it < iterations; it++)
                {
                    for (int k = 0; k < cA.Length; k++)
                    {
                        int a = cA[k], b = cB[k];
                        float wa = invMass[a], wb = invMass[b], w = wa + wb;
                        if (w <= 0f) continue;
                        float3 d = x[b] - x[a];
                        float len = math.length(d);
                        if (len < 1e-9f) continue;
                        float stiff = cK[k] == -1f ? stretchStiffness : bendStiffness;
                        if (stiff <= 0f) continue;
                        // bending pairs only resist folding (getting closer), not straightening
                        if (cK[k] == -2f && len >= cRest[k]) continue;
                        float3 corr = d * ((len - cRest[k]) / (len * w) * stiff);
                        x[a] = x[a] + corr * wa;
                        x[b] = x[b] - corr * wb;
                    }
                }
            }
        }
    }

    // ------------------------------------------------------------------ drawn mesh

    public NativeArray<Vector3> Positions => _pos.Reinterpret<Vector3>();
    public NativeArray<Vector3> Normals => _nrm.Reinterpret<Vector3>();

    /// <summary>Works out the drawn mesh (Positions and Normals, in sail mesh space) from the cloth points x (boat-root space).</summary>
    public void Draw(Vector3[] x, Matrix4x4 toLocal, float smoothing)
    {
        CopyIn(_dx, x);
        new NormalsJob { x = _dx, tri = _tri, pNrm = _pNrm }.Run();
        new VertexJob
        {
            x = _dx, pNrm = _pNrm, fA = _fA, fB = _fB, fC = _fC, fU = _fU, fV = _fV, fW = _fW,
            toLocal = toLocal, alpha = smoothing, pos = _pos, nrm = _nrm,
        }.Run(_pos.Length);
    }

    // Vector3.normalized: a vector shorter than 1e-5 becomes zero
    static float3 Norm(float3 v)
    {
        float m = math.length(v);
        return m > 1e-5f ? v / m : float3.zero;
    }

    [BurstCompile]
    struct NormalsJob : IJob
    {
        [ReadOnly] public NativeArray<float3> x;
        [ReadOnly] public NativeArray<int> tri;
        public NativeArray<float3> pNrm;

        public void Execute()
        {
            for (int i = 0; i < pNrm.Length; i++) pNrm[i] = float3.zero;
            for (int t = 0; t < tri.Length; t += 3)
            {
                int a = tri[t], b = tri[t + 1], c = tri[t + 2];
                float3 cr = math.cross(x[b] - x[a], x[c] - x[a]);   // area-weighted
                pNrm[a] = pNrm[a] + cr; pNrm[b] = pNrm[b] + cr; pNrm[c] = pNrm[c] + cr;
            }
            for (int i = 0; i < pNrm.Length; i++) pNrm[i] = Norm(pNrm[i]);
        }
    }

    // For every fine vertex a Phong tessellation point (the flat position pulled towards the tangent planes of the three
    // cloth points) and an interpolated normal. Shared edges only depend on their two end points, so neighbouring
    // triangles always meet without cracks.
    [BurstCompile]
    struct VertexJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float3> x, pNrm;
        [ReadOnly] public NativeArray<int> fA, fB, fC;
        [ReadOnly] public NativeArray<float> fU, fV, fW;
        public float4x4 toLocal;
        public float alpha;
        [WriteOnly] public NativeArray<float3> pos, nrm;

        public void Execute(int k)
        {
            int a = fA[k], b = fB[k], c = fC[k];
            float u = fU[k], v = fV[k], w = fW[k];
            float3 xa = x[a], xb = x[b], xc = x[c];
            float3 na = pNrm[a], nb = pNrm[b], nc = pNrm[c];
            float3 p = xa * u + xb * v + xc * w;
            if (alpha > 0f)
            {
                float3 pa = p - na * math.dot(p - xa, na);
                float3 pb = p - nb * math.dot(p - xb, nb);
                float3 pc = p - nc * math.dot(p - xc, nc);
                float3 q = pa * u + pb * v + pc * w;
                p = p + (q - p) * alpha;   // Vector3.LerpUnclamped(p, q, alpha)
            }
            pos[k] = math.transform(toLocal, p);
            nrm[k] = Norm(math.rotate(toLocal, na * u + nb * v + nc * w));
        }
    }
}
