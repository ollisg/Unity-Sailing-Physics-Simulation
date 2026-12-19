using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Live polar diagram in the bottom-right corner of the screen.
/// Works like a normal sailing polar: the angle is the true wind angle (TWA) measured from the bow
/// (top = head to wind, 90 = beam reach, bottom = dead downwind; wind from starboard plots on the right,
/// from port on the left) and the distance from the centre is the boat speed. The bright dot is the
/// boat right now; a fading trail shows the last few seconds.
/// Put it on the boat (next to BoatControls, which adds it automatically if it is missing).
/// Everything but the text (panel, rings, spokes, trail, needle) is drawn into one texture (HudRaster) and shown with a
/// single GUI call; with <c>cartoon</c> on (default) in the same comic style as the minimap.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Polar Diagram HUD")]
public class PolarDiagramHUD : MonoBehaviour
{
    [Header("Layout")]
    public bool show = true;
    [Tooltip("Comic look: ink outlines, flat colours. Off = the earlier plain look.")]
    public bool cartoon = true;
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
    readonly HudRaster _g = new HudRaster();
    Color32[] _base;      // the part that does not change: panel, rings, spokes
    float _baseKey = float.NaN;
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

    static readonly Color Ink = new Color(0.07f, 0.1f, 0.22f, 1f);

    void OnGUI() { using (PerfMarkers.PolarGui.Auto()) GuiStep(); }

    // polar -> GUI units: 0 deg = up, + = right (clockwise)
    static Vector2 ToScreen(Vector2 centre, float radius, float twaDeg, float frac)
    {
        float a = twaDeg * Mathf.Deg2Rad;
        return centre + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * (frac * radius);
    }

    void GuiStep()
    {
        if (!show || Event.current.type != EventType.Repaint) return;

        float scale = _controls != null ? _controls.uiScale : uiScale;

        float radius = size * 0.5f;
        float labelRoom = 34f; // under the diagram, for the readout
        Vector2 centre = new Vector2(Screen.width / scale - margin.x - radius - 10f,
                                     Screen.height / scale - margin.y - radius - labelRoom);
        var panel = new Rect(centre.x - radius - 10f, centre.y - radius - 10f, size + 20f, size + 20f + labelRoom);

        // ----- the picture: one texture, in screen pixels (y up inside the texture) -----
        int w = Mathf.CeilToInt(panel.width * scale), h = Mathf.CeilToInt(panel.height * scale);
        _g.Resize(w, h);
        Vector2 C = new Vector2((radius + 10f) * scale, h - (radius + 10f) * scale);   // diagram centre in the texture
        float R = radius * scale;
        int rings = Mathf.FloorToInt(maxSpeedKnots / ringStep + 0.001f);
        float key = w * 7f + h * 13f + maxSpeedKnots * 17f + ringStep * 31f + (cartoon ? 1f : 0f);
        if (_base == null || _base.Length != w * h || key != _baseKey)
        {
            _baseKey = key;
            _g.Clear();
            DrawStatic(w, h, C, R, scale, rings);
            if (_base == null || _base.Length != w * h) _base = new Color32[w * h];
            System.Array.Copy(_g.Px, _base, _base.Length);
        }
        _g.CopyFrom(_base);
        if (HasWind) DrawLive(C, R, scale);
        _g.Disk(C, 2.5f * scale + (cartoon ? 1.4f * scale : 0f), cartoon ? Ink : Color.white);
        if (cartoon) _g.Disk(C, 2.5f * scale, Color.white);
        _g.Apply();

        GUI.matrix = Matrix4x4.identity;
        GUI.DrawTexture(new Rect(Mathf.Round(panel.x * scale), Mathf.Round(panel.y * scale), w, h), _g.Texture);

        // ----- the text, a few labels -----
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        // styles and fixed texts are made once, not on every repaint (that was most of the HUD's garbage)
        if (_label == null)
        {
            _label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 10 };
            _labelBold = new GUIStyle(_label) { fontSize = 12, fontStyle = FontStyle.Bold };
            _spokeText = new string[12];
            for (int k = 0; k < 12; k++) { int a = k * 30; _spokeText[k] = (a <= 180 ? a : 360 - a).ToString("0"); }
        }
        var label = _label;
        if (_ringText == null || _ringText.Length != rings + 1 || _ringTextStep != ringStep)
        {
            _ringText = new string[rings + 1];
            for (int i = 1; i <= rings; i++) _ringText[i] = (i * ringStep).ToString("0.#");
            _ringTextStep = ringStep;
        }
        for (int i = 1; i <= rings; i++)
        {
            float r = radius * (i * ringStep / maxSpeedKnots);
            GUI.Label(new Rect(centre.x - 14f, centre.y - r - 7f, 28f, 14f), _ringText[i], label);
        }
        // angle labels on the right half only (the left half mirrors it): the angle off the wind
        for (int a = 30; a < 180; a += 30)
        {
            Vector2 p = ToScreen(centre, radius + 8f, a, 1f);
            GUI.Label(new Rect(p.x - 14f, p.y - 7f, 28f, 14f), _spokeText[a / 30], label);
        }
        GUI.Label(new Rect(centre.x - 30f, centre.y - radius - 22f, 60f, 14f), "WIND", label);
        GUI.Label(new Rect(centre.x - 14f, centre.y + radius + 1f, 28f, 14f), "180", label);
        GUI.Label(new Rect(panel.x + 5f, panel.y + 4f, 30f, 14f), "P", label);
        GUI.Label(new Rect(panel.xMax - 35f, panel.y + 4f, 30f, 14f), "S", label);

        string text;
        if (!HasWind) text = "No wind";
        else
        {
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
        GUI.Label(new Rect(panel.x, panel.yMax - labelRoom + 4f, panel.width, 18f), text, _labelBold);
        GUI.matrix = Matrix4x4.identity;
    }

    /// <summary>Panel, speed rings and angle spokes: they only change with the size, scale or ring settings.</summary>
    void DrawStatic(int w, int h, Vector2 C, float R, float s, int rings)
    {
        var rect = new Rect(0f, 0f, w, h);
        if (cartoon)
        {
            _g.RoundRect(rect, 11f * s, new Color(0.09f, 0.17f, 0.32f, 0.88f));
            _g.RoundRect(rect, 11f * s, Ink, 3.2f * s);
            _g.RoundRect(new Rect(3.6f * s, 3.6f * s, w - 7.2f * s, h - 7.2f * s), 8f * s, new Color(1f, 1f, 1f, 0.9f), 1.5f * s);
            _g.Disk(C, R, new Color(0.17f, 0.37f, 0.62f, 0.9f));   // the diagram's own disc
        }
        else _g.RoundRect(rect, 3f * s, new Color(0f, 0f, 0f, 0.5f));

        var grid = new Color(1f, 1f, 1f, cartoon ? 0.34f : 0.28f);
        for (int i = 1; i <= rings; i++)
        {
            bool outer = i * ringStep >= maxSpeedKnots - 0.001f;
            _g.Ring(C, R * (i * ringStep / maxSpeedKnots), (outer ? 1.6f : 0.8f) * s, outer ? new Color(1f, 1f, 1f, 0.9f) : grid);
        }
        if (Mathf.Abs(rings * ringStep - maxSpeedKnots) > 0.01f) _g.Ring(C, R, 1.6f * s, new Color(1f, 1f, 1f, 0.9f));

        for (int a = 0; a < 360; a += 30)
        {
            bool major = a == 0 || a == 90 || a == 180 || a == 270;
            float rad = a * Mathf.Deg2Rad;
            _g.Line(C, C + new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * R, (cartoon ? 1.3f : 1f) * s,
                major ? new Color(1f, 1f, 1f, 0.45f) : grid, true);
        }
    }

    /// <summary>The trail, the needle and the boat's point: they move every frame.</summary>
    void DrawLive(Vector2 C, float R, float s)
    {
        if (showTrail)
        {
            float now = Time.time;
            foreach (var p in _trail)
            {
                float age = Mathf.Clamp01((now - p.z) / trailSeconds);
                float f = Mathf.Clamp01(p.y / maxSpeedKnots), a = p.x * Mathf.Deg2Rad;
                _g.Disk(C + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * (f * R), 2.5f * s, new Color(1f, 0.85f, 0.2f, (1f - age) * 0.75f));
            }
        }
        float frac = Mathf.Clamp01(SpeedKnots / maxSpeedKnots), ta = TwaDeg * Mathf.Deg2Rad;
        Vector2 tip = C + new Vector2(Mathf.Sin(ta), Mathf.Cos(ta)) * (frac * R);
        if (cartoon) _g.Line(C, tip, 4.6f * s, new Color(Ink.r, Ink.g, Ink.b, 0.7f), true);
        _g.Line(C, tip, (cartoon ? 2.6f : 2f) * s, new Color(1f, 0.85f, 0.2f, cartoon ? 0.95f : 0.6f), true);
        if (cartoon) _g.Disk(tip, 5.5f * s + 2f * s, Ink);
        _g.Disk(tip, 5.5f * s, new Color(1f, 0.45f, 0.1f, 1f));
        if (cartoon) _g.Disk(tip + new Vector2(-1.7f, 1.7f) * s, 1.8f * s, new Color(1f, 1f, 1f, 0.8f));
    }

    GUIStyle _label, _labelBold;
    string[] _ringText, _spokeText;
    float _ringTextStep;
    string _readout;
    int _kTwa, _kSpeed;
    bool _kStbd;

    void OnDestroy() { _g.Release(); }
}
