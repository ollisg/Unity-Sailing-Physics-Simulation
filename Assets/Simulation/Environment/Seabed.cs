using UnityEngine;

/// <summary>
/// The sea bottom: a height grid read from a Unity Terrain, so the water depth is known anywhere on it.
///
/// Used by:
///  - GerstnerWaveController: waves grow as they reach shallow water (shoaling) and break where the water is too shallow for
///    them (depth-limited breaking); on dry land they are gone. Same numbers on the GPU (the water surface) and the CPU (what
///    the hull feels).
///  - SeabedContact: the hull and foils touch the bottom (grounding).
///  - The water shader: shallow water is tinted and the surf zone foams.
///
/// Outside the terrain the sea is deep (the waves are the open-sea waves, unchanged). The outer Edge Fade band of the terrain
/// is blended to deep water, so a terrain that ends at a moderate depth does not make a step in the long swell at its edge.
/// Switch the component off and every wave and force is as without a seabed (the test suite does this while it runs).
///
/// Edit the terrain with Unity's terrain tools; the grid is read again whenever the heightmap changes.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[DefaultExecutionOrder(-300)] // before anything that asks for the depth
[AddComponentMenu("Sailing/Seabed")]
public class Seabed : MonoBehaviour
{
    [Tooltip("The terrain that is the sea bottom. Empty = the Terrain on this object.")]
    public Terrain terrain;
    [Tooltip("Width of the band along the terrain's edge (m) over which the bottom is blended to deep water.")]
    [Min(0f)] public float edgeFade = 100f;

    [Header("Look of shallow water (water shader)")]
    [Tooltip("Colour the water takes on where it is shallow (sand showing through).")]
    public Color shallowColor = new Color(0.10f, 0.36f, 0.38f, 1f);
    [Tooltip("Depth (m) at which the shallow colour has faded to about a third.")]
    [Min(0.1f)] public float shallowColorDepth = 1.5f;
    [Tooltip("Draw surf foam where the waves break on the depth. Off for now (2026-12-09, the author's choice: the look " +
             "is not right yet). The breaking itself (lower waves in the shallows) is unaffected.")]
    public bool drawSurf = false;
    [Tooltip("How white the surf zone gets where waves break on the depth (0 = no surf foam).")]
    [Range(0f, 2f)] public float surfFoam = 1f;

    [Header("Read-only")]
    [SerializeField] int gridResolution;
    [SerializeField] float shallowestDepth, deepestDepth;

    /// <summary>The seabed in use (enabled, with a baked grid), or null: deep water everywhere.</summary>
    public static Seabed Active { get; private set; }

    /// <summary>Goes up every time the grid is read again (wave refraction is worked out again then).</summary>
    public int Version { get; private set; }
    /// <summary>World XZ of the terrain's corner and its extent (m).</summary>
    public float OriginX => _x0;
    public float OriginZ => _z0;
    public float SizeX => _sizeX;
    public float SizeZ => _sizeZ;

    /// <summary>0 at the terrain's edge rising smoothly to 1 at Edge Fade inside it (1 everywhere without a band).</summary>
    public float EdgeBlend(float x, float z)
    {
        if (edgeFade <= 0f) return 1f;
        float e = Mathf.Min(Mathf.Min(x - _x0, _x0 + _sizeX - x), Mathf.Min(z - _z0, _z0 + _sizeZ - z));
        float t = Mathf.Clamp01(e / edgeFade);
        return t * t * (3f - 2f * t);
    }

    /// <summary>Bottom height used where there is no bottom (outside the terrain): far below any wave's reach.</summary>
    public const float DeepBottom = -10000f;

    float[] _h;            // bottom world Y, row-major [z * _n + x]
    int _n;                // samples per side
    float _x0, _z0, _dx, _dz, _sizeX, _sizeZ;
    Texture2D _tex;

    static readonly int TexId = Shader.PropertyToID("_SeabedTex");
    static readonly int ParamsId = Shader.PropertyToID("_SeabedParams");
    static readonly int LookId = Shader.PropertyToID("_SeabedLook");
    static readonly int ShallowColorId = Shader.PropertyToID("_SeabedShallowColor");

    void OnEnable()
    {
        Bake();
        TerrainCallbacks.heightmapChanged += OnHeightmapChanged;
    }

    void OnDisable()
    {
        TerrainCallbacks.heightmapChanged -= OnHeightmapChanged;
        if (Active == this) Active = null;
        Shader.SetGlobalVector(ParamsId, Vector4.zero);
        Shader.SetGlobalVector(LookId, Vector4.zero);
        if (_tex != null) { if (Application.isPlaying) Destroy(_tex); else DestroyImmediate(_tex); _tex = null; }
    }

    void OnValidate() { if (isActiveAndEnabled) Bake(); }

    void OnHeightmapChanged(Terrain t, RectInt rect, bool synched)
    {
        if (t == Source && synched) Bake();
    }

    Terrain Source => terrain != null ? terrain : GetComponent<Terrain>();

    /// <summary>Reads the terrain into the height grid and the GPU texture.</summary>
    [ContextMenu("Bake")]
    public void Bake()
    {
        Terrain t = Source;
        if (t == null || t.terrainData == null)
        {
            if (Active == this) Active = null;
            Shader.SetGlobalVector(ParamsId, Vector4.zero);
            return;
        }
        TerrainData d = t.terrainData;
        Vector3 pos = t.transform.position, size = d.size;
        _n = Mathf.Clamp(d.heightmapResolution, 2, 2049);
        _x0 = pos.x; _z0 = pos.z; _sizeX = size.x; _sizeZ = size.z;
        _dx = size.x / (_n - 1); _dz = size.z / (_n - 1);
        _h = new float[_n * _n];

        float water = WaterLevel();
        float lo = float.MaxValue, hi = float.MinValue;
        for (int j = 0; j < _n; j++)
        for (int i = 0; i < _n; i++)
        {
            float u = i / (float)(_n - 1), v = j / (float)(_n - 1);
            float y = pos.y + d.GetInterpolatedHeight(u, v);
            if (y < water) { lo = Mathf.Min(lo, water - y); hi = Mathf.Max(hi, water - y); }
            // edge band: blend to deep water (smoothly, so the waves see no step)
            float edge = Mathf.Min(Mathf.Min(u * size.x, (1f - u) * size.x), Mathf.Min(v * size.z, (1f - v) * size.z));
            if (edgeFade > 0f && edge < edgeFade)
            {
                float s = Mathf.Clamp01(edge / edgeFade);
                s = s * s * (3f - 2f * s);
                // blend the depth, not the height, on a log scale so the shallow end changes slowly
                float depth = Mathf.Max(water - y, 0.01f);
                y = water - Mathf.Exp(Mathf.Lerp(Mathf.Log(water - DeepBottom), Mathf.Log(depth), s));
            }
            _h[j * _n + i] = y;
        }
        shallowestDepth = lo == float.MaxValue ? 0f : lo;
        deepestDepth = hi == float.MinValue ? 0f : hi;
        gridResolution = _n;

        if (_tex == null || _tex.width != _n)
        {
            if (_tex != null) { if (Application.isPlaying) Destroy(_tex); else DestroyImmediate(_tex); }
            _tex = new Texture2D(_n, _n, TextureFormat.RFloat, false, true)
            {
                name = "SeabedHeights", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
        }
        _tex.SetPixelData(_h, 0);
        _tex.Apply(false, false);
        Version++;
        Active = this;
        PushGlobals();
    }

    void PushGlobals()
    {
        Shader.SetGlobalTexture(TexId, _tex);
        // xy = world XZ of the first sample, zw = 1 / extent between first and last sample. The texel centres sit at the samples,
        // so the shader maps to uv = 0.5/n + (p - origin) / extent * (n - 1) / n.
        Shader.SetGlobalVector(ParamsId, new Vector4(_x0, _z0, 1f / Mathf.Max(_sizeX, 1e-3f), 1f / Mathf.Max(_sizeZ, 1e-3f)));
        Shader.SetGlobalVector(LookId, new Vector4(1f / Mathf.Max(shallowColorDepth, 0.1f), drawSurf ? surfFoam : 0f, _n, 1f));
        Shader.SetGlobalColor(ShallowColorId, shallowColor);
    }

    void Update()
    {
        // Another seabed may have taken over, or the globals been cleared (domain reload): keep ours current.
        if (Active == null && _h != null) { Active = this; }
        if (Active == this && _tex != null) PushGlobals();
    }

    static float WaterLevel()
    {
        var sea = FindAnyObjectByType<GerstnerWaveController>();
        return sea != null ? sea.BaseHeight : 0f;
    }

    /// <summary>World Y of the bottom at world (x, z): bilinear between the grid samples; DeepBottom outside the terrain.</summary>
    public float BottomY(float x, float z)
    {
        if (_h == null) return DeepBottom;
        float fx = (x - _x0) / _dx, fz = (z - _z0) / _dz;
        if (fx < 0f || fz < 0f || fx > _n - 1 || fz > _n - 1) return DeepBottom;
        int i = Mathf.Min((int)fx, _n - 2), j = Mathf.Min((int)fz, _n - 2);
        float tx = fx - i, tz = fz - j;
        int k = j * _n + i;
        float a = _h[k] + (_h[k + 1] - _h[k]) * tx;
        float b = _h[k + _n] + (_h[k + _n + 1] - _h[k + _n]) * tx;
        return a + (b - a) * tz;
    }

    /// <summary>Upward unit normal of the bottom at world (x, z) (from the slope across one grid cell).</summary>
    public Vector3 Normal(float x, float z)
    {
        float hx = BottomY(x + _dx, z) - BottomY(x - _dx, z);
        float hz = BottomY(x, z + _dz) - BottomY(x, z - _dz);
        if (Mathf.Abs(hx) > 1000f || Mathf.Abs(hz) > 1000f) return Vector3.up;   // at the terrain's edge
        return new Vector3(-hx / (2f * _dx), 1f, -hz / (2f * _dz)).normalized;
    }
}
