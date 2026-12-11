using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The scene side of the start menu: shows the chosen boat on the water with a camera circling it, and keeps
/// everything else still meanwhile.
///  - The ILCA 7 is the boat in the scene, held on its spot head to wind (MenuBoatHold), every force script running.
///  - A hull-only boat is a mesh riding the wave surface (heave, pitch and roll from the wave heights at its ends and
///    sides, eased); the ILCA is hidden while it shows. It is a picture only: no physics acts on it.
///  - The keyboard controls, HUDs and the chase camera are paused and the course's marks hidden; Exit puts all of it back, the boat where and how it
///    stood at Play (at its floating height, at rest), so a race, a free sail or a test starts as after a plain Play.
/// </summary>
[AddComponentMenu("")]
public class MenuStage : MonoBehaviour
{
    [Tooltip("Share of the screen width the menu's panels cover from the left; the boat is framed in the rest.")]
    public float coveredLeft = 0.3f;

    const float OrbitRate = 5f;        // degrees per second the camera circles (chosen)
    const float Elevation = 14f;       // degrees the camera looks down (chosen)

    HullBuoyancy _hull; Rigidbody _rb; Transform _boat; BoomRig _rig;
    GerstnerWaveController _sea;
    MainCamera _chase; Camera _cam;
    readonly List<Behaviour> _paused = new List<Behaviour>();
    readonly List<GameObject> _hidden = new List<GameObject>();
    Vector3 _startPos; Quaternion _startRot;
    MenuBoatHold _hold;
    Material _hullMat;
    BoatCatalog.Boat _shown;
    readonly Dictionary<BoatCatalog.Boat, GameObject> _hulls = new Dictionary<BoatCatalog.Boat, GameObject>();
    Vector3 _ilcaSize;                 // length, beam, depth of the physics hull (m)

    float _orbit, _dist, _distVel, _look, _lookVel, _turn, _turnVel, _y, _yVel;
    bool _snap = true;
    // the hull-only boat's motion on the waves
    float _hy, _hPitch, _hRoll, _hYaw;

    public bool Enter()
    {
        _hull = FindAnyObjectByType<HullBuoyancy>();
        if (_hull == null) return false;
        _boat = _hull.transform;
        _rb = _hull.GetComponent<Rigidbody>();
        _rig = _hull.GetComponentInChildren<BoomRig>(true);
        _sea = _hull.waves != null ? _hull.waves : FindAnyObjectByType<GerstnerWaveController>();
        _startPos = _boat.position; _startRot = _boat.rotation;
        _hold = _hull.gameObject.AddComponent<MenuBoatHold>();
        _hold.spot = _startPos;

        Pause(_hull.GetComponent<BoatControls>());
        Pause(FindAnyObjectByType<Minimap>());
        Pause(FindAnyObjectByType<PolarDiagramHUD>());
        Pause(FindAnyObjectByType<CourseProgress>());
        _chase = MainCamera.instance != null ? MainCamera.instance : FindAnyObjectByType<MainCamera>();
        _cam = _chase != null ? _chase.GetComponent<Camera>() : Camera.main;
        Pause(_chase);
        // the course's marks stand right beside the start: out of the picture while the boat is on show
        foreach (var level in FindObjectsByType<LevelLoader>())
            if (level.gameObject.activeSelf) { level.gameObject.SetActive(false); _hidden.Add(level.gameObject); }

        foreach (var r in _boat.GetComponentsInChildren<MeshRenderer>(true))
            if (r.name == "Hull1") { _hullMat = r.sharedMaterial; break; }
        _ilcaSize = _hull.hull != null ? Extent(_hull.hull.sharedMesh, _hull.hull.transform, _boat) : new Vector3(4.2f, 1.4f, 0.5f);
        _orbit = Yaw(_boat) + 140f;   // start off the starboard quarter
        return true;
    }

    void Pause(Behaviour b)
    {
        if (b == null || !b.enabled) return;
        b.enabled = false;
        _paused.Add(b);
    }

    public void Show(BoatCatalog.Boat boat)
    {
        _shown = boat;
        foreach (var kv in _hulls) kv.Value.SetActive(kv.Key == boat);
        if (boat.meshPath == null) { _boat.gameObject.SetActive(true); return; }
        _boat.gameObject.SetActive(false);
        if (!_hulls.ContainsKey(boat))
        {
            var go = new GameObject(boat.name + " (on show)");
            Mesh mesh = BoatCatalog.LoadMesh(boat);
            if (mesh != null)
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                if (_hullMat != null) mr.sharedMaterial = _hullMat;
            }
            else Debug.LogWarning($"Start menu: no mesh for {boat.name} at {boat.meshPath}.");
            _hulls[boat] = go;
            _hYaw = MenuBoatHold.HeadToWind(Yaw(_boat));
            _hy = _sea != null ? _sea.GetHeight(_startPos) : 0f;
            _hPitch = _hRoll = 0f;
        }
        _hulls[boat].SetActive(true);
    }

    /// <summary>Puts the scene back as it was at Play, the boat at rest on its spot and the controls on.</summary>
    public void Exit()
    {
        foreach (var kv in _hulls) Destroy(kv.Value);
        _hulls.Clear();
        _boat.gameObject.SetActive(true);
        if (_hold != null) { _hold.enabled = false; Destroy(_hold); }
        Vector3 p = _boat.position; p.x = _startPos.x; p.z = _startPos.z;
        _boat.SetPositionAndRotation(p, _startRot);
        if (_rb != null)
        {
            _rb.position = p; _rb.rotation = _startRot;
            _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
        }
        Physics.SyncTransforms();
        foreach (var b in _paused) if (b != null) b.enabled = true;
        _paused.Clear();
        foreach (var go in _hidden) if (go != null) go.SetActive(true);
        _hidden.Clear();
        if (_chase != null) _chase.Snap();
    }

    /// <summary>Size facts measured from the scene for the boat on show: "label|value".</summary>
    public List<string> Measured(BoatCatalog.Boat boat)
    {
        var list = new List<string>();
        if (boat.meshPath == null)
        {
            list.Add($"Hull|{_ilcaSize.x:F2} m long, {_ilcaSize.y:F2} m beam (physics mesh)");
            if (_rig != null) list.Add($"Sail force on|{_rig.sailArea:F2} m² ({(Mathf.Abs(_rig.sailArea - BoomRig.ClothArea) < 0.01f ? "cloth area" : "set area")})");
            list.Add($"Hull model|{_hull.hullModel} ({(_hull.hullModel == HullModel.General ? "from the mesh" : "tank data")})");
        }
        else if (_hulls.TryGetValue(boat, out var go) && go.TryGetComponent(out MeshFilter mf))
        {
            var b = mf.sharedMesh.bounds;
            list.Add($"Hull|{b.size.z:F1} m long, {b.size.x:F1} m beam, {-b.min.y:F2} m draft (mesh)");
        }
        return list;
    }

    void LateUpdate()
    {
        if (_shown == null || _cam == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        float water = _sea != null ? _sea.BaseHeight : 0f;
        Vector3 centre;
        float length, height;
        if (_shown.meshPath == null)
        {
            centre = _boat.position;
            length = _ilcaSize.x;
            height = _shown.lookHeight;
        }
        else
        {
            centre = new Vector3(_startPos.x, water, _startPos.z);
            Vector3 size = _hulls.TryGetValue(_shown, out var go) && go.TryGetComponent(out MeshFilter mf) ? mf.sharedMesh.bounds.size : new Vector3(3f, 1f, 10f);
            length = size.z;
            height = _shown.lookHeight;
            Ride(go, centre, size, dt);
        }

        // distance from the boat's length (chosen: a 4 m dinghy and its mast at about 11 m, a 13 m hull at about 26 m)
        float wantDist = 4f + 1.65f * length;
        float u = 0.5f * (Mathf.Clamp01(coveredLeft) + 1f);   // screen share where the boat sits, from the left
        float tanH = Mathf.Tan(0.5f * _cam.fieldOfView * Mathf.Deg2Rad) * _cam.aspect;
        float wantTurn = Mathf.Atan((2f * u - 1f) * tanH) * Mathf.Rad2Deg;
        if (_snap) { _dist = wantDist; _look = height; _turn = wantTurn; _y = centre.y; _snap = false; }
        _dist = Mathf.SmoothDamp(_dist, wantDist, ref _distVel, 0.8f, Mathf.Infinity, dt);
        _look = Mathf.SmoothDamp(_look, height, ref _lookVel, 0.8f, Mathf.Infinity, dt);
        _turn = Mathf.SmoothDamp(_turn, wantTurn, ref _turnVel, 0.35f, Mathf.Infinity, dt);
        _y = Mathf.SmoothDamp(_y, centre.y, ref _yVel, 1.2f, Mathf.Infinity, dt);   // the camera does not bob with the boat
        _orbit = Mathf.Repeat(_orbit + OrbitRate * dt, 360f);

        Vector3 look = new Vector3(centre.x, _y + _look, centre.z);
        Vector3 pos = look - Quaternion.Euler(Elevation, _orbit, 0f) * Vector3.forward * _dist;
        pos.y = Mathf.Max(pos.y, water + 1.5f);
        _cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos) * Quaternion.Euler(0f, -_turn, 0f));
    }

    /// <summary>The hull-only boat on the waves: height and slopes from the surface at its ends and sides, eased so a
    /// heavy hull does not follow every ripple (time constant chosen).</summary>
    void Ride(GameObject go, Vector3 centre, Vector3 size, float dt)
    {
        if (go == null) return;
        _hYaw = Mathf.MoveTowardsAngle(_hYaw, MenuBoatHold.HeadToWind(_hYaw), 10f * dt);
        Quaternion heading = Quaternion.Euler(0f, _hYaw, 0f);
        Vector3 fwd = heading * Vector3.forward, side = heading * Vector3.right;
        float a = 0.4f * size.z, b = 0.4f * size.x;
        float H(Vector3 p) => _sea != null ? _sea.GetHeight(p) : centre.y;
        float bow = H(centre + a * fwd), stern = H(centre - a * fwd), stbd = H(centre + b * side), port = H(centre - b * side);
        float k = 1f - Mathf.Exp(-dt / 0.6f);
        _hy = Mathf.Lerp(_hy, 0.25f * (bow + stern + stbd + port), k);
        _hPitch = Mathf.Lerp(_hPitch, -Mathf.Atan2(bow - stern, 2f * a) * Mathf.Rad2Deg, k);
        _hRoll = Mathf.Lerp(_hRoll, Mathf.Atan2(stbd - port, 2f * b) * Mathf.Rad2Deg, k);
        go.transform.SetPositionAndRotation(new Vector3(centre.x, _hy, centre.z), heading * Quaternion.Euler(_hPitch, 0f, _hRoll));
    }

    static float Yaw(Transform t)
    {
        Vector3 f = Vector3.ProjectOnPlane(t.forward, Vector3.up);
        return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
    }

    /// <summary>Length (along the boat's z), beam (x) and depth (y) of a mesh, in the boat's frame.</summary>
    static Vector3 Extent(Mesh mesh, Transform meshTransform, Transform boat)
    {
        if (mesh == null || !mesh.isReadable) return new Vector3(4.2f, 1.4f, 0.5f);
        Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
        foreach (var v in mesh.vertices)
        {
            Vector3 p = boat.InverseTransformPoint(meshTransform.TransformPoint(v));
            lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p);
        }
        Vector3 s = hi - lo;
        return new Vector3(s.z, s.x, s.y);
    }
}
