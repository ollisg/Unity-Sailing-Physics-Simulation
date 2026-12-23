using UnityEngine;

/// <summary>
/// Clouds for the whole scene: one field of cloud heaps in the air, seen overhead and all the way down to the horizon,
/// reflected by the water, and casting moving shadows on the sea.
///
/// What is seen of them is painted into a map of the sky (Resources/CloudMap.shader marches through the field), a few rows each
/// frame, a new map every few seconds; the sky and the water read the last two maps, blended and shifted along with the wind
/// (SailingClouds.hlsl). So the costly part is spread out, and the clouds on the horizon are the same clouds as those above
/// (until 2026-12-23 a flat layer overhead and a separate painted bank on the horizon, which did not fit together).
/// The field comes from one tiling noise texture made here at start, which the shadows read too. The clouds drift with the
/// WeatherController's wind, and their cover and darkness follow the wind speed: a calm day has
/// a few fair-weather clouds, a near gale is mostly overcast and grey. Like the sea, the cover
/// changes gradually.
///
/// The boat and sailor use Unity's own Lit shader, which can't read the cloud layer, so in Play
/// mode the sun is dimmed by the cloud shadow at the boat (a cloud shadow is hundreds of metres
/// wide, so the whole boat is in or out of it). The water undoes that dimming and draws its own
/// per-pixel shadows.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Sky Clouds")]
public class SkyClouds : MonoBehaviour
{
    [Header("Cover")]
    [Tooltip("Take the cloud cover from the wind speed (Calm -> Gale values below).")]
    public bool followWind = true;
    [Tooltip("How much of the sky is covered (0 = clear, 1 = overcast). Used directly when Follow Wind is off.")]
    [Range(0f, 1f)] public float coverage = 0.35f;
    [Range(0f, 1f)] public float coverageCalm = 0.12f;
    [Range(0f, 1f)] public float coverageGale = 0.85f;
    [Tooltip("Wind speed (m/s) up to which the sky stays as open as in a calm.")]
    [Min(0f)] public float calmWindSpeed = 3f;
    [Tooltip("Wind speed (m/s) where the cover reaches Coverage Gale. ~17 m/s is a gale (Beaufort 8).")]
    [Min(1f)] public float galeWindSpeed = 17f;
    [Tooltip("Seconds for the cover to catch up with a wind change.")]
    [Min(0f)] public float coverageChangeTime = 40f;

    [Header("Shape")]
    [Tooltip("Height of the cloud layer in metres (fair-weather cumulus ~1000-2000 m).")]
    [Min(50f)] public float cloudHeight = 1200f;
    [Tooltip("World size of one repeat of the cloud pattern (m). Bigger = bigger clouds.")]
    [Min(100f)] public float tileSize = 5600f;
    [Tooltip("How crisp the cloud edges are.")]
    [Range(1f, 12f)] public float sharpness = 3.5f;
    [Tooltip("Small-scale detail that reshapes the clouds as they drift (calm weather).")]
    [Range(0f, 1f)] public float detail = 0.3f;
    [Tooltip("Detail in a gale (with Follow Wind): stormy clouds are more ragged.")]
    [Range(0f, 1f)] public float detailGale = 0.55f;
    [Tooltip("Bends the cloud layer into a dome, like the sky of a small planet, so the clouds curve " +
             "down to the horizon instead of looking like a flat ceiling. Smaller = rounder, and a nearer horizon: the clouds must shrink over tens of km for the sky to look deep. " +
             "0 = flat. (The real Earth, 6 371 000 m, is almost flat at this scale.)")]
    [Min(0f)] public float domeRadius = 700000f;
    public int seed = 7;
    [Tooltip("Height of the tallest cloud heaps above their base (m). Low = flat pancakes, high = towers.")]
    [Min(50f)] public float puffHeight = 560f;
    [Tooltip("One repeat of the round lumps the heaps are built of (m); the largest lumps are a quarter of it.")]
    [Min(50f)] public float lumpSize = 1500f;
    [Tooltip("How deep the hollows between the lumps are (0 = smooth heaps).")]
    [Range(0f, 1f)] public float lumpDepth = 0.6f;

    [Header("Map of the sky")]
    [Tooltip("Pixels along each side of the map the clouds are painted into (about 20 MB of video memory each for 2048, three of them).")]
    [Range(512, 4096)] public int mapSize = 2048;
    [Tooltip("Seconds to paint a new map. The work per frame is this much thinner; the clouds move on smoothly in between.")]
    [Range(0.5f, 20f)] public float mapSeconds = 2.5f;

    [Header("Motion")]
    [Tooltip("Cloud drift speed relative to the surface wind (the wind higher up is stronger).")]
    [Min(0f)] public float driftMultiplier = 1.5f;
    [Tooltip("How fast the clouds change shape, as a fraction of the wind speed. The detail noise " +
             "runs ahead of the clouds, downwind, at this extra speed, so the shapes grow, split and fade " +
             "faster in strong wind.")]
    [Min(0f)] public float shapeChange = 0.6f;
    [Tooltip("Shape change speed (m/s) even when there is no wind, so a calm sky isn't frozen.")]
    [Min(0f)] public float shapeChangeMin = 1.5f;

    [Header("Look")]
    [ColorUsage(false, true)] public Color litColor = new Color(1.05f, 1.03f, 1.0f);
    [ColorUsage(false, true)] public Color shadeColor = new Color(0.55f, 0.6f, 0.68f);
    [Tooltip("How dark the shaded bases and folds of the clouds get (0 = flat white).")]
    [Range(0f, 1f)] public float selfShadow = 0.85f;
    [Tooltip("How much darker the clouds get when the sky is overcast.")]
    [Range(0f, 1f)] public float overcastDarkening = 0.45f;
    [Tooltip("Glow of thin cloud edges near the sun.")]
    [Range(0f, 3f)] public float silverLining = 1.2f;
    [Tooltip("Distance (m) over which far clouds fade into the sky colour.")]
    [Min(100f)] public float horizonFade = 21000f;
    [Tooltip("How much the blue of the sky is paled, most at the horizon (0 = the skybox as it is).")]
    [Range(0f, 1f)] public float haze = 0.5f;

    [Header("Storm Sky")]
    [Tooltip("Colour the clear sky turns towards in a storm (it is also greyed out). " +
             "Darker = gloomier storms.")]
    public Color stormSkyTint = new Color(0.62f, 0.66f, 0.72f);
    [Tooltip("How far the sky goes towards the storm colour at full storm.")]
    [Range(0f, 1f)] public float stormSkyAmount = 0.85f;
    [Tooltip("Play mode: how much weaker the sunlight is overall at full storm (thick, hazy air), " +
             "on top of the cloud shadows.")]
    [Range(0f, 1f)] public float stormSunDim = 0.5f;

    [Header("Ambient Light")]
    [Tooltip("Take over Lighting > Environment Lighting with a 3-colour gradient set here (sky above, " +
             "horizon around, sea below). It looks the same in the editor and in Play mode, and goes " +
             "grey and darker as storms build. Off = Unity's own ambient, untouched by the weather.")]
    public bool controlAmbient = true;
    [Tooltip("Light from above (the open sky). Less blue = warmer models.")]
    public Color ambientSky = new Color(0.60f, 0.67f, 0.76f);
    [Tooltip("Light from around the horizon (hits the sides of the sail, hull and sailor).")]
    public Color ambientHorizon = new Color(0.70f, 0.68f, 0.64f);
    [Tooltip("Light bounced up from the sea.")]
    public Color ambientGround = new Color(0.20f, 0.25f, 0.28f);
    [Range(0f, 2f)] public float ambientIntensity = 1f;
    [Tooltip("How much darker the ambient light gets at full storm (it is also greyed by the storm tint).")]
    [Range(0f, 1f)] public float stormAmbientDarken = 0.35f;

    [Header("Environment Reflections")]
    [Tooltip("Drive Lighting > Environment Reflections > Intensity Multiplier from the wind: Calm value " +
             "up to Start Wind, easing to Storm value at End Wind.")]
    public bool controlReflections = true;
    [Range(0f, 1f)] public float reflectionCalm = 1f;
    [Range(0f, 1f)] public float reflectionStorm = 0.6f;
    [Tooltip("Wind speed (m/s) where the reflections start to dim.")]
    [Min(0f)] public float reflectionStartWind = 7f;
    [Tooltip("Wind speed (m/s) where they reach the Storm value.")]
    [Min(0f)] public float reflectionEndWind = 15f;

    [Header("Shadows")]
    [Tooltip("How much sunlight a thick cloud blocks.")]
    [Range(0f, 1f)] public float shadowStrength = 0.6f;
    [Tooltip("Play mode: dim the sun by the cloud shadow at the boat, so the boat and sailor are shaded too.")]
    public bool shadeObjects = true;
    [Tooltip("Where the boat is (found automatically: the boat's mass model, else the main camera).")]
    public Transform focus;
    [Tooltip("The sun (found automatically: Lighting > Sun Source, else the first directional light).")]
    public Light sun;

    [Header("Read-only")]
    [SerializeField, Range(0f, 1f)] float currentCoverage;
    [SerializeField, Range(0f, 1f)] float shadowAtFocus = 1f;
    [SerializeField, Range(0f, 1f)] float stormAmount;
    [SerializeField] float reflectionIntensity = 1f;
    float _reflWind = -1f;

    const int Size = 512;
    const float DetailScale = 4f; // mip 3 + log2(4) = mip 5 for the detail layer in shadows

    Texture2D _noise;
    float[] _shapeMip3, _billowMip5;
    int _builtSeed = int.MinValue;
    Vector2 _offA, _offB;
    float _baseIntensity = -1f;
    bool _dimming;
    // Unity's own environment lighting from before we took over, to give it back
    [SerializeField, HideInInspector] bool _envTaken;
    [SerializeField, HideInInspector] UnityEngine.Rendering.AmbientMode _envMode;
    [SerializeField, HideInInspector] Color _envSky, _envEquator, _envGround;
    [SerializeField, HideInInspector] float _envIntensity;

    static readonly int NoiseId = Shader.PropertyToID("_CloudNoise");
    static readonly int ParamsId = Shader.PropertyToID("_CloudParams");
    static readonly int OffsetId = Shader.PropertyToID("_CloudOffset");
    static readonly int ShapeId = Shader.PropertyToID("_CloudShape");
    static readonly int LitId = Shader.PropertyToID("_CloudLit");
    static readonly int ShadeId = Shader.PropertyToID("_CloudShade");
    static readonly int SunId = Shader.PropertyToID("_CloudSun");
    static readonly int MiscId = Shader.PropertyToID("_CloudMisc");
    static readonly int MapAId = Shader.PropertyToID("_CloudMapA");
    static readonly int MapBId = Shader.PropertyToID("_CloudMapB");
    static readonly int MapShiftId = Shader.PropertyToID("_CloudMapShift");
    static readonly int MapInfoId = Shader.PropertyToID("_CloudMapInfo");
    static readonly int FormId = Shader.PropertyToID("_CloudForm");
    static readonly int SkyTintId = Shader.PropertyToID("_CloudSkyTint");

    public float CurrentCoverage => currentCoverage;
    public float ShadowAtFocus => shadowAtFocus;

    void OnEnable()
    {
        currentCoverage = TargetCoverage();
        FindRefs();
        BuildNoise();
        if (Application.isPlaying && sun != null) { _baseIntensity = sun.intensity; _dimming = true; }
        Push(0f);
    }

    void OnDisable()
    {
        if (_dimming && sun != null && _baseIntensity >= 0f) sun.intensity = _baseIntensity;
        _dimming = false;
        ReleaseAmbient();
        Shader.SetGlobalVector(ParamsId, Vector4.zero); // turns the clouds off everywhere
        ReleaseMaps();
    }

    void OnDestroy()
    {
        if (_noise != null) { if (Application.isPlaying) Destroy(_noise); else DestroyImmediate(_noise); }
    }

    void OnValidate()
    {
        if (!isActiveAndEnabled) return;
        if (seed != _builtSeed) BuildNoise();
        if (!Application.isPlaying) currentCoverage = TargetCoverage();
        _whole = true;       // show the change at once
        Push(0f);
    }

    void Update()
    {
        if (_noise == null || seed != _builtSeed) BuildNoise();
        float dt = Application.isPlaying ? Time.deltaTime : 0f;

        float target = TargetCoverage();
        if (!Application.isPlaying || coverageChangeTime <= 0f) currentCoverage = target;
        else currentCoverage = Mathf.MoveTowards(currentCoverage, target, dt / coverageChangeTime);

        Push(dt);
    }

    float TargetCoverage()
    {
        if (!followWind) return coverage;
        float w = WeatherController.Instance != null ? WeatherController.Instance.WindSpeed : 6f;
        return Mathf.Lerp(coverageCalm, coverageGale, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(calmWindSpeed, galeWindSpeed, w)));
    }

    float CurrentDetail()
    {
        if (!followWind) return detail;
        float w = WeatherController.Instance != null ? WeatherController.Instance.WindSpeed : 6f;
        return Mathf.Lerp(detail, detailGale, Mathf.SmoothStep(0f, 1f, w / galeWindSpeed));
    }

    void FindRefs()
    {
        if (sun == null) sun = RenderSettings.sun;
        if (sun == null)
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                if (l.type == LightType.Directional) { sun = l; break; }
        if (focus == null)
        {
            var boat = FindAnyObjectByType<BoatMassModel>();
            if (boat != null) focus = boat.transform;
            else if (Camera.main != null) focus = Camera.main.transform;
        }
    }

    // Sends everything to the shaders and moves the clouds with the wind.
    void Push(float dt)
    {
        // the CPU copies can be missing or of another size for a moment after a script reload
        if (_noise == null || _shapeMip3 == null || _shapeMip3.Length != Size / 8 * (Size / 8)) return;
        float invTile = 1f / tileSize;

        Vector3 wind = WeatherController.Instance != null ? WeatherController.Instance.WindVector : Vector3.zero;
        Vector2 drift = new Vector2(wind.x, wind.z) * (driftMultiplier * dt * invTile);
        _offA = Frac(_offA - drift);
        _drifted += drift * tileSize;
        _boil += (1f + 0.15f * wind.magnitude) * dt;      // the lumps rise through the heaps, slowly (chosen)
        // detail moves with the clouds and a bit faster, in the same direction, which reshapes them
        // (faster in strong wind)
        Vector2 w2 = new Vector2(wind.x, wind.z);
        float ws = w2.magnitude;
        Vector2 wd = ws > 1e-3f ? w2 / ws : Vector2.right;
        Vector2 morph = wd * ((shapeChangeMin + ws * shapeChange) * dt * invTile);
        _offB = Frac(_offB - (drift + morph) * DetailScale);

        float c = currentCoverage;
        float dark = overcastDarkening * c * c;
        Color shade = shadeColor * (1f - dark);
        Color lit = Color.Lerp(litColor, shade * 1.25f, c * c * c * 0.6f);
        Color sunTint = sun != null ? sun.color : Color.white;
        lit *= sunTint; shade *= Color.Lerp(Color.white, sunTint, 0.5f);

        Vector3 toSun = sun != null ? -sun.transform.forward : Vector3.up;

        Shader.SetGlobalTexture(NoiseId, _noise);
        Shader.SetGlobalVector(ParamsId, new Vector4(c, sharpness, invTile, cloudHeight));
        Shader.SetGlobalVector(OffsetId, new Vector4(_offA.x, _offA.y, _offB.x, _offB.y));
        Shader.SetGlobalVector(ShapeId, new Vector4(CurrentDetail(), DetailScale, selfShadow, horizonFade));
        Shader.SetGlobalVector(LitId, (Vector4)lit.linear);
        Shader.SetGlobalVector(ShadeId, (Vector4)shade.linear);
        Shader.SetGlobalVector(FormId, new Vector4(puffHeight, haze, 0f, 0f));
        // storm amount follows the (gradually changing) cover, so the sky darkens with the clouds
        float lo = followWind ? coverageCalm : 0.3f, hi = followWind ? coverageGale : 0.95f;
        stormAmount = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(lo, hi, c));
        Color st = stormSkyTint.linear;
        Shader.SetGlobalVector(SkyTintId, new Vector4(st.r, st.g, st.b, stormAmount * stormSkyAmount));
        ApplyAmbient(st);
        ApplyReflections(dt);
        Shader.SetGlobalVector(SunId, new Vector4(toSun.x, toSun.y, toSun.z, shadowStrength));

        // cloud shadow at the boat; dim the sun by it (Play mode only, so the Inspector value stays put)
        Vector3 fp = focus != null ? focus.position : Vector3.zero;
        shadowAtFocus = ShadowAt(fp, toSun, c, invTile);
        float comp = 1f;
        if (_dimming && sun != null && _baseIntensity >= 0f)
        {
            if (shadeObjects)
            {
                sun.intensity = _baseIntensity * shadowAtFocus * (1f - stormSunDim * stormAmount);
                comp = 1f / Mathf.Max(shadowAtFocus, 0.05f);
            }
            else sun.intensity = _baseIntensity * (1f - stormSunDim * stormAmount);
        }
        Shader.SetGlobalVector(MiscId, new Vector4(Size, comp, silverLining, domeRadius));
        PaintMaps(dt, c, toSun, invTile);
    }

    // ---------- the map of the sky ----------

    RenderTexture _mapOld, _mapNew, _mapNext;
    Vector2 _placeOld, _placeNew, _placeNext;      // drift + camera (m) each was painted for
    Vector2 _drifted;                              // how far the clouds have gone since the start (m)
    Material _painter;
    Texture3D _lumps;
    UnityEngine.Rendering.CommandBuffer _cmd;
    float _rows, _blend = 1f, _boil;
    int _row;
    bool _whole = true;                            // paint the next map at once
    Hash128 _painted;

    void PaintMaps(float dt, float cover, Vector3 toSun, float invTile)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
        if (_painter == null)
        {
            var sh = Resources.Load<Shader>("CloudMap");
            if (sh == null) return;
            _painter = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
        }
        if (_lumps == null) _lumps = Lumps();
        if (_mapNew == null || _mapNew.width != mapSize || !_mapNew.IsCreated())
        {
            ReleaseMaps(false);
            _mapOld = Map(); _mapNew = Map(); _mapNext = Map();
            _whole = true;
        }
        var cam = Camera.main;
        Vector2 eye = cam != null ? new Vector2(cam.transform.position.x, cam.transform.position.z) : Vector2.zero;

        // outside Play nothing moves: paint only when something was changed
        if (!Application.isPlaying)
        {
            var now = new Hash128();
            now.Append(cover); now.Append(cloudHeight); now.Append(tileSize); now.Append(CurrentDetail()); now.Append(domeRadius); now.Append(seed);
            now.Append(puffHeight); now.Append(lumpSize); now.Append(lumpDepth); now.Append(horizonFade); now.Append(toSun.x); now.Append(toSun.y); now.Append(toSun.z);
            _whole = now != _painted; _painted = now;
        }
        else if ((eye - _placeEye).sqrMagnitude > 1e6f) _whole = true;       // the camera jumped a kilometre

        if (_whole)
        {
            Begin(cover, toSun, invTile, eye);
            Rows(0, mapSize);
            _mapNext.GenerateMips();
            (_mapNew, _mapNext) = (_mapNext, _mapNew); _placeNew = _placeNext;
            Graphics.CopyTexture(_mapNew, _mapOld); _placeOld = _placeNew;
            _blend = 1f; _row = 0; _rows = 0f; _whole = false;
        }
        else if (Application.isPlaying)
        {
            float share = Mathf.Min(dt, 0.1f) / mapSeconds;
            _blend = Mathf.Min(_blend + share, 1f);
            if (_row == 0 && _rows <= 0f) Begin(cover, toSun, invTile, eye);
            _rows += share * mapSize;
            int upTo = Mathf.Min((int)_rows, mapSize);
            if (upTo > _row) { Rows(_row, upTo); _row = upTo; }
            if (_row >= mapSize && _blend >= 1f)
            {
                _mapNext.GenerateMips();
                (_mapOld, _mapNew, _mapNext) = (_mapNew, _mapNext, _mapOld);
                _placeOld = _placeNew; _placeNew = _placeNext;
                _blend = 0f; _row = 0; _rows = 0f;
            }
        }
        Shader.SetGlobalTexture(MapAId, _mapOld); Shader.SetGlobalTexture(MapBId, _mapNew);
        // a cloud now at q was at q - (drift since) when the map was painted
        Vector2 a = -_drifted - _placeOld, b = -_drifted - _placeNew;
        Shader.SetGlobalVector(MapShiftId, new Vector4(a.x, a.y, b.x, b.y));
        Shader.SetGlobalVector(MapInfoId, new Vector4(Mathf.SmoothStep(0f, 1f, _blend), 2.8f / mapSize, 0f, 1f));
    }

    Vector2 _placeEye;

    // fixes the weather and the place for the whole of the next map
    void Begin(float cover, Vector3 toSun, float invTile, Vector2 eye)
    {
        _placeNext = eye - _drifted; _placeEye = eye;
        _painter.SetVector("_PaintField", new Vector4(cover, CurrentDetail(), lumpDepth, 1f / lumpSize));
        // the noise's offsets, with the camera at the origin; the lumps move with the detail
        _painter.SetVector("_PaintOffset", new Vector4(Mathf.Repeat(_offA.x + eye.x * invTile, 1f), Mathf.Repeat(_offA.y + eye.y * invTile, 1f),
                                                       Mathf.Repeat(_offB.x + eye.x * invTile * DetailScale, 1f), Mathf.Repeat(_offB.y + eye.y * invTile * DetailScale, 1f)));
        Vector2 lump = (eye - _drifted) / lumpSize;
        _painter.SetVector("_PaintLump", new Vector4(Mathf.Repeat(lump.x, 1f), Mathf.Repeat(lump.y, 1f), Mathf.Repeat(_boil / lumpSize, 1f), mapSize));
        _painter.SetVector("_PaintPlace", new Vector4(_placeNext.x * invTile, _placeNext.y * invTile, _placeNext.x / lumpSize, _placeNext.y / lumpSize));
        _painter.SetVector("_PaintSun", toSun);
        _painter.SetTexture("_Lumps", _lumps);
    }

    void Rows(int from, int to)
    {
        if (_cmd == null) _cmd = new UnityEngine.Rendering.CommandBuffer { name = "Cloud map" };
        _cmd.Clear();
        _cmd.SetRenderTarget(_mapNext, 0);
        _cmd.EnableScissorRect(new Rect(0, from, mapSize, to - from));
        _cmd.DrawProcedural(Matrix4x4.identity, _painter, 0, MeshTopology.Triangles, 3);
        _cmd.DisableScissorRect();
        Graphics.ExecuteCommandBuffer(_cmd);
    }

    RenderTexture Map()
    {
        var rt = new RenderTexture(mapSize, mapSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
        {
            name = "Cloud map", useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        rt.Create();
        return rt;
    }

    void ReleaseMaps(bool all = true)
    {
        foreach (var o in new Object[] { _mapOld, _mapNew, _mapNext, all ? _painter : null, all ? _lumps : null })
        {
            if (o == null) continue;
            if (o is RenderTexture rt) rt.Release();
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }
        _mapOld = _mapNew = _mapNext = null;
        if (!all) return;
        _painter = null; _lumps = null; _cmd?.Release(); _cmd = null; _whole = true; _painted = default;
        Shader.SetGlobalVector(MapInfoId, Vector4.zero);
    }

    // Round lumps in space, in three sizes, repeating every tile: 1 in the middle of a lump, 0 in the hollows between.
    static Texture3D Lumps()
    {
        const int N = 64;
        var px = new byte[N * N * N];
        int[] cells = { 4, 9, 19 }; float[] share = { 0.58f, 0.28f, 0.14f };
        System.Threading.Tasks.Parallel.For(0, N, z =>
        {
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float sum = 0f;
                    for (int o = 0; o < 3; o++) sum += share[o] * Lump((x + 0.5f) / N, (y + 0.5f) / N, (z + 0.5f) / N, cells[o]);
                    px[x + N * (y + N * z)] = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(sum));
                }
        });
        var t = new Texture3D(N, N, N, TextureFormat.R8, true) { name = "Cloud lumps", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave };
        t.SetPixelData(px, 0);
        t.Apply(true, true);
        return t;
    }

    static float Lump(float u, float v, float w, int cells)
    {
        float x = u * cells, y = v * cells, z = w * cells, best = 4f;
        int cx = (int)x, cy = (int)y, cz = (int)z;
        for (int k = -1; k <= 1; k++)
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    uint h = (uint)(Mod(cx + i, cells) * 73856093 ^ Mod(cy + j, cells) * 19349663 ^ Mod(cz + k, cells) * 83492791 ^ cells * 2654435);
                    h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                    float dx = cx + i + (h & 1023) / 1023f - x, dy = cy + j + ((h >> 10) & 1023) / 1023f - y, dz = cz + k + ((h >> 20) & 1023) / 1023f - z;
                    best = Mathf.Min(best, dx * dx + dy * dy + dz * dz);
                }
        return 1f - Mathf.Min(Mathf.Sqrt(best), 1f);
    }

    // Ambient light as a sky / horizon / ground gradient, greyed and darkened by the storm the same
    // way the skybox is (StormSky in SailingClouds.hlsl). Unity updates its ambient at once for
    // gradients, so this is cheap enough to do every frame.
    void ApplyAmbient(Color stormTintLinear)
    {
        if (!controlAmbient) { ReleaseAmbient(); return; }
        if (!_envTaken)
        {
            _envMode = RenderSettings.ambientMode;
            _envSky = RenderSettings.ambientSkyColor;
            _envEquator = RenderSettings.ambientEquatorColor;
            _envGround = RenderSettings.ambientGroundColor;
            _envIntensity = RenderSettings.ambientIntensity;
            _envTaken = true;
        }
        float a = stormAmount * stormSkyAmount;
        float k = ambientIntensity * (1f - stormAmbientDarken * stormAmount);
        Color tint = stormTintLinear.gamma;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Storm(ambientSky, tint, a) * k;
        RenderSettings.ambientEquatorColor = Storm(ambientHorizon, tint, a) * k;
        RenderSettings.ambientGroundColor = Storm(ambientGround, tint, a) * k;
    }

    static Color Storm(Color c, Color tint, float a)
    {
        float lum = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
        return Color.Lerp(c, new Color(lum * tint.r, lum * tint.g, lum * tint.b), a);
    }

    // Environment reflection strength from the wind. The wind used here follows the real one
    // gradually (same timing as the cloud cover), so the reflections fade in step with the sky.
    void ApplyReflections(float dt)
    {
        if (!controlReflections) return;
        float w = WeatherController.Instance != null ? WeatherController.Instance.WindSpeed : 6f;
        if (_reflWind < 0f || dt <= 0f || coverageChangeTime <= 0f) _reflWind = w;
        else _reflWind = Mathf.Lerp(_reflWind, w, Mathf.Clamp01(dt * 3f / coverageChangeTime));
        float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(reflectionStartWind, Mathf.Max(reflectionEndWind, reflectionStartWind + 0.01f), _reflWind));
        reflectionIntensity = Mathf.Lerp(reflectionCalm, reflectionStorm, t);
        RenderSettings.reflectionIntensity = reflectionIntensity;
    }

    // Gives Unity its own environment lighting back.
    void ReleaseAmbient()
    {
        if (!_envTaken) return;
        RenderSettings.ambientMode = _envMode;
        RenderSettings.ambientSkyColor = _envSky;
        RenderSettings.ambientEquatorColor = _envEquator;
        RenderSettings.ambientGroundColor = _envGround;
        RenderSettings.ambientIntensity = _envIntensity;
        _envTaken = false;
        if (_envMode == UnityEngine.Rendering.AmbientMode.Skybox) DynamicGI.UpdateEnvironment();
    }

    // Same as CloudShadow() in SailingClouds.hlsl, on the CPU.
    float ShadowAt(Vector3 p, Vector3 toSun, float cover, float invTile)
    {
        float sy = Mathf.Max(toSun.y, 0.1f);
        float qx = p.x + toSun.x / sy * (cloudHeight - p.y);
        float qz = p.z + toSun.z / sy * (cloudHeight - p.y);
        float u = qx * invTile, v = qz * invTile;
        float n1 = Bilinear(_shapeMip3, Size / 8, u + _offA.x, v + _offA.y);
        float n2 = Bilinear(_billowMip5, Size / 32, u * DetailScale + _offB.x, v * DetailScale + _offB.y);
        float n = n1 + (n2 - 0.5f) * CurrentDetail();
        float d = Mathf.Clamp01((n - (1f - cover)) * sharpness);
        return 1f - d * shadowStrength;
    }

    static float Bilinear(float[] m, int s, float u, float v)
    {
        float x = u * s - 0.5f, y = v * s - 0.5f;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        int xa = Mod(x0, s), xb = Mod(x0 + 1, s), ya = Mod(y0, s), yb = Mod(y0 + 1, s);
        float a = Mathf.Lerp(m[ya * s + xa], m[ya * s + xb], fx);
        float b = Mathf.Lerp(m[yb * s + xa], m[yb * s + xb], fx);
        return Mathf.Lerp(a, b, fy);
    }

    static int Mod(int a, int m) { int r = a % m; return r < 0 ? r + m : r; }
    static Vector2 Frac(Vector2 v) => new Vector2(v.x - Mathf.Floor(v.x), v.y - Mathf.Floor(v.y));

    // ---------- noise texture ----------

    // R = cloud shape: tiling fractal Perlin noise with rounded lumps. G = billows: round bumps in three sizes.
    // Both are histogram-equalised, so 'coverage' is roughly the covered fraction.
    void BuildNoise()
    {
        _builtSeed = seed;
        var shape = new float[Size * Size]; var billow = new float[Size * Size];
        var rnd = new System.Random(seed);
        var gx = new float[64 * 64]; var gy = new float[64 * 64];
        for (int i = 0; i < gx.Length; i++)
        {
            double a = rnd.NextDouble() * Mathf.PI * 2.0;
            gx[i] = (float)System.Math.Cos(a); gy[i] = (float)System.Math.Sin(a);
        }
        int[] periods = { 4, 8, 16, 32, 64 };
        System.Threading.Tasks.Parallel.For(0, Size, y =>
        {
            for (int x = 0; x < Size; x++)
            {
                float u = x / (float)Size, v = y / (float)Size, sum = 0f, amp = 1f, norm = 0f;
                for (int o = 0; o < periods.Length; o++)
                {
                    int p = periods[o];
                    sum += amp * Perlin(u * p, v * p, p, gx, gy, o * 17);
                    norm += amp; amp *= 0.42f;
                }
                float lumps = 0.65f * Bumps(u, v, 8, 3) + 0.35f * Bumps(u, v, 19, 5);
                shape[y * Size + x] = sum / norm + 0.45f * lumps;
                billow[y * Size + x] = 0.55f * Bumps(u, v, 7, 7) + 0.3f * Bumps(u, v, 16, 11) + 0.15f * Bumps(u, v, 37, 13);
            }
        });
        Equalise(shape); Equalise(billow);

        // a texture kept over a script reload may be from an older version of this code
        if (_noise != null && (_noise.width != Size || _noise.format != TextureFormat.RG16)) DestroyImmediate(_noise);
        if (_noise == null)
        {
            _noise = new Texture2D(Size, Size, TextureFormat.RG16, true, true)
            {
                name = "CloudNoise", wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear, hideFlags = HideFlags.DontSave
            };
        }
        var px = new byte[Size * Size * 2];
        for (int i = 0; i < shape.Length; i++)
        {
            px[2 * i] = (byte)Mathf.RoundToInt(shape[i] * 255f); px[2 * i + 1] = (byte)Mathf.RoundToInt(billow[i] * 255f);
            shape[i] = px[2 * i] / 255f; billow[i] = px[2 * i + 1] / 255f;
        }
        _noise.SetPixelData(px, 0);
        _noise.Apply(true, false);

        // CPU copies of the mips the shadow uses (box filtered, like the GPU's mips)
        _shapeMip3 = shape; _billowMip5 = billow;
        for (int s = Size; s > Size / 8; s /= 2) _shapeMip3 = Downsample(_shapeMip3, s);
        for (int s = Size; s > Size / 32; s /= 2) _billowMip5 = Downsample(_billowMip5, s);
    }

    // value -> its rank, so the result is evenly spread over 0..1
    static void Equalise(float[] f)
    {
        var idx = new int[f.Length];
        for (int i = 0; i < idx.Length; i++) idx[i] = i;
        System.Array.Sort((float[])f.Clone(), idx);
        for (int r = 0; r < idx.Length; r++) f[idx[r]] = r / (float)(idx.Length - 1);
    }

    // Round bumps (1 at the middle of each, falling with the distance to the nearest one), repeating every tile.
    static float Bumps(float u, float v, int cells, int salt)
    {
        float x = u * cells, y = v * cells, best = 4f;
        int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
        for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                uint h = (uint)(Mod(cx + i, cells) * 73856093 ^ Mod(cy + j, cells) * 19349663 ^ salt * 83492791);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                float dx = cx + i + (h & 0xffff) / 65535f - x, dy = cy + j + (h >> 16) / 65535f - y;
                best = Mathf.Min(best, dx * dx + dy * dy);
            }
        return 1f - Mathf.Min(Mathf.Sqrt(best), 1f);
    }

    static float[] Downsample(float[] src, int s)
    {
        int h = s / 2;
        var dst = new float[h * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < h; x++)
                dst[y * h + x] = 0.25f * (src[(2 * y) * s + 2 * x] + src[(2 * y) * s + 2 * x + 1] +
                                          src[(2 * y + 1) * s + 2 * x] + src[(2 * y + 1) * s + 2 * x + 1]);
        return dst;
    }

    // Perlin noise that repeats every 'period' cells.
    static float Perlin(float x, float y, int period, float[] gx, float[] gy, int salt)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        float u = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f);
        float v = fy * fy * fy * (fy * (fy * 6f - 15f) + 10f);
        float n00 = Grad(x0, y0, fx, fy, period, gx, gy, salt);
        float n10 = Grad(x0 + 1, y0, fx - 1f, fy, period, gx, gy, salt);
        float n01 = Grad(x0, y0 + 1, fx, fy - 1f, period, gx, gy, salt);
        float n11 = Grad(x0 + 1, y0 + 1, fx - 1f, fy - 1f, period, gx, gy, salt);
        return Mathf.Lerp(Mathf.Lerp(n00, n10, u), Mathf.Lerp(n01, n11, u), v);
    }

    static float Grad(int ix, int iy, float dx, float dy, int period, float[] gx, float[] gy, int salt)
    {
        ix = Mod(ix, period); iy = Mod(iy, period);
        int h = ((ix * 73856093) ^ (iy * 19349663) ^ (salt * 83492791)) & 0x7fffffff;
        int g = h % gx.Length;
        return gx[g] * dx + gy[g] * dy;
    }
}
