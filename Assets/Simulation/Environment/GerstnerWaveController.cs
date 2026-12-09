using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Generates a wind-driven sea from the scene's WeatherController and feeds it to the
/// GerstnerWater shader. Also exposes CPU-side sampling (GetHeight) so floating objects
/// match the GPU surface.
///
/// The real wind (WeatherController) is never applied directly. A "sea state" chases it:
///  - wind speed sets the peak wavelength, longest wave (Pierson-Moskowitz sea) and the wave
///    height (fitted to the WMO Beaufort table, see Height Coefficient / Height Exponent),
///  - when the sea is still catching up to a stronger wind it is steeper, when it is settling
///    after the wind dropped it is flatter,
///  - every wave turns towards a new wind direction at its own pace: short chop follows quickly,
///    long swell keeps its old heading for a while (a natural cross-sea during a wind shift).
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class GerstnerWaveController : MonoBehaviour
{
    public const int MaxWaves = 128; // must match MAX_WAVES in the shader

    [Header("Target")]
    public Material waterMaterial;
    [Tooltip("Optional. Used by GetHeight() as the base water level.")]
    public Transform waterSurface;

    [Header("Weather")]
    [Tooltip("Optional. Leave empty to use the WeatherController in the scene. " +
             "Without any WeatherController the fallback wind below is used.")]
    public WeatherController weather;
    [Tooltip("Used only when there is no WeatherController.")]
    [Knots] public float fallbackWindSpeed = 6f;
    [Tooltip("Used only when there is no WeatherController. Direction the waves travel in degrees (0 = +X axis, 90 = +Z axis).")]
    [Range(0f, 360f)] public float windDirection = 0f;

    [Header("Sea State (how fast the sea follows the wind)")]
    [Tooltip("Seconds the sea needs to catch up with a stronger or weaker wind speed (about 63% of the way).")]
    [Min(0.1f)] public float seaResponseTime = 30f;
    [Tooltip("The sea calms down slower than it builds up. 2 = twice as slow.")]
    [Min(1f)] public float decayTimeFactor = 2f;

    [Header("Wind Direction Changes (waves never rotate: they fade out and regrow on the new heading)")]
    [Tooltip("Base time in seconds before waves that point the wrong way start fading out after the wind direction changed. " +
             "Independent of Sea Response Time. Lower = the sea turns faster.")]
    [Min(0.1f)] public float directionResponseTime = 20f;
    [Tooltip("How long the shortest chop waits after the wind turned before it starts fading out, as a fraction of Direction Response Time.")]
    [Range(0.02f, 1f)] public float shortWaveResponse = 0.1f;
    [Tooltip("How long the longest swell waits before fading out, as a multiple of Direction Response Time. " +
             "Old swell lingering while new chop grows is what makes the cross-sea.")]
    [Range(0.5f, 5f)] public float swellResponse = 1.5f;
    [Tooltip("A wave is replaced once its heading is more than this many degrees away from where it would be for the current wind.")]
    [Range(2f, 60f)] public float headingTolerance = 15f;
    [Tooltip("Fade out / fade in length in wave periods. Short waves have short periods, so chop turns over in seconds and big swell takes about a minute.")]
    [Range(2f, 20f)] public float fadePeriods = 6f;

    [Header("Wind -> Waves")]
    [Tooltip("Shortest wave in metres (the fine chop).")]
    [Min(0.05f)] public float minWavelength = 0.25f;
    [Tooltip("Hard limit for the longest wave in metres, so a gale can't create absurdly long waves.")]
    [Min(5f)] public float maxWavelengthLimit = 200f;
    [Tooltip("Multiplies the wavelength the wind builds (0.83 x windspeed^2 metres at 1). Lower = shorter, choppier sea, e.g. a small lake.")]
    [Min(0.05f)] public float wavelengthScale = 1f;
    [Tooltip("Significant wave height = Height Coefficient x windspeed ^ Height Exponent (metres, m/s).\n" +
             "Defaults 0.0425 and 1.66 fit the WMO Beaufort table's probable wave heights for the open sea " +
             "(force 4 ~1 m, 6 ~3 m, 8 ~5.5 m, 10 ~9 m, 12 ~14 m).\n" +
             "0.022 and 2 give the Pierson-Moskowitz fully developed sea (days of wind, unlimited fetch): " +
             "about 60% higher in strong wind.")]
    [Min(0f)] public float heightCoefficient = 0.0425f;
    [Tooltip("See Height Coefficient.")]
    [Range(1f, 2.5f)] public float heightExponent = 1.66f;
    [Tooltip("Multiplies the wave height from the formula above, e.g. below 1 for a lake or small sea with little fetch.")]
    [Min(0f)] public float heightScale = 1f;

    [Header("Steepness (growing / steady / decaying sea)")]
    [Tooltip("Steepness (amplitude x wavenumber) when the sea has caught up with the wind.")]
    [Range(0.01f, 0.15f)] public float steepnessSteady = 0.04f;
    [Tooltip("Steepness while the sea is still growing towards a stronger wind.")]
    [Range(0.01f, 0.15f)] public float steepnessGrowing = 0.05f;
    [Tooltip("Steepness while the sea settles after the wind dropped.")]
    [Range(0.01f, 0.15f)] public float steepnessDecaying = 0.03f;
    [Tooltip("Wind speed difference (m/s) between real and sea wind at which steepness reaches the growing/decaying value.")]
    [Min(0.1f)] public float steepnessGapRange = 3f;

    [Header("Wave Count & Seed")]
    [Range(1, MaxWaves)] public int waveCount = 64;
    public int seed = 1234;

    [Header("Wavelength Distribution")]
    [Tooltip("Where the waves sit between min and max wavelength.\n" +
             "X: wave (0 = first ... 1 = last). Y: 0 = shortest ... 1 = longest (log scale).\n" +
             "A straight diagonal spreads them evenly; bend it to put more waves at the short or long end. " +
             "The sea keeps the same energy whatever you do here.")]
    public AnimationCurve wavelengthDistribution = AnimationCurve.Linear(0f, 0f, 1f, 1f);
    [Tooltip("Optional extra shaping on top of the wind spectrum.\n" +
             "X: 0 = shortest ... 1 = longest wavelength. Y: height multiplier (flat 1 = pure wind spectrum).")]
    public AnimationCurve spectrumShape = AnimationCurve.Constant(0f, 1f, 1f);

    [Header("Direction Spread (tied to the sea's wind speed)")]
    [Tooltip("Waves deviate randomly up to +/- this many degrees from the wind direction in a calm sea. 180 = waves from everywhere.")]
    [Range(0f, 180f)] public float spreadCalm = 75f;
    [Tooltip("Same in a very strong wind (long swell always deviates less than short chop).")]
    [Range(0f, 180f)] public float spreadStrong = 12f;
    [Tooltip("Sea wind speed (m/s) at and below which the spread is the calm value.")]
    [Min(0f)] public float spreadCalmWind = 2f;
    [Tooltip("Sea wind speed (m/s) at and above which the spread is the strong value.")]
    [Min(0.1f)] public float spreadStrongWind = 18f;

    [Header("Shape & Motion")]
    [Tooltip("0 = pure sine waves, 1 = sharpest crests the surface allows without looping over itself.")]
    [Range(0f, 1f)] public float choppiness = 0.7f;
    [Tooltip("Random variation in each wave's amplitude and wavelength (wavelengths jitter within their slot of the distribution).")]
    [Range(0f, 1f)] public float randomness = 0.4f;
    [Range(0f, 3f)] public float speedMultiplier = 1f;
    [Min(0.1f)] public float gravity = 9.81f;
    [Range(0f, 5f)] public float timeScale = 1f;

    [Header("Foam")]
    [Tooltip("Tileable texture that breaks up the foam into fine bubbles. Leave empty to use the built-in one " +
             "(Assets/Resources/GerstnerFoam). It is assigned to the water material for you.")]
    public Texture foamTexture;

    [Header("Sky Reflection")]
    [Tooltip("Copy the panoramic texture, tint, exposure and rotation of the scene skybox (Lighting > Skybox Material) into the water material so it reflects the sky at full resolution.")]
    public bool syncSkyboxReflection = true;
    [Tooltip("Optional: use this skybox material instead of the one set in the Lighting window.")]
    public Material skyboxOverride;

    [Header("Surface Sampling (floating objects, buoyancy)")]
    [Tooltip("Waves shorter than this (metres) are ignored by GetHeight / GetNormal / GetVelocity. " +
             "Fine ripples can't lift a boat, so this makes sampling cheaper without changing how the sea looks. 0 = use every wave.")]
    [Min(0f)] public float samplingMinWavelength = 0.5f;

    [Header("Persistent Foam (Play mode only)")]
    [Tooltip("Foam that lingers behind the crests and slowly dissolves. Uses a foam map that follows the camera.")]
    public bool persistentFoam = true;
    [Tooltip("Foam map texels per side. 512 is plenty; 256 is cheaper and coarser.")]
    [Range(128, 1024)] public int foamMapResolution = 512;
    [Tooltip("Metres covered by the foam map, centred on the camera. Bigger = more distance with trails but coarser foam.")]
    [Min(10f)] public float foamMapSize = 80f;
    [Tooltip("Seconds until foam has faded to about a third of its strength.")]
    [Min(0.1f)] public float foamLifetime = 3f;
    [Tooltip("How quickly breaking crests lay down foam. Higher = denser, whiter trails.")]
    [Min(0.1f)] public float foamInjectRate = 6f;
    [Tooltip("Crest sharpness needed to make foam (same scale as the material's Foam Threshold).")]
    [Range(0f, 1f)] public float foamInjectThreshold = 0.12f;
    [Tooltip("Softness of the foam threshold above.")]
    [Range(0.01f, 1f)] public float foamInjectSoftness = 0.15f;
    [Tooltip("Foam slides along with the wind: this fraction of the wind speed (0 = foam stays where it formed).")]
    [Range(0f, 0.2f)] public float foamDrift = 0.03f;
    [Tooltip("Optional. The foam map is centred on this camera. Empty = Camera.main.")]
    public Camera foamCamera;
    [Tooltip("How often the foam map (and the hull waves) are advanced, per second. The foam is a slow field and the hull waves " +
             "already step at 60 Hz, so 60 looks the same as updating every frame but costs half as much at 120 fps. 0 = every frame.")]
    [Min(0f)] public float foamUpdateRate = 60f;

    [Header("Hull Waves (Play mode only; needs Persistent Foam)")]
    [Tooltip("Simulate the waves the hull pushes up (bow wave, wake). They lift the water surface and make foam where they break.")]
    public bool hullWaves = true;
    [Tooltip("How fast the hull's waves travel (m/s). The wake only forms a V once the boat is faster than this; slower waves make a narrower V.")]
    [Min(0.3f)] public float hullWaveSpeed = 1.6f;
    [Tooltip("How strongly gravity pulls the raised or lowered water back to flat (rad/s). Higher = waves stay closer to the hull and settle sooner; also makes them more water-like.")]
    [Range(0.5f, 8f)] public float hullWaveRestore = 3f;
    [Tooltip("Seconds until the hull's waves have died down to about a third.")]
    [Min(0.1f)] public float hullWaveLifetime = 2.5f;
    [Tooltip("Scale of the hull waves on the water surface (1 = as simulated).")]
    [Range(0f, 4f)] public float hullWaveHeight = 1f;
    [Tooltip("Wave height (m) above which the hull's waves start to make foam.")]
    [Min(0.005f)] public float hullWaveFoamHeight = 0.05f;
    [Tooltip("Wave slope above which the hull's waves start to make foam.")]
    [Min(0.02f)] public float hullWaveFoamSlope = 0.2f;
    [Tooltip("How quickly breaking hull waves lay down foam.")]
    [Min(0f)] public float hullWaveFoamRate = 8f;

    [Header("Shallow Water (needs an enabled Seabed in the scene)")]
    [Tooltip("Let the water depth change the waves: they grow as they run into shallow water (shoaling, linear wave theory), " +
             "the water moves more to and fro than up and down there, and they break where the water is too shallow for them. " +
             "Off, or no Seabed: open-sea waves everywhere.")]
    public bool depthEffects = true;
    [Tooltip("Largest significant wave height as a share of the water depth (depth-limited breaking). 0.6 = Thornton and Guza's " +
             "surf-zone value (rms height 0.42 x depth) for the significant height.")]
    [Range(0.3f, 1f)] public float breakingRatio = 0.6f;
    [Tooltip("Share of their open-sea height that the short waves (chop) keep in shallow water, whatever breaking, the " +
             "depth and an island's shadow do to the swell: the wind raises chop again within a few metres, so the sea " +
             "is never flat up to the waterline. 0 = the short waves break and shade like the rest.")]
    [Range(0f, 1f)] public float shoreChop = 1f;
    [Tooltip("Waves shorter than half this wavelength (m) count fully as chop, fading out to none at this wavelength.")]
    [Min(0.5f)] public float shoreChopWavelength = 3f;
    [Tooltip("Bend the crests over the seabed (refraction): waves slow down and shorten in shallow water, turn to face the " +
             "shallows, wrap round an island and grow where they converge. Worked out per wave on a grid over the terrain " +
             "(eikonal equation, on a worker thread). Off: each wave keeps its open-sea direction and wavelength.")]
    public bool refraction = true;
    [Tooltip("Refraction grid nodes per side over the terrain.")]
    [Range(32, 256)] public int refractionResolution = 128;

    [Header("Live Sea State (read-only, overwritten every frame)")]
    [SerializeField, Knots] float liveSeaWindSpeed;
    [SerializeField] float livePeakWavelength;
    [SerializeField] float liveWaveHeight;
    [SerializeField] float liveSteepness;
    [SerializeField] float liveSpread;
    [SerializeField] int liveTurningWaves;

    static readonly int WaveAId = Shader.PropertyToID("_GerstnerWaveA");
    static readonly int WaveBId = Shader.PropertyToID("_GerstnerWaveB");
    static readonly int WaveCountId = Shader.PropertyToID("_WaveCount");
    static readonly int TotalAmpId = Shader.PropertyToID("_TotalAmplitude");
    static readonly int WaveTimeId = Shader.PropertyToID("_WaveTime");
    static readonly int CullMarginId = Shader.PropertyToID("_CullMargin");
    static readonly int FoamTexId = Shader.PropertyToID("_FoamTex");

    static readonly int FoamMapId = Shader.PropertyToID("_FoamMap");
    static readonly int FoamMapParamsId = Shader.PropertyToID("_FoamMapParams");
    static readonly int FmOriginId = Shader.PropertyToID("_MapOrigin");
    static readonly int FmSizeId = Shader.PropertyToID("_MapSize");
    static readonly int FmResId = Shader.PropertyToID("_MapRes");
    static readonly int FmShiftId = Shader.PropertyToID("_Shift");
    static readonly int FmDecayId = Shader.PropertyToID("_Decay");
    static readonly int FmInjectId = Shader.PropertyToID("_Inject");
    static readonly int FmThresholdId = Shader.PropertyToID("_Threshold");
    static readonly int FmSoftnessId = Shader.PropertyToID("_Softness");
    static readonly int FmKCutId = Shader.PropertyToID("_KCut");
    static readonly int FmSourcesId = Shader.PropertyToID("_Sources");
    static readonly int FmSourceCountId = Shader.PropertyToID("_SourceCount");
    static readonly int FmSourceDtId = Shader.PropertyToID("_SourceDt");

    /// <summary>Things that lay foam on the water (the hull): they register here and the foam map asks them every update.</summary>
    public interface IFoamEmitter
    {
        /// <summary>Append foam stamps (x = world X, y = world Z, z = radius in m, w = foam per second) to dst starting at count; return the new count.</summary>
        int CollectFoam(Vector4[] dst, int count);
    }
    public static readonly List<IFoamEmitter> FoamEmitters = new List<IFoamEmitter>();

    /// <summary>Things that push the water (the hull): the wave map asks them every update.</summary>
    public interface IWaveEmitter
    {
        /// <summary>Append pushes (x = world X, y = world Z, z = radius in m, w = upward push in m/s^2) to dst starting at count; return the new count.</summary>
        int CollectWaves(Vector4[] dst, int count);
    }
    public static readonly List<IWaveEmitter> WaveEmitters = new List<IWaveEmitter>();
    readonly Vector4[] _waveSources = new Vector4[128];

    static readonly int HwMapId = Shader.PropertyToID("_HullWaveMap");
    static readonly int HwParamsId = Shader.PropertyToID("_HullWaveParams");
    static readonly int HwInfoId = Shader.PropertyToID("_HullWaveInfo");
    static readonly int HwKId = Shader.PropertyToID("_K");
    static readonly int HwBId = Shader.PropertyToID("_B");
    static readonly int HwVDampId = Shader.PropertyToID("_VDamp");
    static readonly int HwHDampId = Shader.PropertyToID("_HDamp");
    static readonly int HwStepDtId = Shader.PropertyToID("_StepDt");
    static readonly int WaveTexId = Shader.PropertyToID("_WaveTex");
    static readonly int WaveFoamOnId = Shader.PropertyToID("_WaveFoamOn");
    static readonly int WaveFoamRateId = Shader.PropertyToID("_WaveFoamRate");
    static readonly int WaveFoamHeightId = Shader.PropertyToID("_WaveFoamHeight");
    static readonly int WaveFoamSlopeId = Shader.PropertyToID("_WaveFoamSlope");

    // hull wave map state
    RenderTexture _wvA, _wvB; // _wvA = latest
    Material _wvMat;
    int _wvRes; float _wvSize;
    int _wvOriginX, _wvOriginZ;
    bool _wvValid;
    float _wvAcc;
    const int MaxFoamSources = 128;
    readonly Vector4[] _foamSources = new Vector4[MaxFoamSources];

    static readonly int SkyTexId = Shader.PropertyToID("_SkyTex");
    static readonly int SkyCubeId = Shader.PropertyToID("_SkyCube");
    static readonly int SkyTintId = Shader.PropertyToID("_SkyTint");
    static readonly int SkyExposureId = Shader.PropertyToID("_SkyExposure");
    static readonly int SkyRotationId = Shader.PropertyToID("_SkyRotation");
    static readonly int UseSkyTexId = Shader.PropertyToID("_UseSkyTex");
    static readonly int EnvReflResId = Shader.PropertyToID("_EnvReflectionResolution");

    // Property names used by Unity's Skybox/Panoramic (_MainTex) and Skybox/Cubemap (_Tex) shaders
    static readonly int PanoTexId = Shader.PropertyToID("_MainTex");
    static readonly int CubeTexId = Shader.PropertyToID("_Tex");
    static readonly int PanoTintId = Shader.PropertyToID("_Tint");
    static readonly int PanoExposureId = Shader.PropertyToID("_Exposure");
    static readonly int PanoRotationId = Shader.PropertyToID("_Rotation");

    // (dir.x, dir.z, amplitude, k)
    readonly Vector4[] _waveA = new Vector4[MaxWaves];
    // (steepness Q, omega, phase, unused). The phase is accumulated on the CPU every frame
    // (the shader gets no time), so wavelength and direction can change without the waves jumping.
    readonly Vector4[] _waveB = new Vector4[MaxWaves];

    // Per wave random numbers, fixed by the seed
    readonly float[] _rAmp = new float[MaxWaves];
    readonly float[] _rLen = new float[MaxWaves];
    readonly float[] _rDir = new float[MaxWaves];
    readonly float[] _rPhase = new float[MaxWaves];
    // Per wave state that evolves over time
    readonly float[] _heading = new float[MaxWaves]; // fixed for a wave's life, changes only when it is reborn
    readonly float[] _phase = new float[MaxWaves];
    readonly float[] _env = new float[MaxWaves];     // 0..1 fade multiplier
    readonly float[] _timer = new float[MaxWaves];
    readonly byte[] _state = new byte[MaxWaves];     // see WaveState
    readonly System.Random _turnRnd = new System.Random();

    const byte Alive = 0, Waiting = 1, FadingOut = 2, FadingIn = 3, Inactive = 255;

    int _count;
    float _totalAmplitude = 1f;
    float _lastRealtime;
    float _simTime; // clock for the water's foam / detail-normal scrolling
    Texture _defaultFoam;
    bool _triedDefaultFoam;
    Texture _lastFoam;

    // Persistent foam map state
    RenderTexture _foamA, _foamB; // _foamA = latest
    Material _foamMat;
    int _foamRes;
    int _originX, _originZ;       // map corner in whole texels (world = index * texel size)
    bool _foamValid;
    Vector2 _driftAcc;            // wind drift not yet applied (in texels)
    float _foamSize;

    int _cachedSeed;
    bool _randomsReady;
    bool _anglesReady;
    bool _seaReady;
    bool _steepReady;
    float _seaSpeed;
    float _steepSmooth;

    [Header("Testing")]
    [Tooltip("Hold the sea flat (0 m waves) whatever the weather says. The test runner switches this on and off; leave it off.")]
    public bool forceFlatSea;

    /// <summary>Significant wave height of the sea right now (m).</summary>
    public float LiveWaveHeight => liveWaveHeight;

    /// <summary>Jumps the sea to the current weather at once (no gradual build-up). Used by the test runner.</summary>
    public void SnapToWeather() { Step(0f, true); }

    float TargetWindSpeed
    {
        get
        {
            if (forceFlatSea) return 0f;
            WeatherController w = weather != null ? weather : WeatherController.Instance;
            return Mathf.Max(0f, w != null ? w.windSpeed : fallbackWindSpeed);
        }
    }

    float TargetWindDirection
    {
        get
        {
            WeatherController w = weather != null ? weather : WeatherController.Instance;
            return w != null ? w.windDirection : windDirection;
        }
    }

    void OnEnable()
    {
        _lastRealtime = Time.realtimeSinceStartup;
        _seaReady = false;
        _steepReady = false;
        _anglesReady = false;
        Step(0f, true);
    }

    void OnValidate()
    {
        // In edit mode there is nothing to animate: show the inspector change at once.
        Step(0f, !Application.isPlaying);
    }

    float _nextSkySync;

    void Update() { using (PerfMarkers.WavesUpdate.Auto()) UpdateStep(); }

    void UpdateStep()
    {
        float now = Time.realtimeSinceStartup;
        float dt = Application.isPlaying ? Time.deltaTime : now - _lastRealtime;
        _lastRealtime = now;
        dt = Mathf.Clamp(dt, 0f, 0.25f);

        // Edit mode has no transitions: the sea simply matches the weather.
        Step(dt, !Application.isPlaying);

        // Optimization: the sky settings almost never change, so in Play mode push them to the
        // material only twice a second instead of every frame (edit mode still syncs every frame).
        if (waterMaterial != null && (!Application.isPlaying || now >= _nextSkySync))
        {
            SyncSkybox();
            _nextSkySync = now + 0.5f;
        }

        // The foam map is a full-screen-sized pass over a 512 x 512 map with every wave in it: at 120 fps, doing it every frame
        // was the most expensive thing after the water itself. Frames in between just add their time up.
        float foamDt = dt * timeScale;
        if (Application.isPlaying && persistentFoam && foamUpdateRate > 0f && _foamValid)
        {
            _foamAcc += foamDt;
            if (_foamAcc < 0.9f / foamUpdateRate) return;   // 0.9: a frame that lands just short of the interval doesn't wait a whole extra one
            foamDt = _foamAcc;
        }
        _foamAcc = 0f;
        UpdateFoamMap(foamDt);
    }

    float _foamAcc;

    void OnDisable()
    {
        DisableFoamMap();
        DisableHullWaves();
        Shader.SetGlobalVector(RefrInfoId, Vector4.zero);
        if (_rfTex != null) { DestroyImmediate(_rfTex); _rfTex = null; }
        if (_rfKrTex != null) { DestroyImmediate(_rfKrTex); _rfKrTex = null; }
        _refr = null; _refrJob = null; _rfDirty = false;
        for (int i = 0; i < MaxWaves; i++) { _rf[i] = null; _rfValid[i] = false; }
    }

    /// <summary>
    /// Copies the skybox texture and its tint/exposure/rotation to the water material so the
    /// water reflects the sky at full resolution. Works with Skybox/Cubemap and Skybox/Panoramic
    /// (latitude-longitude, 360). For other skybox shaders the water falls back to URP's
    /// environment reflection (Lighting > Environment Reflections).
    /// </summary>
    public void SyncSkybox()
    {
        if (waterMaterial == null) return;

        Material sky = skyboxOverride != null ? skyboxOverride : RenderSettings.skybox;
        float mode = 0f;
        if (syncSkyboxReflection && sky != null)
        {
            Texture tex = null;
            if (sky.HasProperty(CubeTexId)) tex = sky.GetTexture(CubeTexId);
            if (tex == null && sky.HasProperty(PanoTexId)) tex = sky.GetTexture(PanoTexId);

            if (tex is Cubemap cube)
            {
                waterMaterial.SetTexture(SkyCubeId, cube);
                mode = 2f;
            }
            else if (tex is Texture2D tex2D)
            {
                waterMaterial.SetTexture(SkyTexId, tex2D);
                mode = 1f;
            }

            if (mode > 0f)
            {
                waterMaterial.SetColor(SkyTintId, sky.HasProperty(PanoTintId) ? sky.GetColor(PanoTintId) : new Color(0.5f, 0.5f, 0.5f, 0.5f));
                waterMaterial.SetFloat(SkyExposureId, sky.HasProperty(PanoExposureId) ? sky.GetFloat(PanoExposureId) : 1f);
                waterMaterial.SetFloat(SkyRotationId, sky.HasProperty(PanoRotationId) ? sky.GetFloat(PanoRotationId) : 0f);
            }
        }

        waterMaterial.SetFloat(UseSkyTexId, mode);
        waterMaterial.SetFloat(EnvReflResId, RenderSettings.defaultReflectionResolution);
    }


    /// <summary>Gives the water material its foam texture (the field above, or the built-in one).</summary>
    void SyncFoam()
    {
        Texture tex = foamTexture;
        if (tex == null)
        {
            if (!_triedDefaultFoam)
            {
                _defaultFoam = Resources.Load<Texture>("GerstnerFoam");
                _triedDefaultFoam = true;
            }
            tex = _defaultFoam;
        }
        if (tex != null && tex != _lastFoam)
        {
            waterMaterial.SetTexture(FoamTexId, tex);
            _lastFoam = tex;
        }
    }

    [ContextMenu("Randomize Seed")]
    public void RandomizeSeed()
    {
        seed = Random.Range(0, 100000);
        Step(0f, true);
    }

    /// <summary>Recomputes all waves at once from the current weather and uploads them (no transition).</summary>
    public void Rebuild()
    {
        Step(0f, true);
    }

    void EnsureRandoms()
    {
        if (_randomsReady && _cachedSeed == seed) return;

        // Same random stream per wave as before, independent of other settings
        var rnd = new System.Random(seed);
        for (int i = 0; i < MaxWaves; i++)
        {
            _rAmp[i] = (float)rnd.NextDouble();
            _rLen[i] = (float)rnd.NextDouble();
            _rDir[i] = (float)rnd.NextDouble();
            _rPhase[i] = (float)rnd.NextDouble();
            _phase[i] = _rPhase[i] * 2f * Mathf.PI;
            _env[i] = 1f;
            _state[i] = Alive;
        }
        _cachedSeed = seed;
        _randomsReady = true;
        _anglesReady = false;
    }

    /// <summary>
    /// Advances the sea state by dt seconds and uploads the waves.
    /// snap = jump straight to the weather (start-up, edit mode) instead of chasing it.
    /// </summary>
    void Step(float dt, bool snap)
    {
        _count = Mathf.Clamp(waveCount, 1, MaxWaves);
        EnsureRandoms();

        // ---- Sea wind speed chases the real wind ----
        float targetSpeed = TargetWindSpeed;
        float targetDir = TargetWindDirection;

        if (snap || !_seaReady)
        {
            _seaSpeed = targetSpeed;
            _seaReady = true;
        }
        else if (dt > 0f)
        {
            float tau = Mathf.Max(0.01f, seaResponseTime * (targetSpeed > _seaSpeed ? 1f : decayTimeFactor));
            _seaSpeed = Mathf.Lerp(_seaSpeed, targetSpeed, 1f - Mathf.Exp(-dt / tau));
        }

        // ---- Steepness: steeper while growing, flatter while decaying ----
        float gap = targetSpeed - _seaSpeed; // > 0 growing, < 0 decaying, 0 steady
        float gapN = Mathf.Clamp(gap / Mathf.Max(0.01f, steepnessGapRange), -1f, 1f);
        float steepTarget = gapN >= 0f
            ? Mathf.Lerp(steepnessSteady, steepnessGrowing, gapN)
            : Mathf.Lerp(steepnessSteady, steepnessDecaying, -gapN);

        if (snap || !_steepReady)
        {
            _steepSmooth = steepTarget;
            _steepReady = true;
        }
        else if (dt > 0f)
        {
            // Smooth, so an instant wind change eases the steepness in instead of snapping it
            float tauS = Mathf.Max(0.5f, seaResponseTime * 0.1f);
            _steepSmooth = Mathf.Lerp(_steepSmooth, steepTarget, 1f - Mathf.Exp(-dt / tauS));
        }
        float steep = Mathf.Max(0.005f, _steepSmooth);

        // ---- Wind speed -> sea size (Pierson-Moskowitz fully developed sea) ----
        float lo = Mathf.Max(0.05f, minWavelength);
        float limit = Mathf.Max(maxWavelengthLimit, lo * 4f);
        float peak = Mathf.Clamp(wavelengthScale * 0.83f * _seaSpeed * _seaSpeed, lo * 3f, limit * 0.5f);
        float hi = Mathf.Clamp(peak * 3f, lo * 4f, limit);
        float hs = heightScale * heightCoefficient * Mathf.Pow(_seaSpeed, heightExponent)
                 * (steep / Mathf.Max(steepnessSteady, 0.005f));

        float logLo = Mathf.Log(lo);
        float logHi = Mathf.Log(hi);
        float slot = _count > 1 ? 1f / (_count - 1) : 0f;
        float h = Mathf.Max(slot * 0.5f, 0.01f);
        float simDt = dt * timeScale;
        _simTime += simDt;

        // Directional spread narrows as the sea's wind builds
        float st = Mathf.Clamp01(Mathf.InverseLerp(spreadCalmWind, Mathf.Max(spreadStrongWind, spreadCalmWind + 0.1f), _seaSpeed));
        float spread = Mathf.Lerp(spreadCalm, spreadStrong, st * st * (3f - 2f * st));
        int turning = 0;

        // Pass 1: wavelength, direction, phase and relative amplitude of every wave
        float sumA2 = 0f;
        for (int i = 0; i < MaxWaves; i++)
        {
            if (i >= _count)
            {
                _waveA[i] = Vector4.zero;
                _waveB[i] = Vector4.zero;
                _state[i] = Inactive; // when Wave Count rises again this wave grows in on the current heading
                continue;
            }

            // Position on the distribution curve, jittered within this wave's slot
            float t = _count > 1 ? i * slot : 1f;
            t = Mathf.Clamp01(t + (_rLen[i] - 0.5f) * slot * randomness);
            float d = Mathf.Clamp01(wavelengthDistribution.Evaluate(t)); // 0 = shortest, 1 = longest
            float len = Mathf.Exp(Mathf.Lerp(logLo, logHi, d));

            // How many waves share this part of the range. The spectrum is energy per wavelength,
            // so a crowded part of the curve gives each wave less, keeping the total sea the same.
            float t0 = Mathf.Clamp01(t - h);
            float t1 = Mathf.Clamp01(t + h);
            float dens = Mathf.Max(0.02f,
                (wavelengthDistribution.Evaluate(t1) - wavelengthDistribution.Evaluate(t0)) / Mathf.Max(t1 - t0, 1e-4f));

            // Pierson-Moskowitz amplitude per wave: r * exp(-0.625 r^2), r = wavelength / peak wavelength
            float r = len / peak;
            float amp = r * Mathf.Exp(-0.625f * r * r) * Mathf.Sqrt(dens)
                      * Mathf.Max(0f, spectrumShape.Evaluate(d))
                      * Mathf.Lerp(1f, 0.6f + 0.8f * _rAmp[i], randomness);

            float k = 2f * Mathf.PI / len;

            // Where this wave would head for the current wind. Long swell follows the wind
            // closely, short chop spreads out more.
            float ideal = targetDir + (_rDir[i] * 2f - 1f) * spread * Mathf.Lerp(1f, 0.35f, d);

            // A wave never rotates. If it points the wrong way it waits (long swell waits longest),
            // fades out, takes the new heading while invisible, and grows back.
            if (snap || !_anglesReady)
            {
                _heading[i] = ideal;
                _env[i] = 1f;
                _state[i] = Alive;
            }
            else if (_state[i] == Inactive)
            {
                _heading[i] = ideal;
                _env[i] = 0f;
                _timer[i] = 0f;
                _state[i] = FadingIn;
            }
            else if (dt > 0f)
            {
                float err = Mathf.Abs(Mathf.DeltaAngle(_heading[i], ideal));
                float period = Mathf.Sqrt(2f * Mathf.PI * len / Mathf.Max(gravity, 0.1f));
                float fadeTime = Mathf.Clamp(fadePeriods * period, 3f, 90f);

                switch (_state[i])
                {
                    case Alive:
                        if (err > headingTolerance)
                        {
                            float wait = directionResponseTime * Mathf.Lerp(shortWaveResponse, swellResponse, d)
                                       * Mathf.Lerp(0.3f, 1.2f, (float)_turnRnd.NextDouble());
                            _timer[i] = wait;
                            _state[i] = Waiting;
                        }
                        break;

                    case Waiting:
                        if (err < headingTolerance * 0.5f) // wind came back: no need to turn
                        {
                            _state[i] = Alive;
                            break;
                        }
                        _timer[i] -= dt;
                        if (_timer[i] <= 0f)
                        {
                            _timer[i] = 0f;
                            _state[i] = FadingOut;
                        }
                        break;

                    case FadingOut:
                    {
                        _timer[i] += dt;
                        float x = Mathf.Clamp01(_timer[i] / fadeTime);
                        _env[i] = 1f - x * x * (3f - 2f * x);
                        if (x >= 1f)
                        {
                            _env[i] = 0f;
                            _heading[i] = ideal; // invisible right now, so no pop
                            _phase[i] = (float)_turnRnd.NextDouble() * 2f * Mathf.PI;
                            _timer[i] = 0f;
                            _state[i] = FadingIn;
                        }
                        break;
                    }

                    case FadingIn:
                    {
                        _timer[i] += dt;
                        float x = Mathf.Clamp01(_timer[i] / fadeTime);
                        _env[i] = x * x * (3f - 2f * x);
                        if (x >= 1f)
                        {
                            _env[i] = 1f;
                            _state[i] = Alive;
                        }
                        break;
                    }
                }
            }
            if (_state[i] != Alive) turning++;
            float rad = _heading[i] * Mathf.Deg2Rad;

            float omega = Mathf.Sqrt(gravity * k) * speedMultiplier;

            // Accumulate the phase: stays continuous when k or the direction change over time
            _phase[i] = Mathf.Repeat(_phase[i] - omega * simDt, 2f * Mathf.PI);

            _waveA[i] = new Vector4(Mathf.Cos(rad), Mathf.Sin(rad), amp, k);
            _waveB[i] = new Vector4(0f, omega, _phase[i], _rfValid[i] && refraction ? 1f : 0f);   // w: refraction field ready
            sumA2 += amp * amp;
        }
        _anglesReady = true;

        // Pass 2: scale to the significant wave height.
        // For random phases the surface std-dev is sqrt(sum(a^2) / 2) and Hs = 4 * std-dev,
        // so the sea keeps the same overall size whatever the wave count is.
        float scale = sumA2 > 0f ? (hs * 0.25f) / Mathf.Sqrt(sumA2 * 0.5f) : 0f;
        float sumKA = 0f;
        for (int i = 0; i < _count; i++)
        {
            float k = _waveA[i].w;
            float amp = Mathf.Min(_waveA[i].z * scale, steep / k); // steepness cap: no spikes
            _waveA[i].z = amp;
            sumKA += k * amp;
        }

        // Pass 3: crest sharpness. sum(Q * k * A) = choppiness <= 1, so the surface never loops over itself.
        float q = choppiness / Mathf.Max(sumKA, 1e-5f);
        for (int i = 0; i < _count; i++)
        {
            _waveB[i].x = q;
            _waveA[i].z *= _env[i]; // fading waves, applied last so the rest of the sea doesn't change
        }

        // Used by the shader to colour troughs/crests: roughly +-1 at typical wave extremes
        _totalAmplitude = Mathf.Max(hs * 0.5f, 0.05f);

        // How far any surface point can be pushed from its flat position (vertical + horizontal).
        // The shader uses it to skip tessellating patches that are outside the camera view.
        float sumAmp = 0f;
        for (int i = 0; i < _count; i++) sumAmp += _waveA[i].z;

        // Shallow water: per wave and depth, how much higher and how much longer-swinging the waves are (see BuildShoalTable)
        BuildShoalTable();
        UpdateRefraction();
        float cullMargin = Mathf.Max(sumAmp, _shoalMaxAmpSum) + Mathf.Max(sumAmp * q, _shoalMaxHorSum) + 0.5f;

        liveSeaWindSpeed = _seaSpeed;
        livePeakWavelength = peak;
        liveWaveHeight = hs;
        liveSteepness = steep;
        liveSpread = spread;
        liveTurningWaves = turning;

        if (waterMaterial != null)
        {
            waterMaterial.SetVectorArray(WaveAId, _waveA);
            waterMaterial.SetVectorArray(WaveBId, _waveB);
            waterMaterial.SetFloat(WaveCountId, _count);
            waterMaterial.SetFloat(TotalAmpId, _totalAmplitude);
            waterMaterial.SetFloat(WaveTimeId, _simTime); // wave motion itself is baked into the phases
            waterMaterial.SetFloat(CullMarginId, cullMargin);
            SyncFoam();
        }

        RebuildSampling();
    }

    // ------------------------------------------------------------------
    // Shallow water (needs a Seabed)
    //
    // Each wave keeps its open-sea wavelength, direction and speed (its phase is shared by the whole sea), but its height and
    // the shape of its orbits change with the local depth h, from linear (Airy) wave theory:
    //  - shoaling: a wave carries its energy forward at the group velocity cg. In shallow water cg drops, so the energy piles
    //    up and the wave grows: height factor Ks = sqrt(cg0 / cg) (energy flux kept, waves meeting the depth contours head on,
    //    no friction). Ks first dips to 0.91 at kh ~ 1.3, then rises without limit as h -> 0,
    //  - the water near the surface moves coth(kh) times further to and fro than up and down (flat ellipses, not circles),
    //  - depth-limited breaking: the sea's significant height cannot exceed breakingRatio x h; where it would, every wave is
    //    scaled down by the same factor (the energy goes into the surf). That share is also handed to the shader as surf foam.
    // k h comes from the dispersion relation w^2 = g k tanh(k h) with w^2 = g k0 (the open-sea wavenumber k0).
    // Refraction (the crests turning, shortening and slowing) is worked out separately per wave (WaveRefraction) and
    // multiplies in its own height factor Kr. Not modelled: diffraction, reflection, friction on the bottom.
    //
    // The factors depend only on the wave and the depth, so they are worked out for 64 depths (closer together in shallow
    // water) and looked up. The same table drives the water surface on the GPU and the sampling the hull uses.
    // ------------------------------------------------------------------

    /// <summary>Depths in the shallow-water table (must match SHOAL_BINS in the water shader).</summary>
    public const int ShoalBins = 64;
    static readonly int ShoalTableId = Shader.PropertyToID("_ShoalTable");
    static readonly int ShoalInfoId = Shader.PropertyToID("_ShoalInfo");
    static readonly int ShoreChopId = Shader.PropertyToID("_ShoreChop");

    /// <summary>Least height factor wave i keeps in the shallows (chop the wind keeps raising; must match ChopFloor in
    /// GerstnerShallow.hlsl). k = its open-sea wavenumber.</summary>
    float ChopFloor(float k)
    {
        float lc = Mathf.Max(shoreChopWavelength, 0.5f);
        return shoreChop * Mathf.Clamp01((lc - 2f * Mathf.PI / Mathf.Max(k, 1e-6f)) / (0.5f * lc));
    }

    // linear-theory factors, index j * MaxWaves + i (depth bin j, wave i); rebuilt only when the wavenumbers change
    readonly float[] _ksT = new float[ShoalBins * MaxWaves];    // shoaling coefficient Ks
    readonly float[] _cothT = new float[ShoalBins * MaxWaves];  // coth(k h)
    readonly float[] _tableK = new float[MaxWaves];
    int _tableCount = -1;
    float _tableDmax = -1f, _tableG = -1f;
    // same index: on the height (Ks) and on the horizontal motion (Ks coth hq); breaking is applied per point from _tr
    readonly float[] _fa = new float[ShoalBins * MaxWaves], _fh = new float[ShoalBins * MaxWaves];
    // per depth bin: breakingRatio x h / (significant height of the shoaled sea), the cap is min(1, _tr / KrRms)
    readonly float[] _tr = new float[ShoalBins];
    Color[] _shoalPixels;
    Texture2D _shoalTex;
    bool _shoalOn;
    float _shoalDmax, _shoalMaxAmpSum, _shoalMaxHorSum;

    /// <summary>True while a seabed shapes the waves.</summary>
    public bool ShallowWaterActive => _shoalOn && Seabed.Active != null;

    /// <summary>Water depth (m) under world (x, z) at calm level; +infinity where there is no seabed.</summary>
    public float DepthAt(float x, float z)
    {
        var sb = Seabed.Active;
        return sb == null ? float.PositiveInfinity : BaseY - sb.BottomY(x, z);
    }

    /// <summary>Depth of table bin j (m): bins are spaced evenly in sqrt(depth), so the shallow end, where the
    /// factors change fastest, gets most of them.</summary>
    float BinDepth(int j, float dmax) { float s = j / (float)(ShoalBins - 1); return dmax * s * s; }

    /// <summary>Linear-theory shoaling coefficient and coth(k h) for a wave whose open-sea k0 h is x0.</summary>
    static void LinearShoal(double x0, out float ks, out float coth)
    {
        if (x0 <= 1e-9) { ks = 0f; coth = 0f; return; }          // dry
        if (x0 > 12.0) { ks = 1f; coth = 1f; return; }           // deep: tanh(12) = 1 - 8e-11
        double x = x0 / System.Math.Sqrt(System.Math.Tanh(x0));  // Eckart's estimate of k h, then Newton on x tanh x = x0
        for (int it = 0; it < 6; it++)
        {
            double t = System.Math.Tanh(x);
            x -= (x * t - x0) / (t + x * (1.0 - t * t));
        }
        double th = System.Math.Tanh(x);
        double n = 0.5 * (1.0 + 2.0 * x / System.Math.Sinh(2.0 * x));   // cg / c
        ks = (float)(1.0 / System.Math.Sqrt(2.0 * n * th));              // sqrt(cg0 / cg), cg0 = c0 / 2, c / c0 = tanh(kh)
        coth = (float)System.Math.Min(1.0 / th, 1000.0);
    }

    void BuildShoalTable()
    {
        _shoalOn = depthEffects && Seabed.Active != null;
        if (!_shoalOn)
        {
            Shader.SetGlobalVector(ShoalInfoId, Vector4.zero);
            _shoalMaxAmpSum = _shoalMaxHorSum = 0f;
            return;
        }

        // Deeper than one longest wavelength every wave is a deep-water wave (k h > 2 pi: Ks within 0.01 % of 1).
        float kMin = float.MaxValue;
        for (int i = 0; i < _count; i++) if (_waveA[i].w > 0f) kMin = Mathf.Min(kMin, _waveA[i].w);
        float dmax = Mathf.Clamp(2f * Mathf.PI / kMin, 1f, 1000f);

        bool rebuild = _tableCount != _count || _tableG != gravity || Mathf.Abs(_tableDmax - dmax) > 0.002f * dmax;
        for (int i = 0; i < _count && !rebuild; i++)
            if (Mathf.Abs(_tableK[i] - _waveA[i].w) > 0.002f * _waveA[i].w) rebuild = true;
        if (rebuild)
        {
            for (int i = 0; i < _count; i++) _tableK[i] = _waveA[i].w;
            _tableCount = _count; _tableDmax = dmax; _tableG = gravity;
            for (int j = 0; j < ShoalBins; j++)
            {
                float h = BinDepth(j, dmax);
                for (int i = 0; i < _count; i++)
                {
                    LinearShoal((double)_tableK[i] * h, out float ks, out float coth);
                    _ksT[j * MaxWaves + i] = ks; _cothT[j * MaxWaves + i] = coth;
                }
            }
        }
        _shoalDmax = _tableDmax;

        if (_shoalPixels == null) _shoalPixels = new Color[ShoalBins * MaxWaves];
        float maxAmp = 0f, maxHor = 0f;
        float gamma = breakingRatio;
        for (int j = 0; j < ShoalBins; j++)
        {
            float h = BinDepth(j, _shoalDmax);
            int row = j * MaxWaves;
            // significant height the shoaled sea would have here: 4 x sqrt(sum a^2 / 2)
            float s2 = 0f;
            for (int i = 0; i < _count; i++) { float a = _waveA[i].z * _ksT[row + i]; s2 += a * a; }
            float hs = 4f * Mathf.Sqrt(0.5f * s2);
            float r = h <= 0f ? 0f : hs > 1e-6f ? Mathf.Min(gamma * h / hs, 1000f) : 1000f;
            _tr[j] = r;
            float cap = Mathf.Min(1f, r);
            // keep the crests from looping over: the horizontal squeeze sum(Q k a_h) stays within the choppiness
            float comp = 0f;
            for (int i = 0; i < _count; i++)
                comp += _waveB[i].x * _waveA[i].w * _waveA[i].z * _ksT[row + i] * cap * _cothT[row + i];
            float hq = comp > choppiness && comp > 0f ? choppiness / comp : 1f;
            float ampSum = 0f, horSum = 0f;
            for (int i = 0; i < _count; i++)
            {
                float ks = _ksT[row + i], g = ks * _cothT[row + i] * hq;
                _fa[row + i] = ks; _fh[row + i] = g;
                ampSum += _waveA[i].z * ks * cap; horSum += _waveB[i].x * _waveA[i].z * g * cap;
                _shoalPixels[i * ShoalBins + j] = new Color(ks, g, r, 0f);
            }
            maxAmp = Mathf.Max(maxAmp, ampSum); maxHor = Mathf.Max(maxHor, horSum);
        }
        float krMax = RefractionActive ? WaveRefraction.MaxKr : 1f;   // focusing can lift a wave this much more
        _shoalMaxAmpSum = maxAmp * krMax; _shoalMaxHorSum = maxHor * krMax;

        if (_shoalTex == null)
            _shoalTex = new Texture2D(ShoalBins, MaxWaves, TextureFormat.RGBAFloat, false, true)
            {
                name = "ShoalTable", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
        _shoalTex.SetPixels(_shoalPixels);
        _shoalTex.Apply(false, false);
        Shader.SetGlobalTexture(ShoalTableId, _shoalTex);
        Shader.SetGlobalVector(ShoalInfoId, new Vector4(BaseY, _shoalDmax, ShoalBins, 1f));
        Shader.SetGlobalVector(ShoreChopId, new Vector4(Mathf.Max(shoreChopWavelength, 0.5f), shoreChop, 0f, 0f));
    }

    // Factors for the packed sampling waves at one place (1 = open sea).
    readonly float[] _fA = new float[MaxWaves], _fH = new float[MaxWaves];
    readonly float[] _fKs = new float[MaxWaves], _fHv = new float[MaxWaves];   // shoaling and horizontal/vertical swing ratio
    readonly int[] _sIdx = new int[MaxWaves];
    bool _fOnes;
    // Refracted waves at that place (used when _rHere): phase offset + clock, local wavevector and direction, amplitudes.
    readonly float[] _rPh = new float[MaxWaves], _rKx = new float[MaxWaves], _rKz = new float[MaxWaves], _rKl = new float[MaxWaves];
    readonly float[] _rA = new float[MaxWaves], _rHx = new float[MaxWaves], _rHz = new float[MaxWaves], _rH = new float[MaxWaves];
    bool _rHere;

    void LocalFactors(float x, float z)
    {
        _rHere = false;
        float u = -1f;
        if (_shoalOn)
        {
            var sb = Seabed.Active;
            if (sb != null)
            {
                float h = BaseY - sb.BottomY(x, z);
                if (h < _shoalDmax) u = Mathf.Sqrt(Mathf.Max(h, 0f) / _shoalDmax) * (ShoalBins - 1);
            }
        }
        bool inGrid = RefractionActive && RefrCell(x, z, out _, out _, out _, out _);
        if (u < 0f && !inGrid)
        {
            if (!_fOnes) { for (int n = 0; n < _sCount; n++) { _fA[n] = 1f; _fH[n] = 1f; } _fOnes = true; }
            return;
        }
        _fOnes = false;
        float krRms = inGrid ? RefrKrRms(x, z) : 1f;
        if (u >= 0f)
        {
            int j = Mathf.Min((int)u, ShoalBins - 2);
            float t = u - j;
            float r = _tr[j] + (_tr[j + 1] - _tr[j]) * t;
            float cap = Mathf.Min(1f, r / Mathf.Max(krRms, 1e-3f));
            for (int n = 0; n < _sCount; n++)
            {
                int a = j * MaxWaves + _sIdx[n], b = a + MaxWaves;
                float ks = _fa[a] + (_fa[b] - _fa[a]) * t, g = _fh[a] + (_fh[b] - _fh[a]) * t;
                _fKs[n] = ks; _fHv[n] = ks > 1e-6f ? Mathf.Min(g / ks, 2f) : 0f;
                _fA[n] = ks * cap;
                _fH[n] = g * cap;
            }
        }
        else for (int n = 0; n < _sCount; n++) { _fA[n] = 1f; _fH[n] = 1f; _fKs[n] = 1f; _fHv[n] = 1f; }
        if (!inGrid)
        {
            // the chop the wind keeps raising never breaks away (see shoreChop)
            for (int n = 0; n < _sCount; n++)
            {
                float fl = ChopFloor(_sK[n]) * Mathf.Min(_fKs[n], 1f);
                if (fl > _fA[n]) { _fA[n] = fl; _fH[n] = fl * _fHv[n]; }
            }
            return;
        }

        RefrCell(x, z, out int c, out float tx, out float tz, out int nN);
        for (int n = 0; n < _sCount; n++)
        {
            int i = _sIdx[n];
            float psi = 0f, kx = _sK[n] * _sDx[n], kz = _sK[n] * _sDz[n], kr = 1f;
            float[] f = _rfValid[i] ? _rf[i] : null;
            if (f != null)
            {
                int c00 = c * 4, c10 = c00 + 4, c01 = c00 + nN * 4, c11 = c01 + 4;
                float w00 = (1f - tx) * (1f - tz), w10 = tx * (1f - tz), w01 = (1f - tx) * tz, w11 = tx * tz;
                psi = f[c00] * w00 + f[c10] * w10 + f[c01] * w01 + f[c11] * w11;
                kx = f[c00 + 1] * w00 + f[c10 + 1] * w10 + f[c01 + 1] * w01 + f[c11 + 1] * w11;
                kz = f[c00 + 2] * w00 + f[c10 + 2] * w10 + f[c01 + 2] * w01 + f[c11 + 2] * w11;
                kr = f[c00 + 3] * w00 + f[c10 + 3] * w10 + f[c01 + 3] * w01 + f[c11 + 3] * w11;
            }
            float kl = Mathf.Sqrt(kx * kx + kz * kz);
            float nx = kl > 1e-6f ? kx / kl : _sDx[n], nz = kl > 1e-6f ? kz / kl : _sDz[n];
            float A = _sAmp[n] * _fA[n] * kr, H = _sQ[n] * _sAmp[n] * _fH[n] * kr;
            float fl = ChopFloor(_sK[n]) * Mathf.Min(_fKs[n], 1f);
            if (fl > _fA[n] * kr) { A = _sAmp[n] * fl; H = _sQ[n] * _sAmp[n] * fl * _fHv[n]; }
            _rPh[n] = psi + _sNow[n];
            _rKx[n] = kx; _rKz[n] = kz; _rKl[n] = kl;
            _rA[n] = A; _rH[n] = H; _rHx[n] = H * nx; _rHz[n] = H * nz;
        }
        _rHere = true;
    }

    // ------------------------------------------------------------------
    // Refraction (WaveRefraction): one phase field per wave over the terrain, solved on a worker thread whenever a wave's
    // wavenumber or heading has moved on, and used by the shader and the sampling below.
    // ------------------------------------------------------------------

    static readonly int RefrTexId = Shader.PropertyToID("_RefrTex");
    static readonly int RefrKrId = Shader.PropertyToID("_RefrKr");
    static readonly int RefrParamsId = Shader.PropertyToID("_RefrParams");
    static readonly int RefrInfoId = Shader.PropertyToID("_RefrInfo");

    WaveRefraction _refr;
    int _refrVersion = -1, _refrGen;
    readonly float[][] _rf = new float[MaxWaves][];
    readonly bool[] _rfValid = new bool[MaxWaves];
    readonly float[] _rfK = new float[MaxWaves], _rfHead = new float[MaxWaves];
    float[] _krRms;
    System.Threading.Tasks.Task<(int gen, int[] waves, float[] k, float[] head, float[][] fields)> _refrJob;
    Texture2DArray _rfTex;
    Texture2D _rfKrTex;
    bool _rfDirty;

    /// <summary>True while wave refraction over a seabed is on and its grid is built.</summary>
    public bool RefractionActive => refraction && _shoalOn && _refr != null && Seabed.Active != null && Seabed.Active.Version == _refrVersion;

    /// <summary>Cell (lower-left node index) and position inside it for world (x, z); false outside the grid.</summary>
    bool RefrCell(float x, float z, out int c, out float tx, out float tz, out int n)
    {
        var g = _refr; n = g.N;
        float fx = (x - g.X0) / g.Dx, fz = (z - g.Z0) / g.Dz;
        c = 0; tx = tz = 0f;
        if (fx < 0f || fz < 0f || fx >= n - 1 || fz >= n - 1) return false;
        int i = (int)fx, j = (int)fz;
        tx = fx - i; tz = fz - j; c = j * n + i;
        return true;
    }

    float RefrKrRms(float x, float z)
    {
        if (_krRms == null || !RefrCell(x, z, out int c, out float tx, out float tz, out int n)) return 1f;
        return (_krRms[c] * (1f - tx) + _krRms[c + 1] * tx) * (1f - tz) + (_krRms[c + n] * (1f - tx) + _krRms[c + n + 1] * tx) * tz;
    }

    void UpdateRefraction()
    {
        var sb = Seabed.Active;
        if (!refraction || !_shoalOn || sb == null)
        {
            Shader.SetGlobalVector(RefrInfoId, Vector4.zero);
            return;
        }
        int res = Mathf.Clamp(refractionResolution, 32, 256);
        if (_refr == null || _refrVersion != sb.Version || _refr.N != res) BuildRefractionGrid(sb, res);

        // collect a finished job
        if (_refrJob != null && _refrJob.IsCompleted)
        {
            if (_refrJob.Status == System.Threading.Tasks.TaskStatus.RanToCompletion)
            {
                var r = _refrJob.Result;
                if (r.gen == _refrGen)
                {
                    for (int q = 0; q < r.waves.Length; q++)
                    {
                        int i = r.waves[q];
                        _rf[i] = r.fields[q]; _rfK[i] = r.k[q]; _rfHead[i] = r.head[q];
                        // still the same wave (its heading has not moved on while the job ran)?
                        _rfValid[i] = Mathf.Abs(Mathf.DeltaAngle(_heading[i], r.head[q])) < 0.5f;
                    }
                    _rfDirty = true;
                }
            }
            else if (_refrJob.Exception != null) Debug.LogException(_refrJob.Exception);
            _refrJob = null;
        }

        // a wave born on a new heading must not use its old field
        for (int i = 0; i < _count; i++)
            if (_rfValid[i] && Mathf.Abs(Mathf.DeltaAngle(_heading[i], _rfHead[i])) >= 0.5f) { _rfValid[i] = false; _rfDirty = true; }

        // start a job for every wave whose field is missing or was made for a wavenumber more than 1 % away
        if (_refrJob == null)
        {
            var list = new List<int>();
            for (int i = 0; i < _count; i++)
                if (_rf[i] == null || !_rfValid[i] || Mathf.Abs(_rfK[i] - _waveA[i].w) > 0.01f * _waveA[i].w) list.Add(i);
            if (list.Count > 0)
            {
                int m = list.Count, gen = _refrGen;
                var waves = list.ToArray(); var ks = new float[m]; var heads = new float[m];
                var dx = new float[m]; var dz = new float[m];
                for (int q = 0; q < m; q++)
                {
                    int i = waves[q];
                    ks[q] = _waveA[i].w; heads[q] = _heading[i]; dx[q] = _waveA[i].x; dz[q] = _waveA[i].y;
                }
                var grid = _refr;
                _refrJob = System.Threading.Tasks.Task.Run(() =>
                {
                    var fields = new float[m][];
                    for (int q = 0; q < m; q++) fields[q] = grid.Solve(ks[q], dx[q], dz[q]);
                    return (gen, waves, ks, heads, fields);
                });
            }
        }

        if (_rfDirty) UploadRefraction();
        var g2 = _refr;
        Shader.SetGlobalVector(RefrParamsId, new Vector4(g2.X0, g2.Z0, 1f / (g2.Dx * (g2.N - 1)), 1f / (g2.Dz * (g2.N - 1))));
        Shader.SetGlobalVector(RefrInfoId, new Vector4(_rfTex != null ? 1f : 0f, g2.N, 0f, 0f));
    }

    void BuildRefractionGrid(Seabed sb, int n)
    {
        float dx = sb.SizeX / (n - 1), dz = sb.SizeZ / (n - 1);
        var depth = new float[n * n]; var edge = new float[n * n];
        for (int j = 0; j < n; j++)
        for (int i = 0; i < n; i++)
        {
            float x = sb.OriginX + i * dx, z = sb.OriginZ + j * dz;
            depth[j * n + i] = BaseY - sb.BottomY(x, z);
            edge[j * n + i] = sb.EdgeBlend(x, z);
        }
        _refr = new WaveRefraction(n, sb.OriginX, sb.OriginZ, dx, dz, depth, edge);
        _refrVersion = sb.Version;
        _refrGen++;   // results of a job on the old grid are dropped
        for (int i = 0; i < MaxWaves; i++) { _rf[i] = null; _rfValid[i] = false; }
        _krRms = null;
        _rfDirty = true;
    }

    // Uploads the fields and the energy-weighted refraction factor sqrt(sum a^2 Kr^2 / sum a^2), which the breaking cap uses.
    void UploadRefraction()
    {
        _rfDirty = false;
        int n = _refr.N, nn = n * n, slices = Mathf.Max(_count, 1);
        var rms = new float[nn];
        float sa = 0f;
        for (int i = 0; i < _count; i++)
        {
            float a2 = _waveA[i].z * _waveA[i].z; sa += a2;
            float[] f = _rfValid[i] ? _rf[i] : null;
            if (f == null) { for (int c = 0; c < nn; c++) rms[c] += a2; continue; }
            for (int c = 0; c < nn; c++) { float kr = f[c * 4 + 3]; rms[c] += a2 * kr * kr; }
        }
        for (int c = 0; c < nn; c++) rms[c] = sa > 0f ? Mathf.Sqrt(rms[c] / sa) : 1f;
        _krRms = rms;

        if (_rfTex == null || _rfTex.width != n || _rfTex.depth < slices)
        {
            if (_rfTex != null) { if (Application.isPlaying) Destroy(_rfTex); else DestroyImmediate(_rfTex); }
            _rfTex = new Texture2DArray(n, n, Mathf.Max(slices, 64), TextureFormat.RGBAFloat, false, true)
            { name = "WaveRefraction", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
        }
        if (_rfKrTex == null || _rfKrTex.width != n)
        {
            if (_rfKrTex != null) { if (Application.isPlaying) Destroy(_rfKrTex); else DestroyImmediate(_rfKrTex); }
            _rfKrTex = new Texture2D(n, n, TextureFormat.RFloat, false, true)
            { name = "WaveRefractionKr", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
        }
        for (int i = 0; i < _count; i++)
            if (_rfValid[i] && _rf[i] != null) _rfTex.SetPixelData(_rf[i], 0, i);
        _rfTex.Apply(false, false);
        _rfKrTex.SetPixelData(rms, 0);
        _rfKrTex.Apply(false, false);
        Shader.SetGlobalTexture(RefrTexId, _rfTex);
        Shader.SetGlobalTexture(RefrKrId, _rfKrTex);
    }

    // ---------- sampling with refracted waves (used when LocalFactors found refraction at the point) ----------

    Vector2 RFindSourcePoint(Vector2 target)
    {
        float gx = target.x, gz = target.y;
        for (int it = 0; it < 4; it++)
        {
            float ox = 0f, oz = 0f;
            for (int i = 0; i < _sCount; i++)
            {
                float c = Mathf.Cos(_sK[i] * (_sDx[i] * gx + _sDz[i] * gz) + _rPh[i]);
                ox += _rHx[i] * c; oz += _rHz[i] * c;
            }
            gx = target.x - ox; gz = target.y - oz;
        }
        return new Vector2(gx, gz);
    }

    float RSample(Vector2 p, out Vector3 vel, out Vector3 normal, out Vector3 offset)
    {
        float height = 0f, nx = 0f, nz = 0f, ny = 0f;
        Vector3 v = Vector3.zero, o = Vector3.zero;
        for (int i = 0; i < _sCount; i++)
        {
            float phase = _sK[i] * (_sDx[i] * p.x + _sDz[i] * p.y) + _rPh[i];
            float s = Mathf.Sin(phase), c = Mathf.Cos(phase), w = _sW[i], A = _rA[i];
            height += A * s;
            o.x += _rHx[i] * c; o.z += _rHz[i] * c;
            v.x += _rHx[i] * s * w; v.z += _rHz[i] * s * w; v.y -= A * c * w;
            nx += _rKx[i] * A * c; nz += _rKz[i] * A * c; ny += _rH[i] * _rKl[i] * s;
        }
        o.y = height;
        vel = v; offset = o;
        normal = new Vector3(-nx, 1f - ny, -nz).normalized;
        return height;
    }

    Footprint RSampleFootprint(Footprint r, Vector2 p, float fx, float fz, float sx, float sz, float halfLength, float halfBeam, Vector3 moving)
    {
        float su = 0f, sv = 0f, suR = 0f, svR = 0f, suA = 0f, svA = 0f;
        for (int i = 0; i < _sCount; i++)
        {
            float kx = _rKx[i], kz = _rKz[i];
            float ku = kx * fx + kz * fz, kv = kx * sx + kz * sz;
            float au2 = ku * halfLength, av2 = kv * halfBeam;
            float mean = Mathf.Exp(-(au2 * au2 + av2 * av2) / 6f);
            if (mean < 1e-4f) continue;
            float phase = _sK[i] * (_sDx[i] * p.x + _sDz[i] * p.y) + _rPh[i];
            float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
            float A = _rA[i], w = _sW[i];
            float rate = kx * moving.x + kz * moving.z - w;
            r.height += A * s * mean;
            r.rise += A * c * rate * mean;
            r.riseAccel -= A * s * rate * rate * mean;
            float au = A * ku * mean, av = A * kv * mean;
            su += au * c; sv += av * c;
            suR -= au * s * rate; svR -= av * s * rate;
            suA -= au * c * rate * rate; svA -= av * c * rate * rate;
            r.velocity.x += _rHx[i] * s * w * mean;
            r.velocity.z += _rHz[i] * s * w * mean;
            r.velocity.y -= A * c * w * mean;
        }
        r.slopeX = su * fx + sv * sx; r.slopeZ = su * fz + sv * sz;
        r.slopeXRate = suR * fx + svR * sx; r.slopeZRate = suR * fz + svR * sz;
        r.slopeXAccel = suA * fx + svA * sx; r.slopeZAccel = suA * fz + svA * sz;
        return r;
    }

    // ------------------------------------------------------------------
    // Persistent foam map
    // ------------------------------------------------------------------

    void DisableFoamMap()
    {
        if (waterMaterial != null)
            waterMaterial.SetVector(FoamMapParamsId, Vector4.zero);
        ReleaseFoamTextures();
        if (_foamMat != null)
        {
            if (Application.isPlaying) Destroy(_foamMat); else DestroyImmediate(_foamMat);
            _foamMat = null;
        }
    }

    void ReleaseFoamTextures()
    {
        if (_foamA != null) { _foamA.Release(); if (Application.isPlaying) Destroy(_foamA); else DestroyImmediate(_foamA); _foamA = null; }
        if (_foamB != null) { _foamB.Release(); if (Application.isPlaying) Destroy(_foamB); else DestroyImmediate(_foamB); _foamB = null; }
        _foamValid = false;
    }

    RenderTexture MakeFoamRT(int res)
    {
        RenderTextureFormat fmt = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RHalf)
            ? RenderTextureFormat.RHalf : RenderTextureFormat.R8;
        var rt = new RenderTexture(res, res, 0, fmt, RenderTextureReadWrite.Linear)
        {
            name = "GerstnerFoamMap",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        rt.Create();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        GL.Clear(false, true, Color.black);
        RenderTexture.active = prev;
        return rt;
    }

    void UpdateFoamMap(float simDt)
    {
        if (waterMaterial == null) return;

        // Edit mode (nothing moves) or switched off: no foam map, the water shows crest foam only.
        if (!Application.isPlaying || !persistentFoam)
        {
            if (_foamA != null || _foamMat != null) DisableFoamMap();
            else waterMaterial.SetVector(FoamMapParamsId, Vector4.zero);
            DisableHullWaves();
            return;
        }

        if (_foamMat == null)
        {
            Shader sh = Shader.Find("Hidden/GerstnerFoamUpdate");
            if (sh == null) sh = Resources.Load<Shader>("GerstnerFoamUpdate");
            if (sh == null) return; // shader missing: stay without trails
            _foamMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
        }

        int res = Mathf.Clamp(foamMapResolution, 64, 2048);
        float size = Mathf.Max(foamMapSize, 5f);
        if (_foamA == null || _foamRes != res || !Mathf.Approximately(_foamSize, size))
        {
            ReleaseFoamTextures();
            _foamA = MakeFoamRT(res);
            _foamB = MakeFoamRT(res);
            _foamRes = res;
            _foamSize = size;
            _driftAcc = Vector2.zero;
        }

        float texel = size / res;

        // Map follows the camera in whole texels, so the foam never swims.
        Camera cam = foamCamera != null ? foamCamera : Camera.main;
        Vector3 centre = cam != null ? cam.transform.position : transform.position;
        int newX = Mathf.FloorToInt((centre.x - size * 0.5f) / texel);
        int newZ = Mathf.FloorToInt((centre.z - size * 0.5f) / texel);
        if (!_foamValid) { _originX = newX; _originZ = newZ; }

        // Wind drift, applied in whole texels as well (no blurring from resampling).
        Vector2Int drift = Vector2Int.zero;
        if (simDt > 0f)
        {
            float rad = TargetWindDirection * Mathf.Deg2Rad;
            Vector2 v = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * (_seaSpeed * foamDrift);
            _driftAcc += v * (simDt / texel);
            drift = new Vector2Int((int)_driftAcc.x, (int)_driftAcc.y);
            _driftAcc -= drift;
        }

        float kcut = 2f * Mathf.PI / (3f * texel); // finest wave the map can show is ~3 texels long
        float lifetime = Mathf.Max(foamLifetime, 0.05f);

        _foamMat.SetVectorArray(WaveAId, _waveA);
        _foamMat.SetVectorArray(WaveBId, _waveB);
        _foamMat.SetFloat(WaveCountId, _count);
        _foamMat.SetVector(FmOriginId, new Vector4(newX * texel, newZ * texel, 0, 0));
        _foamMat.SetFloat(FmSizeId, size);
        _foamMat.SetFloat(FmResId, res);
        _foamMat.SetVector(FmShiftId, new Vector4(newX - _originX - drift.x, newZ - _originZ - drift.y, 0, 0));
        _foamMat.SetFloat(FmDecayId, Mathf.Exp(-simDt / lifetime));
        _foamMat.SetFloat(FmInjectId, foamInjectRate * simDt);
        _foamMat.SetFloat(FmThresholdId, foamInjectThreshold);
        _foamMat.SetFloat(FmSoftnessId, foamInjectSoftness);
        _foamMat.SetFloat(FmKCutId, kcut);
        int srcCount = 0;
        foreach (var e in FoamEmitters) if (e != null) srcCount = e.CollectFoam(_foamSources, srcCount);
        _foamMat.SetVectorArray(FmSourcesId, _foamSources);
        _foamMat.SetFloat(FmSourceCountId, srcCount);
        _foamMat.SetFloat(FmSourceDtId, simDt);

        UpdateHullWaves(simDt, newX, newZ, texel, res, size);
        _foamMat.SetFloat(WaveFoamOnId, (hullWaves && _wvA != null) ? 1f : 0f);
        if (hullWaves && _wvA != null)
        {
            _foamMat.SetTexture(WaveTexId, _wvA);
            _foamMat.SetFloat(WaveFoamRateId, hullWaveFoamRate * simDt);
            _foamMat.SetFloat(WaveFoamHeightId, hullWaveFoamHeight);
            _foamMat.SetFloat(WaveFoamSlopeId, hullWaveFoamSlope);
        }

        Graphics.Blit(_foamA, _foamB, _foamMat);
        (_foamA, _foamB) = (_foamB, _foamA);

        _originX = newX;
        _originZ = newZ;
        _foamValid = true;

        waterMaterial.SetTexture(FoamMapId, _foamA);
        // The leftover (sub-texel) part of the drift is applied here as a smooth offset, so the foam
        // slides continuously instead of hopping one texel at a time.
        waterMaterial.SetVector(FoamMapParamsId, new Vector4((newX + _driftAcc.x) * texel, (newZ + _driftAcc.y) * texel, 1f / size, 1f));
    }

    // ------------------------------------------------------------------
    // Hull waves: a small height-field simulation that follows the camera
    // ------------------------------------------------------------------

    void DisableHullWaves()
    {
        if (waterMaterial != null) waterMaterial.SetVector(HwParamsId, Vector4.zero);
        if (_wvA != null) { _wvA.Release(); if (Application.isPlaying) Destroy(_wvA); else DestroyImmediate(_wvA); _wvA = null; }
        if (_wvB != null) { _wvB.Release(); if (Application.isPlaying) Destroy(_wvB); else DestroyImmediate(_wvB); _wvB = null; }
        if (_wvMat != null) { if (Application.isPlaying) Destroy(_wvMat); else DestroyImmediate(_wvMat); _wvMat = null; }
        _wvValid = false;
        _wvAcc = 0f;
    }

    RenderTexture MakeWaveRT(int res)
    {
        RenderTextureFormat fmt = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGHalf)
            ? RenderTextureFormat.RGHalf : RenderTextureFormat.ARGBHalf;
        var rt = new RenderTexture(res, res, 0, fmt, RenderTextureReadWrite.Linear)
        {
            name = "HullWaveMap",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        rt.Create();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        GL.Clear(false, true, Color.black);
        RenderTexture.active = prev;
        return rt;
    }

    void WaveBlit(int pass)
    {
        Graphics.Blit(_wvA, _wvB, _wvMat, pass);
        (_wvA, _wvB) = (_wvB, _wvA);
    }

    void UpdateHullWaves(float simDt, int newX, int newZ, float texel, int res, float size)
    {
        if (!hullWaves)
        {
            if (_wvA != null || _wvMat != null) DisableHullWaves();
            else waterMaterial.SetVector(HwParamsId, Vector4.zero);
            return;
        }
        if (_wvMat == null)
        {
            Shader sh = Shader.Find("Hidden/HullWaveUpdate");
            if (sh == null) sh = Resources.Load<Shader>("HullWaveUpdate");
            if (sh == null) return;
            _wvMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
        }
        if (_wvA == null || _wvRes != res || !Mathf.Approximately(_wvSize, size))
        {
            if (_wvA != null) { _wvA.Release(); Destroy(_wvA); }
            if (_wvB != null) { _wvB.Release(); Destroy(_wvB); }
            _wvA = MakeWaveRT(res);
            _wvB = MakeWaveRT(res);
            _wvRes = res; _wvSize = size;
            _wvValid = false;
        }
        if (!_wvValid) { _wvOriginX = newX; _wvOriginZ = newZ; _wvAcc = 0f; }

        _wvMat.SetVector(FmOriginId, new Vector4(newX * texel, newZ * texel, 0, 0));
        _wvMat.SetFloat(FmSizeId, size);
        _wvMat.SetFloat(FmResId, res);

        int sx = newX - _wvOriginX, sz = newZ - _wvOriginZ;
        if (sx != 0 || sz != 0)
        {
            _wvMat.SetVector(FmShiftId, new Vector4(sx, sz, 0, 0));
            WaveBlit(0);
        }
        _wvOriginX = newX; _wvOriginZ = newZ;

        const float step = 1f / 60f;
        _wvAcc = Mathf.Min(_wvAcc + simDt, step * 4f);
        int steps = 0;
        while (_wvAcc >= step && steps < 4) { _wvAcc -= step; steps++; }
        if (steps > 0)
        {
            float cdx = hullWaveSpeed * step / texel;
            _wvMat.SetFloat(HwKId, Mathf.Min(cdx * cdx, 0.45f));
            float rw = hullWaveRestore * step;
            _wvMat.SetFloat(HwBId, rw * rw);
            _wvMat.SetFloat(HwVDampId, Mathf.Exp(-step / Mathf.Max(hullWaveLifetime, 0.1f)));
            _wvMat.SetFloat(HwHDampId, Mathf.Exp(-step / (Mathf.Max(hullWaveLifetime, 0.1f) * 6f)));
            _wvMat.SetFloat(HwStepDtId, step);
            int n = 0;
            foreach (var e in WaveEmitters) if (e != null) n = e.CollectWaves(_waveSources, n);
            _wvMat.SetVectorArray(FmSourcesId, _waveSources);
            _wvMat.SetFloat(FmSourceCountId, n);
            for (int i = 0; i < steps; i++) WaveBlit(1);
        }
        _wvValid = true;

        waterMaterial.SetTexture(HwMapId, _wvA);
        waterMaterial.SetVector(HwParamsId, new Vector4(newX * texel, newZ * texel, 1f / size, 1f));
        waterMaterial.SetVector(HwInfoId, new Vector4(texel, hullWaveHeight, 0, 0));
    }

    // ------------------------------------------------------------------
    // CPU sampling (same math as the shader) - use it for buoyancy etc.
    // ------------------------------------------------------------------

    float SamplingKMax => samplingMinWavelength > 0.01f ? 2f * Mathf.PI / samplingMinWavelength : float.MaxValue;

    // The waves the CPU sampling uses, packed tightly. Waves shorter than Sampling Min Wavelength and waves that are faded
    // out are left out (they add nothing), and the products that stay the same between two samples are worked out once per
    // update instead of once per sample. The sums have the same terms in the same order as before, so the results are the same.
    readonly float[] _sDx = new float[MaxWaves], _sDz = new float[MaxWaves], _sK = new float[MaxWaves], _sPh = new float[MaxWaves];
    readonly float[] _sAmp = new float[MaxWaves], _sQ = new float[MaxWaves], _sQax = new float[MaxWaves], _sQaz = new float[MaxWaves], _sW = new float[MaxWaves];
    int _sCount;
    float _sSumAmp;

    void RebuildSampling()
    {
        float kMax = SamplingKMax;
        int n = 0;
        float sum = 0f;
        for (int i = 0; i < _count; i++)
        {
            Vector4 a = _waveA[i];
            if (a.w > kMax || a.z == 0f) continue;
            Vector4 b = _waveB[i];
            float qa = b.x * a.z;
            _sDx[n] = a.x; _sDz[n] = a.y; _sK[n] = a.w; _sPh[n] = b.z; _sAmp[n] = a.z;
            _sQ[n] = b.x; _sQax[n] = qa * a.x; _sQaz[n] = qa * a.y;
            _sW[n] = b.y * timeScale;   // d(phase)/dt = -omega * timeScale
            _sIdx[n] = i; _fA[n] = 1f; _fH[n] = 1f;
            sum += Mathf.Abs(a.z);
            n++;
        }
        _sCount = n;
        _sSumAmp = sum;
        _fOnes = true;
        System.Array.Copy(_sPh, _sNow, n);
        _phaseTime = Time.time;
        _physStamp = float.NaN;
    }

    // The phases advance once per rendered frame (Update), the physics runs on its own fixed clock. Inside a physics step the
    // sampling therefore moves every phase on to Time.fixedTime, so the water a hull feels does not depend on the frame rate.
    readonly float[] _sNow = new float[MaxWaves];
    float _phaseTime, _physStamp = float.NaN;

    void SyncClock()
    {
        if (!Application.isPlaying) return;
        if (Time.inFixedTimeStep)
        {
            if (_physStamp == Time.fixedTime) return;
            _physStamp = Time.fixedTime;
            float dt = Time.fixedTime - _phaseTime;
            for (int i = 0; i < _sCount; i++) _sNow[i] = _sPh[i] - _sW[i] * dt;
        }
        else if (!float.IsNaN(_physStamp))
        {
            _physStamp = float.NaN;
            System.Array.Copy(_sPh, _sNow, _sCount);
        }
    }

    /// <summary>Starts the sea again from the seed's wave phases at the current weather, so two test runs meet the same waves.</summary>
    public void ResetPhases() { _randomsReady = false; Step(0f, true); }

    /// <summary>The water surface averaged over a hull-sized rectangle: the plane that fits it best, how that plane moves, and the
    /// mean orbital velocity. Rates and accelerations are those met by something moving at 'moving' (the wave encounter).</summary>
    public struct Footprint
    {
        public float height;                          // world Y of the plane at the centre
        public float slopeX, slopeZ;                  // rise per metre along world X / Z
        public float rise, riseAccel;                 // m/s, m/s2: vertical motion of the plane at the centre
        public float slopeXRate, slopeZRate;          // 1/s
        public float slopeXAccel, slopeZAccel;        // 1/s2
        public Vector3 velocity;                      // mean orbital velocity of the water, m/s
    }

    /// <summary>The plane of the wave surface under a hull-sized patch (halfLength along 'forward', halfBeam across), worked out
    /// wave by wave: each wave is weighted by how much of it survives averaging over the patch. The weighting is a smooth
    /// (Gaussian) one with the spread of an even rectangle, as a hull fades out towards its ends: waves much shorter than the
    /// hull cancel out completely instead of aliasing into a false heave or tilt, as a few point samples would let them.</summary>
    public Footprint SampleFootprint(Vector3 centre, Vector3 forward, float halfLength, float halfBeam, Vector3 moving)
    {
        SyncClock();
        var r = new Footprint { height = BaseY };
        float fx = forward.x, fz = forward.z, len = Mathf.Sqrt(fx * fx + fz * fz);
        if (len < 1e-5f) { fx = 1f; fz = 0f; } else { fx /= len; fz /= len; }
        float sx = -fz, sz = fx;
        LocalFactors(centre.x, centre.z);
        if (_rHere) return RSampleFootprint(r, RFindSourcePoint(new Vector2(centre.x, centre.z)), fx, fz, sx, sz, halfLength, halfBeam, moving);
        Vector2 p = FindSourcePoint(new Vector2(centre.x, centre.z));
        float su = 0f, sv = 0f, suR = 0f, svR = 0f, suA = 0f, svA = 0f;
        for (int i = 0; i < _sCount; i++)
        {
            float k = _sK[i], kx = k * _sDx[i], kz = k * _sDz[i];
            float ku = kx * fx + kz * fz, kv = kx * sx + kz * sz;
            float au2 = ku * halfLength, av2 = kv * halfBeam;
            float mean = Mathf.Exp(-(au2 * au2 + av2 * av2) / 6f);    // share of this wave left after averaging
            if (mean < 1e-4f) continue;
            float phase = kx * p.x + kz * p.y + _sNow[i];
            float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
            float A = _sAmp[i] * _fA[i], w = _sW[i];
            float rate = kx * moving.x + kz * moving.z - w;      // phase rate met while moving
            r.height += A * s * mean;
            r.rise += A * c * rate * mean;
            r.riseAccel -= A * s * rate * rate * mean;
            float au = A * ku * mean, av = A * kv * mean;
            su += au * c; sv += av * c;
            suR -= au * s * rate; svR -= av * s * rate;
            suA -= au * c * rate * rate; svA -= av * c * rate * rate;
            r.velocity.x += _sQax[i] * _fH[i] * s * w * mean;
            r.velocity.z += _sQaz[i] * _fH[i] * s * w * mean;
            r.velocity.y -= A * c * w * mean;
        }
        r.slopeX = su * fx + sv * sx; r.slopeZ = su * fz + sv * sz;
        r.slopeXRate = suR * fx + svR * sx; r.slopeZRate = suR * fz + svR * sz;
        r.slopeXAccel = suA * fx + svA * sx; r.slopeZAccel = suA * fz + svA * sz;
        return r;
    }

    /// <summary>The highest world Y the sampled surface can reach anywhere: calm level plus the sum of all wave amplitudes (plus 1 mm).
    /// Anything above it is dry, so callers can skip sampling there.</summary>
    public float SampleCeiling => BaseY + (ShallowWaterActive ? Mathf.Max(_sSumAmp, _shoalMaxAmpSum) : _sSumAmp) + 0.001f;

    /// <summary>Total displacement of the surface point whose undisplaced XZ position is p.</summary>
    public Vector3 GetDisplacement(Vector2 p)
    {
        SyncClock();
        LocalFactors(p.x, p.y);
        if (_rHere) { RSample(p, out _, out _, out Vector3 ro); return ro; }
        Vector3 offset = Vector3.zero;
        for (int i = 0; i < _sCount; i++)
        {
            float phase = _sK[i] * (_sDx[i] * p.x + _sDz[i] * p.y) + _sNow[i];
            float s = Mathf.Sin(phase);
            float c = Mathf.Cos(phase);

            offset.x += _sQax[i] * _fH[i] * c;
            offset.z += _sQaz[i] * _fH[i] * c;
            offset.y += _sAmp[i] * _fA[i] * s;
        }
        return offset;
    }

    /// <summary>
    /// Gerstner waves move points horizontally, so find the undisplaced position that ends up
    /// at the given world XZ (a few fixed-point iterations are enough). Only the horizontal
    /// displacement matters here, so only the cosines are worked out.
    /// </summary>
    Vector2 FindSourcePoint(Vector2 target)
    {
        float gx = target.x, gz = target.y;
        for (int it = 0; it < 4; it++)
        {
            float ox = 0f, oz = 0f;
            for (int i = 0; i < _sCount; i++)
            {
                float c = Mathf.Cos(_sK[i] * (_sDx[i] * gx + _sDz[i] * gz) + _sNow[i]);
                ox += _sQax[i] * _fH[i] * c;
                oz += _sQaz[i] * _fH[i] * c;
            }
            gx = target.x - ox;
            gz = target.y - oz;
        }
        return new Vector2(gx, gz);
    }

    float BaseY => waterSurface != null ? waterSurface.position.y : transform.position.y;
    /// <summary>World Y of the calm (undisturbed) water surface.</summary>
    public float BaseHeight => BaseY;

    /// <summary>World-space water height at a world position.</summary>
    public float GetHeight(Vector3 worldPos)
    {
        SyncClock();
        LocalFactors(worldPos.x, worldPos.z);
        if (_rHere) return BaseY + RSample(RFindSourcePoint(new Vector2(worldPos.x, worldPos.z)), out _, out _, out _);
        Vector2 p = FindSourcePoint(new Vector2(worldPos.x, worldPos.z));
        float height = 0f;
        for (int i = 0; i < _sCount; i++)
        {
            float phase = _sK[i] * (_sDx[i] * p.x + _sDz[i] * p.y) + _sNow[i];
            height += _sAmp[i] * _fA[i] * Mathf.Sin(phase);
        }
        return BaseY + height;
    }

    /// <summary>
    /// World-space water height and surface normal at a world position, in one lookup.
    /// The normal uses the same formula as the shader.
    /// </summary>
    public float GetHeightAndNormal(Vector3 worldPos, out Vector3 normal)
    {
        SyncClock();
        LocalFactors(worldPos.x, worldPos.z);
        if (_rHere) return BaseY + RSample(RFindSourcePoint(new Vector2(worldPos.x, worldPos.z)), out _, out normal, out _);
        Vector2 p = FindSourcePoint(new Vector2(worldPos.x, worldPos.z));

        float height = 0f;
        float nx = 0f, nz = 0f, ny = 0f;
        for (int i = 0; i < _sCount; i++)
        {
            float phase = _sK[i] * (_sDx[i] * p.x + _sDz[i] * p.y) + _sNow[i];
            float s = Mathf.Sin(phase);
            float c = Mathf.Cos(phase);

            float a = _sAmp[i] * _fA[i];
            float ka = _sK[i] * a;
            height += a * s;
            nx += _sDx[i] * ka * c;
            nz += _sDz[i] * ka * c;
            ny += _sQ[i] * (_sK[i] * _sAmp[i] * _fH[i]) * s;
        }

        normal = new Vector3(-nx, 1f - ny, -nz).normalized;
        return BaseY + height;
    }

    /// <summary>
    /// Water height (world Y) and water velocity (m/s) at a world position, with one search for
    /// the source point (cheaper than GetHeight + GetVelocity). Used by HullBuoyancy.
    /// </summary>
    public float SampleWater(Vector3 worldPos, out Vector3 velocity)
    {
        SyncClock();
        LocalFactors(worldPos.x, worldPos.z);
        if (_rHere)
        {
            float rh = RSample(RFindSourcePoint(new Vector2(worldPos.x, worldPos.z)), out velocity, out _, out _);
            return BaseY + rh;
        }
        Vector2 p = FindSourcePoint(new Vector2(worldPos.x, worldPos.z));
        float height = 0f;
        Vector3 v = Vector3.zero;
        for (int i = 0; i < _sCount; i++)
        {
            float phase = _sK[i] * (_sDx[i] * p.x + _sDz[i] * p.y) + _sNow[i];
            float s = Mathf.Sin(phase);
            float c = Mathf.Cos(phase);
            float w = _sW[i];
            float a = _sAmp[i] * _fA[i], fh = _fH[i];
            height += a * s;
            v.x += _sQax[i] * fh * s * w;
            v.z += _sQaz[i] * fh * s * w;
            v.y += -a * c * w;
        }
        velocity = v;
        return BaseY + height;
    }

    /// <summary>
    /// Velocity (m/s) of the water at a world position. Gerstner water moves in circles,
    /// so use it for drag: a floating object is carried along by it, not pushed through still water.
    /// </summary>
    public Vector3 GetVelocity(Vector3 worldPos)
    {
        SampleWater(worldPos, out Vector3 v);
        return v;
    }
}
