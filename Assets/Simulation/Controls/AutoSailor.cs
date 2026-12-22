using UnityEngine;

/// <summary>
/// The automatic sailor of the speed test, the tack tests and the probes. One copy since 2026-12-08: before, each test
/// had its own, and their gains had drifted apart. Between manoeuvres it does what a sailor does:
/// - Steers for a course. Over the ground, a slow offset (CourseOffset) learns the leeway; a slow rudder trim learns the
///   weather helm; the rudder answers the heading error and damps the turn rate.
/// - Hikes against the heel error and the roll rate, plus a slowly built-up part that finds the hike the wind asks for,
///   and moves no faster than a person (HikeGains.rate).
/// - Depowers as the heel passes a limit, in Day's (2017) order: flatten the sail to 0.6, let the top twist off to 0.19,
///   then ease the sheet.
/// Every gain here is chosen, not measured. The tack comparison's grade moves by about 30 points between reasonable sets
/// of gains (docs/results-log.md, 2026-12-07), which is why they live in one place. Plain class: a test owns one, calls
/// Reset at the start of a run and the step methods every FixedUpdate. The tack itself (rudder, crossing, sheet through
/// the turn) stays in TackTest; Boat Controls' automatic sailor (H, T) uses the depowering and heel here with its own
/// hiking gains, which act through the keyboard's hike rate.
/// </summary>
public class AutoSailor
{
    /// <summary>How the sailor hikes. Hike is -1 to 1 (Sailor Pose); errors in degrees.</summary>
    [System.Serializable]
    public struct HikeGains
    {
        [Tooltip("Hike per degree of heel error.")] public float heel;
        [Tooltip("Hike per degree per second of roll rate (damps the roll).")] public float rollRate;
        [Tooltip("Hike built up per degree-second of heel error (finds the steady hike).")] public float integral;
        [Tooltip("Hike per second the sailor moves at most; infinity = jumps there.")] public float rate;

        /// <summary>The speed test's sailor (2026-12-07, chosen): gentle enough not to pump the roll when the sailor's push
        /// on the boat (Sailor Reaction) is on. The default everywhere.</summary>
        public static HikeGains Gentle => new HikeGains { heel = 0.015f, rollRate = 0.005f, integral = 0.02f, rate = 1.8f };
    }

    // ---------- depowering (Day 2017) ----------
    /// <summary>Depowering effort used to flatten the sail fully and then to twist it fully (degrees of sheet each).</summary>
    public const float FlattenEffort = 6f, TwistEffort = 6f;
    /// <summary>How fast the effort builds: degrees of sheet per degree of heel past the limit and second. Chosen. 1.2 until 2026-12-22: faster than
    /// the boat answers, so at 11 to 12 kn upwind it swung between 37 and 54° off the wind and was 0.15 kn slow.
    /// From 0.45 up a 15 kn beam reach still swings; at 0.3 the boat rounds up when it starts a 20 kn beam reach (docs/results-log.md).</summary>
    public const float DepowerGain = 0.4f;
    /// <summary>Twist the sailor lets the sail reach: Day's sailor in 15 kn.</summary>
    public const float AutoTwist = 0.19f;

    /// <summary>The order of depowering as the heel builds: flatten to SailWing.MinFlat, then twist to AutoTwist, then
    /// ease the sheet. 'effort' is 0 or more, in units of about a degree of sheet; returns the sheet ease in degrees.</summary>
    public static float Depower(SailWing wing, float effort)
    {
        wing.flat = Mathf.Lerp(1f, SailWing.MinFlat, effort / FlattenEffort);
        wing.twist = Mathf.Lerp(0f, AutoTwist, (effort - FlattenEffort) / TwistEffort);
        return Mathf.Max(0f, effort - FlattenEffort - TwistEffort);
    }

    /// <summary>Heel in degrees, + with the mast towards leeward. f: flat heading; windFrom: flat direction the wind comes from.</summary>
    public static float LeewardHeel(Vector3 hullUp, Vector3 f, Vector3 windFrom)
    {
        Vector3 lee = Vector3.Cross(Vector3.up, f).normalized;
        if (Vector3.Dot(lee, -windFrom) < 0f) lee = -lee;
        return Mathf.Asin(Mathf.Clamp(Vector3.Dot(hullUp, lee), -1f, 1f)) * Mathf.Rad2Deg;
    }

    // ---------- state ----------
    /// <summary>Heading offset from the course (degrees) that makes the track follow it: the learnt leeway.</summary>
    public float CourseOffset;
    /// <summary>Learnt steady rudder (degrees): the weather helm.</summary>
    public float RudderTrim;
    /// <summary>Slowly built-up hike.</summary>
    public float HikeSum;
    /// <summary>Depowering effort built up while the heel is past the limit (degrees of sheet, about).</summary>
    public float Ease;
    /// <summary>Roll rate (°/s, smoothed) of Hull Buoyancy's HeelDeg.</summary>
    public float HeelRate;
    float _heelPrev;

    /// <summary>Forgets everything learnt: at the start of a run or in a new wind.</summary>
    public void Reset(float heelDeg, float ease = 0f)
    {
        CourseOffset = RudderTrim = HikeSum = 0f; Ease = ease; ResetRoll(heelDeg);
    }

    /// <summary>Starts the roll rate afresh (it is a difference of heel between steps).</summary>
    public void ResetRoll(float heelDeg) { HeelRate = 0f; _heelPrev = heelDeg; }

    /// <summary>Call every step before Hike: follows the roll rate.</summary>
    public void TrackRoll(float heelDeg, float dt)
    {
        HeelRate = Mathf.Lerp(HeelRate, (heelDeg - _heelPrev) / dt, 0.2f);
        _heelPrev = heelDeg;
    }

    /// <summary>The rudder angle (degrees) to sail 'course'. f: flat heading, v: flat velocity, yawRad: turn rate (rad/s,
    /// Rigidbody angularVelocity.y).
    /// overGround: learn the leeway, so the track (not the bow) follows the course. trimLimit bounds the learnt helm.</summary>
    public float Steer(Vector3 f, Vector3 v, Vector3 course, float yawRad, float dt, bool overGround,
                       float limit = 20f, float trimLimit = 12f, float damping = 0.05f)
    {
        if (overGround)
        {
            float off = Vector3.SignedAngle(v, course, Vector3.up);
            if (v.magnitude > 0.8f && Mathf.Abs(off) < 15f) CourseOffset = Mathf.Clamp(CourseOffset + 0.4f * off * dt, -20f, 20f);   // not during a turn
            course = Quaternion.AngleAxis(CourseOffset, Vector3.up) * course;
        }
        float err = Vector3.SignedAngle(f, course, Vector3.up);
        if (Mathf.Abs(err) < 15f) RudderTrim = Mathf.Clamp(RudderTrim + 0.5f * err * dt, -trimLimit, trimLimit);
        return Mathf.Clamp(0.8f * err + RudderTrim - damping * yawRad * Mathf.Rad2Deg, -limit, limit);
    }

    /// <summary>The new hike for a heel error (degrees; Hull Buoyancy's HeelDeg sign, minus the heel to hold).</summary>
    public float Hike(float hike, float heelError, float dt, HikeGains g)
    {
        HikeSum = Mathf.Clamp(HikeSum - g.integral * heelError * dt, -1f, 1f);
        float want = Mathf.Clamp(-g.heel * heelError - g.rollRate * HeelRate + HikeSum, -1f, 1f);
        return float.IsInfinity(g.rate) ? want : Mathf.MoveTowards(hike, want, g.rate * dt);
    }

    /// <summary>Builds up the depowering effort while the leeward heel is past 'limit' and lets it off below; returns it.</summary>
    public float EaseFor(float heel, float limit, float dt, float max, float gain = DepowerGain)
    {
        Ease = Mathf.Clamp(Ease + gain * (heel - limit) * dt, 0f, max);
        return Ease;
    }

    /// <summary>Extra sheet (degrees) eased at once when the heel runs more than 6° past the limit.</summary>
    public static float Overshoot(float heel, float limit) => Mathf.Max(0f, heel - limit - 6f);
}
