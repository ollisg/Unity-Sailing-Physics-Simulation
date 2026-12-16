using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The foam boats lay on the water, in a fine map of its own around the camera (picture only). Each update the last map
/// is faded and the emitters' stamps (GerstnerWaveController.IFoamEmitter) are drawn on it as small squares, so only the
/// texels under a boat cost anything. Three things age at their own speeds: fresh white foam, the thin web of old foam it
/// leaves, and the smooth water of the wake; a fourth holds the small waves shown right now, which the shader turns into
/// slopes. The water shader draws them (GerstnerWaterCommon.hlsl); the web's pattern
/// is made here. All times, gains and sizes are chosen by eye, none measured. Owned by GerstnerWaveController.
/// </summary>
class WakeFoamMap
{
    const int Res = 1024;
    const float Size = 128f;            // m, so a texel is 12.5 cm
    const float FreshTime = 2f;        // s, to fade to about a third
    const float OldTime = 18f;
    const float SlickTime = 25f;
    const float RippleTime = 0.08f;     // short: a moving crest is shown where it is, without a trail
    const int MaxStamps = 1024;

    static readonly int MapId = Shader.PropertyToID("_WakeMap");
    static readonly int ParamsId = Shader.PropertyToID("_WakeMapParams");
    static readonly int LaceId = Shader.PropertyToID("_FoamLace");

    RenderTexture _a, _b;               // _a = latest
    Material _mat;
    Mesh _mesh;
    CommandBuffer _cmd;
    Texture2D _lace;
    int _x, _z;                         // the map's corner, in texels
    bool _valid;
    Vector2 _drift;                     // texels of wind drift not yet applied
    readonly List<GerstnerWaveController.FoamStamp> _stamps = new List<GerstnerWaveController.FoamStamp>(MaxStamps);
    readonly List<Vector3> _v = new List<Vector3>(4 * MaxStamps);
    readonly List<Vector4> _uv = new List<Vector4>(4 * MaxStamps), _add = new List<Vector4>(4 * MaxStamps);
    readonly List<int> _tri = new List<int>(6 * MaxStamps);

    bool Make(Material water)
    {
        if (_mat != null) return true;
        Shader sh = Shader.Find("Hidden/WakeFoam");
        if (sh == null) sh = Resources.Load<Shader>("WakeFoam");
        if (sh == null) return false;
        _mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
        _a = Target(); _b = Target();
        _mesh = new Mesh { name = "Wake foam stamps", hideFlags = HideFlags.HideAndDontSave };
        _mesh.MarkDynamic();
        _cmd = new CommandBuffer { name = "Wake foam" };
        _lace = Lace();
        water.SetTexture(LaceId, _lace);
        _valid = false;
        return true;
    }

    static RenderTexture Target()
    {
        var rt = new RenderTexture(Res, Res, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
        {
            name = "WakeFoamMap", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
        };
        rt.Create();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        GL.Clear(false, true, Color.clear);
        RenderTexture.active = prev;
        return rt;
    }

    /// <summary>One step of the map: fade, then stamp. drift = how the water carries the foam (m/s, x and z).</summary>
    public void Update(Material water, float dt, Vector3 centre, Vector2 drift)
    {
        if (!Make(water)) return;
        const float texel = Size / Res;
        int x = Mathf.FloorToInt((centre.x - Size * 0.5f) / texel), z = Mathf.FloorToInt((centre.z - Size * 0.5f) / texel);
        if (!_valid) { _x = x; _z = z; _drift = Vector2.zero; }
        _drift += drift * (dt / texel);
        var whole = new Vector2Int((int)_drift.x, (int)_drift.y);
        _drift -= whole;

        _mat.SetFloat("_MapRes", Res);
        _mat.SetVector("_Shift", new Vector4(x - _x - whole.x, z - _z - whole.y, 0f, 0f));
        _mat.SetVector("_Decay", new Vector4(Mathf.Exp(-dt / FreshTime), Mathf.Exp(-dt / OldTime), Mathf.Exp(-dt / SlickTime), Mathf.Exp(-dt / RippleTime)));
        Graphics.Blit(_a, _b, _mat, 0);
        (_a, _b) = (_b, _a);
        _x = x; _z = z; _valid = true;

        _stamps.Clear();
        foreach (var e in GerstnerWaveController.FoamEmitters) if (e != null) e.CollectFoam(_stamps);
        int n = Mathf.Min(_stamps.Count, MaxStamps);
        if (n > 0 && dt > 0f)
        {
            float shown = 1f - Mathf.Exp(-dt / RippleTime);   // added each update, this holds a still crest at its height
            _v.Clear(); _uv.Clear(); _add.Clear(); _tri.Clear();
            for (int i = 0; i < n; i++)
            {
                var s = _stamps[i];
                Vector2 a = s.along * Mathf.Max(s.length, 1.5f * texel), b = new Vector2(-s.along.y, s.along.x) * Mathf.Max(s.width, 1.2f * texel);
                var add = new Vector4(s.fresh * dt, s.old * dt, s.smooth * dt, s.ripple * shown);
                int q = _v.Count;
                for (int c = 0; c < 4; c++)
                {
                    float u = (c == 1 || c == 2) ? 1f : -1f, v = c >= 2 ? 1f : -1f;
                    _v.Add(new Vector3(s.at.x + u * a.x + v * b.x, s.at.y + u * a.y + v * b.y, 0f));
                    _uv.Add(new Vector4(u, v, 0f, 0f));
                    _add.Add(add);
                }
                _tri.Add(q); _tri.Add(q + 1); _tri.Add(q + 2); _tri.Add(q); _tri.Add(q + 2); _tri.Add(q + 3);
            }
            _mesh.Clear();
            _mesh.SetVertices(_v);
            _mesh.SetUVs(0, _uv);
            _mesh.SetUVs(1, _add);
            _mesh.SetTriangles(_tri, 0, false);
            _mat.SetVector("_MapOrigin", new Vector4(x * texel, z * texel, 0f, 0f));
            _mat.SetFloat("_MapSize", Size);
            _cmd.Clear();
            _cmd.SetRenderTarget(_a);
            _cmd.DrawMesh(_mesh, Matrix4x4.identity, _mat, 0, 1);
            Graphics.ExecuteCommandBuffer(_cmd);
        }

        water.SetTexture(MapId, _a);
        water.SetVector(ParamsId, new Vector4((x + _drift.x) * texel, (z + _drift.y) * texel, 1f / Size, 1f));
    }

    public void Release(Material water)
    {
        if (water != null) water.SetVector(ParamsId, Vector4.zero);
        Destroy(_a); Destroy(_b); Destroy(_mat); Destroy(_mesh); Destroy(_lace);
        _cmd?.Release();
        _a = _b = null; _mat = null; _mesh = null; _lace = null; _cmd = null;
        _valid = false;
    }

    static void Destroy(Object o)
    {
        if (o == null) return;
        if (o is RenderTexture rt) rt.Release();
        if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
    }

    /// <summary>A tileable web: bright on the borders between random cells (where bubbles collect), dark inside them.</summary>
    static Texture2D Lace()
    {
        const int N = 256, Cells = 9;
        var seed = new Vector2[Cells * Cells];
        var rnd = new System.Random(7);
        for (int i = 0; i < seed.Length; i++) seed[i] = new Vector2((float)rnd.NextDouble(), (float)rnd.NextDouble());
        var px = new Color[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                var p = new Vector2((x + 0.5f) * Cells / N, (y + 0.5f) * Cells / N);
                int cx = (int)p.x, cy = (int)p.y;
                float first = 9f, second = 9f;
                for (int j = -1; j <= 1; j++)
                    for (int i = -1; i <= 1; i++)
                    {
                        int gx = cx + i, gy = cy + j;
                        Vector2 s = seed[(gx + Cells) % Cells + Cells * ((gy + Cells) % Cells)];
                        float d = Vector2.Distance(p, new Vector2(gx + s.x, gy + s.y));
                        if (d < first) { second = first; first = d; } else if (d < second) second = d;
                    }
                float web = 1f - Mathf.Clamp01((second - first) / 0.6f);   // 1 on a border, falling into the cell
                px[x + N * y] = new Color(web, web, web, 1f);
            }
        var t = new Texture2D(N, N, TextureFormat.RGBA32, true, true)
        {
            name = "Foam lace", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4,
            hideFlags = HideFlags.HideAndDontSave
        };
        t.SetPixels(px);
        t.Apply(true);
        return t;
    }
}
