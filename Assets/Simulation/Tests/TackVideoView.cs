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

    /// <summary>Seconds from the rudder moving; the test sets it every step.</summary>
    [System.NonSerialized] public float time = -100f;

    /// <summary>The camera's attitude for a wind that comes from this flat direction.</summary>
    public static Quaternion Attitude(Vector3 windFrom) =>
        Quaternion.Euler(LookDown, Mathf.Atan2(windFrom.x, windFrom.z) * Mathf.Rad2Deg + WindFromLeft, Roll);

    /// <summary>The hull's angle in the picture (degrees from the horizontal, bow to the left and up = +), as read from the video.</summary>
    public static float PictureAngle(Quaternion attitude, Vector3 bow) =>
        Mathf.Atan2(Vector3.Dot(bow, attitude * Vector3.up), -Vector3.Dot(bow, attitude * Vector3.right)) * Mathf.Rad2Deg;

    static Vector4 At(float t)
    {
        if (t <= Shots[0].x) return Shots[0];
        for (int i = 1; i < Shots.Length; i++)
            if (t <= Shots[i].x) return Vector4.Lerp(Shots[i - 1], Shots[i], (t - Shots[i - 1].x) / (Shots[i].x - Shots[i - 1].x));
        return Shots[Shots.Length - 1];
    }

    Transform _boat; float _waterY; Quaternion _attitude;
    Camera _cam; float _oldFov; Vector3 _oldPos; Quaternion _oldRot;
    WaterClipmap _clip; Transform _oldFollow; GerstnerWaveController _sea; Camera _oldFoamCam;
    GameObject _anchor;
    Material _oldWater, _water; float _oldInject;
    Light _sun; Quaternion _oldSun;
    readonly List<GameObject> _hidden = new List<GameObject>();
    readonly List<Behaviour> _paused = new List<Behaviour>();

    /// <summary>Takes the main camera over, or returns null when nothing is drawn (a headless run).</summary>
    public static TackVideoView Open(Transform boat, GerstnerWaveController sea)
    {
        var cam = Camera.main;
        if (cam == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
        var v = new GameObject("Tack video view").AddComponent<TackVideoView>();
        v._boat = boat; v._cam = cam; v._sea = sea;
        v._oldFov = cam.fieldOfView; v._oldPos = cam.transform.position; v._oldRot = cam.transform.rotation;
        v.Pause(cam.GetComponent<MainCamera>());
        v.Hide(FindAnyObjectByType<Minimap>()); v.Hide(FindAnyObjectByType<CourseProgress>()); v.Hide(FindAnyObjectByType<LevelLoader>()); v.Hide(FindAnyObjectByType<WindParticles>());
        v.Pause(boat.GetComponent<PolarDiagramHUD>());
        // the fine water and the foam map are centred on the camera: here on the boat, which is far from it
        v._anchor = new GameObject("Tack video anchor");
        var centre = v._anchor.AddComponent<Camera>(); centre.enabled = false;
        v._clip = FindAnyObjectByType<WaterClipmap>();
        if (v._clip != null) { v._oldFollow = v._clip.follow; v._clip.follow = v._anchor.transform; }
        v._oldFoamCam = sea.foamCamera; sea.foamCamera = centre;
        v.Look();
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

    public void Aim(Vector3 windFrom, float waterY) { _attitude = Attitude(windFrom); _waterY = waterY; if (_sun != null) _sun.transform.rotation = Quaternion.Euler(45f, _attitude.eulerAngles.y - 25f, 0f); Place(); }

    string _save;
    /// <summary>Saves the picture of the frame being drawn; the test's own steps do not wait for it.</summary>
    public void SaveNext(string file) => _save = file;

    void LateUpdate()
    {
        if (_cam == null || _boat == null) return;
        Place();
        if (_save != null) { Save(_save); _save = null; }
    }

    void Place()
    {
        Vector4 s = At(time);
        float height = s.y / Aspect;
        Vector3 at = _boat.position; at.y = _waterY;                       // not the boat's heave
        _anchor.transform.position = at;
        Vector3 pos = at - _attitude * new Vector3((s.z - 0.5f) * s.y, (0.5f - s.w) * height, Distance);
        _cam.transform.SetPositionAndRotation(pos, _attitude);
        _cam.fieldOfView = 2f * Mathf.Atan(0.5f * height / Distance) * Mathf.Rad2Deg;
    }

    /// <summary>Saves what the camera sees now, 1280 x 720 and without the screen's texts.</summary>
    void Save(string file)
    {
        var rt = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var oldTarget = _cam.targetTexture; var oldActive = RenderTexture.active;
        _cam.targetTexture = rt; _cam.Render();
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
