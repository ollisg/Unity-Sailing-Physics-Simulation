using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Keyboard / gamepad controls for testing:
/// The boat is on WASD, the sailor on the arrows.
///   A / D (triggers)                     rudder. It starts slowly (for small corrections), speeds up while the
///                                        key is held, and drifts slowly back to the middle when let go
///   W / S (right stick)                  ease / pull in the mainsheet (boom line) -> BoomRig.sheetMaxAngle
///   J / L (held)                         push the boom out to the left (-X) / right (+X) side by hand -> BoomRig.pushToDeg.
///                                        In irons, push it out on the side the wind comes from (backing the sail): the
///                                        boat goes backwards and its bow turns towards the boom. The sheet is eased to let it out
///   Left / Right arrow (left stick)      hike toward the + side / the - side -> SailorPose.hike (-1..1)
///                                        0 = ducked in the middle; holding Right past 0 carries the sailor
///                                        over (mirrored) to the other side. The sailor speeds up and brakes
///   Up / Down arrow (left stick)         move forward (towards the sail) / aft (towards the rudder)
///                                        -> SailorPose.foreAft (m from the starting spot)
///   H (north button)                     auto-sailor on / off: the sailor hikes and moves fore and aft by
///                                        themselves. Touching the arrows (or left stick) switches it off
///   R / F (d-pad up / down)              raise / lower the centreboard -> FoilForces.boardUp
///   E / Q (d-pad right / left)           flatten the sail / let it fill again -> SailWing.flat
///   C / Z (right / left shoulder)        let the top of the sail twist off / close it again -> SailWing.twist
///   T (west button)                      auto-trim on / off: Flat, Twist and the centreboard set themselves, as the
///                                        speed test's sailor sets them. Touching E / Q, C / Z or R / F switches it off
///   Wind dial (top right, mouse)         click or hold the left mouse button inside the circle: the
///                                        wind vector points from the centre to the mouse. Centre = calm,
///                                        edge = Max Wind Speed. Seen from above: right = +X, up = +Z.
/// Hiking moves the sailor's mass outboard (SailorMassModel + BoatMassModel), so with buoyancy
/// on, the boat heels to the other side. Moving fore or aft trims the boat and changes the hull's
/// drag (HullHydrodynamics). The sheet sets how far the boom may swing out.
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
    public Key hikePlusKey = Key.LeftArrow;
    public Key hikeMinusKey = Key.RightArrow;
#endif
    [Tooltip("Fastest the sailor moves across (hike units per second; 1 = from the middle to fully out).")]
    [Min(0f)] public float hikeMaxRate = 1.8f;
    [Tooltip("How quickly the sailor gets up to that speed while a key is held (per second²). A chosen value, for feel.")]
    [Min(0.1f)] public float hikeAcceleration = 6f;
    [Tooltip("How quickly the sailor stops after letting go, turning back, or nearing fully out (per second²). Chosen.")]
    [Min(0.1f)] public float hikeBraking = 8f;

    [Header("Moving fore and aft")]
#if ENABLE_INPUT_SYSTEM
    public Key seatForwardKey = Key.UpArrow;
    public Key seatAftKey = Key.DownArrow;
#endif
    [Tooltip("Metres per second while a key is held. The limits are on the sailor (Fore Aft Range).")]
    [Min(0f)] public float moveSpeed = 0.5f;

    [Header("Auto-sailor")]
    [Tooltip("The sailor hikes to hold the heel below and moves to the seat the towing tank found easiest for the speed. " +
             "Steering and sail trim stay with you.")]
    public bool autoSailor = true;
#if ENABLE_INPUT_SYSTEM
    public Key autoSailorKey = Key.H;
#endif
    [Tooltip("Heel to leeward the auto-sailor aims for (degrees). Chosen: a nearly flat boat.")]
    [Range(0f, 20f)] public float autoHeel = 5f;
    [Tooltip("On: when the bow goes through the wind the auto-sailor moves straight to the new side (its built-up hike is " +
             "mirrored). Off: it waits for the boat to heel on the new tack (before 2026-12-05).")]
    public bool crossOnTack = true;
    [Tooltip("With the boom out at least this far (degrees, chosen: off the wind) the side comes from the boom, not the " +
             "wind: the auto-sailor stays off the boom's side and crosses only when the boom does (a gybe). Dead downwind " +
             "the wind's side flips with every wobble of the heading, which made it cross back and forth.")]
    [Range(10f, 90f)] public float boomSideAngle = 30f;
    [Tooltip("Roll tack (2026-12-18, chosen, as TackTest's sailor): when you head up fast into a tack (bow within 50° of the wind, " +
             "turning towards it at Roll Turn Rate or more, sheet in) the auto-sailor stays out on the old side so the boat rolls " +
             "to windward, coming in as the roll passes Roll Heel; once the bow is through the wind it crosses and hikes hard to " +
             "bring the boat flat, which swings the rig through the air (up to 3 s). Off: it balances the boat all through.")]
    public bool rollTack = true;
    [Tooltip("Roll tack: windward heel (degrees) before head to wind at which the sailor starts coming in (full in at 10° more). Chosen.")]
    [Range(0f, 30f)] public float rollHeel = 10f;
    [Tooltip("Roll tack: turn rate towards the wind (degrees per second) that counts as starting a tack, with the rudder at Roll Rudder or more. Chosen.")]
    [Range(2f, 30f)] public float rollTurnRate = 8f;
    [Tooltip("Roll tack: rudder angle (degrees, either side) that counts as putting the helm over for a tack, so a wave that " +
             "swings the bow up does not start one. Chosen.")]
    [Range(5f, 35f)] public float rollRudder = 15f;
    [Tooltip("The auto-sailor never sits on the sail's side, whatever the heel asks: at low speed, hiking to leeward and " +
             "back rocked the boat (since 2026-12-16). The side is the boom's with the boom at least this far off the " +
             "centreline (degrees, chosen), else the wind's once it is clearly on one side; head to wind, either side.")]
    [Range(0f, 10f)] public float sailSideAngle = 2f;
    [Tooltip("How much of its normal reaction the auto-sailor keeps when the boat is (nearly) stopped (2026-12-17, chosen). " +
             "It scales both how fast the sailor moves across and how fast the slow, built-up part grows. 1 = no slow-down; " +
             "0.1 = a tenth of the speed. The multiplier rises smoothly to 1 between Slow Speed and Full Speed.")]
    [Range(0.02f, 1f)] public float slowReaction = 0.1f;
    [Tooltip("Boat speed (knots) at and below which the auto-sailor reacts at Slow Reaction. Chosen.")]
    [Knots] public float slowSpeed = 0.5f * Physical.Knot;
    [Tooltip("Boat speed (knots) from which the auto-sailor reacts at full speed. Chosen: about when the foils and sail bite.")]
    [Knots(0.5f)] public float fullSpeed = 3f * Physical.Knot;

    [Header("Auto-trim")]
    [Tooltip("Flat, Twist and the centreboard set themselves (sheet and steering stay with you): the board goes up off the " +
             "wind, and once the boat heels past Depower Heel the sail is flattened, then twisted, in the order of the speed " +
             "test's sailor (after Day 2017). It fills again when the heel drops.")]
    public bool autoTrim = true;
#if ENABLE_INPUT_SYSTEM
    public Key autoTrimKey = Key.T;
#endif
    [Tooltip("Heel to leeward (degrees) past which auto-trim depowers. Chosen, as the speed test's 8°.")]
    [Range(0f, 25f)] public float depowerHeel = 8f;
    [Tooltip("Share of the centreboard raised from 60° and from 120° off the true wind (as the speed test: 25 % and Day's 50 %).")]
    public Vector2 autoBoardUp = new Vector2(0.25f, 0.5f);

    [Header("Mainsheet")]
#if ENABLE_INPUT_SYSTEM
    public Key easeSheetKey = Key.W;
    public Key pullSheetKey = Key.S;
#endif
    [Tooltip("Sheet change in degrees per second while a key is held.")]
    [Min(0f)] public float sheetSpeed = 30f;
    [Range(0f, 90f)] public float minSheetAngle = 0f;
    [Range(0f, 90f)] public float maxSheetAngle = 90f;

    [Header("Pushing the boom (backing the sail)")]
#if ENABLE_INPUT_SYSTEM
    public Key pushBoomLeftKey = Key.J;
    public Key pushBoomRightKey = Key.L;
#endif
    [Tooltip("Boom angle the sailor pushes the boom out to while a push key is held (degrees). Chosen; how far it gets " +
             "against the wind depends on BoomRig's Push Max Torque. The sheet is eased to at least this and stays eased.")]
    [Range(10f, 90f)] public float pushBoomAngle = 60f;

    [Header("Gusts")]
    [Tooltip("Gusts, lulls and wind shifts about the set wind (WeatherController). The start menu turns them on for free sail.")]
    public bool gusts;
#if ENABLE_INPUT_SYSTEM
    public Key gustKey = Key.G;
#endif

    [Header("Rudder")]
#if ENABLE_INPUT_SYSTEM
    public Key rudderLeftKey = Key.A;
    public Key rudderRightKey = Key.D;
#endif
    [Tooltip("Rudder rate when a key is first pressed (degrees per second): low, so a short tap makes a small correction.")]
    [Min(0f)] public float rudderStartRate = 18f;
    [Tooltip("Fastest rudder rate, reached while the key stays held (degrees per second).")]
    [Min(0f)] public float rudderMaxRate = 80f;
    [Tooltip("How quickly the rudder rate builds up while the key is held (degrees per second²).")]
    [Min(0f)] public float rudderAcceleration = 180f;
    [Tooltip("Largest rudder angle to the hull, either side (degrees). Chosen: 35 (60 from 2026-12-05 to 12-07: hand tacks showed the " +
             "blade stalled past about 14° and mostly braking, with almost no turning moment at 50 to 60°).")]
    [Range(0f, 90f)] public float maxRudderAngle = 35f;
    [Tooltip("Keep the rudder within its blade's stall (the first peak of its lift curve), for the flow it meets now (speed, leeway, " +
             "yaw rate, the centreboard's wake: FoilForces.RudderStallRange). Past it the blade stalls and mostly brakes. The " +
             "limit follows the flow, so in a fast turn more rudder is allowed on the turning side. Off = only Max Rudder Angle. " +
             "On by default since 2026-12-08 (author's request).")]
    public bool rudderStallLimit = true;
    [Tooltip("Rudder angle always allowed each side, even when the blade would already be past its stall (degrees), so the helm " +
             "can start any correction, for example against a fast turn. Chosen.")]
    [Range(0f, 35f)] public float rudderMinReach = 10f;
    [Tooltip("Rudder centring with the keys let go (degrees per second). 0 = it stays put. Chosen, for feel: a real tiller " +
             "let go does not centre itself like this.")]
    [Min(0f)] public float rudderCentringRate = 15f;

    [Header("Centreboard")]
#if ENABLE_INPUT_SYSTEM
    public Key boardRaiseKey = Key.R;
    public Key boardLowerKey = Key.F;
#endif
    [Tooltip("Share of the board raised or lowered per second while a key is held.")]
    [Min(0f)] public float boardSpeed = 0.5f;

    [Header("Sail trim (wing model)")]
#if ENABLE_INPUT_SYSTEM
    public Key flattenKey = Key.E;
    public Key fillKey = Key.Q;
    public Key twistKey = Key.C;
    public Key untwistKey = Key.Z;
#endif
    [Tooltip("Change of Flat per second while a key is held.")]
    [Min(0f)] public float flattenSpeed = 0.25f;
    [Tooltip("Change of Twist per second while a key is held.")]
    [Min(0f)] public float twistSpeed = 0.15f;

    [Header("Wind dial")]
    public bool showWindDial = true;
    [Min(60f)] public float windDialSize = 150f;
    [Tooltip("Wind speed at the edge of the dial.")]
    [Knots(1f)] public float maxWindSpeed = 20f;

    [Header("Readout")]
    public bool showReadout = true;
    [Tooltip("Scales the whole HUD (readout, speed meter, wind dial).")]
    [Range(0.5f, 3f)] public float uiScale = 1.3f;

    [Header("Speed meter")]
    public bool showSpeedMeter = true;
    [Tooltip("Window for the average and top speed (seconds).")]
    [Min(5f)] public float speedWindow = 30f;

    float _hike, _hikeVelocity, _rudderRate, _rudderSide;
    float _autoHikeSum, _trimEffort;
    float _windSide;   // which side the wind was last clearly on (+1 / -1, 0 = not known), for the auto-sailor's tack
    float _boomSide;   // which side the boom was last well out on (+1 = boat +X, -1, 0 = in), for its gybe
    bool _autoWas, _trimWas;
    int _rollPhase;      // roll tack: 0 none, 1 heading up (weight held out), 2 flattening on the new tack
    float _rollTime;     // seconds in the current roll phase
    Rigidbody _rb;
    HullHydrodynamics _hydro;
    FoilForces _foils;
    HullBuoyancy _buoy;

    void Awake()
    {
        if (GetComponent<HandTackLogger>() == null) gameObject.AddComponent<HandTackLogger>();   // records tacks sailed by hand
        if (rig == null) rig = GetComponentInChildren<BoomRig>(true);
        if (sailor == null) sailor = GetComponentInChildren<SailorPose>(true);
        if (sailor != null) _hike = sailor.hike;
        _foils = GetComponent<FoilForces>();
        if (GetComponent<PolarDiagramHUD>() == null) gameObject.AddComponent<PolarDiagramHUD>(); // live polar, bottom right
    }

    // a test run switches the controls off and moves the sailor itself: no leftover motion afterwards
    void OnDisable() { if (rig != null) rig.pushToDeg = float.NaN; _hikeVelocity = 0f; _rudderRate = 0f; _rudderSide = 0f; _autoWas = false; _trimWas = false; _windSide = 0f; _rollPhase = 0; if (WeatherController.Instance != null) WeatherController.Instance.gustLevel = 0f; }

    // Flat and Twist from one depowering effort, built up while the boat heels past depowerHeel and let off below it
    // (AutoSailor.Depower: flatten to 0.6, then twist to 0.19; the sheet part is left to you). The board by the true wind angle.
    void AutoTrim(float dt)
    {
        if (_buoy == null) _buoy = GetComponent<HullBuoyancy>();
        var weather = WeatherController.Instance;
        if (_buoy == null || rig == null || weather == null || dt <= 0f) return;
        Vector3 f = Vector3.ProjectOnPlane(_buoy.HullForward, Vector3.up).normalized;
        Vector3 windTo = Vector3.ProjectOnPlane(weather.WindVector, Vector3.up);
        if (!_trimWas)   // start from the trim as it is
            _trimEffort = rig.wing.twist > 0.001f ? AutoSailor.FlattenEffort + rig.wing.twist / AutoSailor.AutoTwist * AutoSailor.TwistEffort
                        : (1f - rig.wing.flat) / (1f - SailWing.MinFlat) * AutoSailor.FlattenEffort;
        _trimWas = true;
        if (windTo.magnitude < 0.5f) return;
        float heel = AutoSailor.LeewardHeel(_buoy.HullUp, f, -windTo);   // + to leeward
        _trimEffort = Mathf.Clamp(_trimEffort + AutoSailor.DepowerGain * (heel - depowerHeel) * dt, 0f, AutoSailor.FlattenEffort + AutoSailor.TwistEffort);
        float flat = rig.wing.flat, twist = rig.wing.twist;
        AutoSailor.Depower(rig.wing, _trimEffort);
        float wantFlat = rig.wing.flat, wantTwist = rig.wing.twist;   // move there at the keys' speed
        rig.wing.flat = Mathf.MoveTowards(flat, wantFlat, flattenSpeed * dt);
        rig.wing.twist = Mathf.MoveTowards(twist, wantTwist, twistSpeed * dt);
        if (_foils != null)
        {
            float twa = Vector3.Angle(f, -windTo);
            float want = twa < 60f ? 0f : twa < 120f ? autoBoardUp.x : autoBoardUp.y;
            _foils.boardUp = Mathf.MoveTowards(_foils.boardUp, Mathf.Min(want, _foils.MaxRaise), boardSpeed * dt);
        }
    }

    /// <summary>The auto-sailor's share of its normal reaction at a boat speed (m/s): Slow Reaction at and below Slow Speed,
    /// 1 from Full Speed, a smooth rise between.</summary>
    public float ReactionAt(float speed)
    {
        float t = Mathf.Clamp01(Mathf.InverseLerp(slowSpeed, Mathf.Max(fullSpeed, slowSpeed + 1e-3f), speed));
        return Mathf.Lerp(slowReaction, 1f, t * t * (3f - 2f * t));
    }

    bool BoomOut() => rig != null && Mathf.Abs(rig.Angle) * Mathf.Rad2Deg >= boomSideAngle;

    // Hike: proportional to the heel error and the roll rate, plus a slowly built-up part that finds the hike the wind
    // asks for. The sailor moves at the same limited speed as with the keys. Gains are chosen, as in the test sailors.
    void AutoSail(float dt)
    {
        if (_rb == null) _rb = GetComponent<Rigidbody>();
        if (_buoy == null) _buoy = GetComponent<HullBuoyancy>();
        float input = 0f;
        if (_buoy != null && _rb != null && dt > 0f)
        {
            // leeward side from the wind: fades out head to wind and dead downwind, and in a calm
            float leeward = 0f, windwardHeel = 0f;
            bool headingUp = false, crossed = false;
            var weather = WeatherController.Instance;
            if (weather != null && weather.windSpeed > 0.5f)
            {
                Vector3 across = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(_buoy.HullForward, Vector3.up).normalized);
                float a = weather.windDirection * Mathf.Deg2Rad;
                float side = Vector3.Dot(across, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)));
                leeward = Mathf.Clamp(3f * side, -1f, 1f);
                // the bow has gone through the wind (tack or gybe): the sailor crosses to the new side now, as sailors do,
                // instead of waiting for the slow part below to unwind while the boat lies over on the new tack.
                // Not with the boom well out: there the boom's side decides (below).
                if (Mathf.Abs(side) > 0.1f && !BoomOut())
                {
                    float now = Mathf.Sign(side);
                    if (crossOnTack && _autoWas && _windSide != 0f && now != _windSide) { _autoHikeSum = -_autoHikeSum; crossed = true; }
                    _windSide = now;
                }
                // roll tack: is the bow heading up fast near the wind? (turn rate towards the side the wind is on)
                Vector3 fFlat = Vector3.ProjectOnPlane(_buoy.HullForward, Vector3.up).normalized;
                Vector3 windTo = Vector3.ProjectOnPlane(weather.WindVector, Vector3.up);
                if (windTo.sqrMagnitude > 0.25f)
                {
                    Vector3 windFrom = -windTo.normalized;
                    windwardHeel = -AutoSailor.LeewardHeel(_buoy.HullUp, fFlat, windFrom);
                    float towards = Vector3.SignedAngle(fFlat, windFrom, Vector3.up);          // + : the wind is to the right of the bow
                    float yawDeg = _rb.angularVelocity.y * Mathf.Rad2Deg;                      // + : turning right
                    headingUp = Vector3.Dot(fFlat, windFrom) > Mathf.Cos(50f * Mathf.Deg2Rad) && Mathf.Sign(towards) * yawDeg > rollTurnRate && !BoomOut()
                              && _foils != null && Mathf.Abs(_foils.rudderAngle) >= rollRudder;
                }
            }
            // off the wind the boom says which side is which: a gybe (the boom crossing) moves the sailor across, and the
            // sailor stays off the boom's side. Signs are opposite (measured 2026-12-16): boom angle + puts the sail on the
            // boat's +X side, hike + puts the sailor on −X.
            float boom = BoomOut() ? Mathf.Sign(rig.Angle) : 0f;
            if (boom != 0f)
            {
                if (crossOnTack && _autoWas && _boomSide != 0f && boom != _boomSide) _autoHikeSum = -_autoHikeSum;
                _boomSide = boom;
                _windSide = 0f;   // after the run, the next tack starts from what the wind says
            }
            float error = _buoy.HeelDeg + leeward * autoHeel;
            float rollRate = Vector3.Dot(_rb.angularVelocity, _buoy.HullForward) * Mathf.Rad2Deg;
            float react = ReactionAt(_foils != null ? _foils.SpeedKnots * Physical.Knot : fullSpeed);   // slower when stopped
            float quick = -0.04f * error - 0.015f * rollRate;
            if (!_autoWas) _autoHikeSum = Mathf.Clamp(sailor.hike - quick, -1f, 1f);   // starts from where the sailor is
            _autoHikeSum = Mathf.Clamp(_autoHikeSum - react * 0.02f * error * dt, -1f, 1f);
            float wanted = Mathf.Clamp(quick + _autoHikeSum, -1f, 1f);
            // never on the sail's side. With the boom on the centreline (sheet hard in) the sail still lies to leeward:
            // the wind's side decides once the wind is clearly on one side (leeward > 0: the sail lies to the +X side)
            float sail = rig != null && Mathf.Abs(rig.Angle) * Mathf.Rad2Deg >= sailSideAngle ? Mathf.Sign(rig.Angle)
                       : Mathf.Abs(leeward) >= 0.5f ? Mathf.Sign(leeward) : 0f;
            if (sail > 0f) { wanted = Mathf.Max(wanted, 0f); _autoHikeSum = Mathf.Max(_autoHikeSum, -quick); }
            else if (sail < 0f) { wanted = Mathf.Min(wanted, 0f); _autoHikeSum = Mathf.Min(_autoHikeSum, -quick); }
            // roll tack: hold the weight out on the way up, then flatten hard on the new tack (the sail-side clamp above is
            // overridden: the boat is rolled on purpose; the sailor moves at full speed, not the slow-boat speed)
            if (rollTack)
            {
                _rollTime += dt;
                if (_rollPhase == 0 && headingUp) { _rollPhase = 1; _rollTime = 0f; }
                else if (_rollPhase == 1 && crossed) { _rollPhase = 2; _rollTime = 0f; }
                else if (_rollPhase == 1 && (_rollTime > 6f || (!headingUp && _rollTime > 1f && windwardHeel < 2f))) _rollPhase = 0;   // gave up or bore away
                else if (_rollPhase == 2 && (_rollTime > 3f || (_rollTime > 0.5f && Mathf.Abs(_buoy.HeelDeg) < 2f && Mathf.Abs(rollRate) < 5f))) _rollPhase = 0;
                if (_rollPhase == 1)
                {
                    float balance = Mathf.Clamp(-0.03f * _buoy.HeelDeg - 0.01f * rollRate, -1f, 1f);
                    wanted = Mathf.Lerp(_hike, balance, Mathf.Clamp01((windwardHeel - rollHeel) / 10f));
                    react = 1f;
                }
                else if (_rollPhase == 2)
                {
                    wanted = Mathf.Clamp(-0.10f * _buoy.HeelDeg - 0.02f * rollRate, -1f, 1f);
                    _autoHikeSum = Mathf.Clamp(wanted - quick, -1f, 1f);   // hand back to the normal hiking without a jump
                    react = 1f;
                }
            }
            if (Mathf.Abs(wanted - _hike) > 0.01f) input = react * Mathf.Clamp(6f * (wanted - _hike), -1f, 1f);
        }
        _autoWas = true;
        MoveHike(input, dt);
        if (_foils != null)
            sailor.foreAft = Mathf.MoveTowards(sailor.foreAft, BestSeat(_foils.SpeedKnots * Physical.Knot), moveSpeed * dt);
    }

    // The seat (m from the starting spot) with the least hull drag at this speed, from the tank's trimmed tows; the
    // starting spot unless somewhere else saves at least half a percent. The sail's bow-down push is not in it.
    float BestSeat(float speed)
    {
        if (_hydro == null) _hydro = GetComponent<HullHydrodynamics>();
        if (_hydro == null || !_hydro.trimResistance) return 0f;
        float best = 0f, least = 0.995f;
        for (float x = sailor.foreAftRange.x; x <= sailor.foreAftRange.y + 1e-3f; x += 0.05f)
        {
            float drag = HullHydrodynamics.TrimDragAt(speed, _hydro.CrewTrimDegAt(x));
            if (drag < least) { least = drag; best = x; }
        }
        return best;
    }

    /// <summary>One physics step of hand sailing with the rudder key held (+1 = D, -1 = A, 0 = none): the rudder as the keys
    /// move it, with its stall limit, and the auto-trim. For test runs that switch these controls off.</summary>
    public void HandStep(float rudderInput, float dt)
    {
        if (_foils == null) _foils = GetComponent<FoilForces>();
        if (_foils != null) MoveRudder(rudderInput, dt);
        if (autoTrim) AutoTrim(dt);
    }

    void MoveRudder(float input, float dt)
    {
        float r = _foils.rudderAngle, side = input > 0f ? 1f : input < 0f ? -1f : 0f;
        if (side != _rudderSide) { _rudderRate = rudderStartRate; _rudderSide = side; }   // new press or turned back
        if (side != 0f)
        {
            r += input * _rudderRate * dt;   // a trigger pressed part way moves it slower
            _rudderRate = Mathf.MoveTowards(_rudderRate, rudderMaxRate, rudderAcceleration * dt);
        }
        else r = Mathf.MoveTowards(r, 0f, rudderCentringRate * dt);
        float lo = -maxRudderAngle, hi = maxRudderAngle;
        if (rudderStallLimit) _foils.RudderStallRange(maxRudderAngle, rudderMinReach, out lo, out hi);
        _foils.rudderAngle = Mathf.Clamp(r, lo, hi);
    }

    void MoveHike(float input, float dt)
    {
        if (input == 0f && _hikeVelocity == 0f) { _hike = sailor.hike; return; }   // the Inspector slider still works
        float wanted = input * hikeMaxRate;
        bool braking = input == 0f || wanted * _hikeVelocity < 0f;
        _hikeVelocity = Mathf.MoveTowards(_hikeVelocity, wanted, (braking ? hikeBraking : hikeAcceleration) * dt);
        // slow down in time to arrive gently at fully out
        _hikeVelocity = Mathf.Clamp(_hikeVelocity, -Mathf.Sqrt(2f * hikeBraking * Mathf.Max(0f, 1f + _hike)),
                                    Mathf.Sqrt(2f * hikeBraking * Mathf.Max(0f, 1f - _hike)));
        _hike = Mathf.Clamp(_hike + _hikeVelocity * dt, -1f, 1f);
        sailor.hike = _hike;
    }

    // speed history for the meter: (time, knots), oldest first
    readonly System.Collections.Generic.List<Vector2> _speedLog = new System.Collections.Generic.List<Vector2>();
    float _speedNow, _speedAvg, _speedTop, _speedBest;

    void SampleSpeed()
    {
        if (_foils == null) return;
        float t = Time.time, v = _foils.SpeedKnots;
        if (_speedLog.Count > 0 && t < _speedLog[_speedLog.Count - 1].x) { _speedLog.Clear(); _speedBest = 0f; }
        _speedLog.Add(new Vector2(t, v));
        int cut = 0;
        while (cut < _speedLog.Count - 1 && _speedLog[cut].x < t - speedWindow) cut++;
        if (cut > 0) _speedLog.RemoveRange(0, cut);
        // time-weighted average over the window, so frame rate does not skew it
        float sum = 0f, dur = 0f, top = 0f;
        for (int i = 0; i < _speedLog.Count; i++)
        {
            top = Mathf.Max(top, _speedLog[i].y);
            if (i + 1 < _speedLog.Count)
            {
                float dt = _speedLog[i + 1].x - _speedLog[i].x;
                sum += _speedLog[i].y * dt; dur += dt;
            }
        }
        _speedNow = v; _speedTop = top; _speedAvg = dur > 0.01f ? sum / dur : v;
        _speedBest = Mathf.Max(_speedBest, v);
    }

    void SpeedMeter(float y)
    {
        if (!showSpeedMeter || _foils == null) return;
        var box = new Rect(10, y, 260, 74);
        GUI.Box(box, GUIContent.none);
        var big = _bold22 ?? (_bold22 = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold });
        if (_tMeterNow.Stale(Q(_speedNow, 10f))) _tMeterNow.Text = $"{_speedNow:F1} kn";
        if (_tMeterAvg.Stale(Q(speedWindow, 1f), Q(_speedAvg, 10f), Q(_speedTop, 10f))) _tMeterAvg.Text = $"Avg {speedWindow:F0} s  {_speedAvg:F1} kn    Top {_speedTop:F1} kn";
        if (_tMeterBest.Stale(Q(_speedBest, 10f))) _tMeterBest.Text = $"Best this run {_speedBest:F1} kn";
        GUI.Label(new Rect(18, y + 4, 240, 30), _tMeterNow.Text, big);
        GUI.Label(new Rect(18, y + 36, 250, 20), _tMeterAvg.Text);
        GUI.Label(new Rect(18, y + 54, 250, 20), _tMeterBest.Text);
    }

    void Update()
    {
        SampleSpeed();
        float hikeIn = 0f, moveIn = 0f, sheetIn = 0f, steerIn = 0f, boardIn = 0f, flatIn = 0f, twistIn = 0f, pushIn = 0f;
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb[autoSailorKey].wasPressedThisFrame) autoSailor = !autoSailor;
            if (kb[autoTrimKey].wasPressedThisFrame) autoTrim = !autoTrim;
            if (kb[gustKey].wasPressedThisFrame) gusts = !gusts;
            if (kb[hikePlusKey].isPressed) hikeIn += 1f;
            if (kb[hikeMinusKey].isPressed) hikeIn -= 1f;
            if (kb[seatForwardKey].isPressed) moveIn += 1f;
            if (kb[seatAftKey].isPressed) moveIn -= 1f;
            if (kb[easeSheetKey].isPressed) sheetIn += 1f;
            if (kb[pullSheetKey].isPressed) sheetIn -= 1f;
            if (kb[rudderRightKey].isPressed) steerIn += 1f;
            if (kb[rudderLeftKey].isPressed) steerIn -= 1f;
            if (kb[boardRaiseKey].isPressed) boardIn += 1f;
            if (kb[boardLowerKey].isPressed) boardIn -= 1f;
            if (kb[flattenKey].isPressed) flatIn += 1f;
            if (kb[fillKey].isPressed) flatIn -= 1f;
            if (kb[twistKey].isPressed) twistIn += 1f;
            if (kb[untwistKey].isPressed) twistIn -= 1f;
            if (kb[pushBoomRightKey].isPressed) pushIn += 1f;
            if (kb[pushBoomLeftKey].isPressed) pushIn -= 1f;
        }
        var pad = Gamepad.current;
        if (pad != null)
        {
            if (pad.buttonNorth.wasPressedThisFrame) autoSailor = !autoSailor;
            if (pad.buttonWest.wasPressedThisFrame) autoTrim = !autoTrim;
            float y = pad.leftStick.ReadValue().y;
            if (Mathf.Abs(y) > 0.15f) moveIn += y;
            float s = pad.rightStick.ReadValue().y;
            if (Mathf.Abs(s) > 0.15f) sheetIn += s;
            float x = pad.leftStick.ReadValue().x;
            if (Mathf.Abs(x) > 0.15f) hikeIn -= x;
            steerIn += pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
            boardIn += pad.dpad.ReadValue().y;
            flatIn += pad.dpad.ReadValue().x;
            twistIn += (pad.rightShoulder.isPressed ? 1f : 0f) - (pad.leftShoulder.isPressed ? 1f : 0f);
        }
#else
        float Held(KeyCode plus, KeyCode minus) => (Input.GetKey(plus) ? 1f : 0f) - (Input.GetKey(minus) ? 1f : 0f);
        hikeIn = Held(KeyCode.LeftArrow, KeyCode.RightArrow);
        moveIn = Held(KeyCode.UpArrow, KeyCode.DownArrow);
        sheetIn = Held(KeyCode.W, KeyCode.S);
        steerIn = Held(KeyCode.D, KeyCode.A);
        boardIn = Held(KeyCode.R, KeyCode.F);
        flatIn = Held(KeyCode.E, KeyCode.Q);
        twistIn = Held(KeyCode.C, KeyCode.Z);
        pushIn = Held(KeyCode.L, KeyCode.J);
        if (Input.GetKeyDown(KeyCode.H)) autoSailor = !autoSailor;
        if (Input.GetKeyDown(KeyCode.T)) autoTrim = !autoTrim;
        if (Input.GetKeyDown(KeyCode.G)) gusts = !gusts;
#endif
        float dt = Time.deltaTime;
        if (_foils != null && _foils.fixedKeel) boardIn = 0f;   // nothing to raise, and the keys leave auto-trim on
        if (boardIn != 0f || flatIn != 0f || twistIn != 0f) autoTrim = false;   // your hand on the trim takes over
        if (autoTrim) AutoTrim(dt); else _trimWas = false;
        var wind = WeatherController.Instance;   // gusts come and go over 5 s
        if (wind != null) wind.gustLevel = Mathf.MoveTowards(wind.gustLevel, gusts ? 1f : 0f, dt / 5f);
        if (_foils != null)
        {
            MoveRudder(Mathf.Clamp(steerIn, -1f, 1f), dt);
            if (boardIn != 0f)
                _foils.boardUp = Mathf.Clamp(_foils.boardUp + Mathf.Clamp(boardIn, -1f, 1f) * boardSpeed * dt, 0f, _foils.MaxRaise);
        }
        if (sailor != null)
        {
            if (hikeIn != 0f || moveIn != 0f) autoSailor = false;   // your hand on the sailor takes over
            if (autoSailor) AutoSail(dt);
            else
            {
                _autoWas = false;
                MoveHike(Mathf.Clamp(hikeIn, -1f, 1f), dt);
                if (moveIn != 0f)
                    sailor.foreAft = Mathf.Clamp(sailor.foreAft + Mathf.Clamp(moveIn, -1f, 1f) * moveSpeed * dt,
                                                 sailor.foreAftRange.x, sailor.foreAftRange.y);
            }
        }
        if (rig != null)
        {
            if (pushIn != 0f)
            {
                rig.pushToDeg = Mathf.Sign(pushIn) * pushBoomAngle;
                rig.sheetMaxAngle = Mathf.Max(rig.sheetMaxAngle, Mathf.Min(pushBoomAngle, maxSheetAngle));   // let the sheet run
            }
            else rig.pushToDeg = float.NaN;
        }
        if (rig != null && sheetIn != 0f)
            rig.sheetMaxAngle = Mathf.Clamp(rig.sheetMaxAngle + Mathf.Clamp(sheetIn, -1f, 1f) * sheetSpeed * dt,
                                            minSheetAngle, maxSheetAngle);
        if (rig != null && flatIn != 0f)
            rig.wing.flat = Mathf.Clamp(rig.wing.flat - Mathf.Clamp(flatIn, -1f, 1f) * flattenSpeed * dt, SailWing.MinFlat, 1f);
        if (rig != null && twistIn != 0f)
            rig.wing.twist = Mathf.Clamp(rig.wing.twist + Mathf.Clamp(twistIn, -1f, 1f) * twistSpeed * dt, 0f, SailWing.MaxTwist);
    }

    Texture2D _white, _disc;
    bool _dragWind;
    SailCloth _cloth;

    void MakeTextures()
    {
        if (_white == null) { _white = new Texture2D(1, 1); _white.SetPixel(0, 0, Color.white); _white.Apply(); }
        if (_disc == null)
        {
            const int n = 128;
            _disc = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    float fill = Mathf.Clamp01((1f - d) * n / 2f);                    // antialiased edge
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.985f) * n / 2f);  // outline
                    float mid = Mathf.Clamp01(1f - Mathf.Abs(d - 0.5f) * n / 1.2f);   // half-speed ring
                    var c = new Color(0.1f, 0.2f, 0.35f, 0.55f * fill);
                    c = Color.Lerp(c, new Color(1f, 1f, 1f, 0.35f), mid * 0.5f);
                    c = Color.Lerp(c, new Color(1f, 1f, 1f, 0.9f), ring);
                    _disc.SetPixel(x, y, c);
                }
            _disc.Apply();
        }
    }

    // a line of the given thickness from a to b, in GUI space
    void Line(Vector2 a, Vector2 b, float w, Color col)
    {
        Vector2 d = b - a; float len = d.magnitude; if (len < 0.5f) return;
        var saved = GUI.matrix; var savedCol = GUI.color;
        // rotate about the line's start in the (already scaled) GUI space; GUIUtility.RotateAroundPivot ignores GUI.matrix scale
        GUI.matrix = saved * Matrix4x4.TRS(new Vector3(a.x, a.y, 0f), Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg), Vector3.one);
        GUI.color = col;
        GUI.DrawTexture(new Rect(0f, -w * 0.5f, len, w), _white);
        GUI.matrix = saved; GUI.color = savedCol;
    }

    void WindDial()
    {
        var weather = WeatherController.Instance;
        if (!showWindDial || weather == null) return;
        MakeTextures();
        float size = windDialSize, radius = size * 0.5f;
        Vector2 centre = new Vector2(Screen.width / uiScale - size * 0.5f - 14f, size * 0.5f + 28f);
        var rect = new Rect(centre.x - radius, centre.y - radius, size, size);

        Event e = Event.current;
        if (e.type == EventType.MouseDown && e.button == 0 && (e.mousePosition - centre).magnitude <= radius) _dragWind = true;
        if (_dragWind && (e.type == EventType.MouseDown || e.type == EventType.MouseDrag))
        {
            Vector2 v = e.mousePosition - centre; v.y = -v.y;        // up on the screen = +Z
            float speed = Mathf.Round(Mathf.Clamp01(v.magnitude / radius) * maxWindSpeed / KnotsAttribute.MsPerKnot) * KnotsAttribute.MsPerKnot;   // whole knots
            float dir = v.sqrMagnitude < 1f ? weather.windDirection : Mathf.Repeat(Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg, 360f);
            weather.SetWind(speed, dir);
            e.Use();
        }
        if (e.type == EventType.MouseUp) _dragWind = false;

        if (e.type != EventType.Repaint) return;
        GUI.DrawTexture(rect, _disc);
        var label = Label10();
        GUI.Label(new Rect(centre.x - 20, rect.y - 14, 40, 14), "+Z", label);
        GUI.Label(new Rect(rect.xMax + 0, centre.y - 7, 20, 14), "+X", label);

        float frac = Mathf.Clamp01(weather.SpeedNow / maxWindSpeed);
        float a = weather.DirectionNow * Mathf.Deg2Rad;
        Vector2 dirV = new Vector2(Mathf.Cos(a), -Mathf.Sin(a));    // GUI y is down
        Vector2 tip = centre + dirV * (frac * radius);
        Color arrow = new Color(1f, 0.85f, 0.2f, 1f);
        if (frac > 0.01f)
        {
            Line(centre, tip, 3f, arrow);
            Vector2 side = new Vector2(-dirV.y, dirV.x);
            float h = Mathf.Min(10f, frac * radius);
            Line(tip, tip - dirV * h + side * h * 0.5f, 3f, arrow);
            Line(tip, tip - dirV * h - side * h * 0.5f, 3f, arrow);
        }
        GUI.DrawTexture(new Rect(centre.x - 3, centre.y - 3, 6, 6), _white);
        if (_tDial.Stale(Mathf.RoundToInt(weather.windSpeed / KnotsAttribute.MsPerKnot * 10f), Mathf.RoundToInt(weather.windDirection)))
            _tDial.Text = $"Wind {weather.windSpeed / KnotsAttribute.MsPerKnot:F1} kn  {weather.windDirection:F0}°";
        GUI.Label(new Rect(rect.x - 20, rect.yMax + 2, size + 40, 20), _tDial.Text, label);
        float now = weather.SpeedNow / KnotsAttribute.MsPerKnot, from = Mathf.Repeat(weather.DirectionNow, 360f);
        if (_tGust.Stale(gusts ? Mathf.RoundToInt(now * 10f) : -1, gusts ? Mathf.RoundToInt(from) : 0))
            _tGust.Text = gusts ? $"now {now:F1} kn  {from:F0}°  (G)" : "G: gusts";
        GUI.Label(new Rect(rect.x - 20, rect.yMax + 16, size + 40, 20), _tGust.Text, label);
    }

    // ---- text and styles are made once and only rebuilt when a number that is shown changes: this runs several times a
    // frame, and building a GUIStyle and a dozen strings each time was most of the HUD's garbage (and a good part of its CPU time)
    sealed class HudText
    {
        int _a, _b, _c; public string Text;
        public bool Stale(int a, int b = 0, int c = 0)
        {
            if (Text != null && a == _a && b == _b && c == _c) return false;
            _a = a; _b = b; _c = c; return true;
        }
    }
    readonly HudText _tGust = new HudText(), _tDial = new HudText(), _tHike = new HudText(), _tSheet = new HudText(), _tHeel = new HudText(), _tRudder = new HudText(),
                     _tSpeed = new HudText(), _tSailPush = new HudText(), _tSailEff = new HudText(), _tWind = new HudText(),
                     _tMeterNow = new HudText(), _tMeterAvg = new HudText(), _tMeterBest = new HudText(), _tSeat = new HudText(), _tAuto = new HudText(), _tBoard = new HudText(), _tTrim = new HudText();
    SeabedContact _contact;
    GUIStyle _label10, _bold22;
    GUIStyle Label10() => _label10 ?? (_label10 = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 10 });
    static int Q(float v, float scale) => Mathf.RoundToInt(v * scale);

    void OnGUI() { using (PerfMarkers.ControlsGui.Auto()) GuiStep(); }

    void GuiStep()
    {
        GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));
        WindDial();
        if (!showReadout) return;
        if (Event.current.type != EventType.Repaint) return;   // the labels below only draw on repaint
        // a boat with no sailor (a yacht) has no hike, seat or auto-sailor lines: the rest moves up
        bool crew = sailor != null;
        float top = crew ? 0f : -36f;
        var r = new Rect(10, 10, 260, (_foils != null ? 138 : 84) + 54 + 54 + (crew ? 0 : -54));
        GUI.Box(r, GUIContent.none);
        if (crew)
        {
            float hike = sailor.hike;
            if (_tHike.Stale(Q(hike, 100f))) _tHike.Text = $"Hike  {hike:+0.00;-0.00;0.00}   (← + / → -)";
            GUI.Label(new Rect(18, 14, 250, 20), _tHike.Text);
            if (_hydro == null) _hydro = GetComponent<HullHydrodynamics>();
            float seat = sailor.ForeAftShown;
            float drag = _hydro != null ? (_hydro.TrimDragFactor - 1f) * 100f : 0f;
            if (_tSeat.Stale(Q(seat, 100f), Q(drag, 1f)))
                _tSeat.Text = $"Seat  {Mathf.Abs(seat):F2} m {(seat < -0.005f ? "aft" : "fwd")}   hull drag {drag:+0;-0;0} %   (↑ / ↓)";
            GUI.Label(new Rect(18, 32, 250, 20), _tSeat.Text);
        }
        float sheet = rig != null ? rig.sheetMaxAngle : 0f;
        bool pushing = rig != null && !float.IsNaN(rig.pushToDeg);
        if (_tSheet.Stale(Q(sheet, 1f), pushing ? (rig.pushToDeg < 0f ? 1 : 2) : 0))
            _tSheet.Text = pushing ? $"Sheet {sheet:F0}°   pushing boom {(rig.pushToDeg < 0f ? "left" : "right")}"
                                   : $"Sheet {sheet:F0}°   (W / S,  J / L push boom)";
        GUI.Label(new Rect(18, 50 + top, 250, 20), _tSheet.Text);
        if (_buoy == null) _buoy = GetComponent<HullBuoyancy>();
        if (_buoy != null)
        {
            float heel = _buoy.HeelDeg, pitch = _buoy.PitchDeg;
            if (_tHeel.Stale(Q(heel, 10f), Q(pitch, 10f))) _tHeel.Text = $"Heel  {heel:F1}°   Pitch {pitch:F1}°";
            GUI.Label(new Rect(18, 68 + top, 250, 20), _tHeel.Text);
        }
        if (_foils != null)
        {
            float lo = -maxRudderAngle, hi = maxRudderAngle;
            if (rudderStallLimit) _foils.RudderStallRange(maxRudderAngle, rudderMinReach, out lo, out hi);
            if (_tRudder.Stale(Q(_foils.rudderAngle, 1f), Q(lo, 1f), Q(hi, 1f)))
                _tRudder.Text = rudderStallLimit ? $"Rudder {_foils.rudderAngle:F0}°  (stall at {lo:F0} / +{hi:F0})   (A / D)" : $"Rudder {_foils.rudderAngle:F0}°   (A / D)";
            GUI.Label(new Rect(18, 86 + top, 360, 20), _tRudder.Text);
            if (_tSpeed.Stale(Q(_foils.SpeedKnots, 10f), Q(_foils.LeewayDeg, 1f))) _tSpeed.Text = $"Speed {_foils.SpeedKnots:F1} kn   Leeway {_foils.LeewayDeg:F0}°";
            GUI.Label(new Rect(18, 104 + top, 250, 20), _tSpeed.Text);
            if (_tBoard.Stale(Q(_foils.boardUp, 100f)))
                _tBoard.Text = _foils.fixedKeel ? "Keel (fixed)"
                             : $"Board {(_foils.boardUp < 0.005f ? "down" : $"{_foils.boardUp * 100f:F0} % up")}   (R raise / F lower)";
            GUI.Label(new Rect(18, 122 + top, 250, 20), _tBoard.Text);
        }
        if (_cloth == null && rig != null) _cloth = rig.GetComponentInChildren<SailCloth>(true);
        if (_cloth == null) _cloth = GetComponentInChildren<SailCloth>(true);
        float sy = (_foils != null ? 140f : 86f) + top;
        if (_cloth != null && _cloth.Ready)
        {
            if (_tSailPush.Stale(Q(_cloth.DriveForce, 1f), Q(_cloth.SideForce, 1f)))
                _tSailPush.Text = $"Sail push {_cloth.DriveForce:F0} N   side {_cloth.SideForce:F0} N";
            GUI.Label(new Rect(18, sy + 18, 250, 20), _tSailPush.Text);
            if (_tSailEff.Stale(Q(_cloth.SailEfficiency, 100f), Q(_cloth.LuffFraction, 100f), Q(_cloth.FlapSpeed, 10f)))
                _tSailEff.Text = $"Sail eff. {_cloth.SailEfficiency * 100f:F0} %   luff {_cloth.LuffFraction * 100f:F0} %   flap {_cloth.FlapSpeed:F1} m/s";
            GUI.Label(new Rect(18, sy + 36, 250, 20), _tSailEff.Text);
        }
        var wx = WeatherController.Instance;
        float wy = (_foils != null ? 140f : 86f) + top;
        if (wx != null)
        {
            float windKn = wx.windSpeed / KnotsAttribute.MsPerKnot;
            // with a seabed: the depth under the boat, and whether it touches the bottom
            var sb = Seabed.Active;
            if (_contact == null) _contact = GetComponent<SeabedContact>();
            float depth = sb != null ? (_buoy != null && _buoy.waves != null ? _buoy.waves.BaseHeight : 0f) - sb.BottomY(transform.position.x, transform.position.z) : -1f;
            bool open = sb == null || depth > 100f;
            bool ground = _contact != null && _contact.aground;
            if (_tWind.Stale(Q(windKn, 10f), open ? -1 : Q(depth, 10f), ground ? 1 : 0))
                _tWind.Text = open ? $"Wind  {windKn:F1} kn"
                                   : $"Wind  {windKn:F1} kn   depth {Mathf.Max(depth, 0f):F1} m{(ground ? "  AGROUND" : "")}";
            GUI.Label(new Rect(18, wy, 250, 20), _tWind.Text);
        }
        if (rig != null)
        {
            if (_tTrim.Stale(Q(rig.wing.flat, 100f), Q(rig.wing.twist, 100f)))
                _tTrim.Text = $"Flat {rig.wing.flat * 100f:F0} %  twist {rig.wing.twist * 100f:F0} %   (E / Q,  C / Z)";
            GUI.Label(new Rect(18, wy + 54, 250, 20), _tTrim.Text);
        }
        if (crew)
        {
            float react = autoSailor ? ReactionAt(_foils != null ? _foils.SpeedKnots * Physical.Knot : fullSpeed) : 1f;
            if (_tAuto.Stale(autoSailor ? 1 : 0, Q(react, 100f)))
                _tAuto.Text = !autoSailor ? "Auto-sailor off   (H)"
                            : react < 0.995f ? $"Auto-sailor ON   (H)   slow: {react * 100f:F0} %" : "Auto-sailor ON   (H)";
            GUI.Label(new Rect(18, wy + 72, 250, 20), _tAuto.Text);
        }
        GUI.Label(new Rect(18, wy + (crew ? 90 : 72), 250, 20), autoTrim ? "Auto-trim ON   (T)" : "Auto-trim off   (T)");
        SpeedMeter(r.yMax + 6f);
    }
}
