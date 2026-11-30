using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Keyboard / gamepad controls for testing:
///   W / S (or left stick up/down)        hike toward the + side / the - side -> SailorPose.hike (-1..1)
///                                        0 = ducked in the middle; holding S past 0 carries the sailor
///                                        over (mirrored) to the other side
///   D / A (or right / left trigger)      ease / trim the sheet -> BoomRig.sheetMaxAngle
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
    public Key hikeOutKey = Key.W;
    public Key hikeInKey = Key.S;
#endif
    [Tooltip("Hike change per second while a key is held.")]
    [Min(0f)] public float hikeSpeed = 0.7f;

    [Header("Mainsheet")]
#if ENABLE_INPUT_SYSTEM
    public Key easeKey = Key.D;
    public Key trimKey = Key.A;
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

    [Header("Readout")]
    public bool showReadout = true;

    float _hike;
    FoilForces _foils;
    HullBuoyancy _buoy;

    void Awake()
    {
        if (rig == null) rig = GetComponentInChildren<BoomRig>(true);
        if (sailor == null) sailor = GetComponentInChildren<SailorPose>(true);
        if (sailor != null) _hike = sailor.hike;
        _foils = GetComponent<FoilForces>();
    }

    void Update()
    {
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
            if (Mathf.Abs(y) > 0.15f) hikeIn += y;
            sheetIn += pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
            float x = pad.leftStick.ReadValue().x;
            if (Mathf.Abs(x) > 0.15f) steerIn += x;
        }
#else
        hikeIn = Input.GetAxisRaw("Vertical");
        sheetIn = Input.GetAxisRaw("Horizontal");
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

    void OnGUI()
    {
        if (!showReadout) return;
        var r = new Rect(10, 10, 260, _foils != null ? 102 : 66);
        GUI.Box(r, GUIContent.none);
        GUI.Label(new Rect(18, 14, 250, 20), $"Hike  {(sailor != null ? sailor.hike : 0f):+0.00;-0.00;0.00}   (W + / S -)");
        GUI.Label(new Rect(18, 32, 250, 20), $"Sheet {(rig != null ? rig.sheetMaxAngle : 0f):F0}°   (D ease / A trim)");
        if (_buoy == null) _buoy = GetComponent<HullBuoyancy>();
        if (_buoy != null) GUI.Label(new Rect(18, 50, 250, 20), $"Heel  {_buoy.HeelDeg:F1}°   Pitch {_buoy.PitchDeg:F1}°");
        if (_foils != null)
        {
            GUI.Label(new Rect(18, 68, 250, 20), $"Rudder {_foils.rudderAngle:F0}°   (← / →)");
            GUI.Label(new Rect(18, 86, 250, 20), $"Speed {_foils.SpeedKnots:F1} kn   Leeway {_foils.LeewayDeg:F0}°");
        }
    }
}
