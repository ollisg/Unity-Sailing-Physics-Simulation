using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// The start menu's hand: take the shown boat by its mast with the mouse and drag it about or lift it out of the water,
/// to see what the water does. The point taken follows the mouse in the upright plane facing the camera, pulled by a
/// spring and damper. The force is added at that point like any force script's (before AddedMass), so the boat swings,
/// heels and pitches about the hand as it would, and the water answers. The hold on the spot (MenuBoatHold) is off while
/// the boat is in the hand and comes back a moment after it is let go; the camera stands still meanwhile.
/// Gains and limits are chosen. Only boats that sail (the others are pictures with no physics).
/// </summary>
[DefaultExecutionOrder(9000)]
[AddComponentMenu("")]
public class MenuGrab : MonoBehaviour
{
    public MenuStage stage;

    const float Period = 0.8f;        // s, the hand's spring (critically damped)
    const float Strength = 3f;        // largest pull, times the boat's weight
    const float Calm = 1.2f;          // 1/s, damping of the boat's turning while held (a hand steadies it)
    const float Reach = 1.5f;         // how far sideways from where it was taken, in boat lengths
    const float Return = 2f;          // s after letting go before the menu holds the boat on its spot again

    Rigidbody _rb;                    // the boat in the hand
    MenuBoatHold _hold;
    Vector3 _local, _target, _from;
    Plane _plane;
    float _length, _comeBack;
    bool _hover;
    Vector3 _hoverAt;
    Texture2D _ring;
    GUIStyle _hint;

    public bool Holding => _rb != null;
    /// <summary>The mouse is near enough the mast to take it (the camera stops circling meanwhile).</summary>
    public bool Hovering => _hover;

    void Update()
    {
        if (_comeBack > 0f && (_comeBack -= Time.deltaTime) <= 0f && _hold != null) { _hold.enabled = true; _hold = null; }
        _hover = false;
        var cam = stage != null ? stage.Camera : null;
        if (cam == null || !ReadMouse(out Vector2 mouse, out bool pressed, out bool down)) { Release(); return; }

        if (_rb != null)
        {
            if (!down || stage.ShownBody != _rb) { Release(); return; }
            Ray ray = cam.ScreenPointToRay(mouse);
            if (_plane.Raycast(ray, out float d))
            {
                Vector3 t = ray.GetPoint(d);
                Vector3 off = t - _from; off.y = 0f;
                off = Vector3.ClampMagnitude(off, Reach * _length);
                _target = new Vector3(_from.x + off.x, t.y, _from.z + off.z);
            }
            return;
        }

        // over the panels the mouse belongs to the menu
        if (mouse.x < stage.coveredLeft * Screen.width || mouse.x > Screen.width || mouse.y < 0f || mouse.y > Screen.height) return;
        if (!stage.Mast(out Vector3 foot, out Vector3 head, out Rigidbody rb)) return;
        float best = 0.045f * Screen.height;   // how near the mast the mouse must be
        Vector3 at = default;
        const int Steps = 40;
        for (int i = 0; i <= Steps; i++)
        {
            Vector3 p = Vector3.Lerp(foot, head, i / (float)Steps);
            Vector3 s = cam.WorldToScreenPoint(p);
            if (s.z <= 0f) continue;
            float away = Vector2.Distance(new Vector2(s.x, s.y), mouse);
            if (away < best) { best = away; at = p; _hover = true; }
        }
        if (!_hover) return;
        _hoverAt = at;
        if (pressed) Take(cam, rb, at);
    }

    void Take(Camera cam, Rigidbody rb, Vector3 point)
    {
        if (_hold != null) _hold.enabled = true;   // a boat let go just before, not yet held again
        _rb = rb;
        _local = rb.transform.InverseTransformPoint(point);
        _from = _target = point;
        Vector3 facing = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
        _plane = new Plane(facing, point);
        _length = stage.ShownLength;
        _hold = rb.GetComponent<MenuBoatHold>();
        if (_hold != null) _hold.enabled = false;
        _comeBack = 0f;
    }

    /// <summary>Lets the boat go (it falls from where it is).</summary>
    public void Release()
    {
        if (_rb == null) return;
        _rb = null;
        if (_hold != null) _comeBack = Return;
    }

    void FixedUpdate()
    {
        if (_rb == null || _rb.isKinematic) return;
        Vector3 p = _rb.transform.TransformPoint(_local);
        float w = 2f * Mathf.PI / Period;
        Vector3 err = Vector3.ClampMagnitude(_target - p, 0.4f * _length);
        Vector3 want = w * w * err - 2f * w * _rb.GetPointVelocity(p);   // the acceleration asked of the point

        // force for that acceleration at this point: far from the centre of mass the boat gives way more easily than
        // its mass says (it turns), and a force sized by the mass there would shake it apart
        Vector3 r = p - _rb.worldCenterOfMass;
        Matrix4x4 give = Matrix4x4.identity;
        Quaternion frame = _rb.rotation * _rb.inertiaTensorRotation;
        for (int i = 0; i < 3; i++)
        {
            Vector3 e = Vector3.zero; e[i] = 1f;
            Vector3 t = Quaternion.Inverse(frame) * Vector3.Cross(r, e), I = _rb.inertiaTensor;
            Vector3 spin = frame * new Vector3(t.x / I.x, t.y / I.y, t.z / I.z);
            Vector3 a = e / _rb.mass + Vector3.Cross(spin, r);
            give.SetColumn(i, new Vector4(a.x, a.y, a.z, 0f));
        }
        Vector3 force = give.inverse.MultiplyVector(want);
        force = Vector3.ClampMagnitude(force, Strength * _rb.mass * Physics.gravity.magnitude);
        _rb.AddForceAtPosition(force, p);

        Vector3 turn = Quaternion.Inverse(frame) * _rb.angularVelocity;
        _rb.AddTorque(frame * Vector3.Scale(_rb.inertiaTensor, turn) * -Calm);
    }

    static bool ReadMouse(out Vector2 at, out bool pressed, out bool down)
    {
#if ENABLE_INPUT_SYSTEM
        var m = Mouse.current;
        if (m == null) { at = default; pressed = down = false; return false; }
        at = m.position.ReadValue(); pressed = m.leftButton.wasPressedThisFrame; down = m.leftButton.isPressed;
#else
        at = Input.mousePosition; pressed = Input.GetMouseButtonDown(0); down = Input.GetMouseButton(0);
#endif
        return true;
    }

    void OnGUI()
    {
        if (stage == null || stage.Camera == null || Event.current.type != EventType.Repaint) return;
        if (!stage.Mast(out _, out _, out _)) return;
        float scale = Mathf.Clamp(Screen.height / 720f, 0.75f, 2.5f);
        if (_hint == null) _hint = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
        _hint.fontSize = Mathf.RoundToInt(13f * scale);
        _hint.normal.textColor = new Color(1f, 1f, 1f, _hover || Holding ? 0.95f : 0.6f);
        float left = stage.coveredLeft * Screen.width;
        GUI.Label(new Rect(left, Screen.height - 58f * scale, Screen.width - left, 24f * scale),
                  Holding ? "Let go to drop the boat" : "Drag the mast to move or lift the boat", _hint);

        if (!_hover && !Holding) return;
        Vector3 s = stage.Camera.WorldToScreenPoint(Holding ? _rb.transform.TransformPoint(_local) : _hoverAt);
        if (s.z <= 0f) return;
        if (_ring == null) _ring = Ring();
        float d = 22f * scale;
        GUI.DrawTexture(new Rect(s.x - 0.5f * d, Screen.height - s.y - 0.5f * d, d, d), _ring);
    }

    static Texture2D Ring()
    {
        const int N = 32;
        var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float r = new Vector2((x + 0.5f) / N * 2f - 1f, (y + 0.5f) / N * 2f - 1f).magnitude;
                t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - Mathf.Abs(r - 0.78f) / 0.14f)));
            }
        t.Apply();
        return t;
    }

    void OnDestroy()
    {
        if (_ring != null) Destroy(_ring);
    }
}
