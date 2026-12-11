using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Chase camera for the boat that keeps several points in view at once and leads the boat's motion.
///
/// How it works, every frame:
///  1. Direction. The camera swings round to sit BEHIND the boat. The direction it aims for is the bow (the hull's
///     forward axis, flattened), mixed a little with the course over ground (the velocity, which includes leeway)
///     when the boat moves forward, plus a lead into a turn (the current rate of turn x Turn Lead Seconds). It
///     follows that direction with a lag (Yaw Lag), so tacks and gybes are a smooth pan, not a snap.
///     (The earlier camera never turned behind the boat on its own: it only looked at a point 0.5 s ahead, which
///     at dinghy speeds is about 2 m and barely moved it, so after a tack it stayed beside or in front of the boat.)
///  2. Look point. A weighted mean of: the boat, a point ahead of the boat (Look Ahead: metres from seconds of
///     travel), the Extra Targets (e.g. the mast top) and any targets added while playing (AddTarget: a buoy,
///     another boat). Targets fade in and out over Fade Time, so the view pans instead of jumping. The look
///     point is kept relative to the boat, so it does not trail behind when the boat moves; only its changes
///     are smoothed. Up and down motion of the boat in waves is smoothed separately (Vertical Lag).
///  3. Distance. At least Distance (closer when slow: Slow Zoom In), and further if needed so that every
///     framed point stays inside Frame Fill of the screen. Capped at Max Distance.
///  4. Nearby marks. Buoys, start pins and the goal from the LevelLoader that are within Mark Range and roughly
///     ahead (Mark Angle) are added as targets automatically, and fade out again once passed.
///
/// Mouse: hold the right button and drag to look around (springs back when released), scroll to zoom.
/// </summary>
[AddComponentMenu("Sailing/Main Camera")]
[RequireComponent(typeof(Camera))]
public class MainCamera : MonoBehaviour
{
    public static MainCamera instance;

    [Header("What to follow")]
    [Tooltip("The boat's Rigidbody. Found automatically (the hull with HullBuoyancy) if left empty.")]
    [SerializeField] private Rigidbody mainTarget;
    [Tooltip("Pull of the boat itself on the look point, against the other points.")]
    [SerializeField] [Min(0f)] private float mainTargetWeight = 1f;
    [Tooltip("Extra points kept in view (e.g. the top of the mast). More can be added while playing with AddTarget().")]
    [SerializeField] private Transform[] extraTargets;
    [Tooltip("Pull of each extra target on the look point.")]
    [SerializeField] [Min(0f)] private float extraTargetWeight = 1f;
    [Tooltip("Seconds a target added or removed while playing takes to fade in or out.")]
    [SerializeField] [Min(0.01f)] private float fadeTime = 1f;

    [Header("Direction (camera swings behind the boat)")]
    [Tooltip("Seconds the camera takes to swing round behind the boat after a turn. Lower = follows the bow more tightly.")]
    [SerializeField] [Range(0.1f, 3f)] private float yawLag = 0.8f;
    [Tooltip("Share of the direction taken from the course over ground (velocity, includes leeway) instead of the bow. " +
             "Only used while the boat moves forward, so drifting sideways or backwards does not swing the camera.")]
    [SerializeField] [Range(0f, 1f)] private float courseBlend = 0.3f;
    [Tooltip("The camera turns ahead of the boat by this many seconds of the current rate of turn, so in a tack it is " +
             "already looking where the bow is going.")]
    [SerializeField] [Range(0f, 2f)] private float turnLeadSeconds = 0.6f;
    [Tooltip("Largest turn lead in degrees.")]
    [SerializeField] [Range(0f, 90f)] private float maxTurnLead = 35f;

    [Header("Look ahead")]
    [Tooltip("The look-ahead point runs this many seconds of travel ahead of the boat.")]
    [SerializeField] [Min(0f)] private float lookAheadTime = 1.5f;
    [Tooltip("Look-ahead distance in metres when the boat is standing still.")]
    [SerializeField] [Min(0f)] private float lookAheadMin = 2f;
    [Tooltip("Longest look-ahead distance in metres.")]
    [SerializeField] [Min(0f)] private float lookAheadMax = 10f;
    [Tooltip("Pull of the look-ahead point on the look point.")]
    [SerializeField] [Min(0f)] private float lookAheadWeight = 1f;

    [Header("Distance")]
    [Tooltip("Normal distance from the camera to the look point (m).")]
    [FormerlySerializedAs("horizontalDefault")]
    [SerializeField] [Min(1f)] private float distance = 11f;
    [Tooltip("How far the camera looks down (degrees).")]
    [SerializeField] [Range(-10f, 60f)] private float pitch = 12f;
    [Tooltip("The camera never goes lower than this above the boat (m), so it stays out of the water.")]
    [SerializeField] [Min(0f)] private float minHeight = 1.2f;
    [Tooltip("Share by which the distance shrinks when the boat stands still (0 = never).")]
    [FormerlySerializedAs("relaxZoom")]
    [SerializeField] [Range(0f, 0.8f)] private float slowZoomIn = 0.1f;
    [Tooltip("Boat speed (m/s) at which the slow zoom-in has gone.")]
    [SerializeField] [Min(0.1f)] private float fullSpeed = 4f;
    [Tooltip("Framed points are kept inside this share of the screen (from the centre to the edge).")]
    [SerializeField] [Range(0.3f, 1f)] private float frameFill = 0.75f;
    [Tooltip("The camera never pulls back further than this to fit the targets (m).")]
    [SerializeField] [Min(1f)] private float maxDistance = 40f;

    [Header("Smoothing (seconds; lower = snappier)")]
    [Tooltip("Smoothing of changes of the look point relative to the boat (heel, look-ahead, targets).")]
    [SerializeField] [Range(0.02f, 2f)] private float lookLag = 0.3f;
    [Tooltip("Smoothing of the boat's up and down motion in waves.")]
    [SerializeField] [Range(0.02f, 3f)] private float verticalLag = 0.6f;
    [Tooltip("Smoothing of the distance when pulling back; moving in again takes twice as long.")]
    [SerializeField] [Range(0.02f, 3f)] private float distanceLag = 0.5f;
    [Tooltip("A boat jump larger than this in one frame (m), e.g. a test moving it, snaps the camera instead of gliding.")]
    [SerializeField] [Min(1f)] private float snapDistance = 20f;

    [Header("Nearby marks (from the LevelLoader)")]
    [SerializeField] private bool frameNearbyMarks = true;
    [Tooltip("Marks within this distance of the boat (m) are kept in view.")]
    [SerializeField] [Min(1f)] private float markRange = 35f;
    [Tooltip("...and only if they are within this angle of the boat's direction (degrees), i.e. roughly ahead.")]
    [SerializeField] [Range(0f, 180f)] private float markAngle = 60f;
    [Tooltip("Pull of a mark on the look point.")]
    [SerializeField] [Min(0f)] private float markWeight = 0.5f;

    [Header("Mouse")]
    [Tooltip("Degrees of look-around per pixel of mouse movement (right button held).")]
    [SerializeField] [Min(0f)] private float orbitSensitivity = 0.2f;
    [Tooltip("Seconds the view takes to return behind the boat after the right button is released.")]
    [SerializeField] [Range(0.05f, 5f)] private float orbitReturnLag = 1f;
    [Tooltip("Off: the look-around angle stays where you leave it.")]
    [SerializeField] private bool orbitSpringsBack = true;

    public Camera Camera { get; private set; }

    private class Target
    {
        public Transform transform;
        public Vector3 lastPosition;
        public float weight;
        public float fade;        // 0..1, eased in and out
        public bool frame;        // keep it on screen (not only pull the look point)
        public bool removing;
        public bool auto;         // added by the nearby-marks logic
        public bool fromInspector;
    }

    private readonly List<Target> _targets = new List<Target>();
    private readonly List<Vector4> _rel = new List<Vector4>();   // framed points relative to the boat (xyz) and their fade (w)
    private readonly List<Transform> _marks = new List<Transform>();
    private readonly List<string> _boatParts = new List<string>();   // names of the extra targets on the boat followed

    private Vector3 _bowFlat = Vector3.forward;
    private float _yaw, _yawVel, _yawRate;
    private float _boatY, _boatYVel;
    private Vector3 _lookOffset, _lookOffsetVel;
    private float _dist, _distVel;
    private float _zoom = 1f;
    private float _orbitYaw, _orbitYawVel, _orbitPitch, _orbitPitchVel;
    private Vector3 _lastBoatPos;
    private bool _snapPending = true;
    private LevelLoader _level;
    private float _markTimer;

    // ------------------------------------------------------------------ public API

    /// <summary>The scroll wheel's zoom: the camera distance × this (0.4 to 3). Tests set it for a boat of another size.</summary>
    public float Zoom { get => _zoom; set => _zoom = Mathf.Clamp(value, 0.4f, 3f); }

    /// <summary>Keep this transform in view too (e.g. a buoy). It fades in. Weight = its pull on the look point;
    /// frame = false only pulls the look point without widening the shot. Adding it again updates the settings.</summary>
    public void AddTarget(Transform target, float weight = 1f, bool frame = true) => Add(target, weight, frame, false);

    /// <summary>Stop keeping it in view: it fades out. Safe to call with a target that is about to be destroyed
    /// (the camera keeps its last position while it fades).</summary>
    public void RemoveTarget(Transform target)
    {
        var t = Find(target);
        if (t != null) t.removing = true;
    }

    /// <summary>Put the camera straight behind the boat without gliding (e.g. after moving the boat).</summary>
    public void Snap() => _snapPending = true;

    /// <summary>The body the camera follows (a test can point it at another hull, the start menu at another boat);
    /// setting it snaps the camera. The Inspector's extra targets on the old boat (its mast top) move to the parts of the
    /// same name on the new one, or drop out if it has none, and come back when the boat is followed again.</summary>
    public Rigidbody MainTarget
    {
        get => mainTarget;
        set { Retarget(value); _snapPending = true; }
    }

    private void Retarget(Rigidbody next)
    {
        Rigidbody old = mainTarget;
        mainTarget = next;
        if (old == next) return;
        for (int i = _targets.Count - 1; i >= 0; i--)
        {
            var t = _targets[i];
            if (t.fromInspector && (t.transform == null || (old != null && t.transform.IsChildOf(old.transform))))
                _targets.RemoveAt(i);
        }
        if (next == null) return;
        foreach (string part in _boatParts)
        {
            var t = FindPart(next.transform, part);
            if (t == null) continue;
            Add(t, extraTargetWeight, true, false);
            var added = Find(t);
            added.fade = 1f;
            added.fromInspector = true;
        }
    }

    private static Transform FindPart(Transform root, string name)
    {
        if (root.name == name) return root;
        foreach (Transform c in root)
        {
            var t = FindPart(c, name);
            if (t != null) return t;
        }
        return null;
    }

    // ------------------------------------------------------------------ setup

    private void Awake()
    {
        instance = this;
        Camera = GetComponent<Camera>();

        // Graphics: the PC renderer has MSAA off and the camera AA was None, so thin rigging and sail edges
        // aliased. SMAA is a cheap post-process AA that works with the post-processing stack.
        var urpData = GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        if (urpData != null)
        {
            urpData.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            urpData.antialiasingQuality = UnityEngine.Rendering.Universal.AntialiasingQuality.High;
        }

        if (mainTarget == null)
        {
            var hull = FindAnyObjectByType<HullBuoyancy>();
            if (hull != null) mainTarget = hull.GetComponent<Rigidbody>();
        }
        if (mainTarget == null)
        {
            Debug.LogError("MainCamera: no Main Target (Rigidbody) set and no boat found.", this);
            enabled = false;
            return;
        }

        if (extraTargets != null)
            foreach (var t in extraTargets)
                if (t != null && t != mainTarget.transform)
                {
                    if (t.IsChildOf(mainTarget.transform)) _boatParts.Add(t.name);
                    Add(t, extraTargetWeight, true, false);
                    var added = Find(t);
                    added.fade = 1f;
                    added.fromInspector = true;
                }
        _dist = distance;
    }

    // ------------------------------------------------------------------ every frame

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || mainTarget == null) return;

        Transform boat = mainTarget.transform;
        Vector3 boatPos = boat.position;   // interpolated transform, not the Rigidbody's physics-step position
        if ((boatPos - _lastBoatPos).sqrMagnitude > snapDistance * snapDistance) _snapPending = true;
        _lastBoatPos = boatPos;

        ReadMouse(dt);

        // 1. direction: behind the bow, with some course over ground and a lead into turns
        float chaseYaw = ChaseYaw(boat, dt, out float forwardSpeed);
        if (_snapPending) { _yaw = chaseYaw; _yawVel = 0f; }
        else _yaw = Mathf.SmoothDampAngle(_yaw, chaseYaw, ref _yawVel, yawLag);

        if (frameNearbyMarks) UpdateMarks(boatPos, chaseYaw, dt);
        UpdateTargets(dt);

        // 2. look point, relative to the boat
        Vector3 leadDir = Quaternion.Euler(0f, chaseYaw, 0f) * Vector3.forward;
        float lead = Mathf.Clamp(lookAheadMin + Mathf.Max(0f, forwardSpeed) * lookAheadTime, 0f, lookAheadMax);

        _rel.Clear();
        Vector3 sum = Vector3.zero;
        float wSum = 0f;
        void Point(Vector3 rel, float weight, float fade, bool frame)
        {
            sum += rel * (weight * fade);
            wSum += weight * fade;
            if (frame && fade > 0f) _rel.Add(new Vector4(rel.x, rel.y, rel.z, fade));
        }
        Point(Vector3.zero, mainTargetWeight, 1f, true);
        Point(leadDir * lead, lookAheadWeight, 1f, true);
        foreach (var t in _targets)
        {
            if (t.fromInspector) t.weight = extraTargetWeight;   // live Inspector edits
            Point(t.lastPosition - boatPos, t.weight, Ease(t.fade), t.frame);
        }
        Vector3 rawOffset = wSum > 1e-5f ? sum / wSum : Vector3.zero;

        if (_snapPending)
        {
            _lookOffset = rawOffset; _lookOffsetVel = Vector3.zero;
            _boatY = boatPos.y; _boatYVel = 0f;
        }
        else
        {
            _lookOffset = Vector3.SmoothDamp(_lookOffset, rawOffset, ref _lookOffsetVel, lookLag);
            _boatY = Mathf.SmoothDamp(_boatY, boatPos.y, ref _boatYVel, verticalLag);
        }
        Vector3 look = new Vector3(boatPos.x, _boatY, boatPos.z) + _lookOffset;

        // 3. distance: the normal one, or further if a framed point would leave the screen
        Quaternion rot = Quaternion.Euler(Mathf.Clamp(pitch + _orbitPitch, -30f, 85f), _yaw + _orbitYaw, 0f);
        float speed01 = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / fullSpeed);
        float wanted = distance * _zoom * (1f - slowZoomIn * (1f - speed01));
        float tanV = Mathf.Tan(Camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * frameFill;
        float tanH = tanV * Camera.aspect;
        Quaternion inv = Quaternion.Inverse(rot);
        foreach (var p in _rel)
        {
            // fading targets are drawn towards the look point, so the shot widens and narrows gradually
            Vector3 local = inv * (((Vector3)p - _lookOffset) * p.w);
            wanted = Mathf.Max(wanted, Mathf.Abs(local.x) / tanH - local.z, Mathf.Abs(local.y) / tanV - local.z);
        }
        wanted = Mathf.Min(wanted, maxDistance);
        if (_snapPending) { _dist = wanted; _distVel = 0f; }
        else _dist = Mathf.SmoothDamp(_dist, wanted, ref _distVel, wanted > _dist ? distanceLag : distanceLag * 2f);

        // 4. place the camera, keeping it above the water
        Vector3 pos = look - rot * Vector3.forward * _dist;
        float floor = _boatY + minHeight;
        if (pos.y < floor)
        {
            pos.y = floor;
            rot = Quaternion.LookRotation(look - pos);
        }
        transform.SetPositionAndRotation(pos, rot);

        Debug.DrawLine(boatPos, boatPos + leadDir * lead, Color.red);
        Debug.DrawLine(boatPos, look, Color.yellow);
        _snapPending = false;
    }

    // Yaw (degrees about up) the camera should sit behind.
    private float ChaseYaw(Transform boat, float dt, out float forwardSpeed)
    {
        Vector3 bow = boat.forward; bow.y = 0f;
        if (bow.sqrMagnitude > 1e-4f) _bowFlat = bow.normalized;   // keep the last good one if the bow points up/down
        float heading = Yaw(_bowFlat);

        // course over ground, only while moving forward (drifting sideways or in irons must not swing the camera)
        Vector3 v = mainTarget.linearVelocity; v.y = 0f;
        forwardSpeed = Vector3.Dot(v, _bowFlat);
        float w = courseBlend * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1.5f, forwardSpeed));
        if (w > 0f) heading += Mathf.DeltaAngle(heading, Yaw(v)) * w;

        // lead into turns: the rate of turn, smoothed over about 0.3 s so wave yawing does not shake it
        float rate = mainTarget.angularVelocity.y * Mathf.Rad2Deg;
        _yawRate = _snapPending ? 0f : Mathf.Lerp(_yawRate, rate, 1f - Mathf.Exp(-dt / 0.3f));
        heading += Mathf.Clamp(_yawRate * turnLeadSeconds, -maxTurnLead, maxTurnLead);
        return heading;
    }

    private static float Yaw(Vector3 dir) => Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
    private static float Ease(float x) => x * x * (3f - 2f * x);

    private void UpdateTargets(float dt)
    {
        for (int i = _targets.Count - 1; i >= 0; i--)
        {
            var t = _targets[i];
            if (t.transform == null) t.removing = true;   // destroyed: fade out at its last position
            else t.lastPosition = t.transform.position;
            t.fade = Mathf.MoveTowards(t.fade, t.removing ? 0f : 1f, dt / fadeTime);
            if (t.removing && t.fade <= 0f) _targets.RemoveAt(i);
        }
    }

    private void UpdateMarks(Vector3 boatPos, float chaseYaw, float dt)
    {
        _markTimer -= dt;
        if (_markTimer > 0f) return;
        _markTimer = 0.25f;
        if (_level == null)
        {
            _level = FindAnyObjectByType<LevelLoader>();
            if (_level == null) { _markTimer = 2f; return; }
        }

        _marks.Clear();
        foreach (var b in _level.Buoys) if (b != null) _marks.Add(b);
        if (_level.StartPinA != null) _marks.Add(_level.StartPinA);
        if (_level.StartPinB != null) _marks.Add(_level.StartPinB);
        if (_level.Goal != null) _marks.Add(_level.Goal);

        Vector3 ahead = Quaternion.Euler(0f, chaseYaw, 0f) * Vector3.forward;
        foreach (var m in _marks)
        {
            var existing = Find(m);
            if (existing != null && !existing.auto) continue;   // added by hand: leave it alone
            bool shown = existing != null && !existing.removing;

            Vector3 d = m.position - boatPos; d.y = 0f;
            float dist = d.magnitude;
            float angle = dist > 0.01f ? Vector3.Angle(ahead, d) : 0f;
            // a little hysteresis so a mark on the edge does not flicker in and out
            bool want = shown ? dist < markRange * 1.15f && angle < markAngle + 15f
                              : dist < markRange && angle < markAngle;
            if (want && !shown) Add(m, markWeight, true, true);
            else if (!want && shown) existing.removing = true;
        }
    }

    private void Add(Transform target, float weight, bool frame, bool auto)
    {
        if (target == null || (mainTarget != null && target == mainTarget.transform)) return;
        var t = Find(target);
        if (t == null)
        {
            t = new Target { transform = target, lastPosition = target.position };
            _targets.Add(t);
        }
        t.weight = weight;
        t.frame = frame;
        t.removing = false;
        t.auto = auto;
    }

    private Target Find(Transform target)
    {
        foreach (var t in _targets) if (t.transform == target) return t;
        return null;
    }

    private void ReadMouse(float dt)
    {
        bool held;
        Vector2 delta;
        float scroll;
#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        if (mouse == null) return;
        held = mouse.rightButton.isPressed;
        delta = mouse.delta.ReadValue();
        scroll = mouse.scroll.ReadValue().y;
#else
        held = Input.GetMouseButton(1);
        delta = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 20f;
        scroll = Input.mouseScrollDelta.y;
#endif
        if (held)
        {
            _orbitYaw += delta.x * orbitSensitivity;
            _orbitPitch = Mathf.Clamp(_orbitPitch - delta.y * orbitSensitivity, -pitch - 20f, 80f - pitch);
            _orbitYawVel = _orbitPitchVel = 0f;
        }
        else if (orbitSpringsBack)
        {
            _orbitYaw = Mathf.SmoothDampAngle(_orbitYaw, 0f, ref _orbitYawVel, orbitReturnLag);
            _orbitPitch = Mathf.SmoothDamp(_orbitPitch, 0f, ref _orbitPitchVel, orbitReturnLag);
        }

        // scroll wheels and trackpads report very different sizes, so zoom by a fixed step per frame of scrolling
        if (scroll > 0f) _zoom /= 1.06f;
        else if (scroll < 0f) _zoom *= 1.06f;
        _zoom = Mathf.Clamp(_zoom, 0.4f, 3f);
    }

    private void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying) return;
        Gizmos.color = Color.cyan;
        foreach (var t in _targets) Gizmos.DrawWireSphere(t.lastPosition, 0.3f + 0.7f * t.fade);
    }
}
