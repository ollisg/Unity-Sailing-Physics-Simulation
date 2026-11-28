using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Keyboard / gamepad controls for testing:
///   W / S (or left stick up/down)        hike out / sit in   -> SailorPose.hike (0..1)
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

    [Header("Readout")]
    public bool showReadout = true;

    float _hike;
    HullBuoyancy _buoy;

    void Awake()
    {
        if (rig == null) rig = GetComponentInChildren<BoomRig>(true);
        if (sailor == null) sailor = GetComponentInChildren<SailorPose>(true);
        if (sailor != null) _hike = sailor.hike;
    }

    void Update()
    {
        float hikeIn = 0f, sheetIn = 0f;
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb[hikeOutKey].isPressed) hikeIn += 1f;
            if (kb[hikeInKey].isPressed) hikeIn -= 1f;
            if (kb[easeKey].isPressed) sheetIn += 1f;
            if (kb[trimKey].isPressed) sheetIn -= 1f;
        }
        var pad = Gamepad.current;
        if (pad != null)
        {
            float y = pad.leftStick.ReadValue().y;
            if (Mathf.Abs(y) > 0.15f) hikeIn += y;
            sheetIn += pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
        }
#else
        hikeIn = Input.GetAxisRaw("Vertical");
        sheetIn = Input.GetAxisRaw("Horizontal");
#endif
        float dt = Time.deltaTime;
        if (sailor != null)
        {
            if (hikeIn != 0f) _hike = Mathf.Clamp01(_hike + Mathf.Clamp(hikeIn, -1f, 1f) * hikeSpeed * dt);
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
        var r = new Rect(10, 10, 260, 66);
        GUI.Box(r, GUIContent.none);
        GUI.Label(new Rect(18, 14, 250, 20), $"Hike  {(sailor != null ? sailor.hike : 0f):P0}   (W out / S in)");
        GUI.Label(new Rect(18, 32, 250, 20), $"Sheet {(rig != null ? rig.sheetMaxAngle : 0f):F0}°   (D ease / A trim)");
        if (_buoy == null) _buoy = GetComponent<HullBuoyancy>();
        if (_buoy != null) GUI.Label(new Rect(18, 50, 250, 20), $"Heel  {_buoy.HeelDeg:F1}°   Pitch {_buoy.PitchDeg:F1}°");
    }
}
