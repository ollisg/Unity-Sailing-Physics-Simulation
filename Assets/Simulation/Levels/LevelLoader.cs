using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds a course from a LevelData JSON file: a pin at each end of the start line, the buoys and
/// the goal. Each mark is a prefab if one is assigned, otherwise a coloured sphere. Marks ride the
/// waves (WaterFloater, follow-surface mode).
///
/// Level positions are relative to this object, so it can be moved or rotated to shift the course.
/// Load another level at runtime with LoadLevel(...); the old course is removed first.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Level Loader")]
public class LevelLoader : MonoBehaviour
{
    [Tooltip("JSON level file (see Assets/Levels).")]
    public TextAsset level;
    [Tooltip("Build the level when play starts.")]
    public bool loadOnStart = true;

    [Header("Marks (empty prefab = placeholder)")]
    public GameObject startPinPrefab;
    [Tooltip("Empty = the built-in buoy with a status lamp (BuoyLight).")]
    public GameObject buoyPrefab;
    public GameObject goalPrefab;

    [Header("Placeholders")]
    [Min(0.1f)] public float startPinDiameter = 1.5f;
    [Tooltip("Width of the built-in buoy (its mast and lamp are about 2 x this tall).")]
    [Min(0.1f)] public float buoyDiameter = 2f;
    [Tooltip("Lamp status every buoy starts with.")]
    public BuoyLight.Status initialBuoyStatus = BuoyLight.Status.Idle;

    [Header("Buoy motion on the waves")]
    [Tooltip("How much of the wave slope the buoys lean with (0 = upright, 1 = follows the surface).")]
    [Range(0f, 1f)] public float buoyTilt = 0.6f;
    [Tooltip("How quickly a buoy follows changes of the slope. Lower = lazier.")]
    [Min(0.1f)] public float buoyTiltSpeed = 2.5f;
    [Tooltip("Seconds of lag on the up/down motion: filters out chop, the swell still lifts the buoy. 0 = exact.")]
    [Min(0f)] public float buoyHeaveSmoothing = 0.4f;
    [Tooltip("Goal marker size in metres. The level's goal radius is only drawn as a gizmo.")]
    [Min(0.1f)] public float goalDiameter = 3f;
    public Color startPinColor = new Color(0.2f, 0.8f, 0.3f);
    public Color buoyColor = new Color(1f, 0.5f, 0f);
    public Color goalColor = new Color(0.9f, 0.1f, 0.1f);

    [Tooltip("Leave empty to use the GerstnerWaveController in the scene.")]
    public GerstnerWaveController waves;

    /// <summary>The level that is currently built, or null.</summary>
    public LevelData Current { get; private set; }
    public Transform StartPinA { get; private set; }
    public Transform StartPinB { get; private set; }
    public Transform Goal { get; private set; }
    public IReadOnlyList<Transform> Buoys => _buoys;

    const string RootName = "Level";

    readonly List<Transform> _buoys = new List<Transform>();
    Transform _root;

    void Start()
    {
        if (loadOnStart && level != null) LoadLevel(level);
    }

    public void LoadLevel(TextAsset file) => LoadLevel(LevelData.FromJson(file.text));

    public void LoadLevel(LevelData data)
    {
        Clear();
        Current = data;
        if (waves == null) waves = FindAnyObjectByType<GerstnerWaveController>();

        _root = new GameObject(RootName + ": " + data.name).transform;
        _root.SetParent(transform, false);

        StartPinA = Spawn("Start pin A", startPinPrefab, data.startLine.pinA, startPinDiameter, startPinColor);
        StartPinB = Spawn("Start pin B", startPinPrefab, data.startLine.pinB, startPinDiameter, startPinColor);
        for (int i = 0; i < data.buoys.Length; i++)
            _buoys.Add(Spawn("Buoy " + (i + 1), buoyPrefab, data.buoys[i].position, buoyDiameter, buoyColor, isBuoy: true));
        Goal = Spawn("Goal", goalPrefab, data.goal.position, goalDiameter, goalColor);
        SetAllBuoyStatus(initialBuoyStatus);
    }

    /// <summary>Sets the lamp of buoy <paramref name="index"/> (0 = first in the level file). Ignored if it has no BuoyLight.</summary>
    public void SetBuoyStatus(int index, BuoyLight.Status status)
    {
        if (index < 0 || index >= _buoys.Count) return;
        var light = _buoys[index].GetComponentInChildren<BuoyLight>();
        if (light != null) light.SetStatus(status);
    }

    public void SetAllBuoyStatus(BuoyLight.Status status)
    {
        for (int i = 0; i < _buoys.Count; i++) SetBuoyStatus(i, status);
    }

    public void Clear()
    {
        if (_root != null) Destroy(_root.gameObject);
        _root = null;
        _buoys.Clear();
        StartPinA = StartPinB = Goal = null;
        Current = null;
    }

    Transform Spawn(string markName, GameObject prefab, Vector2 pos, float diameter, Color color, bool isBuoy = false)
    {
        Vector3 world = transform.TransformPoint(new Vector3(pos.x, 0f, pos.y));
        if (waves != null) world.y = waves.GetHeight(world);

        GameObject go;
        if (prefab != null)
        {
            go = Instantiate(prefab, world, Quaternion.identity, _root);
        }
        else if (isBuoy)
        {
            go = BuoyBuilder.Create(diameter, color);
            go.transform.SetParent(_root, false);
            go.transform.position = world;
        }
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.transform.SetParent(_root, false);
            go.transform.position = world;
            go.transform.localScale = Vector3.one * diameter;
            go.GetComponent<Renderer>().sharedMaterial = BuoyBuilder.ColourMaterial(color);
            Destroy(go.GetComponent<Collider>()); // marks are scenery for now; a trigger comes with race logic
        }
        go.name = markName;

        var floater = go.AddComponent<WaterFloater>();
        floater.waves = waves;
        floater.alignToSurface = isBuoy; // a buoy leans with the swell; the spheres do not need to
        if (isBuoy)
        {
            floater.tiltAmount = buoyTilt;
            floater.alignSpeed = buoyTiltSpeed;
            floater.heaveSmoothing = buoyHeaveSmoothing;
        }
        floater.drawDebug = false;
        return go.transform;
    }

    // Shows the course in the Scene view while editing, before anything is built
    void OnDrawGizmosSelected()
    {
        if (level == null) return;
        LevelData data;
        try { data = LevelData.FromJson(level.text); }
        catch { return; }

        Vector3 P(Vector2 p) => transform.TransformPoint(new Vector3(p.x, 0f, p.y));

        Gizmos.color = startPinColor;
        Gizmos.DrawLine(P(data.startLine.pinA), P(data.startLine.pinB));
        Gizmos.DrawWireSphere(P(data.startLine.pinA), startPinDiameter * 0.5f);
        Gizmos.DrawWireSphere(P(data.startLine.pinB), startPinDiameter * 0.5f);

        Gizmos.color = buoyColor;
        foreach (var b in data.buoys) Gizmos.DrawWireSphere(P(b.position), buoyDiameter * 0.5f);

        Gizmos.color = goalColor;
        Gizmos.DrawWireSphere(P(data.goal.position), data.goal.radius);
    }
}
