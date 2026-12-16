using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The scene side of the start menu: shows the chosen boat (its BoatSettings prefab) on the water with a camera circling
/// it, and keeps everything else still meanwhile.
///  - A boat that sails (HullBuoyancy, Rigidbody and BoatControls on its prefab's root) is shown live, held on its spot
///    head to wind (MenuBoatHold), every force script running. For the scene's own boat's prefab that is the scene's
///    boat; another such prefab is made on the same spot and the scene's boat hidden while it shows.
///  - Any other prefab is a picture riding the wave surface (heave, pitch and roll from the wave heights at its ends and
///    sides, eased), its scripts off: no physics acts on it.
///  - The keyboard controls, HUDs and the chase camera are paused and the course's marks hidden. Exit keeps the chosen
///    boat if it sails (else the scene's), destroys the rest and puts it all back: the boat where and how the scene's
///    boat stood at Play (at its floating height, at rest), the camera on it, so a race, a free sail or a test starts as
///    after a plain Play.
/// </summary>
[AddComponentMenu("")]
public class MenuStage : MonoBehaviour
{
    [Tooltip("Share of the screen width the menu's panels cover from the left; the boat is framed in the rest.")]
    public float coveredLeft = 0.3f;

    const float OrbitRate = 5f;        // degrees per second the camera circles (chosen)
    const float Elevation = 14f;       // degrees the camera looks down (chosen)

    class Shown
    {
        public GameObject prefab;      // what it was made from (the scene's boat: its BoatIdentity's prefab, or null)
        public GameObject go;
        public bool sails;
        public HullBuoyancy hull; public Rigidbody rb; public BoomRig rig; public BoatMassModel mass;
        public SailorMassModel sailor; public BoatIdentity id;
        public MenuBoatHold hold;
        public readonly List<Behaviour> paused = new List<Behaviour>();
        public Vector3 size;           // length, beam, draft (m)
        public bool hasMast; public Vector3 mastFoot, mastHead;   // the boat's frame
    }

    readonly List<Shown> _boats = new List<Shown>();
    Shown _scene, _shown;
    BoatSettings _sceneOwn, _settings;
    GerstnerWaveController _sea;
    MainCamera _chase; Camera _cam;
    readonly List<Behaviour> _paused = new List<Behaviour>();
    readonly List<GameObject> _hidden = new List<GameObject>();
    Vector3 _startPos; Quaternion _startRot;

    float _orbit, _dist, _distVel, _look, _lookVel, _turn, _turnVel, _y, _yVel;
    bool _snap = true;
    MenuGrab _grab;                    // the mouse's hand on the mast
    Vector3 _at, _atVel;               // the spot the camera circles (eased after the boat)
    // the picture's motion on the waves
    float _hy, _hPitch, _hRoll, _hYaw;

    /// <summary>The settings asset of the boat the scene came with (its BoatIdentity), or null.</summary>
    public BoatSettings SceneSettings => _sceneOwn;

    public Camera Camera => _cam;
    /// <summary>The body of the boat on show, or null for a picture.</summary>
    public Rigidbody ShownBody => _shown != null && _shown.sails ? _shown.rb : null;
    public float ShownLength => _shown != null ? _shown.size.x : 4f;

    /// <summary>The mast of the boat on show, from the deck to its head, in the world; false if it cannot be taken.</summary>
    public bool Mast(out Vector3 foot, out Vector3 head, out Rigidbody body)
    {
        foot = head = default;
        body = ShownBody;
        if (body == null || body.isKinematic || !_shown.hasMast) return false;
        Transform t = _shown.go.transform;
        foot = t.TransformPoint(_shown.mastFoot); head = t.TransformPoint(_shown.mastHead);
        return true;
    }

    /// <summary>The ends of the mast in the boat's frame, from its mesh (the middle of its lowest and highest twentieth).</summary>
    static bool MastEnds(Transform mast, Transform boat, out Vector3 foot, out Vector3 head)
    {
        foot = head = default;
        if (mast == null) return false;
        var points = new List<Vector3>();
        foreach (var mf in mast.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null && mf.sharedMesh.isReadable)
                foreach (var v in mf.sharedMesh.vertices) points.Add(boat.InverseTransformPoint(mf.transform.TransformPoint(v)));
        if (points.Count == 0)
            foreach (var r in mast.GetComponentsInChildren<Renderer>(true))
            {
                Bounds b = r.bounds;
                points.Add(boat.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z)));
                points.Add(boat.InverseTransformPoint(new Vector3(b.center.x, b.max.y, b.center.z)));
            }
        if (points.Count == 0) return false;
        float lo = float.MaxValue, hi = float.MinValue;
        foreach (var p in points) { lo = Mathf.Min(lo, p.y); hi = Mathf.Max(hi, p.y); }
        int nLo = 0, nHi = 0;
        foreach (var p in points)
        {
            if (p.y <= lo + 0.05f * (hi - lo)) { foot += p; nLo++; }
            if (p.y >= hi - 0.05f * (hi - lo)) { head += p; nHi++; }
        }
        foot /= nLo; head /= nHi;
        return true;
    }

    public bool Enter()
    {
        var hull = FindAnyObjectByType<HullBuoyancy>();
        if (hull == null) return false;
        _sea = hull.waves != null ? hull.waves : FindAnyObjectByType<GerstnerWaveController>();
        _startPos = hull.transform.position; _startRot = hull.transform.rotation;
        _scene = Live(hull.gameObject);
        _sceneOwn = _scene.id != null ? _scene.id.settings : null;
        _scene.prefab = _sceneOwn != null ? _sceneOwn.prefab : null;

        Pause(_paused, FindAnyObjectByType<Minimap>());
        Pause(_paused, FindAnyObjectByType<CourseProgress>());
        _chase = MainCamera.instance != null ? MainCamera.instance : FindAnyObjectByType<MainCamera>();
        _cam = _chase != null ? _chase.GetComponent<Camera>() : Camera.main;
        Pause(_paused, _chase);
        // the course's marks stand right beside the start: out of the picture while the boat is on show
        foreach (var level in FindObjectsByType<LevelLoader>())
            if (level.gameObject.activeSelf) { level.gameObject.SetActive(false); _hidden.Add(level.gameObject); }
        _orbit = Yaw(hull.transform) + 140f;   // start off the starboard quarter (of the boat now head to wind)
        _grab = gameObject.AddComponent<MenuGrab>();
        _grab.stage = this;
        return true;
    }

    static void Pause(List<Behaviour> list, Behaviour b)
    {
        if (b == null || !b.enabled) return;
        b.enabled = false;
        list.Add(b);
    }

    /// <summary>A boat that sails, held on the start spot with its controls off.</summary>
    Shown Live(GameObject go)
    {
        var b = new Shown { go = go, sails = true };
        b.hull = go.GetComponent<HullBuoyancy>();
        b.rb = go.GetComponent<Rigidbody>();
        b.rig = go.GetComponentInChildren<BoomRig>(true);
        b.mass = go.GetComponent<BoatMassModel>();
        b.sailor = go.GetComponentInChildren<SailorMassModel>(true);
        b.id = go.GetComponent<BoatIdentity>();
        b.hold = go.AddComponent<MenuBoatHold>();
        b.hold.spot = _startPos;
        Pause(b.paused, go.GetComponent<BoatControls>());
        Pause(b.paused, go.GetComponent<PolarDiagramHUD>());
        // head to wind at once: turned there by the hold, it would heel hard as the sail filled on the way round
        float yaw = Yaw(go.transform);
        go.transform.rotation = Quaternion.AngleAxis(Mathf.DeltaAngle(yaw, MenuBoatHold.HeadToWind(yaw)), Vector3.up) * go.transform.rotation;
        if (b.rb != null) { b.rb.rotation = go.transform.rotation; b.rb.angularVelocity = Vector3.zero; }
        b.size = b.hull != null && b.hull.hull != null ? Extent(b.hull.hull.sharedMesh, b.hull.hull.transform, go.transform) : new Vector3(4.2f, 1.4f, 0.5f);
        b.hasMast = b.rig != null && MastEnds(b.rig.mast, go.transform, out b.mastFoot, out b.mastHead);
        _boats.Add(b);
        return b;
    }

    /// <summary>The boat shown for these settings: the scene's boat for its own prefab (or none), else one made from it.</summary>
    Shown Find(BoatSettings s)
    {
        if (s == null || s.prefab == null || s.prefab == _scene.prefab) return _scene;
        foreach (var b in _boats) if (b.prefab == s.prefab) return b;
        return null;
    }

    Shown Make(BoatSettings s)
    {
        if (BoatSettings.PrefabSails(s.prefab))
        {
            var go = Instantiate(s.prefab, _startPos, _startRot);
            go.name = s.prefab.name;
            var live = Live(go);
            live.prefab = s.prefab;
            return live;
        }
        // a picture: measured upright, then left to ride the waves
        var pic = Instantiate(s.prefab, _startPos, Quaternion.identity);
        pic.name = s.prefab.name + " (on show)";
        foreach (var mb in pic.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
        foreach (var c in pic.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (var rb in pic.GetComponentsInChildren<Rigidbody>(true)) rb.isKinematic = true;
        var b = new Shown { go = pic, prefab = s.prefab };
        bool any = false; Bounds box = default;
        foreach (var r in pic.GetComponentsInChildren<Renderer>(true))
        {
            if (!any) { box = r.bounds; any = true; } else box.Encapsulate(r.bounds);
        }
        b.size = any ? new Vector3(box.size.z, box.size.x, _startPos.y - box.min.y) : new Vector3(3f, 1f, 0.5f);
        if (!any) Debug.LogWarning($"Start menu: {s.prefab.name} has no renderer to show.");
        _hYaw = MenuBoatHold.HeadToWind(Yaw(_scene.go.transform));
        _hy = _sea != null ? _sea.GetHeight(_startPos) : _startPos.y;
        _hPitch = _hRoll = 0f;
        _boats.Add(b);
        return b;
    }

    public void Show(BoatSettings s)
    {
        _settings = s;
        Shown want = Find(s);
        if (want == null && s.prefab != null) want = Make(s);
        foreach (var b in _boats) if (b != want && b.go.activeSelf) b.go.SetActive(false);
        _shown = want;
        if (want == null) return;
        if (!want.go.activeSelf) want.go.SetActive(true);
        if (want.sails)
        {
            if (want.id == null) want.id = want.go.AddComponent<BoatIdentity>();
            want.id.Apply(s);
        }
    }

    /// <summary>Makes the other boats that sail as the menu opens, so browsing to one does not stall the first time
    /// (SMS's hull wave tables take about 1.2 s, 2026-12-16). Each is let start up unseen, then put away.</summary>
    public void Preload(IEnumerable<BoatSettings> boats)
    {
        foreach (var s in boats)
            if (s.prefab != null && Find(s) == null && BoatSettings.PrefabSails(s.prefab))
                StartCoroutine(PutAway(Make(s)));
    }

    IEnumerator PutAway(Shown b)
    {
        var unseen = new List<Renderer>();
        foreach (var r in b.go.GetComponentsInChildren<Renderer>())
            if (r.enabled) { r.enabled = false; unseen.Add(r); }
        yield return null;                        // its Start has run
        yield return new WaitForFixedUpdate();    // and a first physics step
        yield return null;
        if (b != _shown) b.go.SetActive(false);
        foreach (var r in unseen) if (r != null) r.enabled = true;
    }

    /// <summary>Puts the scene back as it was at Play with the boat to use: the chosen one if it sails, else the scene's.
    /// Returns its HullBuoyancy.</summary>
    public HullBuoyancy Exit(BoatSettings chosen)
    {
        if (_grab != null) { _grab.Release(); Destroy(_grab); _grab = null; }
        Shown c = Find(chosen);
        Shown keep = c != null && c.sails ? c : _scene;
        if (keep == _scene && keep.id != null) keep.id.Apply(c == _scene ? chosen : _sceneOwn);
        foreach (var b in _boats)
        {
            if (b == keep) continue;
            b.go.SetActive(false);   // gone from FindAnyObjectByType at once, destroyed at the end of the frame
            Destroy(b.go);
        }
        _boats.Clear();
        _shown = null;

        var go = keep.go;
        go.SetActive(true);
        if (keep.hold != null) { keep.hold.enabled = false; Destroy(keep.hold); }
        Vector3 p = go.transform.position; p.x = _startPos.x; p.z = _startPos.z;
        go.transform.SetPositionAndRotation(p, _startRot);
        if (keep.rb != null)
        {
            keep.rb.position = p; keep.rb.rotation = _startRot;
            keep.rb.linearVelocity = Vector3.zero; keep.rb.angularVelocity = Vector3.zero;
        }
        Physics.SyncTransforms();
        foreach (var b in keep.paused) if (b != null) b.enabled = true;
        foreach (var b in _paused) if (b != null) b.enabled = true;
        _paused.Clear();
        foreach (var h in _hidden) if (h != null) h.SetActive(true);
        _hidden.Clear();
        if (_chase != null)
        {
            if (_chase.MainTarget != keep.rb) _chase.MainTarget = keep.rb;   // snaps, and moves the mast-top target over
            else _chase.Snap();
        }
        return keep.hull;
    }

    /// <summary>Facts measured from the boat on show for these settings: "label|value".</summary>
    public List<string> Measured(BoatSettings s)
    {
        var list = new List<string>();
        var b = Find(s);
        if (b == null) return list;
        if (!b.sails)
        {
            list.Add($"Hull|{b.size.x:F1} m long, {b.size.y:F1} m beam, {b.size.z:F2} m draft (mesh)");
            return list;
        }
        list.Add($"Hull|{b.size.x:F2} m long, {b.size.y:F2} m beam (physics mesh)");
        if (b.mass != null && b.mass.TotalMass > 0f)
            list.Add($"All-up mass|{b.mass.TotalMass:F1} kg (mass model{(b.sailor != null ? $", sailor {b.sailor.bodyMass:g} kg + {b.sailor.clothingMass:g} kg" : "")})");
        if (b.rig != null)
        {
            bool set = b.id != null && b.id.settings != null && b.id.settings.sailArea.use;
            string basis = set ? "boat settings" : Mathf.Abs(b.rig.sailArea - BoomRig.ClothArea) < 0.01f ? "cloth area"
                         : Mathf.Abs(b.rig.sailArea - BoomRig.TriangleArea) < 0.01f ? "triangle" : "set area";
            list.Add($"Sail force on|{b.rig.sailArea:F2} m² ({basis})");
        }
        if (b.hull != null) list.Add($"Hull model|{b.hull.hullModel} ({(b.hull.hullModel == HullModel.General ? "from the mesh" : "tank data")})");
        return list;
    }

    void LateUpdate()
    {
        if (_shown == null || _cam == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (_grab != null && _grab.Holding) return;   // the camera stands still while the boat is in the hand
        float water = _sea != null ? _sea.BaseHeight : 0f;
        Vector3 centre;
        if (_shown.sails) centre = _shown.go.transform.position;
        else
        {
            centre = new Vector3(_startPos.x, water, _startPos.z);
            Ride(_shown, centre, dt);
        }
        float length = _shown.size.x, height = _settings != null ? _settings.menuLookHeight : 1f;

        // distance from the boat's length (chosen: a 4 m dinghy and its mast at about 11 m, a 13 m hull at about 26 m)
        float wantDist = 4f + 1.65f * length;
        float u = 0.5f * (Mathf.Clamp01(coveredLeft) + 1f);   // screen share where the boat sits, from the left
        float tanH = Mathf.Tan(0.5f * _cam.fieldOfView * Mathf.Deg2Rad) * _cam.aspect;
        float wantTurn = Mathf.Atan((2f * u - 1f) * tanH) * Mathf.Rad2Deg;
        if (_snap) { _dist = wantDist; _look = height; _turn = wantTurn; _y = centre.y; _at = centre; _snap = false; }
        _dist = Mathf.SmoothDamp(_dist, wantDist, ref _distVel, 0.8f, Mathf.Infinity, dt);
        _look = Mathf.SmoothDamp(_look, height, ref _lookVel, 0.8f, Mathf.Infinity, dt);
        _turn = Mathf.SmoothDamp(_turn, wantTurn, ref _turnVel, 0.35f, Mathf.Infinity, dt);
        _y = Mathf.SmoothDamp(_y, centre.y, ref _yVel, 1.2f, Mathf.Infinity, dt);   // the camera does not bob with the boat
        _at = Vector3.SmoothDamp(_at, centre, ref _atVel, 0.6f, Mathf.Infinity, dt);
        if (_grab == null || !_grab.Hovering) _orbit = Mathf.Repeat(_orbit + OrbitRate * dt, 360f);

        Vector3 look = new Vector3(_at.x, _y + _look, _at.z);
        Vector3 pos = look - Quaternion.Euler(Elevation, _orbit, 0f) * Vector3.forward * _dist;
        pos.y = Mathf.Max(pos.y, water + 1.5f);
        _cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos) * Quaternion.Euler(0f, -_turn, 0f));
    }

    /// <summary>The picture on the waves: height and slopes from the surface at its ends and sides, eased so a heavy
    /// hull does not follow every ripple (time constant chosen).</summary>
    void Ride(Shown b, Vector3 centre, float dt)
    {
        _hYaw = Mathf.MoveTowardsAngle(_hYaw, MenuBoatHold.HeadToWind(_hYaw), 10f * dt);
        Quaternion heading = Quaternion.Euler(0f, _hYaw, 0f);
        Vector3 fwd = heading * Vector3.forward, side = heading * Vector3.right;
        float a = 0.4f * b.size.x, c = 0.4f * b.size.y;
        float H(Vector3 p) => _sea != null ? _sea.GetHeight(p) : centre.y;
        float bow = H(centre + a * fwd), stern = H(centre - a * fwd), stbd = H(centre + c * side), port = H(centre - c * side);
        float k = 1f - Mathf.Exp(-dt / 0.6f);
        _hy = Mathf.Lerp(_hy, 0.25f * (bow + stern + stbd + port), k);
        _hPitch = Mathf.Lerp(_hPitch, -Mathf.Atan2(bow - stern, 2f * a) * Mathf.Rad2Deg, k);
        _hRoll = Mathf.Lerp(_hRoll, Mathf.Atan2(stbd - port, 2f * c) * Mathf.Rad2Deg, k);
        b.go.transform.SetPositionAndRotation(new Vector3(centre.x, _hy, centre.z), heading * Quaternion.Euler(_hPitch, 0f, _hRoll));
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
