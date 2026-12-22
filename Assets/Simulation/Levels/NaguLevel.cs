using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Free sail in the Turku archipelago off Nagu (docs/level-nagu.md): the real islands and channels of a 10 km square
/// (60.18 N, 21.90 E in the middle) as a seabed and shores, with trees on the land. Choose it in the start menu (ILCA 7 >
/// Free Sail > Nagu archipelago). Nothing in the scene is changed: everything is built when it starts, from
/// Resources/Nagu/nagu_height.bytes (made by tools/nagu_terrain.py).
///
///  - Shores: OpenStreetMap coastline (ODbL), to about 10 m. Depth: EMODnet Bathymetry (CC BY 4.0), a 115 m grid, so
///    channels and shallows narrower than that are not in it. The shore profile and the land heights are assumed.
///  - The boat starts at a random place in the middle 4 km of the square, another one every time (PickStart): deep
///    enough, well clear of the shore and in a water of some size, with a short course ahead of it: the start line and
///    one mark 400 m on. The course points as near to the wind as the water there allows. If that is within 45 degrees
///    of the wind the boat starts close-hauled on a tack with clear water ahead, otherwise along the course.
///  - The wind is the scene's (gusts on in free sail). The trees are a picture only (LevelTrees).
/// </summary>
[AddComponentMenu("")]
[DefaultExecutionOrder(100)] // after LevelLoader has built its own level
public class NaguLevel : MonoBehaviour
{
    // The height file: the same numbers as tools/nagu_terrain.py.
    const float Half = 5000f, Low = -100f, High = 900f;
    const int Samples = 1025;
    const float Step = 2f * Half / (Samples - 1);

    // Where the boat may start (all chosen)
    const float MiddleHalf = 2000f;                          // the start is within this of the square's middle, east and north (m)
    const float StartDepth = 5f, StartShore = 80f;           // least depth and distance to land at the start (m)
    const float CourseDepth = 4f, CourseShore = 40f;         // the same along the course and the first tack
    const float LineAhead = 30f, MarkAhead = 400f;           // the start line from the boat, the mark from the line (m)
    const float FirstTack = 150f;                            // clear water ahead of the bow (m)
    const float WaterDepth = 2f, WaterArea = 300000f;        // the water started in: this deep all over, at least this large (m, m2)
    /// <summary>Used if no random place will do, which has not been seen: the middle of the tight channel (east, north of the
    /// square's middle) and the channel's compass heading.</summary>
    static readonly Vector2 SpareStart = new Vector2(578f, -810f);
    const float SpareCourse = 15f;
    const int TreeSeed = 60182190;                           // the same trees every time

    /// <summary>Where the boat starts (metres east and north of the square's middle) and the compass directions of the course and the bow.</summary>
    public struct Place { public Vector2 boat; public float course, heading; }

    WeatherController _weather;
    BoatControls _controls;
    Vector2 _shift;           // world (x, z) = level position (east, north) + _shift
    Place _place;
    float[] _y;               // height above the water (m), row by row from the south-west corner
    float[] _shore;           // sea: distance to land; land: minus the distance to the sea (m)
    bool[] _open;             // in a water of at least WaterArea

    /// <summary>Starts the level now. The boat should be upright and at rest: it is turned here and the world put round it.</summary>
    public static NaguLevel Begin() => new GameObject("Nagu").AddComponent<NaguLevel>();   // Awake runs inside AddComponent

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
        ReadMap(heights.bytes);
        Transform boat = _controls.transform;
        float windFrom = Mathf.Repeat(270f - _weather.windDirection, 360f);   // compass "from"
        // a generator of its own: the waves' and gusts' random numbers are not touched
        _place = PickStart(windFrom, new System.Random());
        Debug.Log($"Nagu: start {_place.boat.x:F0} m east, {_place.boat.y:F0} m north of the middle, {Depth(_place.boat):F1} m deep, " +
                  $"{ToShore(_place.boat):F0} m from land, course {_place.course:F0}, bow {_place.heading:F0}, wind from {windFrom:F0} degrees.");
        // The world is moved under the boat, so the boat keeps its place near the origin.
        _shift = new Vector2(boat.position.x, boat.position.z) - _place.boat;
        BuildSeabed();

        Quaternion heading = Quaternion.Euler(0f, _place.heading, 0f);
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

    // ---------------------------------------------------------------- the map

    void ReadMap(byte[] bytes)
    {
        const int n = Samples;
        _y = new float[n * n]; _shore = new float[n * n]; _open = new bool[n * n];
        for (int k = 0; k < _y.Length; k++) _y[k] = Low + (High - Low) * ((bytes[2 * k] | bytes[2 * k + 1] << 8) / 65535f);

        // distance to the other side of the shore, by two sweeps over the grid (within about 8 %)
        var toLand = new float[n * n]; var toSea = new float[n * n];
        for (int k = 0; k < _y.Length; k++) { bool land = _y[k] > 0f; toLand[k] = land ? 0f : 1e6f; toSea[k] = land ? 1e6f : 0f; }
        foreach (var d in new[] { toLand, toSea })
        {
            const float side = Step, corner = Step * 1.4142f;
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int k = j * n + i; float v = d[k];
                if (i > 0) v = Mathf.Min(v, d[k - 1] + side);
                if (j > 0)
                {
                    v = Mathf.Min(v, d[k - n] + side);
                    if (i > 0) v = Mathf.Min(v, d[k - n - 1] + corner);
                    if (i < n - 1) v = Mathf.Min(v, d[k - n + 1] + corner);
                }
                d[k] = v;
            }
            for (int j = n - 1; j >= 0; j--)
            for (int i = n - 1; i >= 0; i--)
            {
                int k = j * n + i; float v = d[k];
                if (i < n - 1) v = Mathf.Min(v, d[k + 1] + side);
                if (j < n - 1)
                {
                    v = Mathf.Min(v, d[k + n] + side);
                    if (i < n - 1) v = Mathf.Min(v, d[k + n + 1] + corner);
                    if (i > 0) v = Mathf.Min(v, d[k + n - 1] + corner);
                }
                d[k] = v;
            }
        }
        for (int k = 0; k < _shore.Length; k++) _shore[k] = toLand[k] - toSea[k];

        // the waters large enough to sail about in: no start in a pond or a small bay
        var area = new List<int>(); var seen = new bool[n * n];
        for (int first = 0; first < _y.Length; first++)
        {
            area.Clear();
            void Reach(int k)
            {
                if (seen[k] || _y[k] > -WaterDepth) return;
                seen[k] = true; area.Add(k);
            }
            Reach(first);
            for (int a = 0; a < area.Count; a++)          // grows as it goes
            {
                int k = area[a], i = k % n, j = k / n;
                if (i > 0) Reach(k - 1);
                if (i < n - 1) Reach(k + 1);
                if (j > 0) Reach(k - n);
                if (j < n - 1) Reach(k + n);
            }
            if (area.Count * Step * Step >= WaterArea) foreach (int k in area) _open[k] = true;
        }
    }

    /// <summary>A map value at a level position, between the samples; the edge's value outside.</summary>
    static float Sample(float[] map, Vector2 p)
    {
        float x = Mathf.Clamp((p.x + Half) / Step, 0f, Samples - 1.001f), z = Mathf.Clamp((p.y + Half) / Step, 0f, Samples - 1.001f);
        int i = (int)x, j = (int)z, k = j * Samples + i;
        float tx = x - i, tz = z - j;
        return Mathf.Lerp(Mathf.Lerp(map[k], map[k + 1], tx), Mathf.Lerp(map[k + Samples], map[k + Samples + 1], tx), tz);
    }

    float Depth(Vector2 p) => -Sample(_y, p);
    float ToShore(Vector2 p) => Sample(_shore, p);

    bool Clear(Vector2 p, float depth, float shore)
    {
        if (Mathf.Abs(p.x) > Half - Step || Mathf.Abs(p.y) > Half - Step) return false;
        int k = Mathf.RoundToInt((p.y + Half) / Step) * Samples + Mathf.RoundToInt((p.x + Half) / Step);
        return _open[k] && Depth(p) >= depth && ToShore(p) >= shore;
    }

    bool ClearRun(Vector2 from, float compass, float length)
    {
        Vector2 d = Direction(compass);
        for (float s = 0f; s <= length; s += Step) if (!Clear(from + s * d, CourseDepth, CourseShore)) return false;
        return true;
    }

    /// <summary>Unit vector (east, north) of a compass direction.</summary>
    static Vector2 Direction(float compass) => new Vector2(Mathf.Sin(compass * Mathf.Deg2Rad), Mathf.Cos(compass * Mathf.Deg2Rad));

    Place PickStart(float windFrom, System.Random random)
    {
        float R(float a) => a * (2f * (float)random.NextDouble() - 1f);
        for (int tries = 0; tries < 20000; tries++)
        {
            var p = new Vector2(R(MiddleHalf), R(MiddleHalf));
            if (!Clear(p, StartDepth, StartShore)) continue;
            float hand = random.Next(2) == 0 ? 1f : -1f;
            for (int off = 0; off <= 180; off += 10)
            for (int s = 0; s < (off == 0 || off == 180 ? 1 : 2); s++)
            {
                float turn = off * (s == 0 ? hand : -hand), course = windFrom + turn;
                if (!ClearRun(p, course, LineAhead + MarkAhead + CourseShore)) continue;
                if (TryHeading(p, windFrom, turn, out float bow)) return new Place { boat = p, course = Mathf.Repeat(course, 360f), heading = Mathf.Repeat(bow, 360f) };
            }
        }
        Debug.LogWarning("NaguLevel: no random start found, using the tight channel.");
        TryHeading(SpareStart, windFrom, Mathf.DeltaAngle(windFrom, SpareCourse), out float spare);
        return new Place { boat = SpareStart, course = SpareCourse, heading = Mathf.Repeat(spare, 360f) };
    }

    /// <summary>The bow's direction for a course this far off the wind: along it, or if that is too close to the wind the nearer
    /// close-hauled tack if there is clear water ahead, else the other. False if neither is clear.</summary>
    bool TryHeading(Vector2 p, float windFrom, float offWind, out float bow)
    {
        bow = windFrom + offWind;
        if (Mathf.Abs(offWind) >= 45f) return true;       // the course itself is clear
        float nearer = offWind > 0f ? 45f : -45f;         // straight upwind: starboard tack, as in a race
        bow = windFrom + nearer;
        if (ClearRun(p, bow, FirstTack)) return true;
        bow = windFrom - nearer;
        return ClearRun(p, bow, FirstTack);
    }

    void BuildSeabed()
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
            heights[j, i] = (_y[j * Samples + i] - Low) / (High - Low);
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
                float grass = Mathf.Clamp01((y - 0.6f) / 0.9f);   // the bare strip ends where the trees begin (chosen)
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
        LevelTrees.Plant(transform, new LevelTrees.Ground
        {
            corner = new Vector2(_shift.x - Half, _shift.y - Half), size = 2f * Half, water = level,
            height = (x, z) => level + Sample(_y, new Vector2(x, z) - _shift),
            toWater = (x, z) => Mathf.Max(0f, -ToShore(new Vector2(x, z) - _shift)),
        }, TreeSeed);
    }

    void BuildCourse()
    {
        var loader = FindAnyObjectByType<LevelLoader>();
        if (loader == null) loader = new GameObject("Level").AddComponent<LevelLoader>();
        loader.loadOnStart = false;
        Vector2 up = Direction(_place.course), right = new Vector2(up.y, -up.x);
        // a point of the course: r to the right and u up the course from the start line's middle, in the loader's frame
        Vector2 P(float r, float u)
        {
            Vector2 w = _place.boat + r * right + (LineAhead + u) * up + _shift;
            Vector3 p = loader.transform.InverseTransformPoint(new Vector3(w.x, 0f, w.y));
            return new Vector2(p.x, p.z);
        }
        loader.LoadLevel(new LevelData
        {
            name = "Nagu",
            startLine = new LevelData.StartLine { pinA = P(-25f, 0f), pinB = P(25f, 0f) },
            buoys = new[] { new LevelData.Buoy { position = P(0f, MarkAhead) } },
            goal = new LevelData.Goal { position = P(0f, 0f), radius = 25f },
        });
    }
}
