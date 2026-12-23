using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using static SimFormat;

/// <summary>
/// What happens in a tack, and what takes the speed away. Run by BoatTestSuite (Tools > Boat > Tests > Run Tack Test); not
/// part of Run All. A diagnostic, not graded (the paper mode below is).
///
/// An automatic sailor sails close-hauled on starboard tack until settled, then puts the rudder over at a fixed rate
/// to a fixed angle and holds it until the bow is nearly on the new course. On the way up it moves the weight in to keep the
/// boat level; past head to wind it crosses to the new side and hikes only as far as the heel asks for, easing the sheet if
/// the heel gets large. The sheet is otherwise left where it was, or pulled in while turning up and eased on the way out. If
/// the boat starts going backwards the rudder is reversed. One case leaves the weight hiked out until head to wind. Cases:
/// several rudder angles on flat water, then in the waves of the same wind. The weight moves no faster than Hike Rate.
///
/// A tack is "clean" when the bow gets onto the new course and the heel stays below the knockdown angle until the end.
///
/// Reported from the moment the rudder moves until head to wind (or until the boat stops going forward):
///   speed lost to each force   the force along the boat's velocity, summed over time and divided by the mass (plus the surge
///                              added mass). "other" is what is left of the observed change: the hull's side forces, waves,
///                              and the water's added mass in sway.
///   yaw moments                of rudder, centreboard and sail about the centre of mass, + = helping the turn.
///
/// Output: TestResults/tack_report.txt, tack.csv (one line per case), tack_series.csv. The series also carries the
/// running impulse (N·s) of every force along the velocity, read per physics step (HelmTap*), so any stretch of a tack can
/// be split: change in speed x mass = I_all = the sum of the others, except the rudder and board columns, which together
/// are the foils. I_sailor_motion (last) is BoatMassModel's push when the sailor moves.
///
/// Paper mode (Run Tack Comparison): the conditions of an on-water study of an elite ILCA 7 sailor (Semb et al. 2025,
/// Appl. Sci. 15, 8629): wind 9.2 m/s at every height (the station's height is unstated), rudder to the 42° their traces
/// reach on average. Close-hauled is 40° off the wind over ground, half their mean course change (80°), and the sailor
/// looks 0.35 s ahead (half the time the rudder takes to come back) to settle on the new course instead of swinging past
/// it. The flat-water tack with that rudder is graded against their 12 tacks and the steady rudder angle
/// read from their figures. Theirs was a fjord with waves, the wind from a weather station of unstated height.
/// Output: tack_paper_report.txt, tack_paper.csv, tack_paper_series.csv.
///
/// Video mode (Run Video Tack): one filmed tack, Tom Slingsby in the Laser medal race of London 2012, starboard to port, seen
/// from the helicopter's angle (TackVideoView). Ungraded, a comparison of times. Only the sailor is driven, by the same code as
/// the other cases; the boat is put on the course 24 s before the tack and never after. Everything the video cannot show is an
/// assumption fixed before the first run (2026-12-22): rudder 42° (Semb's measured mean, not chosen to meet the video's times),
/// bow 40° off the wind, 80 kg sailor, wind 16 kn (a news report's figure for the whole race), waves 0.25 m high and 5 m long
/// (about 3 km of fetch), coming from 25° to the right of the wind (read from the picture, ± 10°). Five wave seeds show the scatter.
/// Each sea is sailed twice: by the test sailor, and with the sailor's crossing copied from the video (VideoHike, author's choice 2026-12-22).
/// The crossing is an input to the boat, not its motion; copied, it is no longer a result, so only the sail and the heading are compared.
/// Two more sailings with the copied crossing take the rudder as Semb's sailor moved it (StudyRudder, six measured starboard tacks), since the
/// video does not show it: put over as measured and brought back by the test sailor as the bow nears the course, or the whole movement as measured.
/// Speed (2026-12-22): compared with a reading of the video with its margin of error (VideoSpeed).
/// Output: tack_video_report.txt, tack_video.csv, tack_video_series.csv, tack_video_compare.csv.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Sailing/Tack Test")]
public class TackTest : MonoBehaviour
{
    class Case
    {
        public float rudder;        // degrees held through the turn
        public bool trimSheet;      // pull the sheet in while turning up, ease on the way out
        public bool weightLeft;     // leave the weight hiked out on the old side until head to wind
        public bool waves;
        public float extraSettle;   // in waves: a different moment gives different waves
        public float wind;          // knots; 0 = the test's wind (the Clark case: 12.5)
        public int seed;            // the sea's seed in the video cases; 0 = the scene's
        public bool copied;         // video cases: the sailor crosses when Slingsby does, instead of the test sailor's roll tack
        public int variant;         // video sweep: which one thing differs from the model as it is (SweepNames)
        public int measured;        // video cases, rudder: 0 = straight over and held; 1 = put over as in Semb's tacks; 2 = put over and back as there
    }

    [Tooltip("Wind at 10 m (knots).")]
    [Min(3f)] public float windKnots = 16f;
    [Tooltip("Close-hauled course, degrees off the true wind.")]
    [Range(35f, 60f)] public float closeHauled = 45f;
    [Tooltip("Time sailed close-hauled before the rudder moves (s). 24 since 2026-12-10 (16 before): steering by the wind " +
             "the approach is within 0.01 kn of steady by then.")]
    [Min(5f)] public float settle = 24f;
    [Tooltip("Time allowed for the bow to get onto the new tack (s).")]
    [Min(5f)] public float tackTimeout = 20f;
    [Tooltip("Time sailed after the turn before the exit speed is read (s).")]
    [Min(2f)] public float afterTime = 8f;
    [Tooltip("Rudder and hiking rates. Hiking at Boat Controls' fastest crossing, 1.8 a second (0.7 until 2026-12-05, the " +
             "keyboard's until 2026-12-04: the sailor was not across until 3 to 5 s after head to wind and the boat lay over).")]
    [Min(1f)] public float rudderRate = 60f;
    [Min(0.1f)] public float hikeRate = 1.8f;
    [Tooltip("Sheet angle the automatic sailor starts from close-hauled; it eases further to hold the heel limit.")]
    [Range(5f, 40f)] public float closeHauledSheet = 20f;
    [Tooltip("Sheet angle pulled in to while turning up, in the cases that trim.")]
    [Range(0f, 30f)] public float turnSheet = 10f;
    [Range(0f, 25f)] public float heelLimit = 8f;
    [Tooltip("Sail trim held through every case, as a sailor sets it before tacking in this wind: Flat (1 = full) and Twist. " +
             "Flat 0.60, as flat as it goes (chosen 2026-12-10 after seeing the result, when the sail force moved to its cloth " +
             "area: the speed test's sailor sets 0.60 already at 15 kn; 0.70 before, which then gave 64.0 % instead of 79.0 %).")]
    [Range(SailWing.MinFlat, 1f)] public float sailFlat = 0.6f;
    [Range(0f, SailWing.MaxTwist)] public float sailTwist = AutoSailor.AutoTwist;
    [Tooltip("The automatic sailor's hiking while sailing a course, before and after the turn (AutoSailor, the speed test's; " +
             "chosen). The turn's own weight moves are below in the code.")]
    public AutoSailor.HikeGains hiking = AutoSailor.HikeGains.Gentle;
    [Tooltip("On (author's choice, 2026-12-08): before the turn the sailor hikes stiffly (0.04 per degree of heel, no roll " +
             "damping, moves at once) and keeps the boat a little heeled; 56.0 %. Off: the gentle sailor before and after the " +
             "turn; the approach falls into the slow, high state, 49.4 %.")]
    public bool stiffApproach = true;
    [Tooltip("Heel (either way) counted as a knockdown.")]
    [Range(30f, 90f)] public float knockdownDeg = 60f;
    [Tooltip("Sheet eased past the held angle once through the wind, in the cases that trim (12°, chosen).")]
    [Range(0f, 30f)] public float exitEase = 12f;
    [Tooltip("On (since 2026-12-10): the sailor sailing a course steers the bow at a fixed angle to the true wind, Close-Hauled " +
             "less Leeway Allowance, as a sailor steers by the wind. Off (before): steers the track over the ground and learns " +
             "the leeway, so a slow, sliding boat is pointed higher still; with the foils' lift lag that ran the approach into a stall.")]
    public bool steerByWind = true;
    [Tooltip("Leeway the bow is held above the close-hauled track when steering by the wind (5°, chosen: the leeway the " +
             "approach settled at when steering over the ground, before the lift lag).")]
    [Range(0f, 15f)] public float leewayAllowance = 5f;
    [Tooltip("Leeway allowance in the tack comparison (0 since 2026-12-18, author's choice: the bow at the study's 40° to the wind).")]
    [Range(0f, 15f)] public float paperLeewayAllowance = 0f;
    [Tooltip("After the tack, steering by the wind, the sailor bears away by up to this much below the close-hauled heading " +
             "while the boat is slow, less as the speed comes back to the entry speed (footing, as coaches teach; the angle is " +
             "chosen, no source gives one). 0 = off. Since 2026-12-10; 20 since 2026-12-18 (author's choice; 10 before).")]
    [Range(0f, 30f)] public float footDeg = 20f;
    [Tooltip("Off: no wind drag on hull, mast and sailor from the rudder moving until the new course (a diagnostic bracket).")]
    public bool windDragInTurn = true;
    [Tooltip("On (2026-12-18, author's choice): the sailor ducks under the boom from the rudder moving until the new course, " +
             "so the sailor's wind drag area falls to Windage's Duck Factor.")]
    public bool duckInTurn = true;
    [Tooltip("Diagnostic (2026-12-18, -tackopt stiffexit): after the tack the sailor hikes stiffly, as before it, until the speed is back to 95 % of the entry speed.")]
    public bool stiffExit = false;
    [Tooltip("Roll tack: hiking asked per degree of heel once through the wind (0.10, chosen; -tackopt rollgain=N).")]
    [Range(0f, 0.3f)] public float rollFlattenGain = 0.10f;
    [Tooltip("The sailor's hiking memory set as the turn ends (share of full hike on the new side; 0.8 since before 2026-12-18; -tackopt presum=N).")]
    [Range(0f, 1f)] public float exitHikeMemory = 0.8f;
    [Tooltip("Roll tack (2026-12-18, chosen technique, as coaches teach; no measured sizes): the sailor stays hiked on the old " +
             "side until head to wind, so the boat rolls to windward as the sail empties, then crosses and hikes hard to bring the " +
             "boat flat on the new tack, which swings the rig to windward through the air. On by default, chosen after seeing it: tack " +
             "comparison 35.6 -> 53.0 %, the course over ground 69 to 91° instead of 78 to 130° (no more sideways slide), Clark's " +
             "settling time 5.60 -> 4.98 s. Off: the sailor balances the boat on the way up and hikes only as the heel asks once " +
             "across (the sailor before).")]
    public bool rollTack = true;
    [Tooltip("Roll tack: windward heel before head to wind at which the sailor starts coming in (full in at 10° more; chosen).")]
    [Range(0f, 30f)] public float rollHeel = 10f;
    [Tooltip("After the tack the sheet stays eased by Exit Ease, less as the speed comes back to the entry speed, as the foot " +
             "does (2026-12-18, chosen). Off: the sheet goes straight back to the close-hauled angle at the new course, which at " +
             "1 kn asks more side force than the board can give, so it stalls and the boat slides. Off by default: on its own it made " +
             "the tack worse (35.6 -> 19.3 %; the eased sail lost more drive than the side force it saved).")]
    public bool easeUntilSpeed = false;

    public string Stage { get; private set; } = "";
    public string Summary { get; private set; } = "";

    const float Knot = Physical.Knot;

    static readonly Case[] Cases =
    {
        new Case { rudder = 30f },
        new Case { rudder = 20f },
        new Case { rudder = 15f },
        new Case { rudder = 15f, trimSheet = true },
        new Case { rudder = 30f, weightLeft = true },
        new Case { rudder = 30f, waves = true },
        new Case { rudder = 15f, waves = true },
        new Case { rudder = 30f, waves = true, extraSettle = 3.7f },
        new Case { rudder = 15f, waves = true, extraSettle = 3.7f },
    };

    static readonly Case[] PaperCases =
    {
        new Case { rudder = PaperRudder, trimSheet = true },
        new Case { rudder = 30f, trimSheet = true },
        new Case { rudder = PaperRudder, trimSheet = true, waves = true },
        new Case { rudder = PaperRudder, trimSheet = true, waves = true, extraSettle = 3.7f },
        // Clark (2014): 12 upwind tacks on a lake, wind 12.5 kn, mean largest rudder angle 49°; graded on the tack's duration
        new Case { rudder = ClarkRudder, trimSheet = true, wind = ClarkWind },
    };

    // the rudder is the study's 42°, fixed before the first run and not moved to meet the video's times
    // With the held waves every run meets the same sea, so one sailing of each kind is enough (2026-12-23); with the random ones five seeds, as before.
    Case[] VideoCases()
    {
        var list = new Case[CopyGroups.Length * VideoSeeds];
        for (int i = 0; i < list.Length; i++)
        {
            int kind = i / VideoSeeds;                               // CopyGroups
            list[i] = new Case { rudder = PaperRudder, trimSheet = true, waves = true, seed = i % VideoSeeds, copied = kind > 0, measured = Mathf.Max(kind - 1, 0) };
        }
        return list;
    }
    Case[] _videoCases;
    // -tackopt sweep with the video tack: the copied crossing with one thing changed at a time, to see what takes the speed in the turn (2026-12-23).
    // A diagnostic: every setting is put back afterwards.
    static readonly string[] SweepNames =
    {
        "as it is", "no wind drag from the rudder moving to the new course (a bracket, not physics)", "hull's wind drag by cross flow (Windage > Hull Cross Flow)",
        "the same wind at every height (Windage > Wind Slows Near Water off)", "the same wind at every height and cross flow", "sailor's push on the boat on (Sailor Reaction)",
        "added mass without its turning terms", "sheet left alone in the turn",
        "waves moved half a wave (crests where the troughs were)", "waves 1.6 times as high", "flat water", "waves moved 1 m back along the boat's course",
    };
    int SweepSeeds => HeldSea ? 1 : 3;
    bool _sweep, _oldCross, _oldSlow, _oldReaction, _oldTurning, _oldInTurn; AddedMass _added;

    // which: the numbers of the variants to sail, as "034"; empty = all
    Case[] SweepCases(string which)
    {
        var numbers = new System.Collections.Generic.List<int>();
        for (int v = 0; v < SweepNames.Length; v++) if (which.Length == 0 || which.Contains("0123456789abcdef"[v])) numbers.Add(v);
        _sweepNames = numbers.ConvertAll(v => SweepNames[v]).ToArray();
        var list = new Case[numbers.Count * SweepSeeds];
        for (int i = 0; i < list.Length; i++)
        {
            int v = numbers[i / SweepSeeds];
            list[i] = new Case { rudder = PaperRudder, trimSheet = v != 7, waves = true, copied = true, seed = i % SweepSeeds, variant = v };
        }
        return list;
    }
    Case[] _sweepCases; string[] _sweepNames;

    void ApplyVariant(int v)
    {
        _windage.hullCrossFlow = v == 2 || v == 4 || _oldCross;
        _windage.windSlowsNearWater = v != 3 && v != 4 && _oldSlow;
        windDragInTurn = v != 1 && _oldInTurn;
        if (_massModel != null) _massModel.sailorReaction = v == 5 || _oldReaction;
        if (_added != null) _added.turningTerms = v != 6 && _oldTurning;
    }

    static readonly string[] CopyGroups = { "test sailor", "crossing copied from the video", "crossing copied, rudder put over as measured by Semb", "crossing copied, whole rudder movement as measured by Semb" };

    string[] VideoGroups => _sweep ? _sweepNames : CopyGroups;
    int Seeds => _sweep ? SweepSeeds : VideoSeeds;

    // The rudder in Semb's six starboard tacks (their Figure 5, digitised 2026-12-22, ReferenceData/semb2025_starboard_rudder.csv): the mean, from the
    // angle each tack started at, lined up where the rudder is half over; seconds from the start of the movement, degrees. Another sailor, other wind (17.9 kn).
    static readonly float[] StudyRudder = { 0f, 6f, 9f, 14f, 23f, 30f, 37f, 41f, 40f, 38f, 39f, 40f, 37f, 32f, 22f, 11f, 4f, 1f };
    const float StudyRudderStep = 0.2f, StudyRudderHold = 2.2f;          // s between the values; when it starts to come back
    static float StudyRudderAt(float t)
    {
        float x = Mathf.Clamp(t / StudyRudderStep, 0f, StudyRudder.Length - 1f); int i = Mathf.Min((int)x, StudyRudder.Length - 2);
        return Mathf.Lerp(StudyRudder[i], StudyRudder[i + 1], x - i);
    }

    // The boat's speed through the water in the video (m/s) and its margin, fixed before the first comparison (2026-12-22). Read from how the hull moves
    // over the foam of its own wake (20 to 30 patches followed from frame to frame, every 0.2 s), so the camera's motion drops out; the hull's 4.23 m is the
    // scale. Margin: which foam is used, the hull's ends read by eye (2 px), the zoom, and the foam's own drift; not a statistical interval.
    // Check: the course over the foam came out at the hull's own heading, 0 to 3° off, before the tack. ReferenceData/london2012_tack_video.csv.
    // Changed 2026-12-23, after results were seen: the foam's own drift, measured from the waves' known speed (0.39 m/s to leeward), is taken off; it was 2.7, 2.1 and
    // 2.4 m/s over the foam, with an assumed 0.2 m/s in the margin. The margins stay.
    struct Reading { public string name; public float from, to, value, margin; public bool lowest; }
    static readonly Reading[] VideoSpeed =
    {
        new Reading { name = "speed before the tack (-2 to 0 s)", from = -2f, to = 0f, value = 2.57f, margin = 0.3f },
        new Reading { name = "lowest speed (0.5 to 3 s)", from = 0.5f, to = 3f, value = 1.71f, margin = 0.5f, lowest = true },
        new Reading { name = "speed after the tack (3 to 5 s)", from = 3f, to = 5f, value = 2.02f, margin = 0.5f },
    };
    const float SpeedWindow = 0.45f;         // s either side: the video's speeds are means over this, so the sim's are too
    int VideoSeeds => HeldSea ? 1 : 5;

    [Tooltip("The filmed tack in the waves read from the video (TackVideoWaves): the same crests at the same place and time in every run. " +
             "Off (-tackopt randomsea): random waves of the same height, five seeds, as before 2026-12-23.")]
    public bool videoWaves = true;
    bool HeldSea => video && videoWaves;
    // when the turn can be seen in the video's sense (bow 3° round), s after the rudder starts to move; the slower measured rudder later.
    // From the runs of 2026-12-22 and 23; it only places the waves under the boat.
    static float SeenAfter(Case c) => c.measured > 0 ? 0.6f : 0.4f;

    // Slingsby's crossing by eye from stills every 0.2 to 0.3 s, enlarged (2026-12-22, before the first run with it): seconds from the turn
    // that can be seen; -1 = hiked out on the old side, 0 = in the middle, 1 = hiked out on the new side. Times ± 0.2 s, sizes ± 0.2.
    // Up to 0.5 s the sail hides him: hiked out is assumed. After the last point the test sailor's balance takes over.
    static readonly Vector2[] VideoHike = { new Vector2(0.5f, -1f), new Vector2(0.8f, -0.4f), new Vector2(1.2f, 0f), new Vector2(1.5f, 0.1f), new Vector2(1.7f, 0.25f),
                                            new Vector2(2.1f, 0.45f), new Vector2(2.5f, 0.6f), new Vector2(2.7f, 0.8f), new Vector2(3.1f, 1f) };
    static float VideoHikeAt(float t)
    {
        if (t <= VideoHike[0].x) return VideoHike[0].y;
        for (int i = 1; i < VideoHike.Length; i++)
            if (t <= VideoHike[i].x) return Mathf.Lerp(VideoHike[i - 1].y, VideoHike[i].y, (t - VideoHike[i - 1].x) / (VideoHike[i].x - VideoHike[i - 1].x));
        return VideoHike[VideoHike.Length - 1].y;
    }

    /// <summary>The number after key= in a comma-separated option string, or NaN.</summary>
    static float OptValue(string opts, string key)
    {
        int i = opts.IndexOf("," + key + "=", System.StringComparison.Ordinal);
        if (i < 0) return float.NaN;
        i += key.Length + 2; int j = opts.IndexOf(',', i); if (j < 0) j = opts.Length;
        return float.TryParse(opts.Substring(i, j - i), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : float.NaN;
    }

    /// <summary>Set before Begin: compare with the on-water study instead of the usual cases.</summary>
    [System.NonSerialized] public bool paper;
    /// <summary>Set before Begin: the filmed tack (London 2012) instead of the usual cases.</summary>
    [System.NonSerialized] public bool video;
    bool Study => paper || video;                                // sailed as the study's boat: bow at 40°, looking ahead out of the turn
    const float ClarkWind = 12.5f, ClarkRudder = 49.13f, ClarkTackS = 5.75f, ClarkTackSd = 2.18f;   // Clark 2014, Table 2-4: all 12 tacks
    const float PaperWind = 9.2f / Knot, PaperRudder = 42f;      // knots; degrees (mean peak read from their figures)
    const float PaperCloseHauled = 40f;                          // degrees: half their mean course change (the bow, since 2026-12-18)
    float CloseHauled => Study ? PaperCloseHauled : closeHauled;
    float Lead => Study ? 0.5f * PaperRudder / rudderRate : 0f;  // s the sailor looks ahead coming out of a turn
    Case[] Active => _sweep ? _sweepCases : video ? _videoCases : paper ? PaperCases : Cases;
    float _paperWind = float.NaN;                                // -tackopt wind=: the comparison in another wind, a diagnostic (2026-12-23)
    float WindKnots => paper ? (float.IsNaN(_paperWind) ? PaperWind : _paperWind) : windKnots;
    float After => paper ? Mathf.Max(afterTime, 10f) : afterTime;
    string Stem => _sweep ? "tack_video_sweep" : video ? "tack_video" : paper ? "tack_paper" : "tack";

    // ---------- the filmed tack ----------
    const float VideoWaveHeight = 0.25f, VideoWaveLength = 5f, VideoWavesRightOfWind = 25f;   // m, m, degrees: assumed, assumed, read from the picture
    const float VideoTurnStart = 3f, VideoSteady = 5f, VideoAcross = 0.5f;   // degrees of turn that count as turning; ± degrees that count as steady; share of full hike that counts as on the new side (chosen)
    const float VideoEnd = 7.7f;                                             // s: the shot's length after the start of the tack
    static readonly float[] VideoStills = { -3.3f, -0.5f, 0f, 0.5f, 1f, 1.7f, 2.7f, 3.3f, 4.7f, 7.7f };
    // the hull's angle in the picture, by eye from stills (s from the start of the tack, degrees)
    static readonly Vector2[] VideoHull = { new Vector2(-0.5f, 26f), new Vector2(0.1f, 29f), new Vector2(0.7f, 35f), new Vector2(1.1f, 45f),
                                            new Vector2(1.7f, 52f), new Vector2(2.1f, 57f), new Vector2(3.3f, 71f) };
    struct Seen { public float t, twa, heel, hike, boom, picture, rudder; public Vector3 v; }          // one step of a video case
    readonly StringBuilder _compare = new StringBuilder();
    float[][] _videoTimes;
    // the video's times, and the limits agreed 2026-12-22: within 0.4 s (the reading's own error) good, within twice that fair
    const float VideoSail = 1.2f, VideoSailor = 2.2f, VideoHeading = 3.3f, VideoLimit = 0.4f;
    TackVideoView _view; GameObject _videoWeather; GerstnerWaveController _videoSea;
    WeatherController _oldSeaWeather; float _oldWaveLength, _oldWaveHeight; int _oldSeed;
    float _gradeSum; int _gradeN, _within;
    /// <summary>The graded tack comparison checks are derivative, against a study; the test sailor's settings were chosen after seeing the result: iterated against.</summary>
    public readonly TestGrade.Book Book = new TestGrade.Book();
    public int Passed => _within; public int Total => _gradeN; public float Grade => _gradeN > 0 ? _gradeSum / _gradeN : 0f;

    HullBuoyancy _hull; Rigidbody _rb; BoomRig _rig; SailCloth _cloth; SailorPose _sailor; FoilForces _foils;
    WeatherController _weather; HullHydrodynamics _hydro; BoatMassModel _massModel; Windage _windage; bool _oldWindage;
    FoilForces.Foil _rudder, _board;
    HelmTap _tHull, _tFoils, _tWind, _tHydro, _tAll;     // the force on the boat, read between the force scripts
    T Tap<T>() where T : HelmTap { var t = GetComponent<T>(); return t != null ? t : gameObject.AddComponent<T>(); }
    readonly StringBuilder _rep = new StringBuilder(), _table = new StringBuilder(), _series = new StringBuilder();
    string _dir;
    float _oldRudder, _oldSheet, _oldHike, _oldBoard, _oldFlat, _oldTwist;
    int _flatDone, _flatTotal, _wavesDone, _wavesTotal;
    bool _begun, _airRun;

    void Line(string s) { _rep.AppendLine(s); }
    static string F(float v, string fmt = "F2") => float.IsNaN(v) ? "" : v.ToString(fmt, Inv);

    /// <summary>Finds the parts of the boat; false (with a note in the report) if something is missing.</summary>
    public bool Begin()
    {
        _hull = GetComponent<HullBuoyancy>(); _rb = GetComponent<Rigidbody>();
        _rig = GetComponentInChildren<BoomRig>(true); _cloth = GetComponentInChildren<SailCloth>(true);
        _sailor = GetComponentInChildren<SailorPose>(true); _foils = GetComponent<FoilForces>();
        _weather = WeatherController.Instance; _hydro = GetComponent<HullHydrodynamics>(); _massModel = GetComponent<BoatMassModel>();
        _windage = GetComponent<Windage>(); _oldWindage = _windage != null && _windage.apply;
        _dir = ProjectPaths.Results;
        Directory.CreateDirectory(_dir);
        _rep.Clear(); _table.Clear(); _series.Clear(); Summary = "";
        _flatDone = _flatTotal = _wavesDone = _wavesTotal = 0;
        _gradeSum = 0f; _gradeN = _within = 0; Book.Clear();
        _rudder = _board = null;
        if (_foils != null && _foils.foils != null)
            foreach (var f in _foils.foils) if (f != null) { if (f.isRudder) _rudder = f; else _board = f; }
        Line((video ? "VIDEO TACK (London 2012 Laser medal race, Slingsby, 21:12-21:23)  " : paper ? "TACK COMPARISON with Semb et al. 2025  " : "TACK TEST  ") + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") +
             (paper ? "   (flat water, rudder 42° graded; the rest shown)" : "   (diagnostic, nothing is graded)"));
        if (_rig == null || _cloth == null || _sailor == null || _rudder == null || _board == null || _hydro == null)
        {
            Line("   cannot run: the boat lacks a rig, sail, sailor, hull hydrodynamics, rudder or centreboard");
            File.WriteAllText(Path.Combine(_dir, Stem + "_report.txt"), _rep.ToString());
            Summary = "could not run";
            return false;
        }
        _oldRudder = _foils.rudderAngle; _oldSheet = _rig.sheetMaxAngle; _oldHike = _sailor.hike; _oldBoard = _foils.boardUp;
        _oldFlat = _rig.wing.flat; _oldTwist = _rig.wing.twist;
        _rig.wing.flat = sailFlat; _rig.wing.twist = sailTwist;
        // diagnostic player argument (2026-12-18): -tackopt roll,ease,noroll,noease switches Roll Tack and Ease Until Speed for this run
        string opt = "," + (ProjectPaths.Argument("-tackopt") ?? "") + ",";
        if (opt.Contains(",roll,")) rollTack = true; if (opt.Contains(",noroll,")) rollTack = false;
        if (opt.Contains(",ease,")) easeUntilSpeed = true; if (opt.Contains(",noease,")) easeUntilSpeed = false;
        // and (2026-12-18, the entry speed) sheet=N: Close-Hauled Sheet; lee=N: Leeway Allowance; flat=N, twist=N: the sail trim held
        float oSheet = OptValue(opt, "sheet"), oLee = OptValue(opt, "lee"), oFlat = OptValue(opt, "flat"), oTwist = OptValue(opt, "twist");
        if (!float.IsNaN(oSheet)) closeHauledSheet = oSheet;
        if (!float.IsNaN(oLee)) leewayAllowance = paperLeewayAllowance = oLee;
        if (!float.IsNaN(oFlat)) sailFlat = oFlat;
        if (!float.IsNaN(oTwist)) sailTwist = oTwist;
        // and (2026-12-18, the exit speed) nowindturn: no wind drag from the rudder moving until the new course; exitease=N, foot=N
        int windAt = opt.IndexOf(",wind=");
        _paperWind = windAt >= 0 && float.TryParse(opt.Substring(windAt + 6).Split(',')[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float w) ? w : float.NaN;
        videoWaves = !opt.Contains(",randomsea,");
        if (opt.Contains(",nowindturn,")) windDragInTurn = false;
        if (opt.Contains(",noduck,")) duckInTurn = false;
        if (opt.Contains(",stiffexit,")) stiffExit = true;
        float oPre = OptValue(opt, "presum"); if (!float.IsNaN(oPre)) exitHikeMemory = oPre;
        float oGain = OptValue(opt, "rollgain"); if (!float.IsNaN(oGain)) rollFlattenGain = oGain;
        float oEase = OptValue(opt, "exitease"), oFoot = OptValue(opt, "foot");
        if (!float.IsNaN(oEase)) exitEase = oEase;
        if (!float.IsNaN(oFoot)) footDeg = oFoot;
        _rig.wing.flat = sailFlat; _rig.wing.twist = sailTwist;
        if (video && (opt.Contains(",sweep,") || opt.Contains(",sweep=")) && _windage != null)
        {
            _sweep = true; int at = opt.IndexOf(",sweep="); _sweepCases = SweepCases(at < 0 ? "" : opt.Substring(at + 7).Split(',')[0]); _added = GetComponent<AddedMass>();
            _oldCross = _windage.hullCrossFlow; _oldSlow = _windage.windSlowsNearWater;
            _oldReaction = _massModel != null && _massModel.sailorReaction; _oldTurning = _added != null && _added.turningTerms; _oldInTurn = windDragInTurn;
        }
        else if (_windage != null && (opt.Contains(",crossflow,") || opt.Contains(",evenwind,")))   // the same two switches for the tack comparison
        {
            _airRun = true; _oldCross = _windage.hullCrossFlow; _oldSlow = _windage.windSlowsNearWater;
            _windage.hullCrossFlow |= opt.Contains(",crossflow,"); _windage.windSlowsNearWater &= !opt.Contains(",evenwind,");
        }
        if (opt.Length > 2) Line($"   DIAGNOSTIC -tackopt {opt.Trim(',')}");
        _begun = true;
        _tHull = Tap<HelmTapAfterHull>(); _tFoils = Tap<HelmTapAfterFoils>(); _tWind = Tap<HelmTapAfterWindage>();
        _tHydro = Tap<HelmTapAfterHydro>(); _tAll = Tap<HelmTapAfterAll>();
        Line($"   wind {WindKnots:F1} kn at the sail, {(_windage != null && _windage.windSlowsNearWater ? "slower near the water (Windage)" : "the same at every height")}, boat {_rb.mass:F0} kg, close-hauled: " + (steerByWind ? $"bow {CloseHauled - (Study ? paperLeewayAllowance : leewayAllowance):F0}° off the wind" : $"{CloseHauled:F0}° off the wind over ground") + ", board down");
        Line($"   sail held flat {sailFlat:F2}, twist {sailTwist:F2} (set before the tack; 1.00 and 0 = the sail as full as before)");
        Line($"   rudder to the case's angle at {rudderRate:F0}°/s and held; weight across at {hikeRate:F1}/s; rudder reversed if the boat goes backwards");
        Line($"   completed = bow reaches {CloseHauled - 10f:F0}° off the wind on the new tack within {tackTimeout:F0} s{(Study ? $" (seen {Lead:F2} s ahead by the turn rate)" : "")}");
        Line($"   sailor: roll tack {(rollTack ? "on" : "off")}, sheet eased after the tack until the speed returns {(easeUntilSpeed ? "on" : "off")}, ducks under the boom in the turn {(duckInTurn && _windage != null ? $"on (wind drag area x {_windage.duckFactor:F2})" : "off")}");
        if (exitEase != 12f || !windDragInTurn) Line($"   VARIANT: sheet eased {exitEase:F0}° past the held angle after head to wind (12° normally){(windDragInTurn ? "" : "; no wind drag on hull, mast and sailor during the turn")}");
        Line($"   knockdown = heel past {knockdownDeg:F0}°; clean = new course reached and no knockdown up to {After:F0} s after the turn");
        _table.AppendLine("case,sea,rudder_deg,sheet,weight,clean,through_wind,new_course,knockdown,t_knockdown_s,went_backwards,t_head_to_wind_s,t_new_course_s,speed_start_kn,speed_head_to_wind_kn,speed_lowest_forward_kn," +
                          "speed_after_kn,max_heel_to_head_wind_deg,max_heel_deg,peak_yaw_rate_deg_s,furthest_deg,rudder_attack_first2s_deg,window_s,lost_total_kn,lost_hull_kn,lost_rudder_kn,lost_board_kn,lost_sail_kn,lost_other_kn," +
                          "moment_rudder_Nm,moment_board_Nm,moment_sail_Nm");
        _series.AppendLine("case,t,twa_deg,speed_kn,forward_kn,yaw_rate_deg_s,rudder_deg,rudder_attack_deg,heel_deg,hike,sheet_deg,hull_N,rudder_N,board_N,sail_N,rudder_Nm,board_Nm,sail_Nm," +
                           "mass_kg,board_attack_deg,I_sail,I_board_lift,I_board_drag,I_rudder_lift,I_rudder_drag,I_resist,I_hull_side,I_cross_flow,I_wind,I_added_mass,I_all,I_sailor_motion");
        if (video)
        {
            _videoCases = VideoCases();
            _videoTimes = System.Array.ConvertAll(Active, _ => new float[12]);
            _compare.Clear();
            _compare.AppendLine("case,t,twa_deg,heel_deg,hike_shown,boom_deg,picture_angle_deg,speed_kn,rudder_deg");
            Line("   ASSUMED, fixed before the first run: rudder and bow angle from Semb et al. 2025 (another sailor), sailor's mass the project's, not Slingsby's;");
            if (HeldSea) Line("   waves held as read from the video (TackVideoWaves): the same crests at the same place and time in every run, so one sailing of each kind; 0.12 m high (theory), 2.1 m long (measured);");
            else Line($"   waves {VideoWaveHeight:F2} m high and {VideoWaveLength:F0} m long (peak), coming from {VideoWavesRightOfWind:F0}° to the right of the wind (read from the picture, ± 10°);");
            Line($"   camera {TackVideoView.LookDown:F0}° down, rolled {TackVideoView.Roll:F0}°, wind from {TackVideoView.WindFromLeft:F0}° left of its line of sight (fitted), {TackVideoView.Distance:F0} m away (assumed).");
            Line("   Speed comes from the physics. The boat is not moved or held after it is put on the course. Not graded.");
        }
        return true;
    }

    // the filmed sea: its own size and direction, through a weather only the waves read (the sail keeps the real one)
    void SetVideoSea(GerstnerWaveController sea, float tws, Vector3 windFrom, int seed)
    {
        if (_videoWeather == null)
        {
            _videoSea = sea; _oldSeaWeather = sea.weather; _oldWaveLength = sea.wavelengthScale; _oldWaveHeight = sea.heightScale; _oldSeed = sea.seed;
            _videoWeather = new GameObject("Tack video waves");
            _videoWeather.SetActive(false);                      // never enabled, so it does not become WeatherController.Instance
            sea.weather = _videoWeather.AddComponent<WeatherController>();
        }
        Vector3 from = Quaternion.AngleAxis(VideoWavesRightOfWind, Vector3.up) * windFrom;
        sea.weather.SetWind(tws, Mathf.Atan2(-from.z, -from.x) * Mathf.Rad2Deg);
        sea.wavelengthScale = VideoWaveLength / (0.83f * tws * tws);                                       // the controller's own formulas, turned round
        sea.heightScale = VideoWaveHeight / (sea.heightCoefficient * Mathf.Pow(tws, sea.heightExponent));
        sea.seed = seed != 0 ? seed : _oldSeed;
    }

    public void Restore()
    {
        if (_view != null) { _view.Close(); _view = null; }
        FindAnyObjectByType<GerstnerWaveController>()?.ReleaseWaves();
        if (_videoWeather != null)
        {
            _videoSea.weather = _oldSeaWeather; _videoSea.wavelengthScale = _oldWaveLength; _videoSea.heightScale = _oldWaveHeight; _videoSea.seed = _oldSeed;
            Destroy(_videoWeather); _videoWeather = null;
        }
        if (_sweep) { ApplyVariant(0); _sweep = false; }
        if (_airRun) { _windage.hullCrossFlow = _oldCross; _windage.windSlowsNearWater = _oldSlow; _airRun = false; }
        if (!_begun) return;
        _begun = false;
        if (_foils != null) { _foils.rudderAngle = _oldRudder; _foils.boardUp = _oldBoard; }
        if (_rig != null) { _rig.sheetMaxAngle = _oldSheet; _rig.wing.flat = _oldFlat; _rig.wing.twist = _oldTwist; }
        if (_sailor != null) _sailor.hike = _oldHike;
        if (_windage != null) { _windage.apply = _oldWindage; _windage.duck = 0f; }
    }

    public void Finish()
    {
        if (video) VideoSummary();
        if (_view != null && _view.HasFilm) Debug.Log($"Tack video view: the film was at most {_view.WorstFilmOffset:F2} s from the simulation's clock.");
        if (paper) PaperSummary();
        Line("");
        Summary = $"{_flatDone}/{_flatTotal} clean tacks on flat water, {_wavesDone}/{_wavesTotal} in waves";
        if (paper) Summary = $"grade {TestGrade.Percent(Grade)}, {_within}/{_gradeN} within limit; " + Summary;
        Line("RESULT  " + Summary);
        File.WriteAllText(Path.Combine(_dir, Stem + "_report.txt"), _rep.ToString());
        File.WriteAllText(Path.Combine(_dir, Stem + ".csv"), _table.ToString());
        File.WriteAllText(Path.Combine(_dir, Stem + "_series.csv"), _series.ToString());
        if (video) File.WriteAllText(Path.Combine(_dir, Stem + "_compare.csv"), _compare.ToString());
        _weather.SetWind(0f, _weather.windDirection);
        _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
        Debug.Log(_rep.ToString());
        Restore();
        Stage = "";
    }

    // upright, heading along the course, already moving
    void PutOnCourse(Vector3 course, float speed)
    {
        Vector3 com = _rb.worldCenterOfMass;
        Quaternion level = Quaternion.FromToRotation(_hull.HullUp, Vector3.up);
        Vector3 heading = Flat(level * _hull.HullForward).normalized;
        Quaternion q = Quaternion.AngleAxis(Vector3.SignedAngle(heading, course, Vector3.up), Vector3.up) * level;
        _rb.rotation = q * _rb.rotation;
        _rb.position = com + q * (_rb.position - com);
        transform.SetPositionAndRotation(_rb.position, _rb.rotation);
        Physics.SyncTransforms();
        _hull.PlaceAtWaterline();
        _rb.linearVelocity = course * speed; _rb.angularVelocity = Vector3.zero;
    }

    class Mean
    {
        int _n; double _s;
        public void Add(float x) { _n++; _s += x; }
        public float Value => _n == 0 ? float.NaN : (float)(_s / _n);
    }

    /// <summary>Runs the flat-water cases or the cases in waves; the caller has set the sea.</summary>
    public IEnumerator RunCases(GerstnerWaveController sea, bool waves)
    {
        Line("");
        Line(waves ? "IN THE WAVES OF THIS WIND" : "FLAT WATER");
        for (int index = 0; index < Active.Length; index++)
        {
            Case c = Active[index];
            if (c.waves != waves) continue;
            int id = index + 1;
            string name = $"{id}: rudder {c.rudder:F0}°, sheet {(c.trimSheet ? "trimmed" : "held")}{(c.weightLeft ? ", weight left out" : "")}{(c.extraSettle > 0f ? ", other waves" : "")}{(video ? $", wave seed {(c.seed != 0 ? c.seed.ToString(Inv) : "the scene's")}, {VideoGroups[index / Seeds]}" : "")}";
            Stage = $"case {id}/{Active.Length}: rudder {c.rudder:F0}°{(waves ? " in waves" : "")}, settling";

            // the same layout whatever heading the boat has: the wind comes from the close-hauled angle to starboard of where it points now
            Vector3 now = Flat(_hull.HullForward).normalized;
            Vector3 from = Quaternion.AngleAxis(CloseHauled, Vector3.up) * now;
            float tws = (c.wind > 0f ? c.wind : WindKnots) * Knot;
            _weather.SetWind(tws, Mathf.Atan2(-from.z, -from.x) * Mathf.Rad2Deg);
            if (_sweep) ApplyVariant(c.variant);
            bool held = waves && HeldSea;
            if (video && !held) SetVideoSea(sea, tws, from, c.seed);
            if (held) sea.ReleaseWaves();
            else if (waves) { sea.SnapToWeather(); sea.ResetPhases(); }
            Vector3 oldCourse = Quaternion.AngleAxis(-CloseHauled, Vector3.up) * from;   // wind on the starboard side
            Vector3 newCourse = Quaternion.AngleAxis(CloseHauled, Vector3.up) * from;    // wind on the port side
            // where the bow is held by the wind. The comparison holds the bow at the study's 40° with no allowance (author's choice,
            // 2026-12-18): with the 5° allowance the bow was at 35°, entry 2.07 m/s against 2.43 and a 69° course change against 80
            float bowOff = CloseHauled - (steerByWind ? (Study ? paperLeewayAllowance : leewayAllowance) : 0f);
            Vector3 oldBow = Quaternion.AngleAxis(-bowOff, Vector3.up) * from, newBow = Quaternion.AngleAxis(bowOff, Vector3.up) * from;
            _sailor.hike = 0f; _foils.rudderAngle = 0f; _foils.boardUp = 0f;
            _rig.sheetMaxAngle = closeHauledSheet + 5f;
            PutOnCourse(oldCourse, 5f * Knot);
            var seen = new System.Collections.Generic.List<Seen>(); int still = 0;
            Quaternion attitude = TackVideoView.Attitude(from);
            if (video)
            {
                if (_view == null) _view = TackVideoView.Open(_hull.transform, sea);
                if (_view != null) { _view.time = -100f; _view.seenAfter = SeenAfter(c); _view.Aim(from, sea.BaseHeight); }
                if (index == 0 && !held) Line($"   waves: significant height {sea.LiveWaveHeight:F2} m");
            }

            var sailor = new AutoSailor(); sailor.Reset(_hull.HeelDeg, ease: 5f);
            float t0 = Time.fixedTime, start = settle + c.extraSettle;

            // the held waves: their time zero is the moment the turn is seen, and their origin the place where the boat is then. The place is foreseen
            // from the boat's speed during the approach and left alone for the last 2 s, so the waves do not move under the boat in the turn.
            bool placed = false; float seenAt = start + SeenAfter(c), pace = 1f; Vector3 pacing = 5f * Knot * oldCourse;
            Vector3 WavesBack() => c.variant == 11 ? -1f * oldCourse : Vector3.zero;
            if (held)
            {
                var list = (GerstnerWaveController.HeldWave[])TackVideoWaves.Waves.Clone();
                if (c.variant == 8) for (int i = 0; i < list.Length; i++) list[i].phase += Mathf.PI;
                sea.HoldWaves(list, from, _rb.position + pacing * seenAt + WavesBack(), t0 + seenAt, c.variant == 9 ? 1.6f : c.variant == 10 ? 0.001f : 1f);
            }

            // the turn
            bool turning = false, across = false, done = false, backwards = false, windowOpen = false;
            float tTurn = 0f, tAcross = float.NaN, tDone = float.NaN, tEnd = float.NaN;
            float speedStart = float.NaN, speedAcross = float.NaN, lowest = float.MaxValue, speedAfter = float.NaN;
            float maxHeel = 0f, maxHeelUp = 0f, peakYaw = 0f, furthest = -CloseHauled, oldSide = 1f, heldSheet = 0f, oldHike = 0f;
            float tDown = float.NaN;
            float twaTurn = 0f, tSeen = float.NaN, rudderStart = 0f; bool copying = c.copied, following = c.measured > 0;       // the video's clock starts when the bow has visibly turned
            bool downToWindward = false;
            var attack = new Mean(); var mRudder = new Mean(); var mBoard = new Mean(); var mSail = new Mean();
            double iHull = 0, iRudder = 0, iBoard = 0, iSail = 0;
            float window = 0f, windowEndSpeed = float.NaN;
            Vector3 vPrev = Flat(_rb.linearVelocity);
            int step = 0;
            var imp = new double[12];        // N·s along the velocity since 1 s before the rudder moves, in the columns' order
            var settleTrack = new System.Collections.Generic.List<Vector2>();   // (time from the rudder moving, bow angle to the wind °), for Clark's settling time
            var track = new System.Collections.Generic.List<Vector3>();   // (time from the rudder moving, speed over ground m/s, course °)
            var before = new Mean(); float helmLow = float.MaxValue, helmHigh = float.MinValue;

            while (true)
            {
                yield return new WaitForFixedUpdate();
                float dt = Time.fixedDeltaTime, t = Time.fixedTime - t0;
                Vector3 f = Flat(_hull.HullForward).normalized, v = Flat(_rb.linearVelocity);
                float u = Vector3.Dot(v, f), kn = v.magnitude / Knot;
                float twa = Vector3.SignedAngle(from, f, Vector3.up);          // - starboard tack, 0 head to wind, + port tack
                float yaw = _rb.angularVelocity.y * Mathf.Rad2Deg;
                Vector3 lee = Vector3.Cross(Vector3.up, f).normalized;
                if (Vector3.Dot(lee, -from) < 0f) lee = -lee;
                float heel = Mathf.Asin(Mathf.Clamp(Vector3.Dot(_hull.HullUp, lee), -1f, 1f)) * Mathf.Rad2Deg;   // + to leeward

                if (held && t < start - 2f)
                {
                    pacing = Vector3.Lerp(pacing, v, dt / pace); pace = Mathf.Min(pace + dt, 6f);
                    sea.HeldOrigin = Vector3.MoveTowards(sea.HeldOrigin, _hull.CentrelinePointWorld + pacing * (seenAt - t) + WavesBack(), 1.5f * dt);
                }

                if (held && t >= seenAt && !placed)
                {
                    placed = true; Vector3 miss = Flat(_hull.CentrelinePointWorld + WavesBack() - sea.HeldOrigin);
                    Line($"   the waves lie {miss.magnitude * 100f:F0} cm from their place under the boat at {SeenAfter(c):F1} s after the rudder (their time zero); significant height {sea.LiveWaveHeight:F2} m");
                }
                if (video)
                {
                    float vt = t - start;
                    if (vt >= -4f) seen.Add(new Seen { t = vt, twa = twa, heel = heel, hike = _sailor.Smoothed, boom = _rig.SignedAngleDeg, picture = TackVideoView.PictureAngle(attitude, _hull.HullForward), rudder = _foils.rudderAngle, v = v });
                    if (_view != null)
                    {
                        _view.time = vt;
                        if (!_sweep && (index == 0 || index == VideoSeeds) && still < VideoStills.Length && vt >= VideoStills[still])      // the first case only: the same moments as the video's stills
                        {
                            string folder = Path.Combine(ProjectPaths.Root, "Logs", "tack_video"); Directory.CreateDirectory(folder);
                            _view.SaveNext(Path.Combine(folder, $"{(c.copied ? "copied" : "auto")}_{still:00}_{VideoStills[still].ToString("+0.0;-0.0", Inv)}s.png")); still++;
                        }
                    }
                }
                if (paper && turning) settleTrack.Add(new Vector2(t - tTurn, twa));
                if (paper && t >= start - 6f) track.Add(new Vector3(t - start, v.magnitude, Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg));
                if (paper && !turning && t >= start - 4f)
                {
                    float helm = -_foils.rudderAngle;     // starboard tack: rudder to port bears away = weather helm
                    before.Add(helm); helmLow = Mathf.Min(helmLow, helm); helmHigh = Mathf.Max(helmHigh, helm);
                }

                if (!turning && t >= start)
                {
                    turning = windowOpen = true; tTurn = t; speedStart = kn; twaTurn = twa; rudderStart = _foils.rudderAngle;
                    oldHike = _sailor.hike; oldSide = oldHike >= 0f ? 1f : -1f; heldSheet = _rig.sheetMaxAngle;
                    Stage = $"case {id}/{Active.Length}: rudder {c.rudder:F0}°{(waves ? " in waves" : "")}, tacking";
                }

                // what acted during the step just taken (along the velocity it started with) and about the centre of mass
                Vector3 along = vPrev.sqrMagnitude > 0.04f ? vPrev.normalized : f;
                Vector3 com = _rb.worldCenterOfMass;
                Vector3 fRudder = _rudder.lift + _rudder.drag, fBoard = _board.lift + _board.drag, fSail = _cloth.SailForce * _cloth.boatForceScale;
                Vector3 sailPoint = _rig.WingActive ? _rig.WingPoint : _cloth.CentreOfEffort;
                float hullN = -Vector3.Dot(f, along) * Mathf.Sign(u) * _hydro.ResistanceN;
                float rudderN = Vector3.Dot(fRudder, along), boardN = Vector3.Dot(fBoard, along), sailN = Vector3.Dot(fSail, along);
                float rudderM = fRudder == Vector3.zero ? 0f : Vector3.Cross(_rudder.centreOfPressure - com, fRudder).y;
                float boardM = fBoard == Vector3.zero ? 0f : Vector3.Cross(_board.centreOfPressure - com, fBoard).y;
                float sailM = Vector3.Cross(sailPoint - com, fSail).y;
                vPrev = v;
                if (t >= start - 1f)
                {
                    float Along(Vector3 force) => Vector3.Dot(force, along);
                    float sail = Along(fSail);
                    float shove = _massModel != null ? Along(_massModel.SailorReactionForce) : 0f;
                    float[] part =
                    {
                        sail, Along(_board.lift), Along(_board.drag), Along(_rudder.lift), Along(_rudder.drag), hullN,
                        Along(_tHydro.Force - _tWind.Force) - hullN,       // the hull's side force (in waves: heave forces leaning too)
                        Along(_tHull.Force) - sail - shove,                // water crossing the hull sideways (in waves: wave slope too)
                        Along(_tWind.Force - _tFoils.Force),               // wind on hull, mast and sailor
                        Along(_tAll.Force - _tHydro.Force),                // the added-mass correction (and the rig in the water)
                        Along(_tAll.Force),                                // everything: mass x change of speed
                        shove                                              // the push of the sailor moving in the boat
                    };
                    for (int i = 0; i < part.Length; i++) imp[i] += part[i] * dt;
                }
                sailor.TrackRoll(_hull.HeelDeg, dt);

                if (turning)
                {
                    maxHeel = Mathf.Max(maxHeel, Mathf.Abs(_hull.HeelDeg));
                    if (u < -0.1f) backwards = true;
                    if (float.IsNaN(tDown) && Mathf.Abs(_hull.HeelDeg) > knockdownDeg) { tDown = t - tTurn; downToWindward = heel < 0f; }
                }

                if (turning && !done)
                {
                    float since = t - tTurn;
                    if (!across) maxHeelUp = Mathf.Max(maxHeelUp, Mathf.Abs(_hull.HeelDeg));
                    peakYaw = Mathf.Max(peakYaw, yaw);
                    furthest = Mathf.Max(furthest, twa);
                    lowest = Mathf.Min(lowest, u / Knot);
                    if (since <= 2f) attack.Add(Mathf.Abs(Mathf.DeltaAngle(0f, _rudder.angleOfAttackDeg)));
                    if (windowOpen)
                    {
                        iHull += hullN * dt; iRudder += rudderN * dt; iBoard += boardN * dt; iSail += sailN * dt;
                        mRudder.Add(rudderM); mBoard.Add(boardM); mSail.Add(sailM);
                        window += dt; windowEndSpeed = kn;
                        if ((!across && twa >= 0f) || u <= 0f) windowOpen = false;
                    }
                    if (!across && twa >= 0f) { across = true; tAcross = since; speedAcross = kn; }
                    if (across && twa + Lead * Mathf.Max(0f, yaw) >= CloseHauled - 10f) { done = true; tDone = since; tEnd = t; sailor.CourseOffset = sailor.RudderTrim = 0f; sailor.HikeSum = -exitHikeMemory * oldSide; }
                    else if (since >= tackTimeout) { done = true; tEnd = t; sailor.CourseOffset = sailor.RudderTrim = 0f; sailor.HikeSum = 0f; }
                }

                // ---------- the sailor ----------
                Vector3 course = across || (done && !float.IsNaN(tDone)) ? newCourse : oldCourse;
                bool inTurn = turning && !done;
                if (_windage != null)
                {
                    _windage.apply = _oldWindage && (windDragInTurn || !inTurn);
                    // the sailor ducks under the boom while the boat turns through the wind (2026-12-18), up and down at 2 a second
                    _windage.duck = Mathf.MoveTowards(_windage.duck, duckInTurn && inTurn ? 1f : 0f, 2f * dt);
                }
                if (inTurn)
                {
                    float want = u < -0.15f ? -c.rudder : c.rudder;
                    _foils.rudderAngle = Mathf.MoveTowards(_foils.rudderAngle, want, rudderRate * dt);
                    // weight: balance the boat on the way up; once through the wind cross to the new side and hike as the heel asks
                    float balance = -0.03f * _hull.HeelDeg - 0.01f * sailor.HeelRate;   // 0.08 and 0.03 until 2026-12-07 (pumped the roll; chosen)
                    float hikeWant = across ? Mathf.Clamp(-oldSide * 0.15f + balance, -1f, 1f)
                                   : c.weightLeft ? oldHike : Mathf.Clamp(balance, -1f, 1f);
                    // roll tack: hold the weight out until head to wind, then flatten the boat hard (gain chosen)
                    // before head to wind the weight comes in as the windward roll passes Roll Heel, so a slow turn does not lie down to windward
                    if (rollTack) hikeWant = across ? Mathf.Clamp(-rollFlattenGain * _hull.HeelDeg - 0.02f * sailor.HeelRate, -1f, 1f)
                                                    : Mathf.Lerp(oldHike, Mathf.Clamp(balance, -1f, 1f), Mathf.Clamp01((-heel - rollHeel) / 10f));
                    _sailor.hike = Mathf.MoveTowards(_sailor.hike, hikeWant, hikeRate * dt);
                    float sheetTurn = !c.trimSheet ? heldSheet : across ? heldSheet + exitEase : turnSheet;
                    if (across) sheetTurn += 2f * Mathf.Max(0f, heel - heelLimit);      // ease if the new tack heels the boat
                    _rig.sheetMaxAngle = Mathf.MoveTowards(_rig.sheetMaxAngle, Mathf.Min(sheetTurn, 90f), 30f * dt);
                }
                else
                {
                    // sailing a course (before the turn, and after it): the speed test's sailor
                    float damping = turning && Study ? 0.8f * Lead : 0.05f;      // paper: steer for where the bow is heading
                    Vector3 aim = !steerByWind ? course : course == newCourse ? newBow : oldBow;
                    if (steerByWind && course == newCourse && footDeg > 0f && speedStart > 0.1f)
                        aim = Quaternion.AngleAxis(footDeg * Mathf.Clamp01(1f - kn / speedStart), Vector3.up) * aim;   // + bears away on port
                    float steer = sailor.Steer(f, v, aim, _rb.angularVelocity.y, dt, overGround: !steerByWind, damping: damping);
                    if (u < -0.15f) steer = -steer;
                    _foils.rudderAngle = Mathf.MoveTowards(_foils.rudderAngle, steer, rudderRate * dt);
                    // stiffApproach: before 2026-12-08 the sailor before the turn hiked harder (0.04 per degree), with no roll
                    // damping, and moved at once; a sailor that stiff pumps the roll once the sailor's push on the boat is on
                    var gains = stiffApproach && (!turning || (stiffExit && done && kn < 0.95f * speedStart))
                        ? new AutoSailor.HikeGains { heel = 0.04f, rollRate = 0f, integral = 0.02f, rate = float.PositiveInfinity }
                        : new AutoSailor.HikeGains { heel = hiking.heel, rollRate = hiking.rollRate, integral = hiking.integral, rate = hikeRate };
                    _sailor.hike = sailor.Hike(_sailor.hike, _hull.HeelDeg, dt, gains);
                    float ease = sailor.EaseFor(heel, heelLimit, dt, 60f);
                    float slowEase = easeUntilSpeed && done && speedStart > 0.1f ? exitEase * Mathf.Clamp01(1f - kn / speedStart) : 0f;
                    float sheetWant = Mathf.Min(closeHauledSheet + ease + slowEase + AutoSailor.Overshoot(heel, heelLimit), 90f);
                    _rig.sheetMaxAngle = Mathf.MoveTowards(_rig.sheetMaxAngle, sheetWant, 30f * dt);
                }

                if (turning && following)
                {
                    // measured = 1: put over as measured and held, until the test sailor brings it back (the bow near the new course); 2: the whole movement
                    float since = t - tTurn;
                    if (c.measured == 1 && done) following = false;
                    else if (since >= (StudyRudder.Length - 1) * StudyRudderStep && c.measured == 2) { following = false; sailor.CourseOffset = sailor.RudderTrim = 0f; }
                    else _foils.rudderAngle = rudderStart + StudyRudderAt(c.measured == 1 ? Mathf.Min(since, StudyRudderHold) : since);
                }
                if (turning && copying)
                {
                    if (float.IsNaN(tSeen) && twa - twaTurn > VideoTurnStart) tSeen = t;
                    float tv = float.IsNaN(tSeen) ? -1f : t - tSeen;
                    // SailorPose shows a moving hike about Hike Damp late, so it is asked for that much ahead: what is shown follows the video
                    _sailor.hike = -oldSide * VideoHikeAt(tv + _sailor.hikeDamp);
                    if (tv >= VideoHike[VideoHike.Length - 1].x) { copying = false; sailor.HikeSum = _sailor.hike; }
                }

                if (step++ % 5 == 0 && t >= start - 1f)
                    _series.AppendLine(string.Join(",", id.ToString(Inv), F(t - start), F(twa, "F1"), F(kn), F(u / Knot), F(yaw, "F1"), F(_foils.rudderAngle, "F1"),
                                                   F(_rudder.angleOfAttackDeg, "F1"), F(heel, "F1"), F(_sailor.hike), F(_rig.sheetMaxAngle, "F1"),
                                                   F(hullN, "F0"), F(rudderN, "F0"), F(boardN, "F0"), F(sailN, "F0"), F(rudderM, "F0"), F(boardM, "F0"), F(sailM, "F0"),
                                                   F(_rb.mass, "F1"), F(_board.angleOfAttackDeg, "F1"), string.Join(",", System.Array.ConvertAll(imp, x => F((float)x, "F1")))));

                if (float.IsNaN(_rb.position.y)) break;
                if (done && t - tEnd >= After) { speedAfter = kn; break; }
            }

            bool onCourse = !float.IsNaN(tDone), knocked = !float.IsNaN(tDown), clean = onCourse && !knocked;
            if (waves) { _wavesTotal++; if (clean) _wavesDone++; } else { _flatTotal++; if (clean) _flatDone++; }
            double mass = _rb.mass * (1f + (_hydro.addedMass ? _hydro.surgeAddedMassFraction : 0f));
            float Lost(double impulse) => (float)(-impulse / mass) / Knot;
            float total = speedStart - windowEndSpeed;
            float lHull = Lost(iHull), lRudder = Lost(iRudder), lBoard = Lost(iBoard), lSail = Lost(iSail);
            float other = total - lHull - lRudder - lBoard - lSail;

            Line("");
            string outcome = clean ? "CLEAN TACK" : !across ? "DID NOT GET THROUGH THE WIND" : onCourse ? "onto the new course" : "through the wind but not onto the new course";
            if (knocked) outcome += $", KNOCKED DOWN {(downToWindward ? "to windward" : "to leeward")} {tDown:F1} s after the rudder moved{(float.IsNaN(tAcross) || tDown < tAcross ? " (before head to wind)" : "")}";
            Line($"   {name}:  {outcome}{(backwards ? ", went backwards" : "")}");
            Line($"      head to wind after {D(tAcross)} s, new course after {D(tDone)} s, furthest {furthest:F0}° (0 = head to wind), peak turn rate {peakYaw:F0}°/s");
            Line($"      speed {D(speedStart, "F2")} kn at the start, {D(speedAcross, "F2")} head to wind, lowest forward {D(lowest, "F2")}, " +
                 $"{D(speedAfter, "F2")} {After:F0} s after the turn;   largest heel {maxHeelUp:F0}° up to head to wind, {maxHeel:F0}° in all, rudder meets the water at {D(attack.Value, "F0")}° (first 2 s)");
            Line($"      speed lost in the first {window:F1} s: {total:F2} kn = hull {lHull:F2} + rudder {lRudder:F2} + centreboard {lBoard:F2} + sail {lSail:F2} + other {other:F2}");
            Line($"      mean yaw moment then (+ helps the turn): rudder {D(mRudder.Value, "F0")}, centreboard {D(mBoard.Value, "F0")}, sail {D(mSail.Value, "F0")} N·m");
            _table.AppendLine(string.Join(",", id.ToString(Inv), waves ? "waves" : "flat", F(c.rudder, "F0"), c.trimSheet ? "trimmed" : "held",
                                          c.weightLeft ? "left_out" : "moved", clean ? "1" : "0", across ? "1" : "0", onCourse ? "1" : "0",
                                          knocked ? (downToWindward ? "windward" : "leeward") : "", F(tDown), backwards ? "1" : "0", F(tAcross), F(tDone), F(speedStart), F(speedAcross), F(lowest), F(speedAfter),
                                          F(maxHeelUp, "F1"), F(maxHeel, "F1"), F(peakYaw, "F1"), F(furthest, "F1"), F(attack.Value, "F1"), F(window), F(total), F(lHull), F(lRudder), F(lBoard), F(lSail), F(other),
                                          F(mRudder.Value, "F0"), F(mBoard.Value, "F0"), F(mSail.Value, "F0")));
            if (video) CompareVideo(index, seen, oldSide);
            if (paper && c.wind == ClarkWind)
            {
                // Clark's measure: tack initiation to a steady desired heading (his Table 2-4, mean 5.75 s, sd 2.18 s over 12 tacks);
                // The time until the bow is within 10° of the new course measures the turn alone, not this, so it is shown, not graded (2026-12-22).
                Line("      Clark 2014 (lake, 12.5 kn, 12 tacks; the course change is not given, the study's 40° is used):");
                Line($"      the turn alone, rudder moving to the bow within 10° of the new course: {D(tDone)} s (not graded: Clark timed until the heading was steady)");
                // settling: the last moment the bow is more than 5° from where it ends up (mean of the last 2 s), counted from the rudder moving
                float tLast = settleTrack.Count > 0 ? settleTrack[settleTrack.Count - 1].x : float.NaN, fin = 0f; int nFin = 0;
                foreach (var s in settleTrack) if (s.x >= tLast - 2f) { fin += s.y; nFin++; }
                fin = nFin > 0 ? fin / nFin : float.NaN;
                float settled = float.NaN;
                if (nFin > 0) { settled = 0f; foreach (var s in settleTrack) if (Mathf.Abs(s.y - fin) > 5f) settled = s.x; }
                Line($"      bow ends {D(fin, "F1")}° off the wind on the new tack; last more than 5° from that {D(settled)} s after the rudder moved");
                _paperFour[3] = settled;
                Check("settling time, rudder moving to a steady heading (±5°)", settled, ClarkTackS, ClarkTackSd, "s", TestGrade.Untouched, useSpread: true);
            }
            else if (paper) Compare(track, tAcross, before.Value, helmLow, helmHigh, !c.waves && c.rudder == PaperRudder);
        }
    }

    // the video's moments, read the same way from the boat's motion; times from the rudder moving
    void CompareVideo(int index, System.Collections.Generic.List<Seen> seen, float oldSide)
    {
        float twa0 = float.NaN, boomSide = 0f, tTurnSeen = float.NaN, tBoom = float.NaN, tSailor = float.NaN, fin = 0f, tSteady = float.NaN, up = 0f, down = 0f; int n = 0;
        foreach (var s in seen) if (s.t >= VideoEnd - 2f && s.t <= VideoEnd) { fin += s.twa; n++; }
        fin = n > 0 ? fin / n : float.NaN;
        foreach (var s in seen)
        {
            if (s.t < 0f) { twa0 = s.twa; boomSide = Mathf.Sign(s.boom); }
            if (s.t < 0f || s.t > VideoEnd) continue;
            if (float.IsNaN(tTurnSeen) && s.twa - twa0 > VideoTurnStart) tTurnSeen = s.t;
            if (float.IsNaN(tBoom) && s.boom * boomSide < 0f) tBoom = s.t;
            if (float.IsNaN(tSailor) && -oldSide * s.hike >= VideoAcross) tSailor = s.t;
            if (Mathf.Abs(s.twa - fin) > VideoSteady) tSteady = s.t;
            up = Mathf.Max(up, s.heel); down = Mathf.Min(down, s.heel);
        }
        float[] r = _videoTimes[index];
        r[0] = tTurnSeen; r[1] = tBoom - tTurnSeen; r[2] = tSailor - tTurnSeen; r[3] = tSteady - tTurnSeen; r[4] = fin - twa0; r[5] = up; r[6] = down;
        Line($"      bow has turned {VideoTurnStart:F0}° {D(tTurnSeen, "F2")} s after the rudder moves (the video's 0 is the turn that can be seen, so the times below count from here):");
        Line($"      sail changes side {D(r[1], "F2")} s, sailor on the new side {D(r[2], "F2")} s, heading steady (last more than ±{VideoSteady:F0}° off) {D(r[3], "F2")} s;  bow turned {D(r[4], "F0")}°;  heel {down:F0}° (to windward) to {up:F0}° (to leeward)");
        var line = new StringBuilder("      hull's angle in the picture, sim / video:");
        double sq = 0; int m = 0;
        foreach (var v in VideoHull)
        {
            float a = float.NaN;
            foreach (var s in seen) if (s.t <= v.x + tTurnSeen) a = s.picture;
            line.Append($"  {v.x.ToString("+0.0;-0.0", Inv)} s {D(a, "F0")}/{v.y:F0}°"); sq += (a - v.y) * (a - v.y); m++;
        }
        r[7] = (float)System.Math.Sqrt(sq / m);
        Line(line.Append($"   (rms difference {System.Math.Sqrt(sq / m):F0}°)").ToString());
        var speeds = new StringBuilder("      speed through the water, sim / video:");
        for (int i = 0; i < VideoSpeed.Length; i++)
        {
            var q = VideoSpeed[i]; float sum = 0f, low = float.MaxValue; int c = 0;
            for (float x = q.from; x <= q.to + 0.001f; x += 0.1f)
            {
                Vector3 mean = Vector3.zero; int w = 0;
                foreach (var s in seen) if (Mathf.Abs(s.t - tTurnSeen - x) <= SpeedWindow) { mean += s.v; w++; }
                if (w == 0) continue;
                float speed = mean.magnitude / w; sum += speed; low = Mathf.Min(low, speed); c++;
            }
            r[8 + i] = c == 0 ? float.NaN : q.lowest ? low : sum / c;
            speeds.Append($"  {q.name} {D(r[8 + i] / Knot, "F1")}/{q.value / Knot:F1} ± {q.margin / Knot:F1} kn");
        }
        Line(speeds.ToString());
        // time from the turn seen until the speed (smoothed as the video's) is first back at 80 % of the entry speed after its lowest
        float SpeedAt(float x) { Vector3 mean = Vector3.zero; int w = 0; foreach (var s in seen) if (Mathf.Abs(s.t - tTurnSeen - x) <= SpeedWindow) { mean += s.v; w++; } return w == 0 ? float.NaN : mean.magnitude / w; }
        float slowest = float.MaxValue, at = 0f; r[11] = float.NaN;
        for (float x = 0.5f; x <= 3.001f; x += 0.05f) { float q = SpeedAt(x); if (q < slowest) { slowest = q; at = x; } }
        for (float x = at; x <= 8f; x += 0.05f) if (SpeedAt(x) >= 0.8f * r[8]) { r[11] = x; break; }
        int k = 0;
        foreach (var s in seen)
            if (k++ % 5 == 0) _compare.AppendLine(string.Join(",", (index + 1).ToString(Inv), F(s.t), F(s.twa, "F1"), F(s.heel, "F1"), F(s.hike), F(s.boom, "F1"), F(s.picture, "F1"), F(s.v.magnitude / Knot), F(s.rudder, "F1")));
    }

    // THE SUMMARY OF A FILMED OR LOGGED TACK (author, 2026-12-23): about four numbers that show at a glance how the tack goes, chosen for each test by what its
    // source can measure well, with how close the sim is in plain per cent (100 % less the error as a share of the measured value). The suite's grade is another
    // thing: a share of the error allowed.
    const string SummaryHead = "tack,measure,sim,measured,margin,unit,accuracy_pct,within";
    readonly StringBuilder _summaryCsv = new StringBuilder();
    void SummaryRow(string tack, string measure, float sim, float measured, float margin, string unit, string note = "")
    {
        float accuracy = measured == 0f || float.IsNaN(sim) ? float.NaN : 100f * Mathf.Max(0f, 1f - Mathf.Abs(sim - measured) / Mathf.Abs(measured));
        bool inside = Mathf.Abs(sim - measured) <= margin;
        Line($"      {measure,-34} sim {D(sim, "F2"),5} {unit,-4} measured {measured:F2} ± {margin:F2}   accuracy {D(accuracy, "F0"),3} %   {(inside ? "within" : "OUTSIDE")}{note}");
        _summaryCsv.AppendLine(string.Join(",", tack, measure, F(sim, "F3"), F(measured, "F3"), F(margin, "F3"), unit, F(accuracy, "F1"), inside ? "1" : "0"));
    }
    void SaveSummary() => File.WriteAllText(Path.Combine(_dir, Stem + "_summary.csv"), SummaryHead + "\n" + _summaryCsv);

    // the video's own four, from ReferenceData/london2012_tack_video.csv (water_speed_ms). Margins (2026-12-23): 95 % of 20 000 draws of the speeds' margins;
    // the recovery time then lies between 1.5 s and never within the 5 s that can be read, so it is not compared.
    const float VideoLowRatio = 0.67f, VideoLowRatioMargin = 0.22f, VideoExitRatio = 0.79f, VideoExitRatioMargin = 0.21f, VideoBack80 = 1.9f;

    void VideoSummary()
    {
        Line("");
        Line("SUMMARY  (the few numbers that show the tack best; accuracy = 100 % less the error as a share of the measured value; times from the turn that can be seen)");
        _summaryCsv.Clear();
        for (int group = 0; group < VideoGroups.Length; group++)
        {
            float Mean(System.Func<float[], float> get) { float sum = 0f; for (int k = 0; k < Seeds; k++) sum += get(_videoTimes[group * Seeds + k]); return sum / Seeds; }
            string name = VideoGroups[group].Replace(",", " +"); Line($"   {VideoGroups[group]}:");
            SummaryRow(name, "entry speed", Mean(r => r[8]), VideoSpeed[0].value, VideoSpeed[0].margin, "m/s");
            SummaryRow(name, "lowest / entry speed", Mean(r => r[9] / r[8]), VideoLowRatio, VideoLowRatioMargin, "");
            SummaryRow(name, "exit / entry speed", Mean(r => r[10] / r[8]), VideoExitRatio, VideoExitRatioMargin, "");
            SummaryRow(name, "tack's length, to a steady heading", Mean(r => r[3]), VideoHeading, VideoLimit, "s");
            Line($"      (back to 80 % of the entry speed after {D(Mean(r => r[11]), "F1")} s; not compared: the video gives {VideoBack80:F1} s, but anything from 1.5 to more than 5 within its margin)");
        }
        SaveSummary();
        Line("");
        Line("AGAINST THE VIDEO  (seconds from the turn that can be seen; the video by eye from stills, ± 0.4 s, the sailor's crossing ± 0.2 s; nothing was tuned to them)");
        Line($"   share: 100 % on the video's time, 75 % at {VideoLimit:F1} s off (good), 50 % at {2f * VideoLimit:F1} s (fair), 0 % at {4f * VideoLimit:F1} s; the mean over the wave seeds. Shown, not in the suite's grades.");
        for (int group = 0; group < VideoGroups.Length; group++)
        {
            bool copied = group > 0 || _sweep;
            Line($"   {VideoGroups[group]}:");
            float sum = 0f; int rows = 0;
            void Row(string name, int i, float film, bool compared)
            {
                float lo = float.MaxValue, hi = float.MinValue, mean = 0f, share = 0f; int n = 0;
                for (int k = 0; k < Seeds; k++)
                {
                    float v = _videoTimes[group * Seeds + k][i];
                    share += TestGrade.FromError(v - film, VideoLimit);           // never = 0
                    if (float.IsNaN(v)) continue;
                    n++; mean += v; lo = Mathf.Min(lo, v); hi = Mathf.Max(hi, v);
                }
                share /= Seeds; if (compared) { sum += share; rows++; }
                Line($"      {name,-32} video {film:F1}   sim mean {(n > 0 ? D(mean / n, "F2") : "-")} ({(n > 0 ? $"{lo:F2} to {hi:F2}" : "never")}{(n < Seeds ? $", {Seeds - n} never" : "")})   {(compared ? TestGrade.Percent(share) : "input")}");
            }
            Row("sail changes side", 1, VideoSail, true);
            Row("sailor half hiked, new side", 2, VideoSailor, !copied);
            Row("heading steady", 3, VideoHeading, true);
            float rms = 0f, up = 0f, down = 0f;
            for (int k = 0; k < Seeds; k++) { var r = _videoTimes[group * Seeds + k]; rms += r[7] / Seeds; up += r[5] / Seeds; down += r[6] / Seeds; }
            Line($"      hull's angle in the picture: rms difference {rms:F1}° (mean);  largest heel, mean: {down:F0}° to windward, {up:F0}° to leeward");
            Line($"      mean of the {rows} times compared: {TestGrade.Percent(sum / rows)}");
            for (int i = 0; i < VideoSpeed.Length; i++)
            {
                var q = VideoSpeed[i]; float mean = 0f, lo = float.MaxValue, hi = float.MinValue; int inside = 0;
                for (int k = 0; k < Seeds; k++)
                {
                    float v = _videoTimes[group * Seeds + k][8 + i];
                    mean += v / Seeds; lo = Mathf.Min(lo, v); hi = Mathf.Max(hi, v); if (Mathf.Abs(v - q.value) <= q.margin) inside++;
                }
                Line($"      {q.name,-34} video {q.value / Knot:F1} ± {q.margin / Knot:F1} kn   sim mean {mean / Knot:F1} ({lo / Knot:F1} to {hi / Knot:F1})   {(mean - q.value) / Knot:+0.0;-0.0} kn, {inside}/{Seeds} within the margin");
            }
        }
        Line("   MARGIN OF ERROR. Times: read by eye from stills 0.2 to 0.25 s apart, ± 0.4 s. Speeds: the hull's motion over the foam of its own wake, scaled by the hull's 4.23 m.");
        Line("      Chance (which foam patches) ± 0.1 m/s; the hull's ends read 2 px off, ± 0.1; near or far foam, 0.15 to 0.8; the zoom during the turn, where hull and foam disagree by 15 %;");
        Line("      and the foam's own drift, 0.39 m/s to leeward, measured from the waves' speed and taken off, ± 0.1. Together ± 0.3 m/s (0.6 kn) before the tack and ± 0.5 (1.0 kn) in and after it, set by judgement.");
        Line("      A difference smaller than the margin says nothing either way. After 5 s the reading fails (the caption covers the foam), so nothing is compared there.");
    }

    // The study's measures, taken the same way: a 10 s window centred on head to wind; entry from its first 2 s (course 1 s),
    // exit from its last; time from the start of the window until the speed first reaches 80 % of entry after its low.
    readonly float[] _paperFour = new float[4];           // entry, exit / entry, back to 80 %, Clark's settling time
    void PaperSummary()
    {
        Line("");
        Line("SUMMARY  (the few numbers that show the tack best; accuracy = 100 % less the error as a share of the measured value; the grade above is a share of the error allowed)");
        _summaryCsv.Clear();
        SummaryRow("Semb 2025", "entry speed", _paperFour[0], 2.43f, TestGrade.DerivativeLimit * 2.43f, "m/s");
        SummaryRow("Semb 2025", "exit / entry speed", _paperFour[1], 0.92f, 0.067f, "");
        SummaryRow("Semb 2025", "back to 80 % of entry speed", _paperFour[2], 7.6f, TestGrade.DerivativeLimit * 7.6f, "s", "   (from 5 s before head to wind)");
        SummaryRow("Clark 2014", "tack's length, to a steady heading", _paperFour[3], ClarkTackS, ClarkTackSd, "s");
        SaveSummary();
    }

    void Compare(System.Collections.Generic.List<Vector3> track, float apex, float helm, float helmLow, float helmHigh, bool graded)
    {
        if (float.IsNaN(apex)) { Line("      not through the wind: nothing to compare"); if (graded) for (int i = 0; i < 5; i++) Check("did not tack", float.NaN, 0f, 1f, ""); return; }
        float a = apex - 5f, b = apex + 5f;
        var entry = new Mean(); var exit = new Mean(); var all = new Mean(); var sin0 = new Vector2(); var sin1 = new Vector2();
        float low = float.MaxValue, tLow = 0f;
        foreach (var s in track)
        {
            if (s.x < a || s.x > b) continue;
            all.Add(s.y);
            var dir = new Vector2(Mathf.Cos(s.z * Mathf.Deg2Rad), Mathf.Sin(s.z * Mathf.Deg2Rad));
            if (s.x <= a + 2f) entry.Add(s.y);
            if (s.x >= b - 2f) exit.Add(s.y);
            if (s.x <= a + 1f) sin0 += dir;
            if (s.x >= b - 1f) sin1 += dir;
            if (s.x >= 0f && s.y < low) { low = s.y; tLow = s.x; }
        }
        float t80 = float.NaN;
        foreach (var s in track) if (s.x > tLow && s.x <= b && s.y >= 0.8f * entry.Value) { t80 = s.x - a; break; }
        float lastBelow = float.NaN;
        foreach (var s in track) if (s.x > tLow && s.y < 0.8f * entry.Value) lastBelow = s.x - a;
        float turned = Vector2.Angle(sin0, sin1);
        Line($"      as the study measures it: entry {entry.Value:F2} m/s, exit {exit.Value:F2}, mean {all.Value:F2}, lowest {low:F2};  course changed {turned:F0}° " +
             $"(study 80 ± 7);  back to 80 % of entry speed {D(t80)} s into the window;  rudder before the tack {helm:F1}° weather ({helmLow:F1} to {helmHigh:F1})");
        Line($"      speed last below 80 % of entry {D(lastBelow)} s into the window (not graded; the window ends at 10 s)");
        if (!graded) return;
        // targets: mean of the study's 12 tacks; limits: 5 %, or two standard errors of that mean where those are wider (2026-12-22)
        _paperFour[0] = entry.Value; _paperFour[1] = exit.Value / entry.Value; _paperFour[2] = t80;
        Check("entry speed over ground", entry.Value, 2.43f, 0.45f, "m/s");
        Check("exit speed / entry speed", exit.Value / entry.Value, 0.92f, 0.067f, "", null, useSpread: true);   // two standard errors of the study's mean (sd 0.117, 12 tacks): wider than 5 %
        Check("mean speed over the 10 s / entry speed", all.Value / entry.Value, 0.87f, 0.12f, "");
        Check("time back to 80 % of entry speed", t80, 7.6f, 1.4f, "s");
        // read from their Figures 5 and 6, both tacks averaged to cancel the sensor's zero (tools/yaw_balance.py)
        Check("steady weather helm before the tack", helm, 3.3f, 2.2f, "°", null, useSpread: true);   // two standard errors (1.1°, the sensor's zero uncertain): wider than 1°
    }

    void Check(string name, float value, float target, float limit, string unit, string data = null, bool useSpread = false)
    {
        data = data ?? TestGrade.Iterated;
        // useSpread: keep the limit passed in, from the study's own scatter: Clark's standard deviation, two standard errors of Semb's means for the exit speed and the helm (2026-12-22)
        if (!useSpread) limit = unit == "°" ? TestGrade.DerivativeLimitDegrees : TestGrade.DerivativeLimit * Mathf.Abs(target);   // every derivative check: 5 % of its reference (2026-12-17), 1° when in degrees (2026-12-22); the limit passed in (a study's spread) is shown by the test class's constants only
        float g = TestGrade.FromError(value - target, limit);
        bool within = Mathf.Abs(value - target) <= limit;
        _gradeSum += g; _gradeN++; if (within) _within++;
        Book.Derive(g, within, data);
        Line($"      {TestGrade.Tag(g, within)} derivative [{data}] {name}: {D(value, "F2")} {unit}  (study {target:F2} ± {limit:F2})");
    }
}
