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

    [Tooltip("Wind speed at Reference Height (a weather forecast quotes it at 10 m). Shown here in knots; the code and the " +
             "physics use metres per second.\n~6 light breeze, ~12 moderate (good dinghy sailing), ~20 strong, ~30 near gale.")]
    [Knots] public float windSpeed = 6f;

    [Tooltip("Direction the wind blows towards, in degrees (0 = +X axis, 90 = +Z axis). " +
             "Same convention as the waves.")]
    [Range(0f, 360f)] public float windDirection = 0f;

    [Header("Wind over height")]
    [Tooltip("The water surface slows the air near it. On: Wind Speed holds at Reference Height and the sail, " +
             "which is much lower, gets less. Off: the same speed at every height (as in a wind tunnel).")]
    public bool windGradient = true;
    [Tooltip("Height above the water (m) at which Wind Speed is given. Forecasts and weather stations use 10 m.")]
    [Min(1f)] public float referenceHeight = 10f;
    [Tooltip("Roughness length of the water (m): how strongly the surface slows the wind. " +
             "About 0.0002 for open sea; larger (0.001 to 0.01) for choppy or sheltered water, which weakens the low wind more.")]
    [Range(0.00001f, 0.01f)] public float roughnessLength = 0.0002f;

    /// <summary>Below this height (m) the wind no longer falls off: the profile does not hold among the waves.</summary>
    public const float LowestHeight = 0.2f;

    public float WindSpeed => windSpeed;
    public float WindDirection => windDirection;

    /// <summary>
    /// Wind speed at a height above the water as a share of Wind Speed, from the logarithmic wind profile of a neutral
    /// atmosphere: u(z) / u(zref) = ln(z / z0) / ln(zref / z0). With the defaults: 0.87 at 2.5 m, 0.79 at 1 m.
    /// </summary>
    public float SpeedFactor(float heightAboveWater)
    {
        if (!windGradient) return 1f;
        return Mathf.Log(Mathf.Max(heightAboveWater, LowestHeight) / roughnessLength) / Mathf.Log(referenceHeight / roughnessLength);
    }

    /// <summary>Wind vector at a height above the water (m).</summary>
    public Vector3 WindAt(float heightAboveWater) => WindVector * SpeedFactor(heightAboveWater);

    /// <summary>Wind at Reference Height as a world-space vector (metres per second, Y = 0). Use WindAt for anything near the water.</summary>
    public Vector3 WindVector
    {
        get
        {
            float r = windDirection * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(r), 0f, Mathf.Sin(r)) * windSpeed;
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
