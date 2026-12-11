using UnityEngine;

/// <summary>
/// Keeps the boat on its spot while the start menu shows it: a spring and damper on its position across the water and
/// one on its heading, which is kept head to wind so the sail luffs and the boat stays upright. Heave, pitch and roll
/// stay free, so it rides the waves. These are forces added like any force script's (before AddedMass, which solves
/// on their sum), not Rigidbody constraints, so the Rigidbody check sees no hidden force. Added and removed by the menu.
/// Gains (chosen): natural period about 4 s on 2.5 times the boat's own mass and inertia, so the real boat with its
/// added mass of water is about critically damped.
/// </summary>
[DefaultExecutionOrder(9000)]
[AddComponentMenu("")]
public class MenuBoatHold : MonoBehaviour
{
    public Vector3 spot;
    const float Period = 4f, MassFactor = 2.5f;
    Rigidbody _rb;

    void Awake() => _rb = GetComponent<Rigidbody>();

    /// <summary>Heading (degrees about +y, 0 = +z) that points the bow into the wind; the boat's own if there is none.</summary>
    public static float HeadToWind(float fallback)
    {
        var w = WeatherController.Instance;
        if (w == null || w.windSpeed < 0.1f) return fallback;
        float d = w.windDirection * Mathf.Deg2Rad;   // blows towards (cos d, sin d) in (x, z)
        return Mathf.Atan2(-Mathf.Cos(d), -Mathf.Sin(d)) * Mathf.Rad2Deg;
    }

    void FixedUpdate()
    {
        if (_rb == null || _rb.isKinematic) return;
        float wn = 2f * Mathf.PI / Period;
        float m = MassFactor * _rb.mass;
        Vector3 off = _rb.position - spot; off.y = 0f;
        Vector3 v = _rb.linearVelocity; v.y = 0f;
        _rb.AddForce(-m * wn * wn * off - 2f * m * wn * v);

        // the inertia about the vertical, from the principal moments
        Quaternion frame = _rb.rotation * _rb.inertiaTensorRotation;
        Vector3 up = Quaternion.Inverse(frame) * Vector3.up, I = _rb.inertiaTensor;
        float iz = MassFactor * (I.x * up.x * up.x + I.y * up.y * up.y + I.z * up.z * up.z);
        Vector3 bow = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        float yaw = Mathf.Atan2(bow.x, bow.z) * Mathf.Rad2Deg;
        float err = Mathf.DeltaAngle(yaw, HeadToWind(yaw)) * Mathf.Deg2Rad;
        float rate = Vector3.Dot(_rb.angularVelocity, Vector3.up);
        _rb.AddTorque(Vector3.up * (iz * wn * wn * err - 2f * iz * wn * rate));
    }
}
