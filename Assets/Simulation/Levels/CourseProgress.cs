using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Your own way round the course: which mark is next, and how far it is. A mark counts as rounded when the boat comes
/// within its radius (chosen: 30 m for a race mark, a gate's half width + 10 m, 15 m for a level's buoy); the order
/// of rounding is not judged. The next mark's lamp turns green (BuoyLight Next), rounded ones blue (Passed).
/// On screen a green marker stands over the next mark with its name and distance; off screen it sits at the edge,
/// pointing the way. N shows or hides the marker. The Minimap reads Next to ring the mark.
/// A race (RaceDay) gives its course with SetCourse; otherwise the level's buoys in order, then its goal.
/// Added at Play to any scene with BoatControls; changes nothing in the simulation.
/// </summary>
[AddComponentMenu("Sailing/Course Progress")]
public class CourseProgress : MonoBehaviour
{
    public class Mark
    {
        public string name;
        public Transform a, b;    // b: the other mark of a gate (aim at the middle)
        public float radius;
        public Vector3 Position => b == null ? a.position : 0.5f * (a.position + b.position);
    }

    public static CourseProgress Instance { get; private set; }

    [Tooltip("Height of the marker over the mark (m).")]
    public float markerHeight = 6f;
    public bool showMarker = true;
    public Color color = new Color(0.25f, 1f, 0.35f, 1f);

    readonly List<Mark> _marks = new List<Mark>();
    int _next;
    bool _given;              // a course was given by SetCourse: do not build one from the level
    LevelData _builtFor;
    BoatControls _boat;
    LevelLoader _level;
    float _findAgain;
    Texture2D _tri;
    GUIStyle _label;

    /// <summary>The next mark, or null when the course is done or there is none.</summary>
    /// <summary>Index of the next mark in the course (the count once it is done).</summary>
    public int NextIndex => _next;

    public Mark Next => _next >= 0 && _next < _marks.Count && _marks[_next].a != null ? _marks[_next] : null;

    /// <summary>Makes the course tracker for a scene with a boat. Also run by the start menu after it reloads the scene.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    public static void Boot()
    {
        if (FindAnyObjectByType<BoatControls>() != null) Get();
    }

    public static CourseProgress Get()
    {
        if (Instance == null) Instance = FindAnyObjectByType<CourseProgress>();
        if (Instance == null) Instance = new GameObject("Course Progress").AddComponent<CourseProgress>();
        return Instance;
    }

    void Awake() { if (Instance == null) Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; if (_tri != null) Destroy(_tri); }

    /// <summary>Sets the course; <paramref name="next"/> is the index of the first mark still to round.</summary>
    public void SetCourse(List<Mark> marks, int next)
    {
        _given = true;
        _marks.Clear();
        _marks.AddRange(marks);
        _next = Mathf.Clamp(next, 0, _marks.Count);
        Lights();
    }

    void Update()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null && kb[Key.N].wasPressedThisFrame) showMarker = !showMarker;
#else
        if (Input.GetKeyDown(KeyCode.N)) showMarker = !showMarker;
#endif
        if (Time.unscaledTime >= _findAgain)
        {
            _findAgain = Time.unscaledTime + 1f;
            if (_boat == null) _boat = FindAnyObjectByType<BoatControls>();
            if (_level == null) _level = FindAnyObjectByType<LevelLoader>();
            if (!_given && _level != null && _level.Current != null && _level.Current != _builtFor) FromLevel();
        }
        var m = Next;
        if (m == null || _boat == null) return;
        Vector3 d = m.Position - _boat.transform.position;
        d.y = 0f;
        if (d.magnitude < m.radius)
        {
            _next++;
            Lights();
        }
    }

    void FromLevel()
    {
        _builtFor = _level.Current;
        _marks.Clear();
        for (int i = 0; i < _level.Buoys.Count; i++)
            _marks.Add(new Mark { name = "buoy " + (i + 1), a = _level.Buoys[i], radius = 15f });
        if (_level.Goal != null)
            _marks.Add(new Mark { name = "finish", a = _level.Goal, radius = Mathf.Max(8f, _level.Current.goal.radius) });
        _next = 0;
        Lights();
    }

    /// <summary>The next mark's lamp green, rounded ones blue, the rest as they were at the start.</summary>
    void Lights()
    {
        for (int i = 0; i < _marks.Count; i++)
        {
            var s = i < _next ? BuoyLight.Status.Passed : i == _next ? BuoyLight.Status.Next : BuoyLight.Status.Idle;
            Set(_marks[i].a, s);
            Set(_marks[i].b, s);
        }
        // a gate mark or buoy that comes again later (gates are sailed twice) shows its next use
        for (int i = _marks.Count - 1; i > _next; i--) { Set(_marks[i].a, BuoyLight.Status.Idle); Set(_marks[i].b, BuoyLight.Status.Idle); }
        if (Next != null) { Set(Next.a, BuoyLight.Status.Next); Set(Next.b, BuoyLight.Status.Next); }
    }

    static void Set(Transform t, BuoyLight.Status s)
    {
        if (t == null) return;
        var light = t.GetComponentInChildren<BuoyLight>();
        if (light != null) light.SetStatus(s);
    }

    void OnGUI()
    {
        if (!showMarker || Event.current.type != EventType.Repaint) return;
        var m = Next;
        var cam = Camera.main;
        if (m == null || cam == null || _boat == null) return;
        if (_tri == null) _tri = Triangle(32);
        if (_label == null) _label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };

        float ui = _boat.uiScale;
        Vector3 world = m.Position + Vector3.up * markerHeight;
        Vector3 flat = m.Position - _boat.transform.position; flat.y = 0f;
        string text = $"{m.name}  {flat.magnitude:F0} m";
        _label.fontSize = Mathf.RoundToInt(13 * ui);

        Vector3 sp = cam.WorldToScreenPoint(world);
        bool behind = sp.z < 0f;
        Vector2 p = new Vector2(sp.x, Screen.height - sp.y);   // GUI y runs down
        float edge = 40f * ui;
        bool onScreen = !behind && p.x > edge && p.x < Screen.width - edge && p.y > edge && p.y < Screen.height - edge;
        float size = 18f * ui;
        var saved = GUI.color;

        if (onScreen)
        {
            // a green arrowhead pointing down at the mark, the name and distance above it
            GUI.color = color;
            GUI.DrawTexture(new Rect(p.x - 0.5f * size, p.y - size, size, size), _tri);
            Shadowed(new Rect(p.x - 100f * ui, p.y - size - 20f * ui, 200f * ui, 20f * ui), text);
        }
        else
        {
            // at the screen's edge, pointing out toward the mark
            // the way to turn: the mark's bearing from the camera's heading, ahead up, behind down (as on the minimap)
            Vector2 c = new Vector2(Screen.width, Screen.height) * 0.5f;
            Vector3 look = cam.transform.forward; look.y = 0f;
            Vector3 toMark = m.Position - cam.transform.position; toMark.y = 0f;
            float rel = Vector3.SignedAngle(look, toMark, Vector3.up) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Sin(rel), -Mathf.Cos(rel));   // GUI y runs down
            float sx = (0.5f * Screen.width - edge) / Mathf.Max(1e-4f, Mathf.Abs(dir.x));
            float sy = (0.5f * Screen.height - edge) / Mathf.Max(1e-4f, Mathf.Abs(dir.y));
            Vector2 q = c + dir * Mathf.Min(sx, sy);
            var matrix = GUI.matrix;
            // the texture points down (+y on screen): turn it to dir
            GUIUtility.RotateAroundPivot(Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f, q);
            GUI.color = color;
            GUI.DrawTexture(new Rect(q.x - 0.5f * size, q.y - 0.5f * size, size, size), _tri);
            GUI.matrix = matrix;
            Shadowed(new Rect(q.x - 100f * ui - dir.x * 30f * ui, q.y - 10f * ui - dir.y * 24f * ui, 200f * ui, 20f * ui), text);
        }
        GUI.color = saved;
    }

    void Shadowed(Rect r, string text)
    {
        GUI.color = new Color(0f, 0f, 0f, 0.7f);
        GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), text, _label);
        GUI.color = color;
        GUI.Label(r, text, _label);
    }

    /// <summary>A white triangle pointing down (GUI space), for tinting.</summary>
    static Texture2D Triangle(int n)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            // texture row 0 is the bottom: the point is at the bottom, the flat side at the top
            float half = 0.5f * n * (y + 0.5f) / n;
            bool inside = Mathf.Abs(x + 0.5f - 0.5f * n) <= half;
            px[y * n + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
        }
        t.SetPixels32(px);
        t.Apply(false);
        return t;
    }
}
