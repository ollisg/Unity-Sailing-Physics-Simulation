using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// The picture side of the video tack (TackTest.video): puts the main camera where the helicopter's camera was, seen from the
/// boat, and saves stills at the video's moments. It only looks: nothing here touches the boat, the wind or the sea's waves.
///
/// Fitted 2026-12-22 to hull and mast directions of both boats in four stills of the video (Tom Slingsby, Laser medal race,
/// London 2012, 21:12 to 21:23), taking the boats' tack as about 84° and their masts as 6.0 m above the deck:
///   the camera looks 30° down (28 to 32 over the stills), its picture is rolled 40° (38 to 44), and the wind comes from 82°
///   to the left of its line of sight. The picture's width in metres and the boat's place in it are read per still.
/// Assumed: 200 m from the boat (the lens is then set by the width; the video cannot tell distance from zoom).
/// The look (water colour, little foam, light from behind the camera, marks and map hidden) is set by eye to the video on a copy
/// of the water material; it changes nothing the boat feels.
/// The camera moves with the boat, as the cameraman did, so the boat's place in the picture is an input, not a result.
/// </summary>
[AddComponentMenu("")]
public class TackVideoView : MonoBehaviour
{
    public const float LookDown = 30f, Roll = 40f, WindFromLeft = 82f, Distance = 200f;
    const float Aspect = 16f / 9f;

    // time from the start of the tack (s), width of the picture at the boat (m), the hull's middle in the picture (0..1, from the left and top)
    static readonly Vector4[] Shots =
    {
        new Vector4(-3.3f, 28.8f, 0.296f, 0.545f), new Vector4(-0.5f, 43f, 0.285f, 0.578f), new Vector4(0.5f, 45f, 0.268f, 0.586f),
        new Vector4(1.7f, 48f, 0.282f, 0.590f), new Vector4(2.7f, 50f, 0.300f, 0.579f), new Vector4(4.7f, 51f, 0.306f, 0.579f),
        new Vector4(7.7f, 45f, 0.381f, 0.496f),
    };

    /// <summary>One camera of a filmed scene: where it looked from and what it framed, until the broadcast cut to the next one.</summary>
    public class Take
    {
        public float until = float.PositiveInfinity;                  // s, the scene's clock: the cut to the next camera
        public float lookDown, roll, windFromLeft, distance;
        public Vector4[] shots;                                       // as Shots above
        public Quaternion Attitude(Vector3 windFrom) => Quaternion.Euler(lookDown, Mathf.Atan2(windFrom.x, windFrom.z) * Mathf.Rad2Deg + windFromLeft, roll);
    }

    /// <summary>A filmed scene: its cameras in order, and where the film is if the author has put it beside the project.</summary>
    public class Scene
    {
        public string film; public double turnAt;                     // file name without its ending; the scene's time zero in the whole broadcast (s)
        public float filmFrom = -4f, filmTo = 7f;                     // s from time zero: before and after, the film stands still
        public Take[] takes;
    }

    /// <summary>The tack of 21:12 to 21:23.</summary>
    public static readonly Scene Tack = new Scene
    {
        film = "london2012_tack", turnAt = 1275.3,
        takes = new[] { new Take { lookDown = LookDown, roll = Roll, windFromLeft = WindFromLeft, distance = Distance, shots = Shots } }
    };
    /// <summary>The whole broadcast under this name serves every scene.</summary>
    public const string WholeFilm = "london2012_race";
    Scene _scene = Tack;
    Take Now { get { foreach (var k in _scene.takes) if (time < k.until) return k; return _scene.takes[_scene.takes.Length - 1]; } }

    /// <summary>Seconds from the rudder moving; the test sets it every step.</summary>
    [System.NonSerialized] public float time = -100f;

    /// <summary>The camera's attitude for a wind that comes from this flat direction.</summary>
    public static Quaternion Attitude(Vector3 windFrom) =>
        Quaternion.Euler(LookDown, Mathf.Atan2(windFrom.x, windFrom.z) * Mathf.Rad2Deg + WindFromLeft, Roll);

    /// <summary>The hull's angle in the picture (degrees from the horizontal, bow to the left and up = +), as read from the video.</summary>
    public static float PictureAngle(Quaternion attitude, Vector3 bow) =>
        Mathf.Atan2(Vector3.Dot(bow, attitude * Vector3.up), -Vector3.Dot(bow, attitude * Vector3.right)) * Mathf.Rad2Deg;

    static Vector4 At(Vector4[] Shots, float t)
    {
        if (t <= Shots[0].x) return Shots[0];
        for (int i = 1; i < Shots.Length; i++)
            if (t <= Shots[i].x) return Vector4.Lerp(Shots[i - 1], Shots[i], (t - Shots[i - 1].x) / (Shots[i].x - Shots[i - 1].x));
        return Shots[Shots.Length - 1];
    }

    Transform _boat; float _waterY; Vector3 _windFrom = Vector3.forward;
    Camera _cam; float _oldFov; Vector3 _oldPos; Quaternion _oldRot;
    WaterClipmap _clip; Transform _oldFollow; GerstnerWaveController _sea; Camera _oldFoamCam;
    GameObject _anchor;
    Material _oldWater, _water; float _oldInject;
    Light _sun; Quaternion _oldSun;
    readonly List<GameObject> _hidden = new List<GameObject>();
    readonly List<Behaviour> _paused = new List<Behaviour>();

    /// <summary>Takes the main camera over, or returns null when nothing is drawn (a headless run).</summary>
    public static TackVideoView Open(Transform boat, GerstnerWaveController sea, Scene scene = null)
    {
        var cam = Camera.main;
        if (cam == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
        var v = new GameObject("Tack video view").AddComponent<TackVideoView>();
        v._scene = scene ?? Tack; v._boat = boat; v._cam = cam; v._sea = sea;
        v._oldFov = cam.fieldOfView; v._oldPos = cam.transform.position; v._oldRot = cam.transform.rotation;
        v.Pause(cam.GetComponent<MainCamera>());
        v.Hide(FindAnyObjectByType<Minimap>()); v.Hide(FindAnyObjectByType<CourseProgress>()); v.Hide(FindAnyObjectByType<LevelLoader>()); v.Hide(FindAnyObjectByType<WindParticles>()); v.Hide(FindAnyObjectByType<Gulls>());
        v.Pause(boat.GetComponent<PolarDiagramHUD>());
        // the fine water and the foam map are centred on the camera: here on the boat, which is far from it
        v._anchor = new GameObject("Tack video anchor");
        var centre = v._anchor.AddComponent<Camera>(); centre.enabled = false;
        v._clip = FindAnyObjectByType<WaterClipmap>();
        if (v._clip != null) { v._oldFollow = v._clip.follow; v._clip.follow = v._anchor.transform; }
        v._oldFoamCam = sea.foamCamera; sea.foamCamera = centre;
        v.Look();
        v.OpenFilm();
        return v;
    }

    void Hide(Component c) { if (c != null && c.gameObject.activeSelf && c.transform != _boat) { c.gameObject.SetActive(false); _hidden.Add(c.gameObject); } }

    // the clipmap takes its material when it is switched on
    void Rebuild(Material m)
    {
        if (_clip == null || !_clip.TryGetComponent(out MeshRenderer r)) return;
        _clip.enabled = false; r.sharedMaterial = m; _clip.enabled = true;
    }

    // grey-green water with few whitecaps, as in the video; on a copy, so the material asset stays as it is
    void Look()
    {
        _oldWater = _sea.waterMaterial;
        if (_oldWater != null)
        {
            _sea.enabled = false;                                   // takes its foam and wake maps off the asset, which would keep them after Play
            _water = new Material(_oldWater);
            _water.SetColor("_DeepColor", new Color(0.24f, 0.35f, 0.33f)); _water.SetColor("_ShallowColor", new Color(0.46f, 0.55f, 0.53f));
            _water.SetFloat("_ReflectionStrength", 0.25f); _water.SetFloat("_ReflectionAmount", 0.4f); _water.SetFloat("_CloudReflection", 0f); _water.SetFloat("_NormalStrength", 0.45f); _water.SetFloat("_FoamThreshold", 0.5f);
            _water.SetFloat("_TessMax", 64f);                       // seen from afar the far rings' cells were too coarse for the short waves
            _sea.waterMaterial = _water; _sea.enabled = true;       // the same waves again: their phases are kept
            Rebuild(_water);
        }
        _oldInject = _sea.foamInjectThreshold; _sea.foamInjectThreshold = 0.45f;
        _sun = RenderSettings.sun;
        if (_sun != null) _oldSun = _sun.transform.rotation;
    }

    void Pause(Behaviour b) { if (b != null && b.enabled) { b.enabled = false; _paused.Add(b); } }

    public void Aim(Vector3 windFrom, float waterY) { _windFrom = windFrom; _waterY = waterY; if (_sun != null) _sun.transform.rotation = Quaternion.Euler(45f, _scene.takes[0].Attitude(windFrom).eulerAngles.y - 25f, 0f); Place(); }

    // ---- the film beside the simulation (2026-12-23) ----
    // Plays the film itself on the left of the Game view, in step with the simulated tack, if the author has put the file into ResearchMaterial/videos/
    // (never in git: the broadcast belongs to its makers). Without the file the simulation has the whole picture, as before.
    //   london2012_tack.mp4 (or .mov, .m4v)   the film, or a clip of it
    //   london2012_tack.txt                   optional: turn_at_s = 5.0   the second of that file at which the turn is first seen; 1275.3 for the whole video
    //   london2012_race.mp4                   or the whole broadcast once, which serves every scene without a .txt
    // Another scene has its own name (Scene.film) and its own second.
    /// <summary>When the turn can be seen, seconds after the rudder moves; set by the test for each tack.</summary>
    [System.NonSerialized] public float seenAfter = 0.4f;
    float FilmFrom => _scene.filmFrom; float FilmTo => _scene.filmTo;
    UnityEngine.Video.VideoPlayer _film; RenderTexture _filmPicture; double _turnAt; string _filmNote = ""; float _worst;

    void OpenFilm()
    {
        string folder = Path.Combine(ProjectPaths.Root, "ResearchMaterial", "videos"), file = null;
        foreach (string name in new[] { _scene.film, WholeFilm })
            foreach (string end in new[] { ".mp4", ".mov", ".m4v" }) { string f = Path.Combine(folder, name + end); if (file == null && File.Exists(f)) file = f; }
        if (file == null) return;
        _turnAt = _scene.turnAt; string side = Path.Combine(folder, _scene.film + ".txt");
        if (File.Exists(side) && Path.GetFileNameWithoutExtension(file) == _scene.film)
            foreach (string line in File.ReadAllLines(side))
            {
                string[] w = line.Split('=');
                if (w.Length == 2 && w[0].Trim() == "turn_at_s" && double.TryParse(w[1].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double at)) _turnAt = at;
            }
        _film = gameObject.AddComponent<UnityEngine.Video.VideoPlayer>();
        _film.playOnAwake = false; _film.source = UnityEngine.Video.VideoSource.Url; _film.url = "file://" + file; _film.isLooping = false; _film.skipOnDrop = true;
        _film.audioOutputMode = UnityEngine.Video.VideoAudioOutputMode.None;
        _filmPicture = new RenderTexture(1280, 720, 0); _film.renderMode = UnityEngine.Video.VideoRenderMode.RenderTexture; _film.targetTexture = _filmPicture;
        _film.aspectRatio = UnityEngine.Video.VideoAspectRatio.FitInside;
        _film.errorReceived += (v, e) => { _filmNote = "the film cannot be played: " + e; Debug.LogWarning("Tack video view: " + _filmNote); };
        _film.prepareCompleted += v =>
        {
            if (v.length < _turnAt) { _filmNote = $"the file is {v.length:F0} s long but the turn is asked for at {_turnAt:F1} s: write turn_at_s = ... in {_scene.film}.txt"; Debug.LogWarning("Tack video view: " + _filmNote); }
            else { _filmNote = ""; v.time = _turnAt + FilmFrom; v.Play(); v.Pause(); }
        };
        _filmNote = "loading the film"; _film.Prepare();
    }

    void StepFilm()
    {
        if (_film == null || !_film.isPrepared || _filmNote != "") return;
        float now = time - seenAfter; double want = _turnAt + Mathf.Clamp(now, FilmFrom, FilmTo);
        bool runs = now > FilmFrom && now < FilmTo;
        if (runs && !_film.isPlaying) _film.Play(); else if (!runs && _film.isPlaying) _film.Pause();
        double off = _film.time - want;
        if (System.Math.Abs(off) > (runs ? 0.5 : 0.1)) { if (Time.unscaledTime - _sought > 0.7f) { _film.time = want; _sought = Time.unscaledTime; } }
        else if (runs) { _film.playbackSpeed = (float)System.Math.Max(0.8, System.Math.Min(1.2, 1.0 - off)); if (now > -2f) _worst = Mathf.Max(_worst, (float)System.Math.Abs(off)); }
    }
    float _sought = -10f;

    /// <summary>How far the film has been from the simulation's clock since 2 s before a turn (s), 0 without a film; for the log.</summary>
    public float WorstFilmOffset => _worst;
    public bool HasFilm => _film != null;

    // two pictures of 16:9 side by side; the camera draws the right one
    Rect Half(bool right)
    {
        float w = 0.5f * Screen.width, h = Mathf.Min(w / Aspect, Screen.height); w = h * Aspect;
        return new Rect((right ? 0.75f : 0.25f) * Screen.width - 0.5f * w, 0.5f * (Screen.height - h), w, h);
    }

    void OnGUI()
    {
        if (_film == null || Event.current.type != EventType.Repaint) return;
        GUI.depth = 100;
        Rect a = Half(false), b = Half(true); var black = Texture2D.blackTexture;
        GUI.DrawTexture(new Rect(0, 0, b.x, Screen.height), black, ScaleMode.StretchToFill, false);
        GUI.DrawTexture(new Rect(b.x, 0, Screen.width - b.x, b.y), black, ScaleMode.StretchToFill, false);
        GUI.DrawTexture(new Rect(b.x, b.yMax, Screen.width - b.x, Screen.height - b.yMax), black, ScaleMode.StretchToFill, false);
        GUI.DrawTexture(new Rect(b.xMax, 0, Screen.width - b.xMax, Screen.height), black, ScaleMode.StretchToFill, false);
        if (_filmNote == "") GUI.DrawTexture(a, _filmPicture, ScaleMode.ScaleToFit, false);
        var style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(12, Screen.height / 34), alignment = TextAnchor.UpperCenter, normal = { textColor = Color.white } };
        float now = time - seenAfter, y = Mathf.Max(a.y - 1.6f * style.fontSize, 0f);
        GUI.Label(new Rect(a.x, y, a.width, 2f * style.fontSize), _filmNote == "" ? "Video" : _filmNote, style);
        GUI.Label(new Rect(b.x, y, b.width, 2f * style.fontSize), now < FilmFrom ? "Simulation (getting up to speed)" : $"Simulation   {(now < 0f ? "−" : "+")}{Mathf.Abs(now):F1} s", style);
    }

    string _save;
    /// <summary>Saves the picture of the frame being drawn; the test's own steps do not wait for it.</summary>
    public void SaveNext(string file) => _save = file;

    void LateUpdate()
    {
        if (_cam == null || _boat == null) return;
        Place();
        StepFilm();
        if (_film != null) { Rect r = Half(true); _cam.rect = new Rect(r.x / Screen.width, 1f - r.yMax / Screen.height, r.width / Screen.width, r.height / Screen.height); }
        if (_save != null) { Save(_save); _save = null; }
    }

    void Place()
    {
        Take k = Now; Quaternion attitude = k.Attitude(_windFrom);
        Vector4 s = At(k.shots, time);
        float height = s.y / Aspect;
        Vector3 at = _boat.position; at.y = _waterY;                       // not the boat's heave
        _anchor.transform.position = at;
        Vector3 pos = at - attitude * new Vector3((s.z - 0.5f) * s.y, (0.5f - s.w) * height, k.distance);
        _cam.transform.SetPositionAndRotation(pos, attitude);
        _cam.fieldOfView = 2f * Mathf.Atan(0.5f * height / k.distance) * Mathf.Rad2Deg;
    }

    /// <summary>Saves what the camera sees now, 1280 x 720 and without the screen's texts.</summary>
    void Save(string file)
    {
        var rt = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var oldTarget = _cam.targetTexture; var oldActive = RenderTexture.active;
        Rect part = _cam.rect; _cam.rect = new Rect(0f, 0f, 1f, 1f);
        _cam.targetTexture = rt; _cam.Render(); _cam.rect = part;
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
        _cam.targetTexture = oldTarget; RenderTexture.active = oldActive;
        RenderTexture.ReleaseTemporary(rt);
        File.WriteAllBytes(file, tex.EncodeToPNG());
        Destroy(tex);
    }

    /// <summary>Gives the camera, the water's centre and the screen's texts back.</summary>
    public void Close()
    {
        if (_film != null) { _film.Stop(); _cam.rect = new Rect(0f, 0f, 1f, 1f); _filmPicture.Release(); Destroy(_filmPicture); _film = null; }
        if (_cam != null) { _cam.fieldOfView = _oldFov; _cam.transform.SetPositionAndRotation(_oldPos, _oldRot); }
        if (_clip != null) _clip.follow = _oldFollow;
        if (_sea != null) { _sea.foamCamera = _oldFoamCam; _sea.foamInjectThreshold = _oldInject; if (_water != null) { _sea.enabled = false; _sea.waterMaterial = _oldWater; _sea.enabled = true; } }
        if (_water != null) { Rebuild(_oldWater); Destroy(_water); }
        if (_sun != null) _sun.transform.rotation = _oldSun;
        foreach (var g in _hidden) if (g != null) g.SetActive(true);
        _hidden.Clear();
        foreach (var b in _paused) if (b != null) b.enabled = true;
        _paused.Clear();
        if (_anchor != null) Destroy(_anchor);
        _cam = null;
        Destroy(gameObject);
    }
}
