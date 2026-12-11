using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// A round map in the bottom-left corner, centred on the boat and turned with the camera (what is ahead on screen is
/// up on the map). It shows the boat, the course marks (LevelLoader: start pins, buoys, finish), the replayed fleet in
/// a race (FleetReplay), your next mark in green (CourseProgress), land and shallow water from the Seabed, north and the wind.
/// Marks beyond the edge sit on the rim, smaller, so the way to them is always shown.
/// A grid at fixed world places (cell 10 m to 10 km, stepping with the zoom) gives the scale.
/// M shows or hides it; - and + zoom out and in (the typed character, any keyboard layout). Added at Play to any scene with BoatControls; draws only, changes
/// nothing in the simulation.
/// </summary>
[AddComponentMenu("Sailing/Minimap")]
public class Minimap : MonoBehaviour
{
    [Tooltip("Radius of the map on screen at UI scale 1 (pixels).")]
    [Min(40f)] public float radius = 150f;
    [Tooltip("Gap to the screen's corner (pixels at UI scale 1).")]
    [Min(0f)] public float margin = 14f;
    [Tooltip("Distances (m) from the boat to the map's edge that - and + step through.")]
    public float[] ranges = { 100f, 200f, 400f, 800f, 1600f, 3200f, 6400f };
    [Tooltip("Grid cell sizes (m) to choose from: the smallest giving at most gridCells cells from the centre to the edge.")]
    public float[] gridSteps = { 10f, 25f, 50f, 100f, 250f, 500f, 1000f, 2000f, 5000f, 10000f };
    [Min(1f)] public float gridCells = 4f;
    [Tooltip("Index into ranges at Play.")]
    public int rangeIndex = 2;
    [Tooltip("Cells across the map for land and shallow water.")]
    [Range(10, 80)] public int landCells = 44;
    [Tooltip("Depth (m) below which the water is drawn as shallow.")]
    [Min(0f)] public float shallowDepth = 3f;
    public bool show = true;

    static readonly Color Water = new Color(0.05f, 0.18f, 0.32f, 1f);
    static readonly Color Shallow = new Color(0.16f, 0.42f, 0.48f, 0.85f);
    static readonly Color Land = new Color(0.55f, 0.55f, 0.36f, 0.95f);
    static readonly Color Rim = new Color(0.9f, 0.93f, 1f, 0.85f);
    static readonly Color Grid = new Color(0.9f, 0.93f, 1f, 0.2f);
    static readonly Color Player = new Color(1f, 0.85f, 0.1f, 1f);
    static readonly Color Fleet = new Color(0.92f, 0.92f, 0.92f, 0.9f);
    static readonly Color Buoy = new Color(1f, 0.5f, 0f, 1f);
    static readonly Color Pin = new Color(0.8f, 0.88f, 0.8f, 1f);     // pale: green is the next mark
    static readonly Color Next = new Color(0.25f, 1f, 0.35f, 1f);
    static readonly Color Goal = new Color(0.95f, 0.15f, 0.15f, 1f);
    static readonly Color Wind = new Color(0.45f, 0.8f, 1f, 1f);

    BoatControls _boat;
    LevelLoader _level;
    FleetReplay _fleet;
    GerstnerWaveController _sea;
    Texture2D _tex;
    Color32[] _px;
    int _n;              // canvas size (px)
    Vector2 _origin;     // canvas's bottom-left on screen, from the screen's bottom-left
    GUIStyle _label;
    float _findAgain;

    // the frame being drawn
    Vector2 _c;          // map centre on the canvas (pixels, origin bottom-left)
    float _r, _scale;    // radius (px), pixels per metre
    float _cos, _sin;    // camera yaw
    Vector3 _centre;     // boat position

    /// <summary>Makes the minimap for a scene with a boat. Also run by the start menu after it reloads the scene.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    public static void Boot()
    {
        var boat = FindAnyObjectByType<BoatControls>();
        if (boat != null && FindAnyObjectByType<Minimap>() == null) new GameObject("Minimap").AddComponent<Minimap>();
    }

#if ENABLE_INPUT_SYSTEM
    // zoom by the character typed, so - and + work on any keyboard layout (Key.Minus is a US key position)
    Keyboard _typing;
    void OnEnable() { _typing = Keyboard.current; if (_typing != null) _typing.onTextInput += OnText; }
    void OnDisable() { if (_typing != null) _typing.onTextInput -= OnText; _typing = null; }
    void OnText(char ch)
    {
        if (ch == '-' || ch == '_') rangeIndex++;
        else if (ch == '+' || ch == '=') rangeIndex--;
    }
#endif

    void Update()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb[Key.M].wasPressedThisFrame) show = !show;
            if (kb[Key.NumpadMinus].wasPressedThisFrame) rangeIndex++;
            if (kb[Key.NumpadPlus].wasPressedThisFrame) rangeIndex--;
        }
#else
        if (Input.GetKeyDown(KeyCode.M)) show = !show;
        if (Input.GetKeyDown(KeyCode.Minus)) rangeIndex++;
        if (Input.GetKeyDown(KeyCode.Equals)) rangeIndex--;
#endif
        rangeIndex = Mathf.Clamp(rangeIndex, 0, ranges.Length - 1);
        // the race builds its course and fleet after Play starts: look again now and then
        if (Time.unscaledTime >= _findAgain)
        {
            _findAgain = Time.unscaledTime + 1f;
            if (_boat == null) _boat = FindAnyObjectByType<BoatControls>();
            if (_level == null) _level = FindAnyObjectByType<LevelLoader>();
            if (_fleet == null) _fleet = FindAnyObjectByType<FleetReplay>();
            if (_sea == null) _sea = FindAnyObjectByType<GerstnerWaveController>();
        }
    }

    void OnGUI()
    {
        if (!show || _boat == null || Event.current.type != EventType.Repaint) return;
        var cam = Camera.main;

        float ui = _boat.uiScale;
        _r = radius * ui;
        float pad = 3f * ui;
        _n = Mathf.CeilToInt(2f * (_r + pad));
        _c = new Vector2(0.5f * _n, 0.5f * _n);
        _origin = new Vector2(margin * ui, margin * ui);   // canvas's bottom-left corner on screen (from the bottom)
        float range = ranges[rangeIndex];
        _scale = _r / range;
        _centre = _boat.transform.position;
        Vector3 fwd = cam != null ? cam.transform.forward : _boat.transform.forward;
        if (new Vector2(fwd.x, fwd.z).sqrMagnitude < 1e-4f && cam != null) fwd = cam.transform.up;
        float yaw = Mathf.Atan2(fwd.x, fwd.z);
        _cos = Mathf.Cos(yaw); _sin = Mathf.Sin(yaw);

        // drawn on the CPU into one texture, then shown with a single GUI call
        if (_tex == null || _tex.width != _n)
        {
            if (_tex != null) Destroy(_tex);
            _tex = new Texture2D(_n, _n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            _px = new Color32[_n * _n];
        }
        System.Array.Clear(_px, 0, _px.Length);
        Disk(_c, _r, Water);
        DrawLand(range);
        float cell = GridStep(range);
        DrawGrid(cell, Mathf.Max(1f, ui));
        DrawCourse();
        DrawFleet();
        DrawNext();
        Arrow(_c, Dir(_boat.transform.forward), 9f * ui, Player);   // the boat: bigger, on top
        Ring(_c, _r, 2f * ui, Rim);
        DrawWind(ui);
        _tex.SetPixels32(_px);
        _tex.Apply(false);
        GUI.DrawTexture(new Rect(_origin.x, Screen.height - _origin.y - _n, _n, _n), _tex);

        // text: north and the range
        if (_label == null) _label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        _label.fontSize = Mathf.RoundToInt(11 * ui);
        Vector2 n = _c + Dir(Vector3.forward) * (_r - 10f * ui);
        GUI.Label(Gui(n, 20f * ui), "N", _label);
        _label.fontSize = Mathf.RoundToInt(9 * ui);
        GUI.Label(Gui(_c + new Vector2(_r * 0.9f, -_r * 0.9f), 90f * ui), "grid " + Distance(cell), _label);
    }

    void OnDestroy() { if (_tex != null) Destroy(_tex); }

    // ----- layers -----

    void DrawLand(float range)
    {
        var bed = Seabed.Active;
        if (bed == null) return;
        float water = _sea != null ? _sea.BaseHeight : 0f;
        int n = landCells;
        float cellPx = 2f * _r / n, cellM = 2f * range / n;
        for (int j = 0; j < n; j++)
        for (int i = 0; i < n; i++)
        {
            float u = (i + 0.5f) * cellM - range, v = (j + 0.5f) * cellM - range;
            if (u * u + v * v > (range - 0.5f * cellM) * (range - 0.5f * cellM)) continue;
            // map (u right, v up) to world: right = (cos, -sin), forward = (sin, cos)
            float x = _centre.x + u * _cos + v * _sin, z = _centre.z - u * _sin + v * _cos;
            float depth = water - bed.BottomY(x, z);
            if (depth > shallowDepth) continue;
            Vector2 p = _c + new Vector2(u, v) * _scale;
            Quad(p, 0.5f * cellPx + 0.3f, depth <= 0f ? Land : Shallow);
        }
    }

    void DrawCourse()
    {
        if (_level == null || _level.Current == null) return;
        float ui = _boat.uiScale;
        if (_level.StartPinA != null && _level.StartPinB != null)
        {
            Vector2 a = Map(_level.StartPinA.position), b = Map(_level.StartPinB.position);
            if (Inside(a) && Inside(b)) Line(a, b, 1.2f * ui, Pin);
            Mark(_level.StartPinA.position, 3f * ui, Pin);
            Mark(_level.StartPinB.position, 3f * ui, Pin);
        }
        foreach (var b in _level.Buoys) if (b != null) Mark(b.position, 4f * ui, Buoy);
        if (_level.Goal != null) Mark(_level.Goal.position, 4.5f * ui, Goal);
    }

    /// <summary>Your next mark (CourseProgress): a green ring and a faint line to it from the boat.</summary>
    void DrawNext()
    {
        var next = CourseProgress.Instance != null ? CourseProgress.Instance.Next : null;
        if (next == null) return;
        float ui = _boat.uiScale, size = 7f * ui;
        Vector2 p = Map(next.Position);
        bool inside = Inside(p, size);
        if (!inside) p = _c + (p - _c).normalized * (_r - size);
        var faint = Next; faint.a = 0.45f;
        Line(_c, p, 1.5f * ui, faint);
        Ring(p, size - 2f * ui, 2.5f * ui, Next);
    }

    void DrawFleet()
    {
        if (_fleet == null) return;
        float ui = _boat.uiScale;
        foreach (Transform t in _fleet.transform)
        {
            if (!t.gameObject.activeSelf) continue;
            Vector2 p = Map(t.position);
            if (!Inside(p, 4f)) continue;
            Arrow(p, Dir(t.forward), 5f * ui, Fleet);
        }
    }

    void DrawWind(float ui)
    {
        var w = WeatherController.Instance;
        if (w == null || w.windSpeed < 0.1f) return;
        float a = w.windDirection * Mathf.Deg2Rad;
        Vector2 towards = Dir(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)));
        // an arrow just inside the rim on the side the wind comes from, pointing in (outside it could leave the screen)
        Vector2 back = _c - towards * (_r - 4f * ui);
        Arrow(back + towards * 7f * ui, towards, 7f * ui, Wind);
    }

    float GridStep(float range)
    {
        foreach (float s in gridSteps) if (range / s <= gridCells) return s;
        return gridSteps[gridSteps.Length - 1];
    }

    static string Distance(float m) => m >= 1000f ? $"{m / 1000f:0.#} km" : $"{m:0} m";

    /// <summary>Lines every <paramref name="cell"/> metres east and north, at fixed world places (they slide as you
    /// sail and turn with the map), clipped to the circle.</summary>
    void DrawGrid(float cell, float width)
    {
        float range = _r / _scale;
        int n = Mathf.CeilToInt(range / cell) + 1;
        float x0 = Mathf.Round(_centre.x / cell) * cell, z0 = Mathf.Round(_centre.z / cell) * cell;
        for (int k = -n; k <= n; k++)
        {
            float x = x0 + k * cell, z = z0 + k * cell;
            GridLine(new Vector3(x, 0f, _centre.z - 2f * range), new Vector3(x, 0f, _centre.z + 2f * range), width);
            GridLine(new Vector3(_centre.x - 2f * range, 0f, z), new Vector3(_centre.x + 2f * range, 0f, z), width);
        }
    }

    void GridLine(Vector3 worldA, Vector3 worldB, float width)
    {
        Vector2 a = Map(worldA), b = Map(worldB);
        // clip to the circle: a + t (b - a) at distance _r from the centre
        Vector2 d = b - a, f = a - _c;
        float qa = Vector2.Dot(d, d), qb = 2f * Vector2.Dot(f, d), qc = Vector2.Dot(f, f) - _r * _r;
        float disc = qb * qb - 4f * qa * qc;
        if (disc <= 0f) return;
        float root = Mathf.Sqrt(disc);
        float t0 = Mathf.Max(0f, (-qb - root) / (2f * qa)), t1 = Mathf.Min(1f, (-qb + root) / (2f * qa));
        if (t1 <= t0) return;
        Line(a + d * t0, a + d * t1, width, Grid);
    }

    // ----- helpers -----

    /// <summary>World point to map pixels (unclamped).</summary>
    Vector2 Map(Vector3 world)
    {
        float dx = world.x - _centre.x, dz = world.z - _centre.z;
        return _c + new Vector2(dx * _cos - dz * _sin, dx * _sin + dz * _cos) * _scale;
    }

    /// <summary>World direction to a unit direction on the map.</summary>
    Vector2 Dir(Vector3 d)
    {
        var v = new Vector2(d.x * _cos - d.z * _sin, d.x * _sin + d.z * _cos);
        return v.sqrMagnitude > 1e-8f ? v.normalized : Vector2.up;
    }

    bool Inside(Vector2 p, float pad = 0f) => (p - _c).sqrMagnitude <= (_r - pad) * (_r - pad);

    /// <summary>A mark: a dot, or a smaller one on the rim when it is beyond the edge.</summary>
    void Mark(Vector3 world, float size, Color col)
    {
        Vector2 p = Map(world);
        if (Inside(p, size)) { Disk(p, size, col); return; }
        Vector2 rim = _c + (p - _c).normalized * (_r - size);
        Disk(rim, size * 0.6f, col);
    }

    /// <summary>Canvas point to a GUI rect (GUI y runs down from the screen's top).</summary>
    Rect Gui(Vector2 p, float size) =>
        new Rect(_origin.x + p.x - size * 0.5f, Screen.height - _origin.y - p.y - size * 0.5f, size, size);

    // ----- a tiny rasteriser into _px (alpha blended, no antialiasing) -----

    void Put(int x, int y, Color col)
    {
        if (x < 0 || y < 0 || x >= _n || y >= _n) return;
        int k = y * _n + x;
        Color32 d = _px[k];
        float a = col.a, da = d.a / 255f, oa = a + da * (1f - a);
        if (oa <= 0f) return;
        float Mix(float c, byte dc) => (c * a + dc / 255f * da * (1f - a)) / oa;
        _px[k] = new Color32((byte)(255f * Mix(col.r, d.r)), (byte)(255f * Mix(col.g, d.g)), (byte)(255f * Mix(col.b, d.b)), (byte)(255f * oa));
    }

    void Tri(Vector2 a, Vector2 b, Vector2 c, Color col)
    {
        int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
        int x1 = Mathf.Min(_n - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
        int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
        int y1 = Mathf.Min(_n - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
        float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
        if (Mathf.Abs(area) < 1e-6f) return;
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
            float w0 = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
            float w1 = (c.x - b.x) * (p.y - b.y) - (c.y - b.y) * (p.x - b.x);
            float w2 = (a.x - c.x) * (p.y - c.y) - (a.y - c.y) * (p.x - c.x);
            if (area > 0f ? (w0 >= 0f && w1 >= 0f && w2 >= 0f) : (w0 <= 0f && w1 <= 0f && w2 <= 0f)) Put(x, y, col);
        }
    }

    void Quad(Vector2 p, float h, Color col)
    {
        int x0 = Mathf.FloorToInt(p.x - h), x1 = Mathf.CeilToInt(p.x + h) - 1;
        int y0 = Mathf.FloorToInt(p.y - h), y1 = Mathf.CeilToInt(p.y + h) - 1;
        for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) Put(x, y, col);
    }

    /// <summary>Filled circle; with an inner radius, a ring.</summary>
    void Disk(Vector2 c, float r, Color col, float inner = -1f)
    {
        int x0 = Mathf.FloorToInt(c.x - r), x1 = Mathf.CeilToInt(c.x + r);
        int y0 = Mathf.FloorToInt(c.y - r), y1 = Mathf.CeilToInt(c.y + r);
        float rr = r * r, ii = inner > 0f ? inner * inner : -1f;
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            float d = (x + 0.5f - c.x) * (x + 0.5f - c.x) + (y + 0.5f - c.y) * (y + 0.5f - c.y);
            if (d <= rr && d >= ii) Put(x, y, col);
        }
    }

    void Ring(Vector2 c, float r, float w, Color col) => Disk(c, r + w, col, r);

    void Line(Vector2 a, Vector2 b, float w, Color col)
    {
        Vector2 n = (b - a).normalized; n = new Vector2(-n.y, n.x) * (0.5f * w);
        Tri(a - n, b - n, b + n, col); Tri(a - n, b + n, a + n, col);
    }

    /// <summary>A boat-like arrowhead at p pointing along dir, length 2 size.</summary>
    void Arrow(Vector2 p, Vector2 dir, float size, Color col)
    {
        Vector2 side = new Vector2(-dir.y, dir.x);
        Vector2 tip = p + dir * size, back = p - dir * size;
        Tri(tip, back + side * size * 0.55f, back - side * size * 0.55f, col);
    }
}
