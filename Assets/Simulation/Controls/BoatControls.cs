using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Keyboard / gamepad controls for testing:
///   A / D (or left stick left/right)     hike toward the + side / the - side -> SailorPose.hike (-1..1)
///                                        0 = ducked in the middle; holding D past 0 carries the sailor
///                                        over (mirrored) to the other side
///   W / S (or left stick up/down)        ease / trim the sheet (boom line) -> BoomRig.sheetMaxAngle
///   Left / Right arrow                   rudder
///   Wind dial (top right, mouse)         click or hold the left mouse button inside the circle: the
///                                        wind vector points from the centre to the mouse. Centre = calm,
///                                        edge = Max Wind Speed. Seen from above: right = +X, up = +Z.
/// Hiking moves the sailor's mass outboard (SailorMassModel + BoatMassModel), so with buoyancy
/// on, the boat heels to the other side. The sheet sets how far the boom may swing out.
/// A small on-screen readout shows the values.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Boat Controls")]
public class BoatControls : MonoBehaviour
{
    [Tooltip("Found under the boat if empty.")]
    public BoomRig rig;
    [Tooltip("Found under the boat if empty.")]
    public SailorPose sailor;

    [Header("Hiking")]
#if ENABLE_INPUT_SYSTEM
    public Key hikeOutKey = Key.A;
    public Key hikeInKey = Key.D;
#endif
    [Tooltip("Hike change per second while a key is held.")]
    [Min(0f)] public float hikeSpeed = 0.7f;

    [Header("Mainsheet")]
#if ENABLE_INPUT_SYSTEM
    public Key easeKey = Key.W;
    public Key trimKey = Key.S;
#endif
    [Tooltip("Sheet change in degrees per second while a key is held.")]
    [Min(0f)] public float sheetSpeed = 30f;
    [Range(0f, 90f)] public float minSheetAngle = 0f;
    [Range(0f, 90f)] public float maxSheetAngle = 90f;

    [Header("Rudder")]
#if ENABLE_INPUT_SYSTEM
    public Key steerLeftKey = Key.LeftArrow;
    public Key steerRightKey = Key.RightArrow;
#endif
    [Tooltip("Rudder angle change in degrees per second while a key is held.")]
    [Min(0f)] public float rudderSpeed = 60f;
    [Range(0f, 35f)] public float maxRudderAngle = 30f;
    [Tooltip("Let go of the keys and the rudder centres itself (degrees per second, 0 = stays put).")]
    [Min(0f)] public float rudderReturnSpeed = 45f;

    [Header("Wind dial")]
    public bool showWindDial = true;
    [Min(60f)] public float windDialSize = 150f;
    [Tooltip("Wind speed at the edge of the dial (m/s).")]
    [Min(1f)] public float maxWindSpeed = 20f;

    [Header("Readout")]
    public bool showReadout = true;
    [Tooltip("Scales the whole HUD (readout, speed meter, wind dial).")]
    [Range(0.5f, 3f)] public float uiScale = 1.3f;

    [Header("Speed meter")]
    public bool showSpeedMeter = true;
    [Tooltip("Window for the average and top speed (seconds).")]
    [Min(5f)] public float speedWindow = 30f;

    float _hike;
    FoilForces _foils;
    HullBuoyancy _buoy;

    void Awake()
    {
        if (rig == null) rig = GetComponentInChildren<BoomRig>(true);
        if (sailor == null) sailor = GetComponentInChildren<SailorPose>(true);
        if (sailor != null) _hike = sailor.hike;
        _foils = GetComponent<FoilForces>();
        if (GetComponent<PolarDiagramHUD>() == null) gameObject.AddComponent<PolarDiagramHUD>(); // live polar, bottom right
    }

    // speed history for the meter: (time, knots), oldest first
    readonly System.Collections.Generic.List<Vector2> _speedLog = new System.Collections.Generic.List<Vector2>();
    float _speedNow, _speedAvg, _speedTop, _speedBest;

    void SampleSpeed()
    {
        if (_foils == null) return;
        float t = Time.time, v = _foils.SpeedKnots;
        if (_speedLog.Count > 0 && t < _speedLog[_speedLog.Count - 1].x) { _speedLog.Clear(); _speedBest = 0f; }
        _speedLog.Add(new Vector2(t, v));
        int cut = 0;
        while (cut < _speedLog.Count - 1 && _speedLog[cut].x < t - speedWindow) cut++;
        if (cut > 0) _speedLog.RemoveRange(0, cut);
        // time-weighted average over the window, so frame rate does not skew it
        float sum = 0f, dur = 0f, top = 0f;
        for (int i = 0; i < _speedLog.Count; i++)
        {
            top = Mathf.Max(top, _speedLog[i].y);
            if (i + 1 < _speedLog.Count)
            {
                float dt = _speedLog[i + 1].x - _speedLog[i].x;
                sum += _speedLog[i].y * dt; dur += dt;
            }
        }
        _speedNow = v; _speedTop = top; _speedAvg = dur > 0.01f ? sum / dur : v;
        _speedBest = Mathf.Max(_speedBest, v);
    }

    void SpeedMeter(float y)
    {
        if (!showSpeedMeter || _foils == null) return;
        var box = new Rect(10, y, 260, 74);
        GUI.Box(box, GUIContent.none);
        var big = _bold22 ?? (_bold22 = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold });
        if (_tMeterNow.Stale(Q(_speedNow, 10f))) _tMeterNow.Text = $"{_speedNow:F1} kn";
        if (_tMeterAvg.Stale(Q(speedWindow, 1f), Q(_speedAvg, 10f), Q(_speedTop, 10f))) _tMeterAvg.Text = $"Avg {speedWindow:F0} s  {_speedAvg:F1} kn    Top {_speedTop:F1} kn";
        if (_tMeterBest.Stale(Q(_speedBest, 10f))) _tMeterBest.Text = $"Best this run {_speedBest:F1} kn";
        GUI.Label(new Rect(18, y + 4, 240, 30), _tMeterNow.Text, big);
        GUI.Label(new Rect(18, y + 36, 250, 20), _tMeterAvg.Text);
        GUI.Label(new Rect(18, y + 54, 250, 20), _tMeterBest.Text);
    }

    void Update()
    {
        SampleSpeed();
        float hikeIn = 0f, sheetIn = 0f, steerIn = 0f;
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb[hikeOutKey].isPressed) hikeIn += 1f;
            if (kb[hikeInKey].isPressed) hikeIn -= 1f;
            if (kb[easeKey].isPressed) sheetIn += 1f;
            if (kb[trimKey].isPressed) sheetIn -= 1f;
            if (kb[steerRightKey].isPressed) steerIn += 1f;
            if (kb[steerLeftKey].isPressed) steerIn -= 1f;
        }
        var pad = Gamepad.current;
        if (pad != null)
        {
            float y = pad.leftStick.ReadValue().y;
            if (Mathf.Abs(y) > 0.15f) sheetIn += y;
            float x = pad.leftStick.ReadValue().x;
            if (Mathf.Abs(x) > 0.15f) hikeIn -= x;
            steerIn += pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
        }
#else
        hikeIn = Input.GetAxisRaw("Horizontal");
        sheetIn = Input.GetAxisRaw("Vertical");
#endif
        float dt = Time.deltaTime;
        if (_foils != null)
        {
            float r = _foils.rudderAngle;
            if (steerIn != 0f) r += Mathf.Clamp(steerIn, -1f, 1f) * rudderSpeed * dt;
            else r = Mathf.MoveTowards(r, 0f, rudderReturnSpeed * dt);
            _foils.rudderAngle = Mathf.Clamp(r, -maxRudderAngle, maxRudderAngle);
        }
        if (sailor != null)
        {
            if (hikeIn != 0f) _hike = Mathf.Clamp(_hike + Mathf.Clamp(hikeIn, -1f, 1f) * hikeSpeed * dt, -1f, 1f);
            else _hike = sailor.hike; // the Inspector slider still works when no key is held
            sailor.hike = _hike;
        }
        if (rig != null && sheetIn != 0f)
            rig.sheetMaxAngle = Mathf.Clamp(rig.sheetMaxAngle + Mathf.Clamp(sheetIn, -1f, 1f) * sheetSpeed * dt,
                                            minSheetAngle, maxSheetAngle);
    }

    Texture2D _white, _disc;
    bool _dragWind;
    SailCloth _cloth;

    void MakeTextures()
    {
        if (_white == null) { _white = new Texture2D(1, 1); _white.SetPixel(0, 0, Color.white); _white.Apply(); }
        if (_disc == null)
        {
            const int n = 128;
            _disc = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    float fill = Mathf.Clamp01((1f - d) * n / 2f);                    // antialiased edge
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.985f) * n / 2f);  // outline
                    float mid = Mathf.Clamp01(1f - Mathf.Abs(d - 0.5f) * n / 1.2f);   // half-speed ring
                    var c = new Color(0.1f, 0.2f, 0.35f, 0.55f * fill);
                    c = Color.Lerp(c, new Color(1f, 1f, 1f, 0.35f), mid * 0.5f);
                    c = Color.Lerp(c, new Color(1f, 1f, 1f, 0.9f), ring);
                    _disc.SetPixel(x, y, c);
                }
            _disc.Apply();
        }
    }

    // a line of the given thickness from a to b, in GUI space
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

    void WindDial()
    {
        var weather = WeatherController.Instance;
        if (!showWindDial || weather == null) return;
        MakeTextures();
        float size = windDialSize, radius = size * 0.5f;
        Vector2 centre = new Vector2(Screen.width / uiScale - size * 0.5f - 14f, size * 0.5f + 28f);
        var rect = new Rect(centre.x - radius, centre.y - radius, size, size);

        Event e = Event.current;
        if (e.type == EventType.MouseDown && e.button == 0 && (e.mousePosition - centre).magnitude <= radius) _dragWind = true;
        if (_dragWind && (e.type == EventType.MouseDown || e.type == EventType.MouseDrag))
        {
            Vector2 v = e.mousePosition - centre; v.y = -v.y;        // up on the screen = +Z
            float speed = Mathf.Clamp01(v.magnitude / radius) * maxWindSpeed;
            float dir = v.sqrMagnitude < 1f ? weather.windDirection : Mathf.Repeat(Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg, 360f);
            weather.SetWind(speed < 0.15f ? 0f : speed, dir);
            e.Use();
        }
        if (e.type == EventType.MouseUp) _dragWind = false;

        if (e.type != EventType.Repaint) return;
        GUI.DrawTexture(rect, _disc);
        var label = Label10();
        GUI.Label(new Rect(centre.x - 20, rect.y - 14, 40, 14), "+Z", label);
        GUI.Label(new Rect(rect.xMax + 0, centre.y - 7, 20, 14), "+X", label);

        float frac = Mathf.Clamp01(weather.windSpeed / maxWindSpeed);
        float a = weather.windDirection * Mathf.Deg2Rad;
        Vector2 dirV = new Vector2(Mathf.Cos(a), -Mathf.Sin(a));    // GUI y is down
        Vector2 tip = centre + dirV * (frac * radius);
        Color arrow = new Color(1f, 0.85f, 0.2f, 1f);
        if (frac > 0.01f)
        {
            Line(centre, tip, 3f, arrow);
            Vector2 side = new Vector2(-dirV.y, dirV.x);
            float h = Mathf.Min(10f, frac * radius);
            Line(tip, tip - dirV * h + side * h * 0.5f, 3f, arrow);
            Line(tip, tip - dirV * h - side * h * 0.5f, 3f, arrow);
        }
        GUI.DrawTexture(new Rect(centre.x - 3, centre.y - 3, 6, 6), _white);
        if (_tDial.Stale(Mathf.RoundToInt(weather.windSpeed * 10f), Mathf.RoundToInt(weather.windDirection)))
            _tDial.Text = $"Wind {weather.windSpeed:F1} m/s  {weather.windDirection:F0}°";
        GUI.Label(new Rect(rect.x - 20, rect.yMax + 2, size + 40, 20), _tDial.Text, label);
    }

    // ---- text and styles are made once and only rebuilt when a number that is shown changes: this runs several times a
    // frame, and building a GUIStyle and a dozen strings each time was most of the HUD's garbage (and a good part of its CPU time)
    sealed class HudText
    {
        int _a, _b, _c; public string Text;
        public bool Stale(int a, int b = 0, int c = 0)
        {
            if (Text != null && a == _a && b == _b && c == _c) return false;
            _a = a; _b = b; _c = c; return true;
        }
    }
    readonly HudText _tDial = new HudText(), _tHike = new HudText(), _tSheet = new HudText(), _tHeel = new HudText(), _tRudder = new HudText(),
                     _tSpeed = new HudText(), _tSailPush = new HudText(), _tSailEff = new HudText(), _tWind = new HudText(),
                     _tMeterNow = new HudText(), _tMeterAvg = new HudText(), _tMeterBest = new HudText();
    GUIStyle _label10, _bold22;
    GUIStyle Label10() => _label10 ?? (_label10 = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 10 });
    static int Q(float v, float scale) => Mathf.RoundToInt(v * scale);

    void OnGUI() { using (PerfMarkers.ControlsGui.Auto()) GuiStep(); }

    void GuiStep()
    {
        GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));
        WindDial();
        if (!showReadout) return;
        if (Event.current.type != EventType.Repaint) return;   // the labels below only draw on repaint
        var r = new Rect(10, 10, 260, (_foils != null ? 102 : 66) + 54);
        GUI.Box(r, GUIContent.none);
        float hike = sailor != null ? sailor.hike : 0f;
        if (_tHike.Stale(Q(hike, 100f))) _tHike.Text = $"Hike  {hike:+0.00;-0.00;0.00}   (A + / D -)";
        GUI.Label(new Rect(18, 14, 250, 20), _tHike.Text);
        float sheet = rig != null ? rig.sheetMaxAngle : 0f;
        if (_tSheet.Stale(Q(sheet, 1f))) _tSheet.Text = $"Sheet {sheet:F0}°   (W ease / S trim)";
        GUI.Label(new Rect(18, 32, 250, 20), _tSheet.Text);
        if (_buoy == null) _buoy = GetComponent<HullBuoyancy>();
        if (_buoy != null)
        {
            float heel = _buoy.HeelDeg, pitch = _buoy.PitchDeg;
            if (_tHeel.Stale(Q(heel, 10f), Q(pitch, 10f))) _tHeel.Text = $"Heel  {heel:F1}°   Pitch {pitch:F1}°";
            GUI.Label(new Rect(18, 50, 250, 20), _tHeel.Text);
        }
        if (_foils != null)
        {
            if (_tRudder.Stale(Q(_foils.rudderAngle, 1f))) _tRudder.Text = $"Rudder {_foils.rudderAngle:F0}°   (← / →)";
            GUI.Label(new Rect(18, 68, 250, 20), _tRudder.Text);
            if (_tSpeed.Stale(Q(_foils.SpeedKnots, 10f), Q(_foils.LeewayDeg, 1f))) _tSpeed.Text = $"Speed {_foils.SpeedKnots:F1} kn   Leeway {_foils.LeewayDeg:F0}°";
            GUI.Label(new Rect(18, 86, 250, 20), _tSpeed.Text);
        }
        if (_cloth == null && rig != null) _cloth = rig.GetComponentInChildren<SailCloth>(true);
        if (_cloth == null) _cloth = GetComponentInChildren<SailCloth>(true);
        float sy = _foils != null ? 104f : 68f;
        if (_cloth != null && _cloth.Ready)
        {
            if (_tSailPush.Stale(Q(_cloth.DriveForce, 1f), Q(_cloth.SideForce, 1f)))
                _tSailPush.Text = $"Sail push {_cloth.DriveForce:F0} N   side {_cloth.SideForce:F0} N";
            GUI.Label(new Rect(18, sy + 18, 250, 20), _tSailPush.Text);
            if (_tSailEff.Stale(Q(_cloth.SailEfficiency, 100f), Q(_cloth.LuffFraction, 100f), Q(_cloth.FlapSpeed, 10f)))
                _tSailEff.Text = $"Sail eff. {_cloth.SailEfficiency * 100f:F0} %   luff {_cloth.LuffFraction * 100f:F0} %   flap {_cloth.FlapSpeed:F1} m/s";
            GUI.Label(new Rect(18, sy + 36, 250, 20), _tSailEff.Text);
        }
        var wx = WeatherController.Instance;
        float wy = _foils != null ? 104f : 68f;
        if (wx != null)
        {
            if (_tWind.Stale(Q(wx.windSpeed, 10f))) _tWind.Text = $"Wind  {wx.windSpeed:F1} m/s   ";
            GUI.Label(new Rect(18, wy, 250, 20), _tWind.Text);
        }
        SpeedMeter(r.yMax + 6f);
    }
}
