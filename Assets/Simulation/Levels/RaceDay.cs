using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Sails one race of the Copa de Espana ILCA 7 2025 at Altea: the wind of the day, the course and the real seabed and
/// shores (docs/race-altea.md). Choose it in the start menu (ILCA 7 > Races), or, with the start menu off, with Tools > Race
/// and Play. Nothing in the scene is changed: everything is built when the race starts, from Resources/Race (made by
/// tools/race_conditions.py and tools/altea_terrain.py).
///
///  - Wind direction and its shifts: inferred from the fleet's tacks. Wind speed: chosen (no measurement).
///  - Marks and start line: where the fleet rounded and started. Finish: estimated.
///  - Seabed and shores: EMODnet depths and IGN elevations; replaces the sample seabed while a race is on.
///  - Leg 1: the boat starts below the middle of the start line on starboard tack, 60 s before the gun.
///    A later leg (Tools > Race > Start at leg): the clock jumps to when the fleet rounded the mark before it, less
///    Lead seconds, and the boat starts just past that mark, pointing at the next one (close-hauled on the nearer
///    tack upwind).
///  - The rest of the fleet sails its real tracks (FleetReplay), if the track files are on this machine.
/// Does nothing when a test flag is waiting (TestResults/run_*.flag), and holds the wind while the tests run.
/// </summary>
[AddComponentMenu("")]
[DefaultExecutionOrder(100)] // after LevelLoader has built its own level
public class RaceDay : MonoBehaviour
{
    /// <summary>PlayerPrefs key of the chosen race: 0 = off, 1 to 9.</summary>
    public const string PrefKey = "Sailing.Race";
    /// <summary>PlayerPrefs key of the leg to start at: 1 = the start.</summary>
    public const string LegKey = "Sailing.RaceLeg";

    // The height file: the same numbers as tools/altea_terrain.py.
    const float Half = 5000f, Low = -100f, High = 900f;
    const int Samples = 1025;
    const float StartBelowLine = 30f;   // m downwind of the line (chosen)
    const float PreStart = 60f;         // s from Play to the gun (chosen)
    const float Lead = 15f;             // s before the fleet's median rounding that a later leg starts (chosen)
    const float PastMark = 20f;         // m past the mark that the boat starts a later leg (chosen)

    [Serializable] class Races { public Race[] races; }
    [Serializable] class Race
    {
        public int number;
        public string gunUtc, course;
        public float windFrom, windKnots;
        public Shift[] shifts;
        public Mark pin, committee, finish;
        public Mark[] marks;
        public float[] legStarts;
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
    int _leg;                   // 1-based
    string[] _legNames;         // "U:1", "R:2", ...
    float _clockAtPlay;         // race time when Play started

    // your track, one row a second of race time, written to TestResults/race_tracks/ when Play stops
    readonly System.Text.StringBuilder _track = new System.Text.StringBuilder();
    float _nextSample = float.NegativeInfinity;
    Rigidbody _body;
    BoomRig _rig;
    HullBuoyancy _hull;

    /// <summary>Seconds since the gun (negative before it).</summary>
    float Clock() => Time.time - _start + _clockAtPlay;

    // Begin's choice; 0 = the Tools > Race one (PlayerPrefs)
    static int _askedRace, _askedLeg;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (StartMenuGate.Enabled) return;   // the start menu starts races
        if (PlayerPrefs.GetInt(PrefKey, 0) == 0) return;
        if (Directory.Exists(ProjectPaths.Results) && Directory.GetFiles(ProjectPaths.Results, "run_*.flag").Length > 0) return;
        new GameObject("Race").AddComponent<RaceDay>();
    }

    /// <summary>Starts race <paramref name="number"/> (1 to 9) now, at leg <paramref name="leg"/> (1 = the start), without
    /// touching the Tools > Race choice (the start menu uses this). The boat should be upright and at rest: it is turned
    /// and moved here as at Play.</summary>
    public static RaceDay Begin(int number, int leg)
    {
        _askedRace = number; _askedLeg = Mathf.Max(1, leg);
        try { return new GameObject("Race").AddComponent<RaceDay>(); }   // Awake runs inside AddComponent
        finally { _askedRace = 0; _askedLeg = 0; }
    }

    // Awake runs before any Start and before the first physics step: the boat can be turned freely here.
    void Awake()
    {
        int number = _askedRace > 0 ? _askedRace : PlayerPrefs.GetInt(PrefKey, 0);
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
        _legNames = _race.course.Split(' ');
        _leg = Mathf.Clamp(_askedRace > 0 ? _askedLeg : PlayerPrefs.GetInt(LegKey, 1), 1, _legNames.Length);
        if (_race.legStarts == null || _race.legStarts.Length < _legNames.Length) _leg = 1;
        _gunChecked = _leg > 1;   // the check at the gun is only for a race from the start

        Vector2 start;
        float compass;            // yaw is the compass heading (+z north, +x east)
        if (_leg == 1)
        {
            _clockAtPlay = -PreStart;
            Vector2 line = 0.5f * (V(_race.pin) + V(_race.committee));
            float w = _race.windFrom * Mathf.Deg2Rad;
            start = line - StartBelowLine * new Vector2(Mathf.Sin(w), Mathf.Cos(w));
            compass = _race.windFrom - 45f;   // starboard tack, close-hauled
        }
        else
        {
            _clockAtPlay = _race.legStarts[_leg - 1] - Lead;
            Vector2 from = MarkAt(_leg - 2), to = MarkAt(_leg - 1);
            Vector2 dir = (to - from).normalized;
            start = from + PastMark * dir;
            compass = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            float wind = WindFromAt(_clockAtPlay);
            if (Mathf.Abs(Mathf.DeltaAngle(compass, wind)) < 45f)   // too close to the wind: the nearer tack
                compass = Mathf.DeltaAngle(wind, compass) < 0f ? wind - 45f : wind + 45f;
        }
        // The world is moved under the boat, so the boat keeps its place near the origin.
        _shift = new Vector2(boat.position.x, boat.position.z) - start;

        BuildSeabed(heights.bytes);

        Quaternion heading = Quaternion.Euler(0f, compass, 0f);
        var body = boat.GetComponent<Rigidbody>();
        boat.rotation = heading;
        if (body != null) body.rotation = heading;
        Physics.SyncTransforms();
        if (_leg > 1)
        {
            // A later leg starts sailing: the sheet eased for the wind angle (the speed test's settings, about
            // 0.75 (TWA - 57°): 25° at 90°, 50° at 120°, 70° at 150°) and the boat moving at 2 m/s (chosen).
            float twa = Mathf.Abs(Mathf.DeltaAngle(compass, WindFromAt(_clockAtPlay)));
            var rig = boat.GetComponentInChildren<BoomRig>();
            if (rig != null) rig.sheetMaxAngle = Mathf.Clamp(0.75f * (twa - 57f), 0f, 80f);
            if (body != null) body.linearVelocity = heading * Vector3.forward * 2f;
        }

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
        if (now >= _nextSample)
        {
            _nextSample = now + 1f;
            Sample(now);
        }
        float from = WindFromAt(now);
        // only the change is applied, so a wind change made by hand stays
        _weather.windDirection = Mathf.Repeat(_weather.windDirection - Mathf.DeltaAngle(_lastFrom, from), 360f);
        _lastFrom = from;
    }

    void Sample(float now)
    {
        Transform boat = _controls.transform;
        if (_body == null) _body = boat.GetComponent<Rigidbody>();
        if (_rig == null) _rig = boat.GetComponentInChildren<BoomRig>();
        if (_hull == null) _hull = boat.GetComponent<HullBuoyancy>();
        if (_track.Length == 0)
            _track.AppendLine("clock_s,east_m,north_m,speed_kn,heading_deg,wind_from_deg,wind_kn,angle_to_wind_deg," +
                              "sheet_deg,heel_deg,next_mark,auto_sailor,auto_trim");
        Vector2 p = new Vector2(boat.position.x, boat.position.z) - _shift;
        Vector3 v = _body != null ? _body.linearVelocity : Vector3.zero;
        v.y = 0f;
        float heading = Mathf.Repeat(boat.eulerAngles.y, 360f);
        float from = Mathf.Repeat(270f - _weather.windDirection, 360f);   // as set, a change by hand included
        var course = CourseProgress.Instance;
        string F(float x, string f = "0.0") => x.ToString(f, CultureInfo.InvariantCulture);
        _track.AppendLine(string.Join(",", F(now), F(p.x), F(p.y), F(v.magnitude / Physical.Knot, "0.00"), F(heading),
            F(from), F(_weather.windSpeed / Physical.Knot), F(Mathf.DeltaAngle(from, heading)),
            F(_rig != null ? _rig.sheetMaxAngle : 0f), F(_hull != null ? _hull.HeelDeg : 0f),
            course != null ? course.NextIndex.ToString(CultureInfo.InvariantCulture) : "-1",
            _controls.autoSailor ? "1" : "0", _controls.autoTrim ? "1" : "0"));
    }

    void OnDisable()
    {
        if (_race == null || _track.Length == 0) return;
        try
        {
            string dir = Path.Combine(ProjectPaths.Results, "race_tracks");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, $"race{_race.number}_leg{_leg}_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
            File.WriteAllText(file, _track.ToString());
            Debug.Log($"RaceDay: your track written to {file}. Compare it with the fleet: python3 tools/race_compare.py \"{file}\"");
        }
        catch (Exception e) { Debug.LogWarning("RaceDay: could not write your track: " + e.Message); }
        _track.Clear();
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

    /// <summary>Race position (east, north) of the mark that leg <paramref name="index"/> (0-based) ends at; a gate is its
    /// middle, F the finish.</summary>
    Vector2 MarkAt(int index)
    {
        string name = _legNames[index].Split(':')[1];
        if (name == "F") return V(_race.finish);
        if (name == "G") return 0.5f * (Named("Gl") + Named("Gr"));
        return Named(name);
    }

    Vector2 Named(string name)
    {
        var m = Array.Find(_race.marks, k => k.name == name);
        return m != null ? V(m) : V(_race.finish);
    }

    /// <summary>The leg sailed at race time t: 1-based.</summary>
    int LegAt(float t)
    {
        int leg = 1;
        if (_race.legStarts == null) return leg;
        for (int i = 1; i < _legNames.Length && i < _race.legStarts.Length; i++)
            if (t >= _race.legStarts[i]) leg = i + 1;
        return leg;
    }

    static string LegKind(string token) =>
        token.StartsWith("U") ? "beat" : token.StartsWith("D") ? "run" : "reach";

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

        // your own way round: the course's marks in order, from the leg you start at
        Transform Buoy(string name)
        {
            int i = Array.FindIndex(_race.marks, k => k.name == name);
            return i >= 0 && i < loader.Buoys.Count ? loader.Buoys[i] : loader.Goal;
        }
        var course = new List<CourseProgress.Mark>();
        foreach (var token in _legNames)
        {
            string name = token.Split(':')[1];
            if (name == "F") course.Add(new CourseProgress.Mark { name = "finish", a = loader.Goal, radius = 30f });
            else if (name == "G")
            {
                Transform l = Buoy("Gl"), r = Buoy("Gr");
                course.Add(new CourseProgress.Mark { name = "gate", a = l, b = r,
                    radius = 0.5f * Vector3.Distance(l.position, r.position) + 10f });
            }
            else course.Add(new CourseProgress.Mark { name = "mark " + name, a = Buoy(name), radius = 30f });
        }
        CourseProgress.Get().SetCourse(course, _leg - 1);
    }

    GUIStyle _style;

    void OnGUI()
    {
        if (_race == null) return;
        if (_style == null) _style = new GUIStyle(GUI.skin.box) { fontSize = 14 };
        float t = Clock();
        string clock = t < 0f ? $"start in {Mathf.CeilToInt(-t)} s" : $"{(int)t / 60}:{(int)t % 60:00}";
        // the leg the fleet is on (by its median roundings) and that leg's mark from the boat
        int leg = LegAt(t);
        string token = _legNames[leg - 1], mark = token.Split(':')[1];
        Vector3 boat = _controls.transform.position;
        Vector2 to = MarkAt(leg - 1) + _shift - new Vector2(boat.x, boat.z);
        float bearing = Mathf.Repeat(Mathf.Atan2(to.x, to.y) * Mathf.Rad2Deg, 360f);
        string target = mark == "G" ? "gate" : mark == "F" ? "finish" : "mark " + mark;
        GUI.Box(new Rect(Screen.width / 2 - 260, 8, 520, 44),
            $"Altea 2025, race {_race.number}   {clock}   {(_fleet != null ? _fleet.Count : 0)} boats   wind {WindFromAt(t):F0}°, about {_race.windKnots:F0} kn\n" +
            $"leg {leg} of {_legNames.Length}: {LegKind(token)} to {target}, {to.magnitude:F0} m at {bearing:F0}°", _style);
    }
}
