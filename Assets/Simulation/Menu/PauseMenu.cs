using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Esc during a race, a free sail or a test the start menu started: time stops (Time.timeScale 0, so physics and the
/// tests' clocks stop too) and a panel offers Resume (Esc again) and Back to start menu, which reloads the scene and
/// shows the menu again on the same boat (StartMenu.ReturnToMenu). A test stopped that way writes no report.
/// </summary>
[AddComponentMenu("")]
public class PauseMenu : MonoBehaviour
{
    string _what;
    bool _open;
    int _row;
    float _scaleBefore = 1f;
    float _scale = 1f;
    float _born;
    Vector2 _mouse;
    bool _moved;

    public static PauseMenu Add(string what)
    {
        var p = new GameObject("Pause Menu").AddComponent<PauseMenu>();
        p._what = what;
        p._born = Time.unscaledTime;
        return p;
    }

    void Update()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k == null) return;
        if (k.escapeKey.wasPressedThisFrame) { if (_open) Resume(); else Pause(); return; }
        if (!_open) return;
        if (k.upArrowKey.wasPressedThisFrame) _row = 0;
        if (k.downArrowKey.wasPressedThisFrame) _row = 1;
        if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame)
        {
            if (_row == 0) Resume(); else Back();
        }
#endif
    }

    void Pause()
    {
        _open = true;
        _row = 0;
        _scaleBefore = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
    }

    void Resume()
    {
        _open = false;
        Time.timeScale = _scaleBefore;
    }

    void Back()
    {
        _open = false;
        Debug.Log($"Pause menu: back to the start menu from {_what}.");
        StartMenu.ReturnToMenu();
    }

    void OnDestroy()
    {
        if (_open) Time.timeScale = _scaleBefore;
    }

    // ------------------------------------------------------------------ drawing (the start menu's look)

    static readonly Color Shade = new Color(0f, 0.01f, 0.02f, 0.45f);
    static readonly Color Panel = new Color(0.012f, 0.022f, 0.035f, 0.93f);
    static readonly Color Accent = new Color(0.36f, 0.83f, 0.93f, 1f);
    static readonly Color Row = new Color(1f, 1f, 1f, 0.05f);
    static readonly Color RowHot = new Color(0.25f, 0.65f, 0.75f, 0.32f);
    static readonly Color Dim = new Color(0.66f, 0.74f, 0.80f, 1f);
    static readonly Color Text = new Color(0.93f, 0.96f, 0.98f, 1f);

    GUIStyle _caps, _title, _btn, _hint, _corner;

    void Styles()
    {
        if (_title != null) return;
        GUIStyle S(int size, Color c, FontStyle f, TextAnchor a, bool wrap = false) =>
            new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = f, alignment = a, wordWrap = wrap,
                                           normal = { textColor = c }, padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0) };
        _caps = S(12, Accent, FontStyle.Bold, TextAnchor.UpperLeft);
        _title = S(20, Text, FontStyle.Bold, TextAnchor.UpperLeft, true);
        _btn = S(16, Text, FontStyle.Bold, TextAnchor.MiddleLeft);
        _hint = S(12, Dim, FontStyle.Normal, TextAnchor.UpperLeft);
        _corner = S(13, Color.white, FontStyle.Bold, TextAnchor.UpperRight);
    }

    static void Fill(Rect r, Color c)
    {
        var old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    void OnGUI()
    {
        Styles();
        float dpi = Screen.dpi > 0f ? Screen.dpi : 96f;
        _scale = Mathf.Clamp(Mathf.Min(dpi / 110f, Screen.height / 640f), 0.75f, 3f);
        GUI.depth = -10;
        GUI.matrix = Matrix4x4.Scale(new Vector3(_scale, _scale, 1f));
        float W = Screen.width / _scale, H = Screen.height / _scale;
        if (!_open)
        {
            // for the first seconds, say where the way back is
            float age = Time.unscaledTime - _born, a = Mathf.Clamp01((8f - age) / 2f);
            if (a <= 0f) return;
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.8f * a);
            GUI.Label(new Rect(W - 330f, 14f, 310f, 20f), "Esc  pause, back to the start menu", _corner);
            GUI.color = old;
            return;
        }
        if (Event.current.type == EventType.Repaint)
        {
            _moved = (Event.current.mousePosition - _mouse).sqrMagnitude > 1f;
            _mouse = Event.current.mousePosition;
        }
        Fill(new Rect(0f, 0f, W, H), Shade);

        float pw = 380f, x0 = 0.5f * (W - pw);
        float th = _title.CalcHeight(new GUIContent(_what), pw - 52f);
        float ph = 24f + 18f + th + 20f + 2f * 54f + 16f + 30f;
        var p = new Rect(x0, 0.5f * (H - ph), pw, ph);
        Fill(p, Panel);
        float x = p.x + 26f, w = pw - 52f, y = p.y + 24f;
        GUI.Label(new Rect(x, y, w, 16f), "PAUSED", _caps); y += 18f;
        GUI.Label(new Rect(x, y, w, th), _what, _title); y += th + 20f;
        if (Button(new Rect(p.x + 14f, y, pw - 28f, 46f), "Resume", 0)) Resume();
        y += 54f;
        if (Button(new Rect(p.x + 14f, y, pw - 28f, 46f), "Back to start menu", 1)) { Back(); return; }
        y += 54f + 8f;
        GUI.Label(new Rect(x, y, w, 18f), "Esc  resume      ↑ ↓  choose      Enter  go", _hint);
        if (Event.current.type == EventType.MouseDown) Event.current.Use();
    }

    bool Button(Rect r, string text, int row)
    {
        Vector2 m = Event.current.mousePosition;
        if (_moved && r.Contains(m)) _row = row;
        bool hot = _row == row;
        Fill(r, hot ? RowHot : Row);
        if (hot) Fill(new Rect(r.x, r.y, 4f, r.height), Accent);
        GUI.Label(new Rect(r.x + 18f, r.y, r.width - 36f, r.height), text, _btn);
        return Event.current.type == EventType.MouseDown && Event.current.button == 0 && r.Contains(m);
    }
}
