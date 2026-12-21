using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// The start menu, shown when Play starts: browse the boats (the BoatSettings assets in Resources/Boats, BoatCatalog)
/// with the boat on the water beside the menu, select one, then choose Races, Free Sail or Tests; each opens its own
/// list, and a choice there starts it.
///  - Races: the Altea 2025 races (RaceDay), from any leg.
///  - Free sail: the scene's water with the sample island, the Nagu archipelago (NaguLevel), or open water (no seabed).
///  - Tests: the runs the boat's settings list: the test suite's categories for the ILCA 7, the tow for the Delft hull.
/// Keyboard: ← → browse boats, ↑ ↓ move, Enter (or →) open and start, Esc (or ←) back. The mouse works too.
///
/// Not shown when a test was asked for (Tools > Boat > Tests, a TestResults/run_*.flag, a test set to run on Play), or
/// when Tools > Boat > Start Menu is off (StartMenuGate). Nothing in the scene is changed: the menu is made at Play.
/// Esc during what it started pauses, with Back to start menu (PauseMenu), which reloads the scene (ReturnToMenu).
/// </summary>
[AddComponentMenu("")]
public class StartMenu : MonoBehaviour
{
    enum Page { Boats, Modes }
    const int Races = 0, FreeSail = 1, Tests = 2;
    static readonly string[] LegNames = { "Start and first beat", "Reach", "Run", "Second beat", "Second run", "Reach to the finish" };

    class Item
    {
        public string title, detail, tag;
        public bool enabled = true, stepper;
        /// <summary>Short title and detail: may go on one line when the list is long.</summary>
        public bool line;
        public Action act;
    }

    [Serializable] class RaceFile { public RaceInfo[] races; }
    [Serializable] class RaceInfo { public int number; public string gunUtc, course; public float windFrom, windKnots; }

    List<BoatSettings> _boats;      // the ones being browsed
    List<BoatSettings> _all;        // with the test hulls (BoatSettings.testHull)
    static bool _showTestHulls;
    // where the menu was when it started something, for coming back to it (ReturnToMenu)
    static string _lastBoat;
    static int _lastMode = -1;
    RaceInfo[] _races = new RaceInfo[0];
    MenuStage _stage;
    Page _page = Page.Boats;
    int _boat, _mode = -1, _row, _subRow, _leg = 1;
    bool _inSub;
    float _scale = 1f;
    Vector2 _mouse;
    bool _mouseMoved;

    // ------------------------------------------------------------------ start-up

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!StartMenuGate.Enabled || Application.isBatchMode) return;
        if (Directory.Exists(ProjectPaths.Results) && Directory.GetFiles(ProjectPaths.Results, "run_*.flag").Length > 0) return;
        if (FindAnyObjectByType<HullBuoyancy>() == null || FindAnyObjectByType<BoatControls>() == null) return;
        if (SceneTestAsked()) return;
        new GameObject("Start Menu").AddComponent<StartMenu>();
    }

    /// <summary>Tests that sit in the scene and start in their own Start (which has not run yet): asked for, or Run On Play.</summary>
    static bool SceneTestAsked()
    {
        if (PlayerPrefs.GetInt(BuoyancyTest.RequestKey, 0) == 1 || PlayerPrefs.GetInt(SailWindTest.RequestKey, 0) == 1 ||
            PlayerPrefs.GetInt(CapsizeDrill.RequestKey, 0) == 1) return true;
        foreach (var t in FindObjectsByType<BuoyancyTest>()) if (t.runOnPlay) return true;
        foreach (var t in FindObjectsByType<SailWindTest>()) if (t.runOnPlay) return true;
        foreach (var t in FindObjectsByType<CapsizeDrill>()) if (t.runOnPlay) return true;
        return false;
    }

    void Start()
    {
        // every test's start-up hook ran when the scene loaded, in no set order; one that started a test made its runner
        if (FindAnyObjectByType<BoatTestSuite>() != null || FindAnyObjectByType<DsyhsTowTest>() != null ||
            FindAnyObjectByType<HeldBoatTest>() != null || FindAnyObjectByType<HelmProbe>() != null ||
            FindAnyObjectByType<AccelProbe>() != null || FindAnyObjectByType<SailingProbe>() != null ||
            FindAnyObjectByType<CentreOfMassCheck>() != null ||
            FindAnyObjectByType<PerfProbe>() != null)
        {
            Destroy(gameObject);
            return;
        }
        _stage = gameObject.AddComponent<MenuStage>();
        if (!_stage.Enter()) { Destroy(gameObject); return; }
        _boats = BoatCatalog.All();
        // the scene's boat is always offered: as its own settings asset, or as a plain entry when it has none
        var own = _stage.SceneSettings;
        if (own == null && !_boats.Exists(b => b.prefab == null))
        {
            own = ScriptableObject.CreateInstance<BoatSettings>();
            var hull = FindAnyObjectByType<HullBuoyancy>();
            own.displayName = hull.gameObject.name;
            own.kind = "The boat in the scene (it has no BoatSettings)";
            own.menuLookHeight = 2.4f;
            own.tests.AddRange(new[] { BoatTest.RunAll, BoatTest.Hydrostatics, BoatTest.SailAerodynamics, BoatTest.Hydrodynamics, BoatTest.Speed });
        }
        if (own != null && !_boats.Contains(own)) _boats.Insert(0, own);
        _all = _boats;
        if (_lastBoat != null && _all.Exists(b => b.Title == _lastBoat && b.testHull)) _showTestHulls = true;
        _boats = Browsable();
        if (_boats.Count == 0) { Debug.LogError("Start menu: no boats."); _stage.Exit(null); Destroy(gameObject); return; }
        var json = Resources.Load<TextAsset>("Race/altea_races");
        if (json != null) _races = JsonUtility.FromJson<RaceFile>(json.text).races ?? _races;

        // back from a race, free sail or test: the same boat, its modes open at the same one
        int last = _lastBoat != null ? _boats.FindIndex(b => b.Title == _lastBoat) : -1;
        if (last >= 0)
        {
            _boat = last;
            Select();
            if (_lastMode >= 0 && _lastMode < 3 && ModeItems()[_lastMode].enabled) Open(_lastMode);
        }
        _stage.Show(Boat);
        _stage.Preload(_all);
    }

    // ------------------------------------------------------------------ what each page offers

    BoatSettings Boat => _boats[_boat];

    List<Item> ModeItems()
    {
        var b = Boat;
        string why = b.WhyNotSail();
        int graded = b.tests.FindAll(t => BoatCatalog.Info(t).graded).Count;
        return new List<Item>
        {
            new Item { title = "Races", enabled = why == null && _races.Length > 0,
                       detail = why ?? (_races.Length > 0 ? $"Copa de España ILCA 7, Altea 2025: {_races.Length} races" : "No race files in Resources/Race") },
            new Item { title = "Free Sail", enabled = why == null,
                       detail = why ?? "Sail where you like, as long as you like" },
            new Item { title = "Tests", enabled = b.tests.Count > 0,
                       detail = b.tests.Count == 0 ? "No tests for this boat yet"
                              : graded > 0 ? $"{b.tests.Count} runs, {graded} graded against measurements"
                              : $"{b.tests.Count} runs, ungraded comparisons with measurements" },
        };
    }

    List<Item> SubItems()
    {
        var list = new List<Item>();
        if (_mode == Races)
        {
            list.Add(new Item { stepper = true, title = "Start at leg", detail = $"{_leg}  {LegNames[_leg - 1]}" });
            foreach (var r in _races)
            {
                int n = r.number;
                string when = r.gunUtc != null && r.gunUtc.Length >= 16 ? $"{r.gunUtc.Substring(8, 2)}.{r.gunUtc.Substring(5, 2)}. {r.gunUtc.Substring(11, 5)} UTC" : "";
                list.Add(new Item { title = $"Race {n}", tag = $"{r.windKnots:F0} kn", line = true,
                                    detail = $"Wind from {r.windFrom:F0}°   {when}",
                                    act = () => Launch(_ => RaceDay.Begin(n, _leg), $"Altea 2025 race {n}, leg {_leg}") });
            }
        }
        else if (_mode == FreeSail)
        {
            list.Add(new Item { title = "Sample island", tag = "as the scene",
                                detail = "Windward-leeward marks, an island with shallows 150 m north",
                                act = () => Launch(Gusts, "free sail, sample island") });
            list.Add(new Item { title = "Nagu archipelago", tag = "Turku archipelago", enabled = NaguLevel.Available,
                                detail = NaguLevel.Available ? "Real islands and channels, 10 km square, a course in the northern channel"
                                                             : "No Resources/Nagu files (tools/nagu_terrain.py makes them)",
                                act = () => Launch(h => { NaguLevel.Begin(); Gusts(h); }, "free sail, Nagu archipelago") });
            list.Add(new Item { title = "Nagu, tight channel", tag = "Turku archipelago", enabled = NaguLevel.Available,
                                detail = "The middle of the square: a 130-190 m wide channel, about 60 m from the shore",
                                act = () => Launch(h => { NaguLevel.Begin(true); Gusts(h); }, "free sail, Nagu tight channel") });
            list.Add(new Item { title = "Open water", tag = "no seabed",
                                detail = "The same marks, deep water everywhere",
                                act = () => Launch(h => { OpenWater(); Gusts(h); }, "free sail, open water") });
        }
        else if (_mode == Tests)
        {
            bool sails = Boat.WhyNotSail() == null;
            foreach (var id in Boat.tests)
            {
                var test = BoatCatalog.Info(id);
                var boat = Boat;
                bool can = test.start != null && (sails || !test.sailsTheBoat);
                list.Add(new Item { title = test.name, enabled = can,
                                    detail = can ? test.detail : test.start == null ? test.detail : "Sails the boat: needs one that sails",
                                    tag = test.time + (test.graded ? "   graded" : "   diagnostic"),
                                    act = () => Launch(test.start == null ? null : h => test.start(h, boat), $"{boat.Title}: {test.name}") });
            }
        }
        return list;
    }

    static void OpenWater()
    {
        foreach (var s in FindObjectsByType<Seabed>()) s.gameObject.SetActive(false);
    }

    // free sail has gusts and wind shifts (G switches); races keep their recorded wind, tests a steady one
    static void Gusts(HullBuoyancy hull)
    {
        var controls = hull != null ? hull.GetComponent<BoatControls>() : null;
        if (controls != null) controls.gusts = true;
    }

    void Launch(Action<HullBuoyancy> start, string what)
    {
        Debug.Log($"Start menu: {what}.");
        _lastBoat = Boat.Title; _lastMode = _mode;
        HullBuoyancy hull = _stage.Exit(Boat);
        enabled = false;
        Destroy(gameObject);
        PauseMenu.Add(what);
        start?.Invoke(hull);
    }

    /// <summary>Back to the start menu from a race, free sail or test: reloads the scene, so all it changed is undone,
    /// and runs again the start-up hooks a fresh Play would: the minimap, the course tracker and this menu. A new
    /// [RuntimeInitializeOnLoadMethod] boot that races or free sail need must be added in Reloaded too.</summary>
    public static void ReturnToMenu()
    {
        Time.timeScale = 1f;
        SceneManager.sceneLoaded += Reloaded;
        var scene = SceneManager.GetActiveScene();
        if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
#if UNITY_EDITOR
        else UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
        else SceneManager.LoadScene(scene.name);
#endif
    }

    // after the scene's Awake and OnEnable, before its Start: where the first load runs the AfterSceneLoad hooks
    static void Reloaded(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= Reloaded;
        Minimap.Boot();
        CourseProgress.Boot();
        Boot();
    }

    // ------------------------------------------------------------------ keyboard

    void Update()
    {
        if (_boats == null) return;
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k == null) return;
        bool left = k.leftArrowKey.wasPressedThisFrame, right = k.rightArrowKey.wasPressedThisFrame;
        bool up = k.upArrowKey.wasPressedThisFrame, down = k.downArrowKey.wasPressedThisFrame;
        bool enter = k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame;
        bool back = k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame;

        if (_page == Page.Boats)
        {
            if (left) Browse(-1);
            if (right) Browse(+1);
            if (enter) Select();
            if (k.tKey.wasPressedThisFrame && _all.Exists(b => b.testHull)) ToggleTestHulls();
            return;
        }
        if (!_inSub)
        {
            var modes = ModeItems();
            if (up) _row = Mathf.Max(0, _row - 1);
            if (down) _row = Mathf.Min(modes.Count - 1, _row + 1);
            if ((enter || right) && modes[_row].enabled) Open(_row);
            if (back || left) { if (_mode >= 0) _mode = -1; else _page = Page.Boats; }
            return;
        }
        var subs = SubItems();
        if (subs.Count == 0) { _inSub = false; return; }
        if (up) _subRow = Mathf.Max(0, _subRow - 1);
        if (down) _subRow = Mathf.Min(subs.Count - 1, _subRow + 1);
        var it = subs[Mathf.Clamp(_subRow, 0, subs.Count - 1)];
        if (it.stepper)
        {
            if (left) _leg = Mathf.Max(1, _leg - 1);
            if (right) _leg = Mathf.Min(LegNames.Length, _leg + 1);
            if (back) _inSub = false;
            return;
        }
        if (enter && it.enabled && it.act != null) it.act();
        else if (back || left) _inSub = false;
#endif
    }

    List<BoatSettings> Browsable() => _all.FindAll(b => _showTestHulls || !b.testHull);

    void ToggleTestHulls()
    {
        var current = Boat;
        _showTestHulls = !_showTestHulls;
        _boats = Browsable();
        _boat = Mathf.Max(0, _boats.IndexOf(current));
        _stage.Show(Boat);
    }

    void Browse(int step)
    {
        _boat = (_boat + step + _boats.Count) % _boats.Count;
        _stage.Show(Boat);
    }

    void Select()
    {
        _page = Page.Modes;
        _mode = -1; _inSub = false;
        var modes = ModeItems();
        _row = Mathf.Max(0, modes.FindIndex(m => m.enabled));
    }

    void Open(int mode)
    {
        _mode = mode; _row = mode; _inSub = true;
        _subRow = mode == Races ? 1 : 0;   // the first race, not the leg
    }

    // ------------------------------------------------------------------ drawing

    static readonly Color Panel = new Color(0.012f, 0.022f, 0.035f, 0.93f);
    static readonly Color Accent = new Color(0.36f, 0.83f, 0.93f, 1f);
    static readonly Color Row = new Color(1f, 1f, 1f, 0.05f);
    static readonly Color RowHot = new Color(0.25f, 0.65f, 0.75f, 0.32f);
    static readonly Color RowOpen = new Color(0.25f, 0.65f, 0.75f, 0.16f);
    static readonly Color Dim = new Color(0.66f, 0.74f, 0.80f, 1f);
    static readonly Color Text = new Color(0.93f, 0.96f, 0.98f, 1f);

    GUIStyle _small, _caps, _title, _kind, _body, _factL, _factR, _btn, _btnDetail, _tag, _hint, _primary,
             _btnSmall, _detailSmall, _detailLine, _arrow, _arrowHot, _button, _corner, _lineTitle, _lineDetail, _lineTag;

    void Styles()
    {
        if (_title != null) return;
        GUIStyle S(int size, Color c, FontStyle f = FontStyle.Normal, bool wrap = false, TextAnchor a = TextAnchor.UpperLeft) =>
            new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = f, wordWrap = wrap, alignment = a, richText = true,
                                           normal = { textColor = c }, padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0) };
        _small = S(11, Dim, FontStyle.Bold);
        _caps = S(12, Accent, FontStyle.Bold);
        _title = S(34, Text, FontStyle.Bold);
        _kind = S(15, Dim, FontStyle.Normal, true);
        _body = S(14, new Color(0.85f, 0.9f, 0.93f), FontStyle.Normal, true);
        _factL = S(13, Dim);
        _factR = S(13, Text, FontStyle.Normal, true);
        _btn = S(18, Text, FontStyle.Bold);
        _btnDetail = S(13, Dim, FontStyle.Normal, true);
        _tag = S(12, Accent, FontStyle.Bold, false, TextAnchor.UpperRight);
        _hint = S(12, Dim);
        _primary = S(18, new Color(0.02f, 0.08f, 0.1f), FontStyle.Bold, false, TextAnchor.MiddleCenter);
        _btnSmall = S(15, Text, FontStyle.Bold);
        _detailSmall = S(12, Dim, FontStyle.Normal, true);
        _detailLine = S(12, Dim);
        _arrow = S(24, Dim, FontStyle.Bold, false, TextAnchor.MiddleCenter);
        _arrowHot = S(24, Accent, FontStyle.Bold, false, TextAnchor.MiddleCenter);
        _button = S(14, Text, FontStyle.Normal, false, TextAnchor.MiddleCenter);
        _corner = S(12, new Color(1f, 1f, 1f, 0.55f), FontStyle.Normal, false, TextAnchor.UpperRight);
        _lineTitle = S(15, Text, FontStyle.Bold, false, TextAnchor.MiddleLeft);
        _lineDetail = S(12, Dim, FontStyle.Normal, false, TextAnchor.MiddleLeft);
        _lineTag = S(12, Accent, FontStyle.Bold, false, TextAnchor.MiddleRight);
    }

    static void Fill(Rect r, Color c)
    {
        var old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    float Label(float x, float y, float w, string text, GUIStyle style)
    {
        float h = style.CalcHeight(new GUIContent(text), w);
        GUI.Label(new Rect(x, y, w, h), text, style);
        return h;
    }

    bool Clicked(Rect r) => Event.current.type == EventType.MouseDown && Event.current.button == 0 && r.Contains(Event.current.mousePosition);
    bool Hover(Rect r) => _mouseMoved && r.Contains(Event.current.mousePosition);

    void OnGUI()
    {
        if (_boats == null) return;
        Styles();
        // as large as the screen's pixel density asks, but small enough that the pages fit about 640 units of height
        float dpi = Screen.dpi > 0f ? Screen.dpi : 96f;
        _scale = Mathf.Clamp(Mathf.Min(dpi / 110f, Screen.height / 640f), 0.75f, 3f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(_scale, _scale, 1f));
        if (Event.current.type == EventType.Repaint || Event.current.type == EventType.MouseMove)
        {
            _mouseMoved = (Event.current.mousePosition - _mouse).sqrMagnitude > 1f;
            _mouse = Event.current.mousePosition;
        }
        float W = Screen.width / _scale, H = Screen.height / _scale, m = 28f;
        float pw = Mathf.Min(390f, 0.3f * W), sw = Mathf.Min(410f, 0.31f * W);
        var left = new Rect(m, m, pw, H - 2f * m);
        Fill(left, Panel);
        float right = left.xMax;
        if (_page == Page.Boats) BoatsPage(left);
        else
        {
            ModesPage(left);
            if (_mode >= 0)
            {
                var sub = new Rect(left.xMax + 12f, m, sw, H - 2f * m);
                Fill(sub, Panel);
                SubPanel(sub);
                right = sub.xMax;
            }
        }
        _stage.coveredLeft = right / W;
        GUI.Label(new Rect(W - 420f, H - 24f, 400f, 18f), "Tools > Boat > Start Menu turns this menu off", _corner);
        if (Event.current.type == EventType.MouseDown) Event.current.Use();
    }

    void BoatsPage(Rect p)
    {
        float x = p.x + 26f, w = p.width - 52f, y = p.y + 24f;
        y += Label(x, y, w, "SAILING PHYSICS SIMULATION", _small) + 18f;
        y += Label(x, y, w, $"CHOOSE A BOAT   {_boat + 1} / {_boats.Count}", _caps) + 10f;
        y += Header(x, y, w);
        if (!string.IsNullOrEmpty(Boat.description)) y += Label(x, y, w, Boat.description, _body) + 16f;
        // bottom: browse and select
        float by = p.yMax - 24f - 18f - 14f - 52f;
        Facts(x, y, w, by - 60f);
        var prev = new Rect(x, by - 50f, 0.5f * w - 5f, 40f);
        var next = new Rect(x + 0.5f * w + 5f, by - 50f, 0.5f * w - 5f, 40f);
        if (SmallButton(prev, "‹  Previous", false)) Browse(-1);
        if (SmallButton(next, "Next  ›", false)) Browse(+1);
        var sel = new Rect(x, by, w, 52f);
        bool hot = sel.Contains(Event.current.mousePosition);
        Fill(sel, hot ? Color.Lerp(Accent, Color.white, 0.25f) : Accent);
        GUI.Label(sel, $"Select  {Boat.Title}", _primary);
        if (Clicked(sel)) Select();
        Label(x, p.yMax - 24f - 16f, w, "← →  browse      Enter  select", _hint);
        if (_all.Exists(b => b.testHull))
        {
            var t = new Rect(p.xMax - 26f - 132f, p.yMax - 24f - 20f, 132f, 24f);
            if (SmallButton(t, _showTestHulls ? "Hide test hulls  T" : "Show test hulls  T", true)) ToggleTestHulls();
        }
    }

    void ModesPage(Rect p)
    {
        float x = p.x + 26f, w = p.width - 52f, y = p.y + 22f;
        var back = new Rect(x - 8f, y - 4f, 130f, 26f);
        if (SmallButton(back, "‹  All boats", true)) { _page = Page.Boats; _mode = -1; _inSub = false; }
        y += 34f;
        y += Header(x, y, w) + 8f;

        var modes = ModeItems();
        for (int i = 0; i < modes.Count; i++)
        {
            var r = new Rect(p.x + 14f, y, p.width - 28f, 74f);
            if (Hover(r)) { _row = i; _inSub = false; }
            bool focus = !_inSub && _row == i, open = _mode == i;
            if (BigButton(r, modes[i], focus, open, "›") && modes[i].enabled) Open(i);
            y += r.height + 10f;
        }
        y += 10f;
        Facts(x, y, w, p.yMax - 24f - 16f - 8f);
        Label(x, p.yMax - 24f - 16f, w, "↑ ↓  choose      Enter  open      Esc  back", _hint);
    }

    void SubPanel(Rect p)
    {
        float x = p.x + 22f, w = p.width - 44f, y = p.y + 24f;
        string head = _mode == Races ? "RACES" : _mode == FreeSail ? "FREE SAIL" : "TESTS";
        y += Label(x, y, w, $"{head}   {Boat.Title.ToUpperInvariant()}", _caps) + 8f;
        string about = _mode == Races
            ? "The fleet's wind and its shifts, the course, the seabed and the shores. The other boats sail their GPS tracks if the track files are on this machine. Esc pauses."
            : _mode == FreeSail
            ? "The boat starts where it lies, at the scene's wind. You steer; H gives it to the automatic sailor. Esc pauses, with a way back here."
            : "Each run sets its own wind and sea, then puts the boat back. Reports go to TestResults/. Esc pauses; going back here stops the run.";
        y += Label(x, y, w, about, _btnDetail) + 14f;

        var items = SubItems();
        float bottom = p.yMax - 24f - 26f;
        // the leg stepper keeps its height; the rest share what is left, on one line each when that is short
        int rows = items.Count; float avail = bottom - y;
        if (rows > 0 && items[0].stepper) { rows--; avail -= 58f; }
        float rowH = Mathf.Clamp(avail / Mathf.Max(1, rows) - 6f, 38f, 60f);
        bool oneLine = rowH < 46f && items.Exists(it => it.line);
        if (oneLine) rowH = Mathf.Clamp(avail / Mathf.Max(1, rows) - 4f, 26f, 40f);
        for (int i = 0; i < items.Count; i++)
        {
            float h = items[i].stepper ? 52f : rowH;
            var r = new Rect(p.x + 12f, y, p.width - 24f, h);
            if (r.yMax > bottom + 6f) break;
            if (Hover(r)) { _subRow = i; _inSub = true; }
            bool focus = _inSub && _subRow == i;
            if (items[i].stepper) Stepper(r, items[i], focus);
            else if ((oneLine ? LineButton(r, items[i], focus) : BigButton(r, items[i], focus, false, null, compact: true)) && items[i].act != null) { items[i].act(); return; }
            y += h + (oneLine && !items[i].stepper ? 4f : 6f);
        }
        Label(x, p.yMax - 24f - 16f, w, _mode == Races ? "↑ ↓  choose      ← →  leg (on its row)      Enter  start" : "↑ ↓  choose      Enter  start      Esc  back", _hint);
    }

    /// <summary>The boat's name and kind; returns the height used.</summary>
    float Header(float x, float y, float w)
    {
        float h = Label(x, y, w, Boat.Title, _title) + 2f;
        if (!string.IsNullOrEmpty(Boat.kind)) h += Label(x, y + h, w, Boat.kind, _kind);
        h += 14f;
        return h;
    }

    /// <summary>The boat's stats and measured facts, as many as fit above <paramref name="bottom"/>.</summary>
    float Facts(float x, float y, float w, float bottom)
    {
        float y0 = y;
        var all = new List<string>();
        foreach (var st in Boat.stats) all.Add($"{st.label}|{st.value}");
        all.AddRange(_stage.Measured(Boat));
        foreach (var f in all)
        {
            int bar = f.IndexOf('|');
            string l = bar >= 0 ? f.Substring(0, bar) : "", v = bar >= 0 ? f.Substring(bar + 1) : f;
            float lw = 104f;
            float h = Mathf.Max(18f, _factR.CalcHeight(new GUIContent(v), w - lw));
            if (y + h > bottom) break;
            GUI.Label(new Rect(x, y, lw, 18f), l, _factL);
            GUI.Label(new Rect(x + lw, y, w - lw, h), v, _factR);
            y += h + 5f;
        }
        return y - y0;
    }

    bool SmallButton(Rect r, string text, bool flat)
    {
        bool hot = r.Contains(Event.current.mousePosition);
        if (!flat || hot) Fill(r, hot ? RowHot : Row);
        GUI.Label(r, text, _button);
        return Clicked(r);
    }

    bool BigButton(Rect r, Item it, bool focus, bool open, string arrow, bool compact = false)
    {
        Fill(r, focus ? RowHot : open ? RowOpen : Row);
        if (focus || open) Fill(new Rect(r.x, r.y, 4f, r.height), Accent);
        var old = GUI.color;
        if (!it.enabled) GUI.color = new Color(1f, 1f, 1f, 0.45f);
        bool tight = compact && r.height < 50f;   // two lines in a short row
        float pad = tight ? 5f : compact ? 10f : 16f, tx = r.x + 18f, tw = r.width - 36f - (arrow != null ? 16f : 0f);
        var title = compact ? _btnSmall : _btn;
        GUI.Label(new Rect(tx, r.y + pad - 2f, tw, 24f), it.title, title);
        if (it.tag != null) GUI.Label(new Rect(tx, r.y + pad, tw, 18f), it.tag, _tag);
        float dy = tight ? 19f : compact ? 21f : 28f;
        GUI.Label(new Rect(tx, r.y + pad + dy, tw, Mathf.Max(16f, r.height - pad - dy - 4f)), it.detail, compact ? _detailSmall : _btnDetail);
        if (arrow != null && it.enabled) GUI.Label(new Rect(r.xMax - 30f, r.y, 20f, r.height), arrow, focus || open ? _arrowHot : _arrow);
        GUI.color = old;
        return Clicked(r);
    }

    /// <summary>A list row on one line: title, detail, tag.</summary>
    bool LineButton(Rect r, Item it, bool focus)
    {
        Fill(r, focus ? RowHot : Row);
        if (focus) Fill(new Rect(r.x, r.y, 4f, r.height), Accent);
        float tx = r.x + 18f, tw = r.width - 30f;
        GUI.Label(new Rect(tx, r.y, 78f, r.height), it.title, _lineTitle);
        GUI.Label(new Rect(tx + 78f, r.y, tw - 78f - 50f, r.height), it.detail, _lineDetail);
        if (it.tag != null) GUI.Label(new Rect(tx, r.y, tw, r.height), it.tag, _lineTag);
        return Clicked(r);
    }

    void Stepper(Rect r, Item it, bool focus)
    {
        Fill(r, focus ? RowHot : Row);
        if (focus) Fill(new Rect(r.x, r.y, 4f, r.height), Accent);
        float tx = r.x + 18f;
        GUI.Label(new Rect(tx, r.y + 8f, 160f, 22f), it.title, _btnSmall);
        GUI.Label(new Rect(tx, r.y + 29f, r.width - 120f, 18f), it.detail, _detailLine);
        var minus = new Rect(r.xMax - 92f, r.y + (r.height - 34f) * 0.5f, 38f, 34f);
        var plus = new Rect(r.xMax - 48f, minus.y, 38f, 34f);
        if (SmallButton(minus, "‹", false)) _leg = Mathf.Max(1, _leg - 1);
        if (SmallButton(plus, "›", false)) _leg = Mathf.Min(LegNames.Length, _leg + 1);
    }
}
