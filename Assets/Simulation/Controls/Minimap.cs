using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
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
/// The map layer (water, coast, grid, rim) is drawn on the GPU from the seabed height texture (Resources/MinimapMap shader, cartoon look); the map is a static uGUI image, and the moving parts (marks, fleet, arrows, wind, north badge) are small pooled uGUI images on it, so nothing is painted on the CPU (<c>useUi</c>). Without the shader or with <c>useUi</c> off, the moving parts are one CPU texture (HudRaster) on top. With <c>cartoon</c> on (default) it has thick ink outlines, flat bright colours,
/// round blobby coasts and a dashed grid, with it off the earlier plain look.
/// </summary>
[AddComponentMenu("Sailing/Minimap")]
[DefaultExecutionOrder(1000)] // after whatever moves the boat and the camera: the map layer is drawn in LateUpdate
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
    [Tooltip("Comic look: ink outlines, flat bright colours, round coasts, dashed grid. Off = the earlier plain look.")]
    public bool cartoon = true;

    static readonly Color Ink = new Color(0.07f, 0.1f, 0.22f, 1f);
    static readonly Color CWater = new Color(0.2f, 0.6f, 0.92f, 1f);
    static readonly Color CShallow = new Color(0.52f, 0.87f, 0.9f, 1f);
    static readonly Color CLand = new Color(0.98f, 0.83f, 0.4f, 1f);
    static readonly Color CGrid = new Color(1f, 1f, 1f, 0.42f);
    static readonly Color CRim = new Color(1f, 1f, 1f, 0.95f);
    static readonly Color CWind = new Color(0.62f, 0.9f, 1f, 1f);
    static readonly Color CFleet = new Color(1f, 1f, 1f, 1f);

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
    readonly HudRaster _g = new HudRaster();
    // the map layer (water, coast, grid, rim) is drawn on the GPU from the seabed's height texture into _rt (cartoon look)
    Material _mat;
    RenderTexture _rt;
    bool _noShader;
    /// <summary>Show the map as a uGUI image and draw the moving parts (marks, fleet, arrows) as separate small images on it, so
    /// nothing is painted on the CPU. Off, or without the map shader: the whole map is one IMGUI texture (HudRaster).</summary>
    public bool useUi = true;
    Canvas _canvas; RectTransform _uiRoot; RawImage _uiMap; MinimapUiPen _uiPen;
    MinimapRasterPen _rasterPen; IMinimapPen _p;
    static readonly int FrameId = Shader.PropertyToID("_Frame"), CentreCId = Shader.PropertyToID("_CentreC"),
        RotId = Shader.PropertyToID("_Rot"), GridPId = Shader.PropertyToID("_GridP"), LinearId = Shader.PropertyToID("_Linear");
    float[] _cells;      // depth of each land cell (NaN = not drawn)
    Vector2[] _cellPos;  // where each land cell is on the map
    float _ui;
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

    /// <summary>The map's place, size and turn for this frame, from the boat, the camera and the UI scale.</summary>
    void SetupFrame()
    {
        var cam = Camera.main;
        float ui = _boat.uiScale;
        _ui = ui;
        _r = radius * ui;
        float pad = (cartoon ? 8f : 3f) * ui;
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
    }

    bool UseGpu
    {
        get
        {
            if (!cartoon || _noShader) return false;
            if (_mat != null) return true;
            var sh = Resources.Load<Shader>("MinimapMap");
            if (sh == null || !sh.isSupported) { _noShader = true; return false; }
            _mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            _mat.SetColor("_Ink", Ink); _mat.SetColor("_CWater", CWater); _mat.SetColor("_CShallow", CShallow);
            _mat.SetColor("_CLand", CLand); _mat.SetColor("_CGrid", CGrid); _mat.SetColor("_CRim", CRim);
            return true;
        }
    }

    // The map layer: one full-canvas pass into _rt, before the frame is drawn.
    void LateUpdate()
    {
        if (!show || _boat == null || !UseGpu) { if (_canvas != null) _canvas.enabled = false; return; }
        SetupFrame();
        if (_rt == null || _rt.width != _n)
        {
            if (_rt != null) _rt.Release();
            _rt = new RenderTexture(_n, _n, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                { name = "MinimapMap", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        }
        float range = ranges[rangeIndex];
        float cell = GridStep(range);
        float water = _sea != null ? _sea.BaseHeight : 0f;
        _mat.SetVector(FrameId, new Vector4(_n, _r, _scale, _ui));
        _mat.SetVector(CentreCId, new Vector4(_c.x, _c.y, _centre.x, _centre.z));
        _mat.SetVector(RotId, new Vector4(_cos, _sin, water, shallowDepth));
        _mat.SetVector(GridPId, new Vector4(cell, cell / 6f, 0.55f, Mathf.Max(1.5f, 1.8f * _ui)));
        _mat.SetFloat(LinearId, QualitySettings.activeColorSpace == ColorSpace.Linear ? 1f : 0f);
        Graphics.Blit(Texture2D.whiteTexture, _rt, _mat);
        if (useUi) UpdateUi();
        else if (_canvas != null) _canvas.enabled = false;
    }

    void EnsureUi()
    {
        if (_canvas != null) return;
        var go = new GameObject("MinimapUI");
        go.transform.SetParent(transform, false);
        _canvas = go.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = -50;
        var root = new GameObject("Map", typeof(RectTransform));
        root.transform.SetParent(go.transform, false);
        _uiRoot = root.GetComponent<RectTransform>();
        _uiRoot.anchorMin = _uiRoot.anchorMax = Vector2.zero; _uiRoot.pivot = Vector2.zero;
        var layer = new GameObject("Layer", typeof(RectTransform), typeof(RawImage));
        layer.transform.SetParent(root.transform, false);
        var lr = layer.GetComponent<RectTransform>();
        lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = lr.offsetMax = Vector2.zero;
        _uiMap = layer.GetComponent<RawImage>();
        _uiMap.raycastTarget = false;
        _uiPen = new MinimapUiPen(_uiRoot);
    }

    /// <summary>The map layer is a static picture (_rt); the moving parts are separate small images on it, moved each frame.</summary>
    void UpdateUi()
    {
        EnsureUi();
        _canvas.enabled = true;
        _uiRoot.anchoredPosition = _origin;
        _uiRoot.sizeDelta = new Vector2(_n, _n);
        _uiMap.texture = _rt;
        _p = _uiPen;
        _uiPen.Begin();
        DrawMoving(false);
        _uiPen.End();
    }

    void OnGUI()
    {
        if (!show || _boat == null || Event.current.type != EventType.Repaint) return;
        SetupFrame();
        float ui = _ui;
        float range = ranges[rangeIndex];
        float cell = GridStep(range);
        Vector2 n = _c + Dir(Vector3.forward) * (_r - 10f * ui);
        bool uiMap = useUi && _canvas != null && _canvas.enabled;
        if (!uiMap)
        {
            bool gpu = UseGpu && _rt != null && _rt.width == _n;

            // drawn on the CPU into one texture, then shown with a single GUI call
            _g.Resize(_n, _n);
            _g.Clear();
            if (!gpu)
            {
                if (cartoon) _g.Disk(_c + new Vector2(2f * ui, -3f * ui), _r + 4f * ui, new Color(0f, 0f, 0f, 0.3f));   // drop shadow
                _g.Disk(_c, _r, cartoon ? CWater : Water);
                DrawLand(range);
                DrawGrid(cell, cartoon ? Mathf.Max(1.5f, 1.8f * ui) : Mathf.Max(1f, ui));
            }
            _p = _rasterPen ??= new MinimapRasterPen(_g);
            DrawMoving(!gpu);
            _g.Apply();
            var canvas = new Rect(_origin.x, Screen.height - _origin.y - _n, _n, _n);
            if (gpu) GUI.DrawTexture(canvas, _rt);                   // the map layer, then what moves on it
            GUI.DrawTexture(canvas, _g.Texture);
        }

        // text: north and the range
        if (_label == null) _label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        _label.fontSize = Mathf.RoundToInt(11 * ui);
        var skinColour = _label.normal.textColor;
        if (cartoon) _label.normal.textColor = Ink;
        GUI.Label(Gui(n, 20f * ui), "N", _label);
        _label.normal.textColor = skinColour;
        _label.fontSize = Mathf.RoundToInt(9 * ui);
        GUI.Label(Gui(_c + new Vector2(_r * 0.9f, -_r * 0.9f), 90f * ui), "grid " + Distance(cell), _label);
    }

    /// <summary>What moves on the map: course, fleet, next mark, the boat, the wind arrow and the north badge, through the current pen
    /// (small images in the uGUI path, pixels in the CPU path). With <paramref name="cpuRim"/> also the rim rings, which only the CPU path needs.</summary>
    void DrawMoving(bool cpuRim)
    {
        float ui = _ui;
        DrawCourse();
        DrawFleet();
        DrawNext();
        Vector2 boatDir = Dir(_boat.transform.forward);
        if (cartoon) _p.Arrow(_c, boatDir, 9f * ui + 3f * ui, Ink);
        _p.Arrow(_c, boatDir, 9f * ui, Player);   // the boat: bigger, on top
        if (cpuRim)
        {
            if (cartoon)
            {
                _g.Ring(_c, _r, 4f * ui, Ink);                       // thick ink edge
                _g.Ring(_c, _r - 2.5f * ui, 2f * ui, CRim);          // white inner line
            }
            else _g.Ring(_c, _r, 2f * ui, Rim);
        }
        DrawWind(ui);
        Vector2 n = _c + Dir(Vector3.forward) * (_r - 10f * ui);
        if (cartoon) { _p.Disk(n, 9.5f * ui, Ink); _p.Disk(n, 7.8f * ui, Color.white); }
    }

    void OnDestroy()
    {
        _g.Release();
        if (_uiPen != null) _uiPen.Release();
        if (_rt != null) _rt.Release();
        if (_mat != null) Destroy(_mat);
    }

    // ----- layers -----

    void DrawLand(float range)
    {
        var bed = Seabed.Active;
        if (bed == null) return;
        float water = _sea != null ? _sea.BaseHeight : 0f;
        int n = landCells;
        float cellM = 2f * range / n, cellPx = cellM * _scale;
        // The cells sit on a lattice fixed in the world (not on the map), so the coast keeps its shape and only slides
        // as the boat moves; cells tied to the map would be sampled at new places every frame and the coast would flicker.
        int ix0 = Mathf.FloorToInt((_centre.x - range) / cellM), iz0 = Mathf.FloorToInt((_centre.z - range) / cellM);
        int m = n + 2;
        if (_cells == null || _cells.Length != m * m) { _cells = new float[m * m]; _cellPos = new Vector2[m * m]; }
        // a cell is skipped when its centre is too near the edge (cartoon cells are round and overlap their neighbours)
        float limit = range - (cartoon ? 1f : 0.5f) * cellM;
        for (int j = 0; j < m; j++)
        for (int i = 0; i < m; i++)
        {
            float wx = (ix0 + i + 0.5f) * cellM, wz = (iz0 + j + 0.5f) * cellM;
            float dx = wx - _centre.x, dz = wz - _centre.z;
            int k = j * m + i;
            if (dx * dx + dz * dz > limit * limit) { _cells[k] = float.NaN; continue; }
            float depth = water - bed.BottomY(wx, wz);
            _cells[k] = depth > shallowDepth ? float.NaN : depth;
            _cellPos[k] = Map(new Vector3(wx, 0f, wz));
        }
        float rad = cartoon ? 0.78f * cellPx : 0.5f * cellPx + 0.3f;
        for (int pass = 0; pass < (cartoon ? 3 : 2); pass++)
        for (int k = 0; k < m * m; k++)
        {
            float depth = _cells[k];
            if (float.IsNaN(depth)) continue;
            bool land = depth <= 0f;
            // cartoon: shallow water, then the coast line in ink under the land, then the land itself
            if (pass == 0 ? land : !land) continue;
            Vector2 p = _cellPos[k];
            if (cartoon)
            {
                if (pass == 0) _g.Disk(p, rad, CShallow);
                else if (pass == 1) _g.Disk(p, rad + 2.4f * _ui, Ink);
                else _g.Disk(p, rad, CLand);
            }
            else _g.Quad(p, rad, land ? Land : Shallow);
        }
    }

    void DrawCourse()
    {
        if (_level == null || _level.Current == null) return;
        float ui = _boat.uiScale;
        if (_level.StartPinA != null && _level.StartPinB != null)
        {
            Vector2 a = Map(_level.StartPinA.position), b = Map(_level.StartPinB.position);
            if (Inside(a) && Inside(b))
            {
                if (cartoon) _p.Line(a, b, 3.6f * ui, Ink);
                _p.Line(a, b, cartoon ? 1.8f * ui : 1.2f * ui, Pin);
            }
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
        _p.Line(_c, p, 1.5f * ui, faint);
        if (cartoon) _p.Ring(p, size - 3f * ui, 5f * ui, Ink);
        _p.Ring(p, size - 2f * ui, cartoon ? 3f * ui : 2.5f * ui, Next);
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
            if (cartoon) _p.Arrow(p, Dir(t.forward), 5f * ui + 2f * ui, Ink);
            _p.Arrow(p, Dir(t.forward), 5f * ui, cartoon ? CFleet : Fleet);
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
        Vector2 at = back + towards * 7f * ui;
        if (cartoon) _p.Arrow(at, towards, 7f * ui + 2.5f * ui, Ink);
        _p.Arrow(at, towards, 7f * ui, cartoon ? CWind : Wind);
    }

    float GridStep(float range)
    {
        foreach (float s in gridSteps) if (range / s <= gridCells) return s;
        return gridSteps[gridSteps.Length - 1];
    }

    static string Distance(float m) => m >= 1000f ? $"{m / 1000f:0.#} km" : $"{m:0} m";

    /// <summary>Lines every <paramref name="cell"/> metres east and north, at fixed world places (they slide as you
    /// sail and turn with the map), clipped to the circle. Cartoon: dashed, the dashes fixed to the world too.</summary>
    void DrawGrid(float cell, float width)
    {
        float range = _r / _scale;
        int n = Mathf.CeilToInt(range / cell) + 1;
        float x0 = Mathf.Round(_centre.x / cell) * cell, z0 = Mathf.Round(_centre.z / cell) * cell;
        float period = cell / 6f;
        float za = Mathf.Floor((_centre.z - 2f * range) / period) * period, xa = Mathf.Floor((_centre.x - 2f * range) / period) * period;
        for (int k = -n; k <= n; k++)
        {
            float x = x0 + k * cell, z = z0 + k * cell;
            GridLine(new Vector3(x, 0f, za), new Vector3(x, 0f, _centre.z + 2f * range), width, period);
            GridLine(new Vector3(xa, 0f, z), new Vector3(_centre.x + 2f * range, 0f, z), width, period);
        }
    }

    void GridLine(Vector3 worldA, Vector3 worldB, float width, float period)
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
        if (!cartoon) { _g.Line(a + d * t0, a + d * t1, width, Grid); return; }
        // dashes: world metres along the line from worldA (which sits on a multiple of the period)
        float len = (worldB - worldA).magnitude;
        Vector3 dirW = (worldB - worldA) / len;
        float dash = 0.55f * period, s0 = t0 * len, s1 = t1 * len;
        for (int k = Mathf.FloorToInt(s0 / period), kEnd = Mathf.CeilToInt(s1 / period); k <= kEnd; k++)
        {
            float u0 = Mathf.Max(k * period, s0), u1 = Mathf.Min(k * period + dash, s1);
            if (u1 > u0) _g.Line(Map(worldA + dirW * u0), Map(worldA + dirW * u1), width, CGrid, true);
        }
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
        if (Inside(p, size)) { Sticker(p, size, col); return; }
        Vector2 rim = _c + (p - _c).normalized * (_r - size);
        Sticker(rim, size * 0.6f, col);
    }

    /// <summary>A dot; cartoon: with an ink outline and a small white shine, like a sticker.</summary>
    void Sticker(Vector2 p, float size, Color col)
    {
        if (!cartoon) { _p.Disk(p, size, col); return; }
        _p.Disk(p, size + 1.8f * _ui, Ink);
        _p.Disk(p, size, col);
        if (size >= 3f * _ui) _p.Disk(p + new Vector2(-0.32f, 0.32f) * size, 0.3f * size, new Color(1f, 1f, 1f, 0.75f));
    }

    /// <summary>Canvas point to a GUI rect (GUI y runs down from the screen's top).</summary>
    Rect Gui(Vector2 p, float size) =>
        new Rect(_origin.x + p.x - size * 0.5f, Screen.height - _origin.y - p.y - size * 0.5f, size, size);
}

/// <summary>Where the minimap's moving parts are drawn: into pixels (HudRaster) or as small uGUI images.</summary>
interface IMinimapPen
{
    void Disk(Vector2 c, float r, Color col);
    void Ring(Vector2 c, float r, float w, Color col);
    void Line(Vector2 a, Vector2 b, float w, Color col, bool smooth = false);
    void Arrow(Vector2 p, Vector2 dir, float size, Color col);
}

sealed class MinimapRasterPen : IMinimapPen
{
    readonly HudRaster _g;
    public MinimapRasterPen(HudRaster g) { _g = g; }
    public void Disk(Vector2 c, float r, Color col) => _g.Disk(c, r, col);
    public void Ring(Vector2 c, float r, float w, Color col) => _g.Ring(c, r, w, col);
    public void Line(Vector2 a, Vector2 b, float w, Color col, bool smooth = false) => _g.Line(a, b, w, col, smooth);
    public void Arrow(Vector2 p, Vector2 dir, float size, Color col) => _g.Arrow(p, dir, size, col);
}

/// <summary>Draws with a pool of uGUI Images under one root (map pixels, origin bottom-left). Call order is draw order; the images
/// are reused every frame, so nothing is allocated. Shapes are small white sprites made once and tinted.</summary>
sealed class MinimapUiPen : IMinimapPen
{
    readonly RectTransform _root;
    readonly List<Image> _pool = new List<Image>();
    readonly List<Texture2D> _textures = new List<Texture2D>();
    readonly Dictionary<int, Sprite> _rings = new Dictionary<int, Sprite>();
    Sprite _disc, _arrow;
    int _used;

    public MinimapUiPen(RectTransform root)
    {
        _root = root;
        _disc = Bake(64, (u, v) => 1f - Mathf.Sqrt(u * u + v * v));
        // arrowhead pointing up: tip (0,1), back corners (+-0.55,-1), the shape HudRaster.Arrow draws
        _arrow = Bake(64, (u, v) =>
        {
            float side = -(2f * Mathf.Abs(u) + 0.55f * (v - 1f)) / 2.0744f;
            return Mathf.Min(side, v + 1f);
        });
    }

    Sprite Bake(int size, System.Func<float, float, float> insideDistance)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
        var px = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = insideDistance((x + 0.5f) / half - 1f, (y + 0.5f) / half - 1f);   // in units of half a sprite
            px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(d * half + 0.5f) * 255f + 0.5f));
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        _textures.Add(tex);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    Sprite RingSprite(float inner)
    {
        int key = Mathf.Clamp(Mathf.RoundToInt(inner * 32f), 0, 31);
        if (!_rings.TryGetValue(key, out var sp))
        {
            float k = key / 32f;
            sp = Bake(64, (u, v) => { float r = Mathf.Sqrt(u * u + v * v); return Mathf.Min(1f - r, r - k); });
            _rings[key] = sp;
        }
        return sp;
    }

    public void Begin() { _used = 0; }

    public void End()
    {
        for (int i = _used; i < _pool.Count; i++) if (_pool[i].enabled) _pool[i].enabled = false;
    }

    public void Release()
    {
        foreach (var t in _textures) if (t != null) Object.Destroy(t);
        _textures.Clear();
    }

    void Put(Sprite sprite, Color col, Vector2 p, Vector2 size, float degrees)
    {
        Image im;
        if (_used < _pool.Count) im = _pool[_used];
        else
        {
            var go = new GameObject("e", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_root, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = new Vector2(0.5f, 0.5f);
            im = go.GetComponent<Image>();
            im.raycastTarget = false;
            _pool.Add(im);
        }
        _used++;
        im.enabled = true;
        im.sprite = sprite;
        im.color = col;
        var r = (RectTransform)im.transform;
        r.anchoredPosition = p;
        r.sizeDelta = size;
        r.localEulerAngles = new Vector3(0f, 0f, degrees);
    }

    public void Disk(Vector2 c, float r, Color col) => Put(_disc, col, c, new Vector2(2f * r, 2f * r), 0f);

    public void Ring(Vector2 c, float r, float w, Color col)
    {
        float outer = r + w;
        Put(RingSprite(r / outer), col, c, new Vector2(2f * outer, 2f * outer), 0f);
    }

    public void Line(Vector2 a, Vector2 b, float w, Color col, bool smooth = false)
    {
        Vector2 d = b - a;
        Put(null, col, (a + b) * 0.5f, new Vector2(d.magnitude, w), Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
    }

    public void Arrow(Vector2 p, Vector2 dir, float size, Color col) =>
        Put(_arrow, col, p, new Vector2(2f * size, 2f * size), Mathf.Atan2(-dir.x, dir.y) * Mathf.Rad2Deg);
}
