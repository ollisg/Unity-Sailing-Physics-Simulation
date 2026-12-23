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

    [Header("Shallow Water")]
    [Tooltip("Largest significant wave height as a share of the water depth: over a Seabed the waves are lowered to it, all by the " +
             "same factor, as if they had broken. 0.6 is measured on natural beaches (Thornton and Guza 1983). Only the height: " +
             "the waves do not steepen, slow down or turn. 0 = the depth is ignored.")]
    [Range(0f, 1f)] public float breakingRatio = 0.6f;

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
    public enum HullWaveModel { Simple, Linear }
    [Tooltip("Linear (since 2026-12-16): the linear free-surface equation under the hull's pressure head (HullWakeSource), with " +
             "the speed of water waves at every wavelength (ω² = g k tanh k h), so the wake forms a Kelvin wedge at any boat speed. " +
             "Simple (before): one wave speed and pushes chosen per point; the settings marked Simple apply to it only.")]
    public HullWaveModel hullWaveModel = HullWaveModel.Linear;
    [Tooltip("Linear: seconds until the hull's waves have died down to about a third (chosen; real waves this long fade far " +
             "more slowly, the map's edge soaks them up first).")]
    [Min(0.5f)] public float linearWaveLifetime = 15f;
    [Tooltip("Linear: the seabed slows the hull's waves in shallow water (ω² = g k tanh k h). Off: deep water everywhere.")]
    public bool hullWaveDepth = true;
    [Tooltip("Simple: how fast the hull's waves travel (m/s). The wake only forms a V once the boat is faster than this; slower waves make a narrower V.")]
    [Min(0.3f)] public float hullWaveSpeed = 1.6f;
    [Tooltip("Simple: how strongly gravity pulls the raised or lowered water back to flat (rad/s). Higher = waves stay closer to the hull and settle sooner; also makes them more water-like.")]
    [Range(0.5f, 8f)] public float hullWaveRestore = 3f;
    [Tooltip("Simple: seconds until the hull's waves have died down to about a third.")]
    [Min(0.1f)] public float hullWaveLifetime = 2.5f;
    [Tooltip("Scale of the hull waves on the water surface (1 = as simulated).")]
    [Range(0f, 4f)] public float hullWaveHeight = 1f;
    [Tooltip("Wave height (m) above which the hull's waves start to make foam.")]
    [Min(0.005f)] public float hullWaveFoamHeight = 0.05f;
    [Tooltip("Wave slope above which the hull's waves start to make foam.")]
    [Min(0.02f)] public float hullWaveFoamSlope = 0.2f;
    [Tooltip("How quickly breaking hull waves lay down foam.")]
    [Min(0f)] public float hullWaveFoamRate = 8f;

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
    static readonly int WaveDepthCapId = Shader.PropertyToID("_WaveDepthCap");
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

    /// <summary>A mark a boat leaves on the water: a soft ellipse on the fine foam map (WakeFoamMap).</summary>
    public struct FoamStamp
    {
        public Vector2 at;              // world X and Z
        public Vector2 along;           // unit direction of the long side
        public float length, width;     // half-sizes (m)
        public float fresh, old, smooth; // white foam, lacy foam and smoothed water laid, per second
        public float ripple;            // height of a small wave to show now (0..1)
    }

    /// <summary>Things that mark the water (the hull): they register here and the foam map asks them every update.</summary>
    public interface IFoamEmitter
    {
        void CollectFoam(List<FoamStamp> dst);
    }
    public static readonly List<IFoamEmitter> FoamEmitters = new List<IFoamEmitter>();

    /// <summary>How a hull shapes the water seen around it (picture only; the CPU water the physics samples is not changed):
    /// a heap at the bow, troughs along its sides, and the sea's waves calmed to the hull's own water plane near and behind it.</summary>
    public struct HullShape
    {
        public Vector2 centre, forward;     // world XZ of the waterline's middle, unit direction of the bow
        public float halfLength, halfBeam;  // waterline half-sizes (m)
        public float planeY, slopeX, slopeZ; // the water plane under the hull: world Y at the centre, rise per metre along X and Z
        public float speed;                 // through the water (m/s)
        public float strength;              // 0..1+, scales the heap and the calming
    }

    /// <summary>Things that displace the water around them (the hull): asked once a frame.</summary>
    public interface IHullShape
    {
        bool GetHullShape(out HullShape shape);
    }
    public static readonly List<IHullShape> HullShapes = new List<IHullShape>();

    const int MaxHullShapes = 4;
    static readonly int HullDispAId = Shader.PropertyToID("_HullDispA");
    static readonly int HullDispBId = Shader.PropertyToID("_HullDispB");
    static readonly int HullDispCId = Shader.PropertyToID("_HullDispC");
    static readonly int HullDispCountId = Shader.PropertyToID("_HullDispCount");
    readonly Vector4[] _hdA = new Vector4[MaxHullShapes], _hdB = new Vector4[MaxHullShapes], _hdC = new Vector4[MaxHullShapes];

    void PushHullShapes()
    {
        int n = 0;
        if (Application.isPlaying)
            foreach (var e in HullShapes)
            {
                if (e == null || n >= MaxHullShapes || !e.GetHullShape(out HullShape s)) continue;
                _hdA[n] = new Vector4(s.centre.x, s.centre.y, s.forward.x, s.forward.y);
                _hdB[n] = new Vector4(s.halfLength, s.halfBeam, s.planeY, s.speed);
                _hdC[n] = new Vector4(s.slopeX, s.slopeZ, s.strength, 0f);
                n++;
            }
        waterMaterial.SetVectorArray(HullDispAId, _hdA);
        waterMaterial.SetVectorArray(HullDispBId, _hdB);
        waterMaterial.SetVectorArray(HullDispCId, _hdC);
        waterMaterial.SetFloat(HullDispCountId, n);
    }

    /// <summary>Things that push the water (the hull): the wave map asks them every update.</summary>
    public interface IWaveEmitter
    {
        /// <summary>Append pushes (x = world X, y = world Z, z = radius in m, w = upward push in m/s^2) to dst starting at count; return the new count.</summary>
        int CollectWaves(Vector4[] dst, int count);
    }
    public static readonly List<IWaveEmitter> WaveEmitters = new List<IWaveEmitter>();
    readonly Vector4[] _waveSources = new Vector4[128];

    /// <summary>Things that press on the water (the hull), for the Linear hull wave model: asked once per wave step.</summary>
    public interface IWakeEmitter
    {
        /// <summary>Append pressure-head blobs (x = world X, y = world Z, z = radius in m, w = volume in m³) for the pose
        /// 'ahead' seconds from now (negative: in the past); return the new count.</summary>
        int CollectWake(Vector4[] dst, int count, float ahead);
    }
    public static readonly List<IWakeEmitter> WakeEmitters = new List<IWakeEmitter>();

    // Linear model: hop lengths (texels), weights and representative wavenumbers (texel units) of the dispersive stencil,
    // fitted to ω² = g k (deep) and g k tanh(k h) by tools/fit_hull_wave_stencil.py. Change both together.
    static readonly float[] LinearHops = { 1f, 2f, 5f, 8f, 13f, 21f, 34f };
    static readonly float[] LinearWeights = { 0.375821f, 0.581031f, 0.863212f, 1.093214f, 1.686634f, 2.731732f, 11.433850f };
    static readonly float[] LinearKappa = { 1.31887f, 0.69900f, 0.23476f, 0.14672f, 0.09029f, 0.05273f, 0.03073f };
    readonly float[] _linW = new float[7], _linK = new float[7];
    static readonly int HwHopId = Shader.PropertyToID("_Hop");
    static readonly int HwWId = Shader.PropertyToID("_W");
    static readonly int HwKMId = Shader.PropertyToID("_KM");
    static readonly int HwParityId = Shader.PropertyToID("_Parity");
    static readonly int HwUseDepthId = Shader.PropertyToID("_UseDepth");
    static readonly int HwMinRadiusId = Shader.PropertyToID("_MinRadius");
    static readonly int HwShallowDampId = Shader.PropertyToID("_ShallowDamp");
    static readonly int WaveFoamLinearId = Shader.PropertyToID("_WaveFoamLinear");
    bool _wvLinear;
    int _wvParity;
    /// <summary>Diagnostics: the hull wave map (latest) and its world XZ corner and size, null when off.</summary>
    public RenderTexture HullWaveMap => _wvValid ? _wvA : null;
    public Vector2 HullWaveMapOrigin => new Vector2(_wvOriginX, _wvOriginZ) * (_wvSize / Mathf.Max(_wvRes, 1));
    public float HullWaveMapSize => _wvSize;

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
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;   // no graphics (a headless test run): the maps are only drawn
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

    /// <summary>A sea written down wave by wave (at most Max Waves), for tests: the same crests at the same place and time in every run.
    /// Directions are clockwise from the reference direction given to HoldWaves; phase: height = amplitude · sin(phase) at the origin, at time zero.</summary>
    public struct HeldWave
    {
        public float toward, length, amplitude, phase;                // degrees, m, m, radians
        public HeldWave(float toward, float length, float amplitude, float phase) { this.toward = toward; this.length = length; this.amplitude = amplitude; this.phase = phase; }
    }

    HeldWave[] _held; Vector3 _heldReference; double _heldTime; float _heldScale = 1f;

    /// <summary>Where the held sea's origin lies (world). Move it slowly, or the waves jump.</summary>
    public Vector3 HeldOrigin { get; set; }

    /// <summary>Holds this sea instead of the weather's until ReleaseWaves. zeroAt: the game time (Time.fixedTime) of the waves' time zero.
    /// They move by the deep-water law (w² = g k) as the others do; wind and gusts do not change them.</summary>
    public void HoldWaves(HeldWave[] waves, Vector3 reference, Vector3 origin, double zeroAt, float heightScale = 1f)
    {
        _held = waves; _heldReference = reference; HeldOrigin = origin; _heldTime = zeroAt; _heldScale = heightScale;
        Step(0f, true);
    }

    public void ReleaseWaves()
    {
        if (_held == null) return;
        _held = null; _randomsReady = false; Step(0f, true);
    }

    void StepHeld(float dt)
    {
        _count = Mathf.Min(_held.Length, MaxWaves);
        _simTime += dt * timeScale;
        double t = Time.timeAsDouble - _heldTime;
        float sumKA = 0f, energy = 0f;
        for (int i = 0; i < MaxWaves; i++)
        {
            if (i >= _count) { _waveA[i] = _waveB[i] = Vector4.zero; continue; }
            HeldWave w = _held[i];
            Vector3 dir = Quaternion.AngleAxis(w.toward, Vector3.up) * _heldReference;
            float k = 2f * Mathf.PI / w.length, omega = Mathf.Sqrt(gravity * k) * speedMultiplier, amp = w.amplitude * _heldScale;
            double phase = w.phase - k * (dir.x * (double)HeldOrigin.x + dir.z * (double)HeldOrigin.z) - omega * t * timeScale;
            _waveA[i] = new Vector4(dir.x, dir.z, amp, k);
            _waveB[i] = new Vector4(0f, omega, (float)(phase - System.Math.Floor(phase / (2.0 * System.Math.PI)) * 2.0 * System.Math.PI), 0f);
            sumKA += k * amp; energy += amp * amp;
        }
        float q = Mathf.Min(choppiness / Mathf.Max(sumKA, 1e-5f), 1f);
        for (int i = 0; i < _count; i++) _waveB[i].x = q;
        Upload(4f * Mathf.Sqrt(energy * 0.5f), q);
    }

    /// <summary>
    /// Advances the sea state by dt seconds and uploads the waves.
    /// snap = jump straight to the weather (start-up, edit mode) instead of chasing it.
    /// </summary>
    void Step(float dt, bool snap)
    {
        if (_held != null && Application.isPlaying) { StepHeld(dt); return; }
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
            _waveB[i] = new Vector4(0f, omega, _phase[i], 0f);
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

        liveSeaWindSpeed = _seaSpeed;
        livePeakWavelength = peak;
        liveSteepness = steep;
        liveSpread = spread;
        liveTurningWaves = turning;
        Upload(hs, q);
    }

    // The waves in _waveA and _waveB to the shader and the CPU sampling; hs = the sea's height, q = the crests' sharpness.
    void Upload(float hs, float q)
    {
        // Used by the shader to colour troughs/crests: roughly +-1 at typical wave extremes
        _totalAmplitude = Mathf.Max(hs * 0.5f, 0.05f);

        // How far any surface point can be pushed from its flat position (vertical + horizontal).
        // The shader uses it to skip tessellating patches that are outside the camera view.
        float sumAmp = 0f;
        for (int i = 0; i < _count; i++) sumAmp += _waveA[i].z;
        float cullMargin = sumAmp * (1f + q) + 0.5f;

        liveWaveHeight = hs;

        // the sea's own significant height, from the waves as they are now (Hs = 4 x the surface's standard deviation)
        float energy = 0f;
        for (int i = 0; i < _count; i++) energy += _waveA[i].z * _waveA[i].z;
        _depthCap = breakingRatio > 0f ? breakingRatio / Mathf.Max(4f * Mathf.Sqrt(energy * 0.5f), 0.01f) : 0f;
        Shader.SetGlobalFloat(WaveDepthCapId, _depthCap);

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
    // Persistent foam map
    // ------------------------------------------------------------------

    readonly WakeFoamMap _wake = new WakeFoamMap();

    void DisableFoamMap()
    {
        _wake.Release(waterMaterial);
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
        RenderTextureFormat fmt = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RHalf) ? RenderTextureFormat.RHalf : RenderTextureFormat.R8;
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
        PushHullShapes();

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
        UpdateHullWaves(simDt, newX, newZ, texel, res, size);
        _foamMat.SetFloat(WaveFoamOnId, (hullWaves && _wvA != null) ? 1f : 0f);
        if (hullWaves && _wvA != null)
        {
            _foamMat.SetTexture(WaveTexId, _wvA);
            _foamMat.SetFloat(WaveFoamRateId, hullWaveFoamRate * simDt);
            _foamMat.SetFloat(WaveFoamHeightId, hullWaveFoamHeight);
            _foamMat.SetFloat(WaveFoamSlopeId, hullWaveFoamSlope);
            _foamMat.SetFloat(WaveFoamLinearId, _wvLinear ? 1f : 0f);
        }

        Graphics.Blit(_foamA, _foamB, _foamMat);
        (_foamA, _foamB) = (_foamB, _foamA);

        _originX = newX;
        _originZ = newZ;
        _foamValid = true;

        // the boats' own foam, in the fine map
        float windTo = TargetWindDirection * Mathf.Deg2Rad;
        using var wakeMarker = PerfMarkers.WakeFoam.Auto();
        _wake.Update(waterMaterial, simDt, centre, new Vector2(Mathf.Cos(windTo), Mathf.Sin(windTo)) * (_seaSpeed * foamDrift));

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

    RenderTexture MakeWaveRT(int res, bool linear)
    {
        RenderTextureFormat fmt = !linear && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGHalf)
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
        bool linear = hullWaveModel == HullWaveModel.Linear;
        if (_wvA == null || _wvRes != res || !Mathf.Approximately(_wvSize, size) || _wvLinear != linear)
        {
            if (_wvA != null) { _wvA.Release(); Destroy(_wvA); }
            if (_wvB != null) { _wvB.Release(); Destroy(_wvB); }
            _wvA = MakeWaveRT(res, linear);
            _wvB = MakeWaveRT(res, linear);
            _wvRes = res; _wvSize = size; _wvLinear = linear;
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
        if (steps > 0 && linear) StepLinear(steps, step, texel);
        else if (steps > 0)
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

    // Linear model: per step, the hull's head at that step's time (pass 2), then the dispersive step (pass 3).
    void StepLinear(int steps, float step, float texel)
    {
        float g = Physics.gravity.magnitude;
        for (int m = 0; m < LinearHops.Length; m++) { _linW[m] = LinearWeights[m] * g / texel; _linK[m] = LinearKappa[m] / texel; }
        _wvMat.SetFloatArray(HwHopId, LinearHops);
        _wvMat.SetFloatArray(HwWId, _linW);
        _wvMat.SetFloatArray(HwKMId, _linK);
        _wvMat.SetFloat(HwVDampId, Mathf.Exp(-step / Mathf.Max(linearWaveLifetime, 0.5f)));
        _wvMat.SetFloat(HwStepDtId, step);
        _wvMat.SetFloat(HwUseDepthId, hullWaveDepth ? 1f : 0f);
        _wvMat.SetFloat(HwMinRadiusId, 1.5f * texel);
        _wvMat.SetFloat(HwShallowDampId, 0.05f);
        for (int i = 0; i < steps; i++)
        {
            // The hull's pose at this step: the steps run for time that has already passed, the last one ending
            // _wvAcc seconds ago. The hull moves on at its present velocity (no jitter between 50 Hz physics and 60 Hz waves).
            float ahead = -(_wvAcc + (steps - 1 - i) * step) / Mathf.Max(timeScale, 1e-3f);   // wave seconds to game seconds
            int n = 0;
            foreach (var e in WakeEmitters) if (e != null) n = e.CollectWake(_waveSources, n, ahead);
            _wvMat.SetVectorArray(FmSourcesId, _waveSources);
            _wvMat.SetFloat(FmSourceCountId, n);
            WaveBlit(2);
            _wvMat.SetFloat(HwParityId, _wvParity);
            _wvParity ^= 1;
            WaveBlit(3);
        }
    }

    // ------------------------------------------------------------------
    // CPU sampling (same math as the shader) - use it for buoyancy etc.
    // ------------------------------------------------------------------

    float _depthCap;   // breaking ratio / significant height (1/m); 0 = the depth is ignored

    /// <summary>Share of their open-sea height the waves keep at world XZ (1 in deep water): GerstnerDepthFactor of the shader.</summary>
    public float DepthFactor(float x, float z)
    {
        Seabed bed = Seabed.Active;
        if (bed == null || _depthCap <= 0f) return 1f;
        float r = Mathf.Max(BaseY - bed.BottomY(x, z), 0f) * _depthCap;   // allowed height / open-sea height
        if (r >= 1.5f) return 1f;
        return r <= 0.5f ? r : r - 0.5f * (r - 0.5f) * (r - 0.5f);        // rounded min(r, 1), never above r
    }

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
            sum += Mathf.Abs(a.z);
            n++;
        }
        _sCount = n;
        _sSumAmp = sum;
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
            float A = _sAmp[i], w = _sW[i];
            float rate = kx * moving.x + kz * moving.z - w;      // phase rate met while moving
            r.height += A * s * mean;
            r.rise += A * c * rate * mean;
            r.riseAccel -= A * s * rate * rate * mean;
            float au = A * ku * mean, av = A * kv * mean;
            su += au * c; sv += av * c;
            suR -= au * s * rate; svR -= av * s * rate;
            suA -= au * c * rate * rate; svA -= av * c * rate * rate;
            r.velocity.x += _sQax[i] * s * w * mean;
            r.velocity.z += _sQaz[i] * s * w * mean;
            r.velocity.y -= A * c * w * mean;
        }
        float f = DepthFactor(p.x, p.y);
        if (f < 1f)
        {
            r.height = BaseY + (r.height - BaseY) * f; r.rise *= f; r.riseAccel *= f; r.velocity *= f;
            su *= f; sv *= f; suR *= f; svR *= f; suA *= f; svA *= f;
        }
        r.slopeX = su * fx + sv * sx; r.slopeZ = su * fz + sv * sz;
        r.slopeXRate = suR * fx + svR * sx; r.slopeZRate = suR * fz + svR * sz;
        r.slopeXAccel = suA * fx + svA * sx; r.slopeZAccel = suA * fz + svA * sz;
        return r;
    }

    /// <summary>The highest world Y the sampled surface can reach anywhere: calm level plus the sum of all wave amplitudes (plus 1 mm).
    /// Anything above it is dry, so callers can skip sampling there.</summary>
    public float SampleCeiling => BaseY + _sSumAmp + 0.001f;

    /// <summary>Total displacement of the surface point whose undisplaced XZ position is p.</summary>
    public Vector3 GetDisplacement(Vector2 p)
    {
        SyncClock();
        Vector3 offset = Vector3.zero;
        for (int i = 0; i < _sCount; i++)
        {
            float phase = _sK[i] * (_sDx[i] * p.x + _sDz[i] * p.y) + _sNow[i];
            float s = Mathf.Sin(phase);
            float c = Mathf.Cos(phase);

            offset.x += _sQax[i] * c;
            offset.z += _sQaz[i] * c;
            offset.y += _sAmp[i] * s;
        }
        return offset * DepthFactor(p.x, p.y);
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
                ox += _sQax[i] * c;
                oz += _sQaz[i] * c;
            }
            float f = DepthFactor(gx, gz);
            gx = target.x - ox * f;
            gz = target.y - oz * f;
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
        Vector2 p = FindSourcePoint(new Vector2(worldPos.x, worldPos.z));
        float height = 0f;
        for (int i = 0; i < _sCount; i++)
        {
            float phase = _sK[i] * (_sDx[i] * p.x + _sDz[i] * p.y) + _sNow[i];
            height += _sAmp[i] * Mathf.Sin(phase);
        }
        return BaseY + height * DepthFactor(p.x, p.y);
    }

    /// <summary>
    /// World-space water height and surface normal at a world position, in one lookup.
    /// The normal uses the same formula as the shader.
    /// </summary>
    public float GetHeightAndNormal(Vector3 worldPos, out Vector3 normal)
    {
        SyncClock();
        Vector2 p = FindSourcePoint(new Vector2(worldPos.x, worldPos.z));

        float height = 0f;
        float nx = 0f, nz = 0f, ny = 0f;
        for (int i = 0; i < _sCount; i++)
        {
            float phase = _sK[i] * (_sDx[i] * p.x + _sDz[i] * p.y) + _sNow[i];
            float s = Mathf.Sin(phase);
            float c = Mathf.Cos(phase);

            float ka = _sK[i] * _sAmp[i];
            height += _sAmp[i] * s;
            nx += _sDx[i] * ka * c;
            nz += _sDz[i] * ka * c;
            ny += _sQ[i] * ka * s;
        }

        float f = DepthFactor(p.x, p.y);
        normal = new Vector3(-nx * f, 1f - ny * f, -nz * f).normalized;
        return BaseY + height * f;
    }

    /// <summary>
    /// Water height (world Y) and water velocity (m/s) at a world position, with one search for
    /// the source point (cheaper than GetHeight + GetVelocity). Used by HullBuoyancy.
    /// </summary>
    public float SampleWater(Vector3 worldPos, out Vector3 velocity)
    {
        SyncClock();
        Vector2 p = FindSourcePoint(new Vector2(worldPos.x, worldPos.z));
        float height = 0f;
        Vector3 v = Vector3.zero;
        for (int i = 0; i < _sCount; i++)
        {
            float phase = _sK[i] * (_sDx[i] * p.x + _sDz[i] * p.y) + _sNow[i];
            float s = Mathf.Sin(phase);
            float c = Mathf.Cos(phase);
            float w = _sW[i];
            height += _sAmp[i] * s;
            v.x += _sQax[i] * s * w;
            v.z += _sQaz[i] * s * w;
            v.y += -_sAmp[i] * c * w;
        }
        float f = DepthFactor(p.x, p.y);
        velocity = v * f;
        return BaseY + height * f;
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
