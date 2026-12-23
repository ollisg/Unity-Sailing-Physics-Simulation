using UnityEngine;

/// <summary>
/// The "real" weather of the scene. Put it on an empty GameObject and change it from the
/// Inspector or from code (SetWind). The ocean (GerstnerWaveController) never jumps to these
/// values: it chases them over time, so a wind change builds up and dies down like a real sea.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Weather Controller")]
public class WeatherController : MonoBehaviour
{
    /// <summary>The active weather controller in the scene (null if there is none).</summary>
    public static WeatherController Instance { get; private set; }

    [Tooltip("Wind speed, the same at every height (the boat and sail meet all of it). Shown here in knots; the code and the " +
             "physics use metres per second.\n~6 light breeze, ~12 moderate (good dinghy sailing), ~20 strong, ~30 near gale.")]
    [Knots] public float windSpeed = 10f * Physical.Knot;

    [Tooltip("Direction the wind blows towards, in degrees (0 = +X axis, 90 = +Z axis). " +
             "Same convention as the waves.")]
    [Range(0f, 360f)] public float windDirection = 0f;

    [Header("Gusts and shifts (free sail, G)")]
    [Tooltip("How far gusts and lulls take the wind speed from the set wind, at most, as a share of it (chosen).")]
    [Range(0f, 0.5f)] public float gustShare = 0.25f;
    [Tooltip("How far the wind direction swings to either side of the set wind, at most, in degrees (chosen).")]
    [Range(0f, 30f)] public float shiftDegrees = 10f;

    /// <summary>0 = the set wind, steady; 1 = full gusts and shifts. Only the boat's controls raise it (BoatControls.gusts),
    /// and they put it back when a test switches them off, so every test meets a steady wind. Gusts change the wind with
    /// time only, the same over the whole water; windSpeed and windDirection stay the mean that the sea follows.</summary>
    [System.NonSerialized] public float gustLevel;
    float _seed;
    /// <summary>The same gusts every time, for a diagnostic run (SpeedTest, -speedopt gust=).</summary>
    public void SetGustSeed(float seed) => _seed = seed;

    public float WindSpeed => windSpeed;
    public float WindDirection => windDirection;

    /// <summary>The wind speed at this moment (m/s), gusts and lulls included.</summary>
    public float SpeedNow => gustLevel <= 0f ? windSpeed : windSpeed * (1f + gustLevel * gustShare * Wander(35f, 9f, _seed));
    /// <summary>The direction the wind blows towards at this moment (degrees), shifts included.</summary>
    public float DirectionNow => gustLevel <= 0f ? windDirection : windDirection + gustLevel * shiftDegrees * Wander(150f, 40f, _seed + 17.3f);

    // smooth noise between -1 and 1: a slow swing and a quicker, smaller one (their periods in seconds, chosen)
    // Unity's Perlin noise averages 0.69 / 1.483 = 0.465, not 0.5 (its scaling; checked against an offline copy): with 0.5 the gusts
    // averaged 2.8 % under the set wind and the shifts 1.1° to one side (before 2026-12-22)
    const float NoiseMean = 0.69f / 1.483f;
    static float Wander(float slow, float quick, float seed)
    {
        float t = Time.time;
        float n = 1.5f * (Mathf.PerlinNoise(t / slow, seed) - NoiseMean) + 0.5f * (Mathf.PerlinNoise(t / quick, seed + 5.7f) - NoiseMean);
        return Mathf.Clamp(1.6f * n, -1f, 1f);
    }

    /// <summary>The wind now as a world-space vector (metres per second, Y = 0), the same at every height.</summary>
    public Vector3 WindVector
    {
        get
        {
            float r = DirectionNow * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(r), 0f, Mathf.Sin(r)) * SpeedNow;
        }
    }

    /// <summary>Sets the real wind. The sea follows it gradually.</summary>
    public void SetWind(float speed, float directionDegrees)
    {
        windSpeed = Mathf.Max(0f, speed);
        windDirection = Mathf.Repeat(directionDegrees, 360f);
    }

    void OnEnable()
    {
        Instance = this;
        _seed = (System.Environment.TickCount & 1023) * 0.137f;   // other gusts each time
    }

    void OnDisable()
    {
        if (Instance == this) Instance = null;
    }

    void OnValidate()
    {
        windSpeed = Mathf.Max(0f, windSpeed);
    }

    void OnDrawGizmos()
    {
        float r = windDirection * Mathf.Deg2Rad;
        Vector3 dir = new Vector3(Mathf.Cos(r), 0f, Mathf.Sin(r));
        Vector3 from = transform.position;
        Vector3 to = from + dir * (2f + windSpeed * 0.5f);

        Gizmos.color = new Color(0.4f, 0.8f, 1f);
        Gizmos.DrawLine(from, to);

        Vector3 side = Vector3.Cross(Vector3.up, dir);
        Gizmos.DrawLine(to, to - dir * 0.8f + side * 0.4f);
        Gizmos.DrawLine(to, to - dir * 0.8f - side * 0.4f);
    }
}
