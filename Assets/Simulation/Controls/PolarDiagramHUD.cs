using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Live polar diagram in the bottom-right corner of the screen.
/// Works like a normal sailing polar: the angle is the true wind angle (TWA) measured from the bow
/// (top = head to wind, 90 = beam reach, bottom = dead downwind; wind from starboard plots on the right,
/// from port on the left) and the distance from the centre is the boat speed. The bright dot is the
/// boat right now; a fading trail shows the last few seconds.
/// Put it on the boat (next to BoatControls, which adds it automatically if it is missing).
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Polar Diagram HUD")]
public class PolarDiagramHUD : MonoBehaviour
{
    [Header("Layout")]
    public bool show = true;
    [Min(100f)] public float size = 190f;
    [Tooltip("Distance from the screen edges (GUI pixels).")]
    public Vector2 margin = new Vector2(14f, 14f);
    [Tooltip("Scales the whole HUD. If a BoatControls is on the same object, its UI scale is used instead.")]
    [Range(0.5f, 3f)] public float uiScale = 1.3f;

    [Header("Diagram")]
    [Tooltip("Speed at the outer ring (knots).")]
    [Min(1f)] public float maxSpeedKnots = 10f;
    [Tooltip("Spacing of the speed rings (knots).")]
    [Min(0.5f)] public float ringStep = 2f;
    [Tooltip("Below this true wind speed the angle is meaningless and no point is drawn (m/s).")]
    [Min(0f)] public float minWindSpeed = 0.5f;

    [Header("Trail")]
    public bool showTrail = true;
    [Min(1f)] public float trailSeconds = 20f;
    [Min(0.02f)] public float trailInterval = 0.2f;

    HullBuoyancy _hull;
    FoilForces _foils;
    BoatControls _controls;
    Texture2D _white, _ring, _dot;
    readonly List<Vector3> _trail = new List<Vector3>(); // x = TWA signed (deg), y = knots, z = time
    float _nextSample;

    // live values (also useful for a record mode later)
    public float TwaDeg { get; private set; }
    public float SpeedKnots { get; private set; }
    public bool HasWind { get; private set; }

    void Awake()
    {
        _hull = GetComponent<HullBuoyancy>();
        _foils = GetComponent<FoilForces>();
        _controls = GetComponent<BoatControls>();
    }

    void Update()
    {
        var weather = WeatherController.Instance;
        HasWind = false;
        if (_foils == null || _hull == null || weather == null) return;

        SpeedKnots = _foils.SpeedKnots;
        if (weather.windSpeed < minWindSpeed) return;

        Vector3 bow = Vector3.ProjectOnPlane(_hull.HullForward, Vector3.up);
        if (bow.sqrMagnitude < 1e-4f) return;
        Vector3 windFrom = -weather.WindVector; // direction the wind comes from
        windFrom.y = 0f;
        // signed, clockwise seen from above: + = wind from the right (starboard), - = from the left (port)
        TwaDeg = Vector3.SignedAngle(bow, windFrom, Vector3.up);
        HasWind = true;

        float t = Time.time;
        if (_trail.Count > 0 && t < _trail[_trail.Count - 1].z) _trail.Clear(); // time restarted
        if (showTrail && t >= _nextSample)
        {
            _nextSample = t + trailInterval;
            _trail.Add(new Vector3(TwaDeg, SpeedKnots, t));
        }
        int cut = 0;
        while (cut < _trail.Count && _trail[cut].z < t - trailSeconds) cut++;
        if (cut > 0) _trail.RemoveRange(0, cut);
    }

    // ------------------------------------------------------------------ drawing

    void MakeTextures()
    {
        if (_white == null) { _white = new Texture2D(1, 1); _white.SetPixel(0, 0, Color.white); _white.Apply(); }
        if (_ring == null)
        {
            const int n = 256;
            _ring = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.99f) * n / 2f);
                    _ring.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            _ring.Apply();
        }
        if (_dot == null)
        {
            const int n = 32;
            _dot = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    _dot.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * n / 2f)));
                }
            _dot.Apply();
        }
    }

    void Line(Vector2 a, Vector2 b, float w, Color col)
    {
        Vector2 d = b - a; float len = d.magnitude; if (len < 0.5f) return;
        var saved = GUI.matrix; var savedCol = GUI.color;
        // rotate about the line's start in the (already scaled) GUI space; GUIUtility.RotateAroundPivot ignores GUI.matrix scale
        GUI.matrix = saved * Matrix4x4.TRS(new Vector3(a.x, a.y, 0f), Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg), Vector3.one);
        GUI.color = col;
        GUI.DrawTexture(new Rect(0f, -w * 0.5f, len, w), _white);
        GUI.matrix = saved; GUI.color = savedCol;
    }

    void Disc(Vector2 c, float r, Color col)
    {
        var saved = GUI.color; GUI.color = col;
        GUI.DrawTexture(new Rect(c.x - r, c.y - r, r * 2f, r * 2f), _dot);
        GUI.color = saved;
    }

    // polar -> screen: 0 deg = up, + = right (clockwise)
    static Vector2 ToScreen(Vector2 centre, float radius, float twaDeg, float frac)
    {
        float a = twaDeg * Mathf.Deg2Rad;
        return centre + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * (frac * radius);
    }

    void OnGUI() { using (PerfMarkers.PolarGui.Auto()) GuiStep(); }

    void GuiStep()
    {
        if (!show || Event.current.type != EventType.Repaint) return;
        MakeTextures();

        float scale = _controls != null ? _controls.uiScale : uiScale;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

        float radius = size * 0.5f;
        float labelRoom = 34f; // under the diagram, for the readout
        Vector2 centre = new Vector2(Screen.width / scale - margin.x - radius - 10f,
                                     Screen.height / scale - margin.y - radius - labelRoom);
        var panel = new Rect(centre.x - radius - 10f, centre.y - radius - 10f, size + 20f, size + 20f + labelRoom);
        GUI.Box(panel, GUIContent.none);

        // styles and fixed texts are made once, not on every repaint (that was most of the HUD's garbage)
        if (_label == null)
        {
            _label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 10 };
            _labelBold = new GUIStyle(_label) { fontSize = 12, fontStyle = FontStyle.Bold };
            _spokeText = new string[12];
            for (int k = 0; k < 12; k++) { int a = k * 30; _spokeText[k] = (a <= 180 ? a : 360 - a).ToString("0"); }
        }
        var label = _label;
        var grid = new Color(1f, 1f, 1f, 0.28f);

        // speed rings
        int rings = Mathf.FloorToInt(maxSpeedKnots / ringStep + 0.001f);
        if (_ringText == null || _ringText.Length != rings + 1 || _ringTextStep != ringStep)
        {
            _ringText = new string[rings + 1];
            for (int i = 1; i <= rings; i++) _ringText[i] = (i * ringStep).ToString("0.#");
            _ringTextStep = ringStep;
        }
        for (int i = 1; i <= rings; i++)
        {
            float r = radius * (i * ringStep / maxSpeedKnots);
            var saved = GUI.color;
            GUI.color = i * ringStep >= maxSpeedKnots - 0.001f ? new Color(1f, 1f, 1f, 0.9f) : grid;
            GUI.DrawTexture(new Rect(centre.x - r, centre.y - r, r * 2f, r * 2f), _ring);
            GUI.color = saved;
            GUI.Label(new Rect(centre.x - 14f, centre.y - r - 7f, 28f, 14f), _ringText[i], label);
        }
        if (Mathf.Abs(rings * ringStep - maxSpeedKnots) > 0.01f)
        {
            var saved = GUI.color; GUI.color = new Color(1f, 1f, 1f, 0.9f);
            GUI.DrawTexture(new Rect(centre.x - radius, centre.y - radius, size, size), _ring);
            GUI.color = saved;
        }

        // angle spokes every 30 degrees (both sides), labelled with the angle off the wind
        for (int a = 0; a < 360; a += 30)
        {
            bool major = a == 0 || a == 90 || a == 180 || a == 270;
            Line(centre, ToScreen(centre, radius, a, 1f), 1f, major ? new Color(1f, 1f, 1f, 0.4f) : grid);
            if (a == 0 || a == 180) continue;
            Vector2 p = ToScreen(centre, radius + 8f, a, 1f);
            GUI.Label(new Rect(p.x - 14f, p.y - 7f, 28f, 14f), _spokeText[a / 30], label);
        }
        GUI.Label(new Rect(centre.x - 30f, centre.y - radius - 22f, 60f, 14f), "WIND", label);
        GUI.Label(new Rect(centre.x - 14f, centre.y + radius + 1f, 28f, 14f), "180", label);
        GUI.Label(new Rect(panel.x + 2f, panel.y + 2f, 30f, 14f), "P", label);
        GUI.Label(new Rect(panel.xMax - 32f, panel.y + 2f, 30f, 14f), "S", label);

        string text;
        if (!HasWind)
        {
            text = "No wind";
        }
        else
        {
            // trail
            if (showTrail)
            {
                float now = Time.time;
                foreach (var p in _trail)
                {
                    float age = Mathf.Clamp01((now - p.z) / trailSeconds);
                    float f = Mathf.Clamp01(p.y / maxSpeedKnots);
                    Disc(ToScreen(centre, radius, p.x, f), 2.5f, new Color(1f, 0.85f, 0.2f, (1f - age) * 0.7f));
                }
            }
            float frac = Mathf.Clamp01(SpeedKnots / maxSpeedKnots);
            Vector2 tip = ToScreen(centre, radius, TwaDeg, frac);
            Line(centre, tip, 2f, new Color(1f, 0.85f, 0.2f, 0.6f));
            Disc(tip, 5.5f, new Color(1f, 0.45f, 0.1f, 1f));
            // the text only changes when a shown digit does, so it is only rebuilt then
            int kTwa = Mathf.RoundToInt(Mathf.Abs(TwaDeg)), kSpd = Mathf.RoundToInt(SpeedKnots * 10f);
            bool stbd = TwaDeg >= 0f;
            if (_readout == null || kTwa != _kTwa || kSpd != _kSpeed || stbd != _kStbd)
            {
                _kTwa = kTwa; _kSpeed = kSpd; _kStbd = stbd;
                _readout = $"TWA {Mathf.Abs(TwaDeg):F0}° {(stbd ? "stbd" : "port")}   {SpeedKnots:F1} kn";
            }
            text = _readout;
        }
        Disc(centre, 2.5f, Color.white);
        GUI.Label(new Rect(panel.x, panel.yMax - labelRoom + 4f, panel.width, 18f), text, _labelBold);
    }

    GUIStyle _label, _labelBold;
    string[] _ringText, _spokeText;
    float _ringTextStep;
    string _readout;
    int _kTwa, _kSpeed;
    bool _kStbd;
}
