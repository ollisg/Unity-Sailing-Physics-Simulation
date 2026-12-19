using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Free sail in the Turku archipelago off Nagu (docs/level-nagu.md): the real islands and channels of a 10 km square
/// (60.18 N, 21.90 E in the middle) as a seabed and shores, with a windward-leeward course in the open channel in the
/// north of it. Choose it in the start menu (ILCA 7 > Free Sail > Nagu archipelago). Nothing in the scene is changed:
/// everything is built when it starts, from Resources/Nagu/nagu_height.bytes (made by tools/nagu_terrain.py).
///
///  - Shores: OpenStreetMap coastline (ODbL), to about 10 m. Depth: EMODnet Bathymetry (CC BY 4.0), a 115 m grid, so
///    channels and shallows narrower than that are not in it. The shore profile and the land heights are assumed.
///  - The wind is the scene's (gusts on in free sail). The course is laid out along it when the level starts: the
///    start line across the wind, the windward mark 400 m up it, a wing mark and the finish at the line. The channel
///    is clear for a wind from about 235 degrees; another wind can lay marks on land.
///  - The boat starts 90 m below the line, close-hauled on starboard tack, as in a race.
/// </summary>
[AddComponentMenu("")]
[DefaultExecutionOrder(100)] // after LevelLoader has built its own level
public class NaguLevel : MonoBehaviour
{
    // The height file: the same numbers as tools/nagu_terrain.py.
    const float Half = 5000f, Low = -100f, High = 900f;
    const int Samples = 1025;
    /// <summary>Where the start line's middle is, metres east and north of the middle of the square (chosen: the widest
    /// clear water of the square with the course laid for a wind from 235 degrees).</summary>
    static readonly Vector2 StartPoint = new Vector2(215f, 4375f);
    const float StartBelowLine = 90f;

    WeatherController _weather;
    BoatControls _controls;
    Vector2 _shift;           // world (x, z) = level position (east, north) + _shift
    float _windFrom;

    /// <summary>Starts the level now. The boat should be upright and at rest: it is turned and moved here.</summary>
    public static NaguLevel Begin() => new GameObject("Nagu").AddComponent<NaguLevel>();

    public static bool Available => Resources.Load<TextAsset>("Nagu/nagu_height") != null;

    // Awake runs before any Start and before the first physics step: the boat can be turned freely here.
    void Awake()
    {
        var heights = Resources.Load<TextAsset>("Nagu/nagu_height");
        _controls = FindAnyObjectByType<BoatControls>();
        _weather = FindAnyObjectByType<WeatherController>();
        if (heights == null || _controls == null || _weather == null)
        {
            Debug.LogError("NaguLevel: needs Resources/Nagu/nagu_height, a boat with BoatControls and a WeatherController.");
            enabled = false;
            return;
        }
        Transform boat = _controls.transform;
        _windFrom = Mathf.Repeat(270f - _weather.windDirection, 360f);   // compass "from"
        Vector2 up = Up();
        Vector2 start = StartPoint - StartBelowLine * up;
        // The world is moved under the boat, so the boat keeps its place near the origin.
        _shift = new Vector2(boat.position.x, boat.position.z) - start;
        BuildSeabed(heights.bytes);

        Quaternion heading = Quaternion.Euler(0f, _windFrom - 45f, 0f);   // starboard tack, close-hauled
        var body = boat.GetComponent<Rigidbody>();
        boat.rotation = heading;
        if (body != null) body.rotation = heading;
        Physics.SyncTransforms();
    }

    void Start()
    {
        if (!enabled) return;
        BuildCourse();
        // the shores are kilometres away: see that far, and draw water that far
        var cam = Camera.main;
        if (cam != null) cam.farClipPlane = Mathf.Max(cam.farClipPlane, 15000f);
        var water = FindAnyObjectByType<WaterClipmap>();
        if (water != null && water.levels < 11)
        {
            water.enabled = false;
            water.levels = 11;
            water.enabled = true;
        }
    }

    /// <summary>Unit vector (east, north) towards where the wind comes from.</summary>
    Vector2 Up()
    {
        float w = _windFrom * Mathf.Deg2Rad;
        return new Vector2(Mathf.Sin(w), Mathf.Cos(w));
    }

    void BuildSeabed(byte[] bytes)
    {
        // the sample seabed gives the materials, then makes way
        Terrain sample = null;
        foreach (var other in FindObjectsByType<Seabed>())
        {
            if (sample == null) sample = other.GetComponent<Terrain>();
            other.gameObject.SetActive(false);
        }

        var heights = new float[Samples, Samples];
        for (int j = 0; j < Samples; j++)
        for (int i = 0; i < Samples; i++)
        {
            int k = 2 * (j * Samples + i);
            heights[j, i] = (bytes[k] | bytes[k + 1] << 8) / 65535f;
        }
        var data = new TerrainData { heightmapResolution = Samples };
        data.size = new Vector3(2f * Half, High - Low, 2f * Half);
        data.SetHeights(0, 0, heights);

        if (sample != null && sample.terrainData.terrainLayers.Length >= 2)
        {
            data.alphamapResolution = 1024;
            data.terrainLayers = sample.terrainData.terrainLayers;
            int n = data.alphamapResolution;
            var alpha = new float[n, n, data.terrainLayers.Length];
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float y = Low + (High - Low) * data.GetInterpolatedHeight((i + 0.5f) / n, (j + 0.5f) / n) / data.size.y;
                float grass = Mathf.Clamp01((y - 2.5f) / 1.5f);
                alpha[j, i, 0] = 1f - grass;
                alpha[j, i, 1] = grass;
            }
            data.SetAlphamaps(0, 0, alpha);
        }

        var go = Terrain.CreateTerrainGameObject(data);
        go.name = "Nagu seabed";
        go.transform.SetParent(transform, false);
        var sea = FindAnyObjectByType<GerstnerWaveController>();
        float level = sea != null ? sea.BaseHeight : 0f;
        go.transform.position = new Vector3(_shift.x - Half, level + Low, _shift.y - Half);
        var terrain = go.GetComponent<Terrain>();
        terrain.drawInstanced = true;
        if (sample != null) terrain.materialTemplate = sample.materialTemplate;
        var seabed = go.AddComponent<Seabed>();
        seabed.edgeFade = 0f;   // the square's edges are land or channel: nothing to blend
        seabed.Bake();
    }

    void BuildCourse()
    {
        var loader = FindAnyObjectByType<LevelLoader>();
        if (loader == null) loader = new GameObject("Level").AddComponent<LevelLoader>();
        loader.loadOnStart = false;
        Vector2 up = Up(), right = new Vector2(up.y, -up.x);
        // a point of the course: r to the right and u up the wind of the start line's middle, in the loader's frame
        Vector2 P(float r, float u)
        {
            Vector2 w = StartPoint + r * right + u * up + _shift;
            Vector3 p = loader.transform.InverseTransformPoint(new Vector3(w.x, 0f, w.y));
            return new Vector2(p.x, p.z);
        }
        loader.LoadLevel(new LevelData
        {
            name = "Nagu windward-leeward",
            startLine = new LevelData.StartLine { pinA = P(-40f, 0f), pinB = P(40f, 0f) },
            buoys = new[]
            {
                new LevelData.Buoy { position = P(0f, 400f) },      // windward
                new LevelData.Buoy { position = P(130f, 260f) },    // wing
            },
            goal = new LevelData.Goal { position = P(0f, 0f), radius = 25f },
        });
    }
}
