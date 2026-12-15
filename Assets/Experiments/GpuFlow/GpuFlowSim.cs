using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>
/// Experiment: a lattice Boltzmann water tank on the graphics chip (GpuFlow.compute), a hull held still in it and the
/// water flowing past along +x, as in the OpenFOAM cases (tools/openfoam): half model (or whole with Full), bow at low x, z up
/// from the still water level, y = 0 the hull's centre plane. Not part of the sailing sim (docs/gpu-flow.md).
/// </summary>
public sealed class GpuFlowSim : IDisposable
{
    public const float WaterDensity = 999.1f, Gravity = 9.81f;
    const uint Fluid = 0, Interface = 1, Gas = 2, Solid = 3;

    public readonly int Nx, Ny, Nz, Kw, N;
    public readonly float Dx, Dt, Speed, X0, Z0;
    // Full (2026-12-15): the whole hull in a tank across both sides, y from Y0 = -width to +width (+y = starboard, the bow at
    // low x), so heel and leeway are possible. Otherwise the half model: y from 0, mirrored at the centre plane.
    public readonly bool Full;
    public readonly float Y0;
    float Halves => Full ? 1f : 2f;
    float Yc(int j) => Y0 + (j + 0.5f) * Dx;                                  // cell centre across the tank
    float Gy(float y) => (Full ? y - Y0 : Mathf.Abs(y)) / Dx;                 // across the tank in cells, from the edge
    public readonly int SolidCells, BoundaryCells;
    public int Steps { get; private set; }
    public float Time => Steps * Dt;

    readonly ComputeShader _cs;
    readonly Vector3[][] _tris;           // outward wound, half hull
    readonly ComputeBuffer[] _f = new ComputeBuffer[2], _flags = new ComputeBuffer[2], _mass = new ComputeBuffer[2],
                             _vel = new ComputeBuffer[2], _mark = new ComputeBuffer[3];
    readonly ComputeBuffer _excess, _boundaryIndex, _qLink, _wallNormal;
    readonly int _kStream, _kCancel, _kNeighbours, _kConvert, _kDistribute;
    int _cur;                              // which of the pairs holds the present state

    // readback
    readonly uint[] _flagData; readonly float[] _massData; readonly Vector4[] _velData;

    static readonly Vector3Int[] E =
    {
        new(0,0,0), new(1,0,0), new(-1,0,0), new(0,1,0), new(0,-1,0), new(0,0,1), new(0,0,-1),
        new(1,1,0), new(-1,-1,0), new(1,0,1), new(-1,0,-1), new(0,1,1), new(0,-1,-1),
        new(1,-1,0), new(-1,1,0), new(1,0,-1), new(-1,0,1), new(0,1,-1), new(0,-1,1)
    };

    public struct Setup
    {
        public float dx, speed, latticeSpeed, xMin, xMax, width, depth, air, smagorinsky;
        public Vector3 spongeMetres;      // inlet, outlet, far side
        public float spongeStrength;
        public float slip, blocky;
        public bool full;
    }

    public float VoxelVolume;               // m3 of hull cells below the still level (both halves)
    public float ThinShare;                 // % of the wet skin with less than a cell of hull behind it
    public const int Bins = 22;             // the hull's force along its length, 0.25 m bins from x = -2.75
    public Vector3 Pivot;                  // the pitching moment is taken about this point

    public GpuFlowSim(ComputeShader shader, Setup s, Vector3[][] hull, GpuFlowSim from = null)
    {
        _cs = shader;
        _tris = hull;
        Dx = s.dx;
        Speed = s.speed;
        // the step: the flow crosses latticeSpeed of a cell (still water: as if at 3 m/s)
        Dt = s.latticeSpeed * Dx / Mathf.Max(s.speed, 3f);
        Nx = Mathf.RoundToInt((s.xMax - s.xMin) / Dx / 8f) * 8;
        Full = s.full;
        Ny = Mathf.RoundToInt((Full ? 2f : 1f) * s.width / Dx / 8f) * 8;
        Y0 = Full ? -0.5f * Ny * Dx : 0f;
        Kw = Mathf.RoundToInt(s.depth / Dx);
        Nz = Mathf.CeilToInt((Kw + 1 + s.air / Dx) / 4f) * 4;
        N = Nx * Ny * Nz;
        X0 = s.xMin;
        Z0 = -(Kw + 0.5f) * Dx;           // layer Kw has its centres on z = 0

        var flags = new uint[N];
        var mass = new float[N];
        float g = Gravity * Dt * Dt / Dx;
        for (int k = 0; k < Nz; k++)
        {
            uint type = k < Kw ? Fluid : k == Kw ? Interface : Gas;
            float m = k < Kw ? Mathf.Exp(3f * g * (Kw - k)) : k == Kw ? 0.5f : 0f;
            for (int j = 0; j < Ny; j++)
                for (int i = 0; i < Nx; i++)
                {
                    int c = i + Nx * (j + Ny * k);
                    flags[c] = type;
                    mass[c] = m;
                }
        }

        var start = new Vector4[N];
        for (int k = 0; k < Nz; k++)
            for (int c = Nx * Ny * k; c < Nx * Ny * (k + 1); c++)
                start[c] = new Vector4(flags[c] == Gas ? 0f : s.speed * Dt / Dx, 0f, 0f, Mathf.Exp(3f * g * Mathf.Max(0, Kw - k)) - 1f);
        if (from != null) TakeOver(from, g, flags, mass, start);

        SolidCells = Voxelise(flags, mass);
        if (from != null) CloseSurface(flags, mass, start);
        else
            for (int c = 0; c < N; c++)                 // inside the hull the water starts at rest
                if (flags[c] == Solid) start[c] = new Vector4(0f, 0f, 0f, start[c].w);
        var index = new int[N];
        for (int c = 0; c < N; c++) index[c] = -1;
        var normals = new List<Vector4>();
        var q = WallDistances(flags, index, normals);
        BoundaryCells = q.Count / 19;
        for (int k = 0; k <= Kw; k++)                           // the layer at k = Kw is cut by the water level
            for (int c = Nx * Ny * k; c < Nx * Ny * (k + 1); c++)
                if (flags[c] == Solid) VoxelVolume += Halves * (k < Kw ? 1f : 0.5f) * Dx * Dx * Dx;
        ThinShare = UnbackedShare(flags);

        for (int b = 0; b < 2; b++)
        {
            _f[b] = new ComputeBuffer(19 * N, 4);
            _flags[b] = new ComputeBuffer(N, 4);
            _mass[b] = new ComputeBuffer(N, 4);
            _vel[b] = new ComputeBuffer(N, 16);
        }
        for (int b = 0; b < 3; b++) _mark[b] = new ComputeBuffer(N, 4);
        _excess = new ComputeBuffer(N, 4);
        _boundaryIndex = new ComputeBuffer(N, 4);
        _qLink = new ComputeBuffer(Mathf.Max(q.Count, 19), 4);
        _boundaryIndex.SetData(index);
        if (q.Count > 0) _qLink.SetData(q);
        _wallNormal = new ComputeBuffer(Mathf.Max(BoundaryCells, 1), 16);
        if (normals.Count > 0) _wallNormal.SetData(normals);
        _flagData = flags; _massData = mass; _velData = new Vector4[N];

        _kStream = _cs.FindKernel("StreamCollide");
        _kCancel = _cs.FindKernel("CancelGas");
        _kNeighbours = _cs.FindKernel("Neighbours");
        _kConvert = _cs.FindKernel("Convert");
        _kDistribute = _cs.FindKernel("Distribute");

        float nu = 1.14e-6f * Dt / (Dx * Dx);          // water, 15 C, in lattice units
        _cs.SetInts("_Dim", Nx, Ny, Nz, Kw);
        _cs.SetInt("_Full", Full ? 1 : 0);
        _cs.SetInt("_N", N);
        _cs.SetFloat("_Slip", s.slip);
        _cs.SetFloat("_Blocky", s.blocky);
        _cs.SetInts("_VentLo", 0, 0, 0, 0);
        _cs.SetInts("_VentHi", -1, -1, -1, 0);
        _cs.SetVector("_Flow", new Vector4(s.speed * Dt / Dx, g, 0.5f + 3f * nu, s.smagorinsky * s.smagorinsky));
        _cs.SetVector("_Sponge", new Vector4(s.spongeMetres.x / Dx, s.spongeMetres.y / Dx, s.spongeMetres.z / Dx, s.spongeStrength));

        int init = _cs.FindKernel("Init");
        _flags[1].SetData(flags);
        _mass[1].SetData(mass);
        _cs.SetBuffer(init, "flagsIn", _flags[1]);
        _cs.SetBuffer(init, "massIn", _mass[1]);
        _cs.SetBuffer(init, "fOut", _f[0]);
        _vel[1].SetData(start);
        _cs.SetBuffer(init, "velIn", _vel[1]);
        _cs.SetBuffer(init, "velOut", _vel[0]);
        _cs.SetBuffer(init, "flagsOut", _flags[0]);
        _cs.SetBuffer(init, "massOut", _mass[0]);
        Dispatch(init);
    }

    void Dispatch(int kernel) => _cs.Dispatch(kernel, Nx / 8, Ny / 8, Nz / 4);

    public void Step(int count)
    {
        for (int s = 0; s < count; s++)
        {
            int a = _cur, b = 1 - _cur;
            _cs.SetBuffer(_kStream, "fIn", _f[a]);
            _cs.SetBuffer(_kStream, "fOut", _f[b]);
            _cs.SetBuffer(_kStream, "flagsIn", _flags[a]);
            _cs.SetBuffer(_kStream, "massIn", _mass[a]);
            _cs.SetBuffer(_kStream, "massOut", _mass[b]);
            _cs.SetBuffer(_kStream, "velIn", _vel[a]);
            _cs.SetBuffer(_kStream, "velOut", _vel[b]);
            _cs.SetBuffer(_kStream, "markOut", _mark[0]);
            _cs.SetBuffer(_kStream, "boundaryIndex", _boundaryIndex);
            _cs.SetBuffer(_kStream, "qLink", _qLink);
            _cs.SetBuffer(_kStream, "wallNormal", _wallNormal);
            Dispatch(_kStream);

            _cs.SetBuffer(_kCancel, "markIn", _mark[0]);
            _cs.SetBuffer(_kCancel, "markOut", _mark[1]);
            Dispatch(_kCancel);

            _cs.SetBuffer(_kNeighbours, "markIn", _mark[1]);
            _cs.SetBuffer(_kNeighbours, "flagsIn", _flags[a]);
            _cs.SetBuffer(_kNeighbours, "markOut", _mark[2]);
            Dispatch(_kNeighbours);

            _cs.SetBuffer(_kConvert, "markIn", _mark[2]);
            _cs.SetBuffer(_kConvert, "flagsIn", _flags[a]);
            _cs.SetBuffer(_kConvert, "flagsOut", _flags[b]);
            _cs.SetBuffer(_kConvert, "massOut", _mass[b]);
            _cs.SetBuffer(_kConvert, "velOut", _vel[b]);
            _cs.SetBuffer(_kConvert, "fOut", _f[b]);
            _cs.SetBuffer(_kConvert, "excessOut", _excess);
            Dispatch(_kConvert);

            _cs.SetBuffer(_kDistribute, "flagsOut", _flags[b]);
            _cs.SetBuffer(_kDistribute, "massOut", _mass[b]);
            _cs.SetBuffer(_kDistribute, "excessIn", _excess);
            Dispatch(_kDistribute);
            _cur = b;
            Steps++;
        }
    }

    readonly uint[] _one = new uint[1];

    /// <summary>Waits until the graphics chip has done the steps asked for.</summary>
    public void Sync() => _flags[_cur].GetData(_one, 0, 0, 1);

    /// <summary>Waits for the graphics chip and copies the present state back.</summary>
    public void Read()
    {
        _flags[_cur].GetData(_flagData);
        _mass[_cur].GetData(_massData);
        _vel[_cur].GetData(_velData);
    }

    public struct State
    {
        public Vector3 force;          // pressure force on the whole hull (N), x downstream, z up; pressure carried to
                                       // the hull's surface from 1.2 and 2.4 cells out
        public Vector3 near;           // the same with the pressure simply as read 1.2 cells out
        public float[] binFx, binFz;   // the pressure force on each 0.25 m of the hull's length (N)
        public float moment;           // bow-up pitching moment of the pressure about Pivot (Nm)
        public float yaw, roll;        // full width only, about Pivot (Nm): yaw + turns the bow to port, roll + lifts the starboard side
        public double waterMass;       // kg in the half tank
        public float maxSpeed;         // m/s
        public string fastest;         // where that cell is and what is round it
        public int surfaceCells;
        public float drySharePercent;   // hull area below the still level that no water was found beside
        public float pressureErrorPa;   // mean of (read - still water's) over the wet area below the level
    }

    /// <summary>
    /// Pressure force from the last Read: the gauge pressure outside each piece of the hull, carried to its surface with
    /// the water's weight, times the piece's area (the mesh itself, not the cubes). Dry pieces count nothing. There is no
    /// friction in it.
    /// </summary>
    public State Measure()
    {
        var st = new State();
        float toPascal = WaterDensity * (Dx / Dt) * (Dx / Dt) / 3f;
        var bx = new double[Bins]; var bz = new double[Bins];
        double fx = 0, fy = 0, fz = 0, sx = 0, sy = 0, sz = 0, moment = 0, yaw = 0, roll = 0, dryArea = 0, wetArea = 0, error = 0;
        foreach (var t in _tris)
        {
            Vector3 cross = Vector3.Cross(t[1] - t[0], t[2] - t[0]);
            float area = 0.5f * cross.magnitude;
            if (area < 1e-10f) continue;
            Vector3 n = cross / (2f * area);
            float longest = Mathf.Max((t[1] - t[0]).magnitude, (t[2] - t[1]).magnitude, (t[0] - t[2]).magnitude);
            int m = Mathf.Clamp(Mathf.CeilToInt(longest / Dx), 1, 96);
            float piece = area / (m * m);
            for (int a = 0; a < m; a++)
                for (int b = 0; b < m - a; b++)
                    for (int half = 0; half < (b < m - a - 1 ? 2 : 1); half++)
                    {
                        float u = (a + (half == 0 ? 1f : 2f) / 3f) / m, v = (b + (half == 0 ? 1f : 2f) / 3f) / m;
                        Vector3 p = t[0] + (t[1] - t[0]) * u + (t[2] - t[0]) * v;
                        if (!Sample(p, n, 1.2f * Dx, toPascal, out float pressure, out bool air)) { if (p.z < 0f) dryArea += piece; continue; }
                        float atSkin = Sample(p, n, 2.4f * Dx, toPascal, out float farther, out _) ? 2f * pressure - farther : pressure;
                        if ((p.z > 0f || air) && atSkin < 0f) atSkin = 0f;
                        sx -= atSkin * piece * n.x; sy -= atSkin * piece * n.y; sz -= atSkin * piece * n.z;
                        int bin = Mathf.Clamp(Mathf.FloorToInt((p.x + 2.75f) / 0.25f), 0, Bins - 1);
                        bx[bin] -= Halves * atSkin * piece * n.x; bz[bin] -= Halves * atSkin * piece * n.z;
                        Vector3 r = p - Pivot, push = -atSkin * piece * n;
                        moment -= atSkin * piece * (r.z * n.x - r.x * n.z);
                        yaw += r.x * push.y - r.y * push.x;
                        roll += r.y * push.z - r.z * push.y;
                        if (p.z < 0f) { wetArea += piece; error += (pressure + WaterDensity * Gravity * p.z) * piece; }
                        double f = -pressure * piece;
                        fx += f * n.x; fy += f * n.y; fz += f * n.z;
                    }
        }
        // the mirrored half: y, yaw and roll cancel
        st.near = new Vector3((float)(Halves * fx), Full ? (float)fy : 0f, (float)(Halves * fz));
        st.force = new Vector3((float)(Halves * sx), Full ? (float)sy : 0f, (float)(Halves * sz));
        st.moment = (float)(Halves * moment);
        st.yaw = Full ? (float)yaw : 0f; st.roll = Full ? (float)roll : 0f;
        st.binFx = System.Array.ConvertAll(bx, v => (float)v);
        st.binFz = System.Array.ConvertAll(bz, v => (float)v);
        st.drySharePercent = (float)(100 * dryArea / System.Math.Max(dryArea + wetArea, 1e-9));
        st.pressureErrorPa = (float)(error / System.Math.Max(wetArea, 1e-9));

        float cell = WaterDensity * Dx * Dx * Dx, toSpeed = Dx / Dt;
        int fast = -1;
        for (int c = 0; c < N; c++)
        {
            uint type = _flagData[c];
            if (type == Gas || type == Solid) continue;
            st.waterMass += _massData[c] * cell;
            if (type == Interface) st.surfaceCells++;
            Vector4 v = _velData[c];
            float s = new Vector3(v.x, v.y, v.z).magnitude * toSpeed;
            if (s > st.maxSpeed || float.IsNaN(s)) { st.maxSpeed = s; fast = c; }
        }
        if (fast >= 0) st.fastest = Around(fast);
        return st;
    }

    // share of the hull's wet skin (%) with no hull cell a whole cell behind it: parts thinner than about a cell
    float UnbackedShare(uint[] flags)
    {
        double wet = 0, thin = 0;
        foreach (var t in _tris)
        {
            Vector3 cross = Vector3.Cross(t[1] - t[0], t[2] - t[0]);
            float area = 0.5f * cross.magnitude;
            if (area < 1e-10f) continue;
            Vector3 n = cross / (2f * area);
            float longest = Mathf.Max((t[1] - t[0]).magnitude, (t[2] - t[1]).magnitude, (t[0] - t[2]).magnitude);
            int m = Mathf.Clamp(Mathf.CeilToInt(longest / Dx), 1, 96);
            float piece = area / (m * m);
            for (int a = 0; a < m; a++)
                for (int b = 0; b < m - a; b++)
                {
                    Vector3 p = t[0] + (t[1] - t[0]) * ((a + 1f / 3f) / m) + (t[2] - t[0]) * ((b + 1f / 3f) / m);
                    if (p.z >= 0f) continue;
                    wet += piece;
                    Vector3 inside = p - n * Dx;
                    int i = Mathf.FloorToInt((inside.x - X0) / Dx), j = Mathf.FloorToInt(Gy(inside.y)), k = Mathf.FloorToInt((inside.z - Z0) / Dx);
                    if (i >= 0 && i < Nx && j >= 0 && j < Ny && k >= 0 && k < Nz && flags[i + Nx * (j + Ny * k)] == Solid) continue;
                    thin += piece;
                }
        }
        return (float)(100 * thin / System.Math.Max(wet, 1e-9));
    }

    string Around(int c)
    {
        int i = c % Nx, j = c / Nx % Ny, k = c / (Nx * Ny);
        var count = new int[4];
        for (int d = 1; d < 19; d++)
        {
            int a = i + E[d].x, b = Mathf.Clamp(j + E[d].y, 0, Ny - 1), e = Mathf.Max(k + E[d].z, 0);
            if (a >= 0 && a < Nx && e < Nz) count[_flagData[a + Nx * (b + Ny * e)]]++;
        }
        Vector4 v = _velData[c];
        return string.Format(CultureInfo.InvariantCulture,
            "x {0:F2} y {1:F2} z {2:F3} m, {3} cell, fill {4:F2}, density-1 {5:F3}, neighbours: {6} water {7} surface {8} air {9} hull",
            X0 + (i + 0.5f) * Dx, Yc(j), Z0 + (k + 0.5f) * Dx, _flagData[c] == Fluid ? "water" : "surface",
            _massData[c] / (1f + v.w), v.w, count[0], count[1], count[2], count[3]);
    }

    bool Sample(Vector3 point, Vector3 normal, float away, float toPascal, out float pressure, out bool air)
    {
        air = false;
        Vector3 s = point + normal * away;
        float gx = (s.x - X0) / Dx - 0.5f, gy = Gy(s.y) - 0.5f, gz = (s.z - Z0) / Dx - 0.5f;
        int i0 = Mathf.FloorToInt(gx), j0 = Mathf.FloorToInt(gy), k0 = Mathf.FloorToInt(gz);
        float sum = 0f, weight = 0f;
        for (int d = 0; d < 8; d++)
        {
            int i = i0 + (d & 1), j = Full ? j0 + ((d >> 1) & 1) : Mathf.Max(j0 + ((d >> 1) & 1), 0), k = k0 + ((d >> 2) & 1);
            if (i < 0 || i >= Nx || j < 0 || j >= Ny || k < 0 || k >= Nz) continue;
            int c = i + Nx * (j + Ny * k);
            uint type = _flagData[c];
            if (type == Gas) air = true;
            if (type == Gas || type == Solid) continue;
            float w = (1f - Mathf.Abs(gx - i)) * (1f - Mathf.Abs(gy - (j0 + ((d >> 1) & 1)))) * (1f - Mathf.Abs(gz - k));
            if (type == Interface) w *= Mathf.Clamp01(_massData[c] / (1f + _velData[c].w));
            if (w <= 0f) continue;
            float zc = Z0 + (k + 0.5f) * Dx;
            sum += w * (_velData[c].w * toPascal + WaterDensity * Gravity * (zc - point.z));
            weight += w;
        }
        pressure = weight > 0f ? sum / weight : 0f;
        // above the still level, or with air beside it, water can push but not pull: otherwise hull left dry (an
        // overhang, or a wave trough) reads the water below it and is sucked down
        if ((point.z > 0f || air) && pressure < 0f) pressure = 0f;
        return weight > 0.15f;
    }

    // ---------------------------------------------------------------- carrying on from another run

    /// <summary>Water height, speed and pressure from another run's last Read, on this run's cells.</summary>
    void TakeOver(GpuFlowSim o, float g, uint[] flags, float[] mass, Vector4[] start)
    {
        if (o.Full != Full) throw new Exception("from=last needs the same full= as the run before");
        float[] h = o.SurfaceHeights();
        float oldPascal = WaterDensity * (o.Dx / o.Dt) * (o.Dx / o.Dt) / 3f, newPascal = WaterDensity * (Dx / Dt) * (Dx / Dt) / 3f;
        for (int j = 0; j < Ny; j++)
            for (int i = 0; i < Nx; i++)
            {
                float x = X0 + (i + 0.5f) * Dx, y = Yc(j);
                float gx = (x - o.X0) / o.Dx - 0.5f, gy = o.Gy(y) - 0.5f;
                int i0 = Mathf.FloorToInt(gx), j0 = Mathf.FloorToInt(gy);
                float sum = 0f, weight = 0f;
                for (int d = 0; d < 4; d++)
                {
                    int a = Mathf.Clamp(i0 + (d & 1), 0, o.Nx - 1), b = Mathf.Clamp(j0 + (d >> 1), 0, o.Ny - 1);
                    float z = h[a + o.Nx * b];
                    if (float.IsNaN(z)) continue;
                    float w = (1f - Mathf.Abs(gx - (i0 + (d & 1)))) * (1f - Mathf.Abs(gy - (j0 + (d >> 1))));
                    sum += w * z; weight += w;
                }
                float level = weight > 1e-3f ? sum / weight : 0f;      // under the hull: the still level
                for (int k = 0; k < Nz; k++)
                {
                    int c = i + Nx * (j + Ny * k);
                    float zc = Z0 + (k + 0.5f) * Dx;
                    float fill = Mathf.Clamp01((level - zc) / Dx + 0.5f);
                    flags[c] = fill > 0.999f ? Fluid : fill < 0.001f ? Gas : Interface;
                    if (flags[c] == Gas) { mass[c] = 0f; start[c] = Vector4.zero; continue; }
                    o.Flow(x, y, zc, oldPascal, out Vector3 v, out float extra);
                    if (float.IsNaN(extra)) { v = new Vector3(Speed, 0f, 0f); extra = 0f; }
                    float dense = Mathf.Exp(3f * g * Mathf.Max(0, Kw - k)) - 1f + Mathf.Clamp(extra / newPascal, -0.2f, 0.2f);
                    start[c] = new Vector4(v.x * Dt / Dx, v.y * Dt / Dx, v.z * Dt / Dx, dense);
                    mass[c] = fill * (1f + dense);
                }
            }
    }

    // speed (m/s) and pressure over still water's (Pa) at a point, from the water cells round it
    void Flow(float x, float y, float z, float toPascal, out Vector3 v, out float extra)
    {
        float gx = (x - X0) / Dx - 0.5f, gy = Gy(y) - 0.5f, gz = (z - Z0) / Dx - 0.5f;
        int i0 = Mathf.FloorToInt(gx), j0 = Mathf.FloorToInt(gy), k0 = Mathf.FloorToInt(gz);
        v = Vector3.zero; extra = 0f;
        float weight = 0f, toSpeed = Dx / Dt;
        for (int d = 0; d < 8; d++)
        {
            int i = Mathf.Clamp(i0 + (d & 1), 0, Nx - 1), j = Mathf.Clamp(j0 + ((d >> 1) & 1), 0, Ny - 1), k = Mathf.Clamp(k0 + (d >> 2), 0, Nz - 1);
            int c = i + Nx * (j + Ny * k);
            if (_flagData[c] == Gas || _flagData[c] == Solid) continue;
            float w = (1f - Mathf.Abs(gx - (i0 + (d & 1)))) * (1f - Mathf.Abs(gy - (j0 + ((d >> 1) & 1)))) * (1f - Mathf.Abs(gz - (k0 + (d >> 2))));
            Vector4 u = _velData[c];
            v += w * toSpeed * new Vector3(u.x, u.y, u.z);
            extra += w * (u.w * toPascal + WaterDensity * Gravity * Mathf.Min(Z0 + (k + 0.5f) * Dx, 0f));
            weight += w;
        }
        if (weight < 0.05f) { extra = float.NaN; return; }
        v /= weight; extra /= weight;
    }

    // no water cell may touch air: make those surface cells, full
    void CloseSurface(uint[] flags, float[] mass, Vector4[] start)
    {
        for (int k = 0; k < Nz; k++)
            for (int j = 0; j < Ny; j++)
                for (int i = 0; i < Nx; i++)
                {
                    int c = i + Nx * (j + Ny * k);
                    if (flags[c] != Fluid) continue;
                    for (int d = 1; d < 19; d++)
                    {
                        int a = i + E[d].x, b = j + E[d].y, e = k + E[d].z;
                        if (a < 0 || a >= Nx || b < 0 || b >= Ny || e < 0 || e >= Nz || flags[a + Nx * (b + Ny * e)] != Gas) continue;
                        flags[c] = Interface;
                        break;
                    }
                }
    }

    /// <summary>Buoyancy of a half hull's whole boat (N) and where it acts along x, from the mesh below z = 0.</summary>
    /// <summary>Length of the hull's cut at the still water level (z = 0): the extent along x of every mesh edge that crosses it.</summary>
    public static float WaterlineLength(Vector3[][] tris)
    {
        float lo = float.MaxValue, hi = float.MinValue;
        foreach (var t in tris)
            for (int i = 0; i < 3; i++)
            {
                Vector3 a = t[i], b = t[(i + 1) % 3];
                if ((a.z <= 0f) == (b.z <= 0f)) continue;
                float x = a.x + (b.x - a.x) * (0f - a.z) / (b.z - a.z);
                lo = Mathf.Min(lo, x); hi = Mathf.Max(hi, x);
            }
        return hi > lo ? hi - lo : 0f;
    }

    // Drag correction for the cell size (fitted 2026-12-15 on floating hulls, docs/gpu-flow.md): the pressure drag this solver
    // reads changes with the cell size, so the drag is multiplied by (dx / waterline length / DragX0) ^ DragPower.
    public const float DragX0 = 0.01756f, DragPower = 0.888f;
    public static float DragFactor(float dx, float waterlineLength) =>
        waterlineLength > 0f ? Mathf.Pow(dx / waterlineLength / DragX0, DragPower) : 1f;

    // Speed part of the correction, one formula for any hull (fitted 2026-12-15 by tools/fit_gpu_flow_speed.py on the floating
    // Delft Sysser 1, Fn 0.3 to 0.6, and ILCA 7, 5.5 and 6 kn): S = A exp(B max(0, lam - Lam0) (Fn - Fn0)), lam = Lwl / volume^(1/3).
    // A heavy hull (the Delft, lam 4.83) gets a flat factor; a light slender one (the ILCA, lam 6.97) one that swings with speed.
    // Two hulls fix it exactly: the lam term is a guess for a third. Valid only where it was fitted (ILCA up to 6 kn).
    public const float SpeedA = 1.098f, SpeedB = -6.497f, SpeedLam0 = 4.826f, SpeedFn0 = 0.4812f;
    // The ILCA 7's own factor, from the hull held at Day and Nixon's measured pose at 3 to 9 kn on 5 cm cells (author's choice
    // 2026-12-15; held_ilca.csv, 8 kn from an 18 s run): S = exp(0.01 - 2.6 (Fn - 0.5) + 4 (Fn - 0.5)^2), fitted in newtons on all ten
    // speeds, rms 15.5 N. It multiplies the solver's drag directly (no cell factor): valid for the ILCA on 5 cm cells only. Below
    // 5 kn the solver's drag is near zero and no multiplier lifts it (errors about -20 N there).
    public static float IlcaHeldFactor(float froude) =>
        Mathf.Exp(0.01f - 2.6f * (froude - 0.5f) + 4f * (froude - 0.5f) * (froude - 0.5f));

    public static float SpeedFactor(float froude, float slenderness) =>
        SpeedA * Mathf.Exp(SpeedB * Mathf.Max(0f, slenderness - SpeedLam0) * (froude - SpeedFn0));

    public static void Buoyancy(Vector3[][] tris, out float force, out float x, bool whole = false)
    {
        double v = 0, m = 0;
        var poly = new List<Vector3>(4);
        foreach (var t in tris)
        {
            poly.Clear();
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = t[i], q = t[(i + 1) % 3];
                if (p.z <= 0f) poly.Add(p);
                if (p.z <= 0f != q.z <= 0f) poly.Add(p + (q - p) * (p.z / (p.z - q.z)));
            }
            for (int k = 1; k < poly.Count - 1; k++)
            {
                double dv = Vector3.Dot(poly[0], Vector3.Cross(poly[k], poly[k + 1])) / 6f;
                v += dv;
                m += dv * (poly[0].x + poly[k].x + poly[k + 1].x) / 4f;
            }
        }
        force = (float)((whole ? 1 : 2) * v) * WaterDensity * Gravity;
        x = (float)(m / v);
    }

    // ---------------------------------------------------------------- the hull in the cells

    /// <summary>Cells whose centre is inside the hull become solid (ray towards +y; the half hull is open at y = 0).</summary>
    int Voxelise(uint[] flags, float[] mass)
    {
        Bounds(out Vector3 lo, out Vector3 hi);
        int count = 0;
        var hits = new List<float>();
        int ia = Mathf.Max(0, Mathf.FloorToInt((lo.x - X0) / Dx) - 1), ib = Mathf.Min(Nx - 1, Mathf.CeilToInt((hi.x - X0) / Dx) + 1);
        int ka = Mathf.Max(0, Mathf.FloorToInt((lo.z - Z0) / Dx) - 1), kb = Mathf.Min(Nz - 1, Mathf.CeilToInt((hi.z - Z0) / Dx) + 1);
        for (int k = ka; k <= kb; k++)
            for (int i = ia; i <= ib; i++)
            {
                // one ray per row; a hair off the cell centre so that it does not run along edges
                var o = new Vector3(X0 + (i + 0.5f) * Dx + 1.3e-4f, Y0 - 1f, Z0 + (k + 0.5f) * Dx + 0.7e-4f);
                hits.Clear();
                foreach (var t in _tris)
                    if (Hit(o, Vector3.up, t, out float d) && d > 1f) hits.Add(o.y + d);
                if (hits.Count == 0) continue;
                hits.Sort();
                for (int j = 0; j < Ny; j++)
                {
                    float y = Yc(j);
                    int above = 0;
                    foreach (float h in hits) if (h > y) above++;
                    if ((above & 1) == 0) continue;
                    int c = i + Nx * (j + Ny * k);
                    flags[c] = Solid;
                    mass[c] = 0f;
                    count++;
                }
            }
        return count;
    }

    List<float> WallDistances(uint[] flags, int[] index, List<Vector4> normals)
    {
        var q = new List<float>();
        if (_tris.Length == 0) return q;
        Bounds(out Vector3 lo, out Vector3 hi);
        int ia = Mathf.Max(0, Mathf.FloorToInt((lo.x - X0) / Dx) - 2), ib = Mathf.Min(Nx - 1, Mathf.CeilToInt((hi.x - X0) / Dx) + 2);
        int ja = Full ? Mathf.Max(0, Mathf.FloorToInt(Gy(lo.y)) - 2) : 0, jb = Mathf.Min(Ny - 1, Mathf.CeilToInt(Full ? Gy(hi.y) : hi.y / Dx) + 2);
        int ka = Mathf.Max(0, Mathf.FloorToInt((lo.z - Z0) / Dx) - 2), kb = Mathf.Min(Nz - 1, Mathf.CeilToInt((hi.z - Z0) / Dx) + 2);
        for (int k = ka; k <= kb; k++)
            for (int j = ja; j <= jb; j++)
                for (int i = ia; i <= ib; i++)
                {
                    int c = i + Nx * (j + Ny * k);
                    if (flags[c] == Solid) continue;
                    float[] row = null;
                    var o = new Vector3(X0 + (i + 0.5f) * Dx, Yc(j), Z0 + (k + 0.5f) * Dx);
                    for (int d = 1; d < 19; d++)
                    {
                        int si = i - E[d].x, sj = j - E[d].y, sk = k - E[d].z;
                        if (sj < 0 && !Full) sj = 0;                          // mirrored at the centre plane
                        if (sj < 0 || si < 0 || si >= Nx || sj >= Ny || sk < 0 || sk >= Nz) continue;
                        if (flags[si + Nx * (sj + Ny * sk)] != Solid) continue;
                        if (row == null) { row = new float[19]; for (int a = 0; a < 19; a++) row[a] = 0.5f; }
                        var dir = new Vector3(-E[d].x, -E[d].y, -E[d].z) * Dx;
                        float best = float.MaxValue;
                        foreach (var t in _tris)
                            if (Hit(o, dir, t, out float along) && along > 0f && along < best) best = along;
                        if (best <= 1.0001f) row[d] = Mathf.Clamp(best, 0.02f, 1f);
                    }
                    if (row == null) continue;
                    index[c] = q.Count / 19;
                    q.AddRange(row);
                    normals.Add(NearestNormal(o));
                }
        return q;
    }

    /// <summary>Outward normal of the hull triangle nearest to p.</summary>
    Vector4 NearestNormal(Vector3 p)
    {
        float best = float.MaxValue;
        Vector3 normal = Vector3.zero;
        foreach (var t in _tris)
        {
            Vector3 cross = Vector3.Cross(t[1] - t[0], t[2] - t[0]);
            if (cross.sqrMagnitude < 1e-20f) continue;
            float d = (p - Closest(p, t[0], t[1], t[2])).sqrMagnitude;
            if (d < best) { best = d; normal = cross.normalized; }
        }
        return normal;
    }

    // closest point of a triangle (Ericson, Real-Time Collision Detection, 5.1.5)
    static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a, ac = c - a, ap = p - a;
        float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
        if (d1 <= 0f && d2 <= 0f) return a;
        Vector3 bp = p - b;
        float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
        if (d3 >= 0f && d4 <= d3) return b;
        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
        Vector3 cp = p - c;
        float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
        if (d6 >= 0f && d5 <= d6) return c;
        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
        float va = d3 * d6 - d5 * d4;
        if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f) return b + (c - b) * ((d4 - d3) / (d4 - d3 + (d5 - d6)));
        float denom = 1f / (va + vb + vc);
        return a + ab * (vb * denom) + ac * (vc * denom);
    }

    static bool Hit(Vector3 o, Vector3 dir, Vector3[] t, out float d)
    {
        d = 0f;
        Vector3 e1 = t[1] - t[0], e2 = t[2] - t[0], p = Vector3.Cross(dir, e2);
        float det = Vector3.Dot(e1, p);
        if (Mathf.Abs(det) < 1e-12f) return false;
        float inv = 1f / det;
        Vector3 s = o - t[0];
        float u = Vector3.Dot(s, p) * inv;
        if (u < 0f || u > 1f) return false;
        Vector3 q = Vector3.Cross(s, e1);
        float v = Vector3.Dot(dir, q) * inv;
        if (v < 0f || u + v > 1f) return false;
        d = Vector3.Dot(e2, q) * inv;
        return true;
    }

    void Bounds(out Vector3 lo, out Vector3 hi)
    {
        lo = Vector3.one * float.MaxValue; hi = Vector3.one * float.MinValue;
        foreach (var t in _tris)
            foreach (var p in t) { lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
        if (_tris.Length == 0) { lo = Vector3.zero; hi = Vector3.zero; }
    }

    /// <summary>Diagnosis: along the middle row, the surface height and the speeds; from the last Read.</summary>
    public string Profile()
    {
        var h = SurfaceHeights();
        var sb = new System.Text.StringBuilder("x_m,surface_mm,surface_layer_fill,surface_layer_ux,surface_layer_uz,mid_depth_ux,mid_depth_rho_minus_still\n");
        int j = Full ? 3 * Ny / 4 : Ny / 2;          // the same line, half way to the starboard edge
        float toSpeed = Dx / Dt, g = Gravity * Dt * Dt / Dx;
        for (int i = 0; i < Nx; i++)
        {
            int c = i + Nx * (j + Ny * Kw), mid = i + Nx * (j + Ny * (Kw / 2));
            sb.AppendLine(string.Join(",", new[]
            {
                X0 + (i + 0.5f) * Dx, 1000f * h[i + Nx * j], _massData[c] / (1f + _velData[c].w),
                _velData[c].x * toSpeed, _velData[c].z * toSpeed, _velData[mid].x * toSpeed,
                _velData[mid].w - (Mathf.Exp(3f * g * (Kw - Kw / 2)) - 1f)
            }.Select(v => v.ToString("G5", CultureInfo.InvariantCulture))));
        }
        return sb.ToString();
    }

    /// <summary>Hold a box of cells as air from here on, a ventilated transom (a diagnostic): from xFrom to xTo along the tank, out to
    /// yTo from the centre line, from zFrom up.</summary>
    public void SetVent(float xFrom, float xTo, float yTo, float zFrom)
    {
        int i0 = Mathf.Max(0, Mathf.CeilToInt((xFrom - X0) / Dx - 0.5f)), i1 = Mathf.Min(Nx - 1, Mathf.FloorToInt((xTo - X0) / Dx - 0.5f));
        int j0 = Full ? Mathf.Max(0, Mathf.CeilToInt(Gy(-yTo) - 0.5f)) : 0;
        int j1 = Mathf.Min(Ny - 1, Mathf.FloorToInt((Full ? Gy(yTo) : yTo / Dx) - 0.5f)), k0 = Mathf.Max(0, Mathf.CeilToInt((zFrom - Z0) / Dx - 0.5f));
        _cs.SetInts("_VentLo", i0, j0, k0, 0);
        _cs.SetInts("_VentHi", i1, j1, Nz - 1, 0);
    }

    /// <summary>Along the hull at the given offsets from the centre line (m): where the water meets the hull's underside, from the
    /// last Read. Per column: the hull's lowest and highest solid cell edge, the top of the water cell under it (or the top of the
    /// water where there is no hull), and the pressure in the cell just under the hull, with still water's and the difference.</summary>
    public string SternTable(float[] ys, float xFrom, float xTo)
    {
        float toPascal = WaterDensity * (Dx / Dt) * (Dx / Dt) / 3f, toSpeed = Dx / Dt;
        var sb = new System.Text.StringBuilder("y_m,x_m,hull_bottom_mm,hull_top_mm,water_under_hull_top_mm,pressure_under_hull_pa,still_water_pa,extra_pa,speed_under_hull_ms,cell_under_hull\n");
        foreach (float y in ys)
        {
            int j = Mathf.Clamp(Mathf.FloorToInt(Gy(y)), 0, Ny - 1);
            for (int i = 0; i < Nx; i++)
            {
                float x = X0 + (i + 0.5f) * Dx;
                if (x < xFrom || x > xTo) continue;
                int low = -1, high = -1, wet = -1;
                for (int k = Nz - 1; k >= 0; k--)
                {
                    uint type = _flagData[i + Nx * (j + Ny * k)];
                    if (type == Solid) { if (high < 0) high = k; low = k; }
                    else if (type != Gas && wet < 0) wet = k;
                }
                string hb = low >= 0 ? (1000f * (Z0 + low * Dx)).ToString("F1", CultureInfo.InvariantCulture) : "";
                string ht = high >= 0 ? (1000f * (Z0 + (high + 1) * Dx)).ToString("F1", CultureInfo.InvariantCulture) : "";
                string wt = "", pp = "", sp = "", ex = "", sv = "", kind = "none";
                int kb = low >= 0 ? low - 1 : wet;
                if (kb >= 0)
                {
                    int c = i + Nx * (j + Ny * kb);
                    uint type = _flagData[c];
                    kind = type == Fluid ? "water" : type == Interface ? "surface" : type == Gas ? "air" : "hull";
                    if (type == Fluid || type == Interface)
                    {
                        float fill = type == Interface ? Mathf.Clamp01(_massData[c] / (1f + _velData[c].w)) : 1f;
                        float zc = Z0 + (kb + 0.5f) * Dx, p = _velData[c].w * toPascal, still = WaterDensity * Gravity * (0f - zc);
                        wt = (1000f * (Z0 + (kb + fill) * Dx)).ToString("F1", CultureInfo.InvariantCulture);
                        pp = p.ToString("F0", CultureInfo.InvariantCulture); sp = still.ToString("F0", CultureInfo.InvariantCulture);
                        ex = (p - still).ToString("F0", CultureInfo.InvariantCulture);
                        Vector4 v = _velData[c];
                        sv = (new Vector3(v.x, v.y, v.z).magnitude * toSpeed).ToString("F2", CultureInfo.InvariantCulture);
                    }
                }
                sb.AppendLine(string.Join(",", new[] { y.ToString("F2", CultureInfo.InvariantCulture), x.ToString("F3", CultureInfo.InvariantCulture), hb, ht, wt, pp, sp, ex, sv, kind }));
            }
        }
        return sb.ToString();
    }

    /// <summary>Buoyancy of the whole hull at rest (N), from the mesh's volume below z = 0.</summary>
    public float ExpectedBuoyancy()
    {
        double v = 0;
        var poly = new List<Vector3>(4);
        foreach (var t in _tris)
        {
            poly.Clear();
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = t[i], q = t[(i + 1) % 3];
                if (p.z <= 0f) poly.Add(p);
                if (p.z <= 0f != q.z <= 0f) poly.Add(p + (q - p) * (p.z / (p.z - q.z)));
            }
            for (int k = 1; k < poly.Count - 1; k++)
                v += Vector3.Dot(poly[0], Vector3.Cross(poly[k], poly[k + 1])) / 6f;
        }
        return (float)(Halves * v) * WaterDensity * Gravity;
    }

    // ---------------------------------------------------------------- pictures and files

    /// <summary>Surface height (m) of each column, NaN where the hull is in the way; from the last Read.</summary>
    public float[] SurfaceHeights()
    {
        var h = new float[Nx * Ny];
        for (int j = 0; j < Ny; j++)
            for (int i = 0; i < Nx; i++)
            {
                float z = float.NaN;
                for (int k = Nz - 1; k >= 0; k--)
                {
                    int c = i + Nx * (j + Ny * k);
                    uint type = _flagData[c];
                    if (type == Gas) continue;
                    if (type == Solid) break;
                    float fill = type == Interface ? Mathf.Clamp01(_massData[c] / (1f + _velData[c].w)) : 1f;
                    z = Z0 + (k + fill) * Dx;
                    break;
                }
                h[i + Nx * j] = z;
            }
        return h;
    }

    /// <summary>The centre plane (y = 0) from the last Read, coloured by speed against the inflow's; air black, hull grey.</summary>
    public Color[] CentrePlane(out int height)
    {
        height = Nz;
        var p = new Color[Nx * Nz];
        float toSpeed = Dx / Dt, reference = Mathf.Max(Speed, 0.5f);
        for (int k = 0; k < Nz; k++)
            for (int i = 0; i < Nx; i++)
            {
                int c = i + Nx * ((Full ? Ny / 2 : 0) + Ny * k);
                uint type = _flagData[c];
                Color col = Color.black;
                if (type == Solid) col = Color.grey;
                else if (type != Gas)
                {
                    Vector4 v = _velData[c];
                    float t = Mathf.Clamp(new Vector3(v.x, v.y, v.z).magnitude * toSpeed / reference, 0f, 1.5f);
                    col = t < 1f ? Color.Lerp(new Color(0.05f, 0.05f, 0.3f), new Color(0.2f, 0.6f, 0.9f), t)
                                 : Color.Lerp(new Color(0.2f, 0.6f, 0.9f), Color.yellow, (t - 1f) * 2f);
                    if (type == Interface) col = Color.Lerp(col, Color.white, 0.6f);
                }
                p[i + Nx * k] = col;
            }
        return p;
    }

    public static Vector3[][] ReadStl(string path)
    {
        var tris = new List<Vector3[]>();
        var v = new List<Vector3>(3);
        foreach (string line in File.ReadLines(path))
        {
            string s = line.Trim();
            if (!s.StartsWith("vertex", StringComparison.Ordinal)) continue;
            string[] p = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            v.Add(new Vector3(float.Parse(p[1], CultureInfo.InvariantCulture), float.Parse(p[2], CultureInfo.InvariantCulture),
                              float.Parse(p[3], CultureInfo.InvariantCulture)));
            if (v.Count == 3) { tris.Add(v.ToArray()); v.Clear(); }
        }
        return tris.ToArray();
    }

    public void Dispose()
    {
        foreach (var b in _f) b?.Release();
        foreach (var b in _flags) b?.Release();
        foreach (var b in _mass) b?.Release();
        foreach (var b in _vel) b?.Release();
        foreach (var b in _mark) b?.Release();
        _excess?.Release(); _boundaryIndex?.Release(); _qLink?.Release(); _wallNormal?.Release();
    }
}
