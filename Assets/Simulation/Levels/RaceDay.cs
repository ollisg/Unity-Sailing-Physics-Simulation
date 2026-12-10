using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Sails one race of the Copa de Espana ILCA 7 2025 at Altea: the wind of the day, the course and the real seabed and
/// shores (docs/race-altea.md). Choose it with Tools > Race, then press Play. Nothing in the scene is changed: everything
/// is built when Play starts, from Resources/Race (made by tools/race_conditions.py and tools/altea_terrain.py).
///
///  - Wind direction and its shifts: inferred from the fleet's tacks. Wind speed: chosen (no measurement).
///  - Marks and start line: where the fleet rounded and started. Finish: estimated.
///  - Seabed and shores: EMODnet depths and IGN elevations; replaces the sample seabed while a race is on.
///  - The boat starts below the middle of the start line on starboard tack, 60 s before the gun.
///  - The rest of the fleet sails its real tracks (FleetReplay), if the track files are on this machine.
/// Does nothing when a test flag is waiting (TestResults/run_*.flag), and holds the wind while the tests run.
/// </summary>
[AddComponentMenu("")]
[DefaultExecutionOrder(100)] // after LevelLoader has built its own level
public class RaceDay : MonoBehaviour
{
    /// <summary>PlayerPrefs key of the chosen race: 0 = off, 1 to 9.</summary>
    public const string PrefKey = "Sailing.Race";

    // The height file: the same numbers as tools/altea_terrain.py.
    const float Half = 5000f, Low = -100f, High = 900f;
    const int Samples = 1025;
    const float StartBelowLine = 30f;   // m downwind of the line (chosen)
    const float PreStart = 60f;         // s from Play to the gun (chosen)

    [Serializable] class Races { public Race[] races; }
    [Serializable] class Race
    {
        public int number;
        public string gunUtc, course;
        public float windFrom, windKnots;
        public Shift[] shifts;
        public Mark pin, committee, finish;
        public Mark[] marks;
    }
    [Serializable] class Shift { public float t, from; }
    [Serializable] class Mark { public string name; public float x, y; }

    Race _race;
    WeatherController _weather;
    BoatControls _controls;
    Vector2 _shift;             // world (x, z) = race position (east, north) + _shift
    float _start, _lastFrom;
    FleetReplay _fleet;
    bool _gunChecked;

    /// <summary>Seconds since the gun (negative before it).</summary>
    float Clock() => Time.time - _start - PreStart;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (PlayerPrefs.GetInt(PrefKey, 0) == 0) return;
        if (Directory.Exists(ProjectPaths.Results) && Directory.GetFiles(ProjectPaths.Results, "run_*.flag").Length > 0) return;
        new GameObject("Race").AddComponent<RaceDay>();
    }

    // Awake runs before any Start and before the first physics step: the boat can be turned freely here.
    void Awake()
    {
        int number = PlayerPrefs.GetInt(PrefKey, 0);
        var json = Resources.Load<TextAsset>("Race/altea_races");
        var heights = Resources.Load<TextAsset>("Race/altea_height");
        if (json != null) _race = Array.Find(JsonUtility.FromJson<Races>(json.text).races, r => r.number == number);
        _controls = FindAnyObjectByType<BoatControls>();
        _weather = FindAnyObjectByType<WeatherController>();
        if (_race == null || heights == null || _controls == null || _weather == null)
        {
            Debug.LogError("RaceDay: needs Resources/Race, a boat with BoatControls and a WeatherController.");
            enabled = false;
            return;
        }

        Transform boat = _controls.transform;
        Vector2 line = 0.5f * (V(_race.pin) + V(_race.committee));
        float from = _race.windFrom * Mathf.Deg2Rad;
        Vector2 start = line - StartBelowLine * new Vector2(Mathf.Sin(from), Mathf.Cos(from));
        // The world is moved under the boat, so the boat keeps its place near the origin.
        _shift = new Vector2(boat.position.x, boat.position.z) - start;

        BuildSeabed(heights.bytes);

        // Starboard tack, close-hauled: yaw is the compass heading (+z north, +x east).
        Quaternion heading = Quaternion.Euler(0f, _race.windFrom - 45f, 0f);
        var body = boat.GetComponent<Rigidbody>();
        boat.rotation = heading;
        if (body != null) body.rotation = heading;
        Physics.SyncTransforms();

        _start = Time.time;
        _lastFrom = WindFromAt(Clock());
        _weather.SetWind(_race.windKnots * Physical.Knot, SimDirection(_lastFrom));
    }

    void Start()
    {
        BuildCourse();
        _fleet = new GameObject("Fleet").AddComponent<FleetReplay>();
        _fleet.transform.SetParent(transform, false);
        if (!_fleet.Load(_race.number, _shift, Clock, WindFromAt, _controls.transform))
            Debug.Log($"RaceDay: no fleet tracks in {FleetReplay.Folder}; sailing alone (docs/race-altea.md says how to make them).");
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

    void FixedUpdate()
    {
        // the test suite switches the boat's controls off while it runs
        if (_controls == null || !_controls.enabled) return;
        float now = Clock();
        if (!_gunChecked && now >= 0f && _fleet != null && _fleet.Count > 0)
        {
            // where the replayed fleet is against the course: a check that tracks, marks and line agree
            _gunChecked = true;
            Vector2 mid = _fleet.Middle(now, out int n);
            Vector2 line = 0.5f * (V(_race.pin) + V(_race.committee)) + _shift;
            string marks = "";
            foreach (var m in _race.marks) marks += $" {m.name} {_fleet.ClosestPass(V(m) + _shift):F0} m,";
            Debug.Log($"RaceDay: at the gun {n} boats sail, their middle {Vector2.Distance(mid, line):F0} m from the start line's " +
                      $"middle (line {Vector2.Distance(V(_race.pin), V(_race.committee)):F0} m long). Median closest pass to each mark:{marks.TrimEnd(',')}.");
        }
        float from = WindFromAt(now);
        // only the change is applied, so a wind change made by hand stays
        _weather.windDirection = Mathf.Repeat(_weather.windDirection - Mathf.DeltaAngle(_lastFrom, from), 360f);
        _lastFrom = from;
    }

    float WindFromAt(float t)
    {
        var s = _race.shifts;
        if (s == null || s.Length == 0) return _race.windFrom;
        // each value is the fit over the 5 minutes starting at t, so it sits in the middle of them
        for (int i = 0; i < s.Length; i++)
        {
            if (t >= s[i].t + 150f) continue;
            if (i == 0) return s[0].from;
            return Mathf.LerpAngle(s[i - 1].from, s[i].from, Mathf.InverseLerp(s[i - 1].t, s[i].t, t - 150f));
        }
        return s[s.Length - 1].from;
    }

    /// <summary>Compass "from" to the WeatherController's "towards", 0 = +X (east), 90 = +Z (north).</summary>
    static float SimDirection(float compassFrom) => Mathf.Repeat(270f - compassFrom, 360f);

    static Vector2 V(Mark m) => new Vector2(m.x, m.y);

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
        go.name = "Altea seabed";
        go.transform.SetParent(transform, false);
        var sea = FindAnyObjectByType<GerstnerWaveController>();
        float level = sea != null ? sea.BaseHeight : 0f;
        go.transform.position = new Vector3(_shift.x - Half, level + Low, _shift.y - Half);
        var terrain = go.GetComponent<Terrain>();
        terrain.drawInstanced = true;
        if (sample != null) terrain.materialTemplate = sample.materialTemplate;
        var seabed = go.AddComponent<Seabed>();
        seabed.edgeFade = 0f;   // the edges are deep sea or hills: nothing to blend
        seabed.Bake();
    }

    void BuildCourse()
    {
        var loader = FindAnyObjectByType<LevelLoader>();
        if (loader == null) loader = new GameObject("Level").AddComponent<LevelLoader>();
        loader.loadOnStart = false;
        Vector2 Local(Mark m)
        {
            Vector2 w = V(m) + _shift;
            Vector3 p = loader.transform.InverseTransformPoint(new Vector3(w.x, 0f, w.y));
            return new Vector2(p.x, p.z);
        }
        var buoys = new List<LevelData.Buoy>();
        foreach (var m in _race.marks) buoys.Add(new LevelData.Buoy { position = Local(m) });
        loader.LoadLevel(new LevelData
        {
            name = "Altea race " + _race.number,
            startLine = new LevelData.StartLine { pinA = Local(_race.pin), pinB = Local(_race.committee) },
            buoys = buoys.ToArray(),
            goal = new LevelData.Goal { position = Local(_race.finish), radius = 20f },
        });
    }

    GUIStyle _style;

    void OnGUI()
    {
        if (_race == null) return;
        if (_style == null) _style = new GUIStyle(GUI.skin.box) { fontSize = 14 };
        float t = Clock();
        string clock = t < 0f ? $"start in {Mathf.CeilToInt(-t)} s" : $"{(int)t / 60}:{(int)t % 60:00}";
        // nearest mark, by the names of the course
        Vector3 boat = _controls.transform.position;
        string near = "";
        float best = float.MaxValue;
        foreach (var m in _race.marks)
        {
            float d = Vector2.Distance(V(m) + _shift, new Vector2(boat.x, boat.z));
            if (d < best) { best = d; near = m.name; }
        }
        GUI.Box(new Rect(Screen.width / 2 - 260, 8, 520, 44),
            $"Altea 2025, race {_race.number}   {clock}   {(_fleet != null ? _fleet.Count : 0)} boats   wind {WindFromAt(t):F0}°, about {_race.windKnots:F0} kn\n" +
            $"{_race.course}   nearest mark {near} {best:F0} m", _style);
    }
}
