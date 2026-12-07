using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Records the boat when sailed by hand each time its bow comes within <see cref="nearWindDeg"/> of the wind: a tack, or
/// a boat stuck in irons. Each event runs from <see cref="beforeSeconds"/> before the bow enters that band to
/// <see cref="afterSeconds"/> after it last leaves it (at most <see cref="maxSeconds"/>), and is appended to
/// BuoyancyTests/hand_tacks.csv (every 0.1 s) with a one-line summary in hand_tacks.txt. Off while the tests run
/// (they switch Boat Controls off). Reads only; applies no force.
/// Yaw moments (N·m, Unity's y) are read from the force taps between the scripts, as the tack test does: rig (BoomRig and
/// SailCloth together), mass model, hull crossflow (HullBuoyancy: its upthrust is vertical and turns nothing, so this is its
/// sideways water force), foils, wind drag, hull hydrodynamics, added mass. yaw_Nm_sail_force is the sail's force alone
/// about the centre of mass; boom_push_Nm the sailor's hand on the boom (backing the sail). A file written with other columns is renamed hand_tacks_before_<time>.csv.
/// </summary>
[DefaultExecutionOrder(10002)] // after HelmTapAfterAll (10001)
public class HandTackLogger : MonoBehaviour
{
    public bool record = true;
    [Range(5f, 45f)] public float nearWindDeg = 15f;
    [Min(0f)] public float beforeSeconds = 10f;
    [Min(1f)] public float afterSeconds = 15f;
    [Min(10f)] public float maxSeconds = 90f;

    const float Knot = 0.514444f, Every = 0.1f;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    const string Header = "tack,t_s,time,twa_deg,speed_kn,forward_kn,yaw_rate_deg_s,rudder_deg,rudder_attack_deg,board_attack_deg,heel_deg,hike," +
                          "sheet_deg,boom_deg,sail_fill,flat,twist,auto_sailor,auto_trim," +
                          "yaw_Nm_rig,yaw_Nm_sail_force,yaw_Nm_mass_model,yaw_Nm_hull_crossflow,yaw_Nm_rudder,yaw_Nm_board,yaw_Nm_wind_drag,yaw_Nm_hull_hydro,yaw_Nm_added_mass,yaw_Nm_all," +
                          "drive_N_sail,drag_N_hull,boom_push_Nm";

    Rigidbody _rb; HullBuoyancy _hull; HullHydrodynamics _hydro; FoilForces _foils; BoomRig _rig; SailCloth _cloth;
    SailorPose _sailor; BoatControls _controls;
    HelmTap _tRig, _tMass, _tHull, _tFoils, _tWind, _tHydro, _tAll;
    FoilForces.Foil _rudder, _board;

    readonly Queue<(float t, string row)> _before = new Queue<(float, string)>();
    readonly StringBuilder _event = new StringBuilder();
    bool _active; int _id; float _start, _lastNear, _nextRow;
    bool _crossed; float _twaEnter, _minSpeed, _minForward, _maxRudder, _timeNear;

    T Tap<T>() where T : HelmTap { var t = GetComponent<T>(); return t != null ? t : gameObject.AddComponent<T>(); }

    void Start()
    {
        _rb = GetComponent<Rigidbody>(); _hull = GetComponent<HullBuoyancy>(); _hydro = GetComponent<HullHydrodynamics>();
        _foils = GetComponent<FoilForces>(); _controls = GetComponent<BoatControls>();
        _rig = GetComponentInChildren<BoomRig>(true); _cloth = GetComponentInChildren<SailCloth>(true); _sailor = GetComponentInChildren<SailorPose>(true);
        _tRig = Tap<HelmTapAfterRig>(); _tMass = Tap<HelmTapAfterMass>(); _tHull = Tap<HelmTapAfterHull>(); _tFoils = Tap<HelmTapAfterFoils>(); _tWind = Tap<HelmTapAfterWindage>();
        _tHydro = Tap<HelmTapAfterHydro>(); _tAll = Tap<HelmTapAfterAll>();
    }

    void FixedUpdate()
    {
        bool live = record && _controls != null && _controls.enabled && _rb != null && !_rb.isKinematic && _hull != null && _foils != null
                    && WeatherController.Instance != null;
        if (!live) { if (_active) Finish(); _before.Clear(); return; }
        if (_rudder == null || _board == null)
            foreach (var f in _foils.foils) if (f != null) { if (f.isRudder) _rudder = f; else _board = f; }

        float now = Time.fixedTime;
        Vector3 fwd = Vector3.ProjectOnPlane(_hull.HullForward, Vector3.up).normalized;
        Vector3 v = Vector3.ProjectOnPlane(_rb.linearVelocity, Vector3.up);
        Vector3 windFrom = -WeatherController.Instance.WindVector;
        float twa = windFrom.sqrMagnitude > 1e-6f ? Vector3.SignedAngle(windFrom, fwd, Vector3.up) : 180f;   // 0 = head to wind
        float kn = v.magnitude / Knot, u = Vector3.Dot(v, fwd) / Knot;
        bool near = Mathf.Abs(twa) < nearWindDeg;

        if (!_active && near)
        {
            _active = true; _id++; _start = now; _crossed = false; _twaEnter = twa; _timeNear = 0f;
            _minSpeed = kn; _minForward = u; _maxRudder = 0f;
            _event.Clear();
            foreach (var r in _before) _event.Append(_id.ToString(Inv)).Append(',').Append(F(r.t - _start)).Append(',').Append(r.row).Append('\n');
            _before.Clear();
        }
        if (near) _lastNear = now;

        if (now >= _nextRow)
        {
            _nextRow = now + Every;
            string row = Row(twa, kn, u);
            if (_active) _event.Append(_id.ToString(Inv)).Append(',').Append(F(now - _start)).Append(',').Append(row).Append('\n');
            else
            {
                _before.Enqueue((now, row));
                while (_before.Count > 0 && now - _before.Peek().t > beforeSeconds) _before.Dequeue();
            }
        }

        if (_active)
        {
            if (near) _timeNear += Time.fixedDeltaTime;
            if (Mathf.Sign(twa) != Mathf.Sign(_twaEnter) && Mathf.Abs(twa) > 2f) _crossed = true;
            _minSpeed = Mathf.Min(_minSpeed, kn); _minForward = Mathf.Min(_minForward, u);
            _maxRudder = Mathf.Max(_maxRudder, Mathf.Abs(_foils.rudderAngle));
            if (now - _lastNear > afterSeconds || now - _start > maxSeconds) Finish();
        }
    }

    string Row(float twa, float kn, float u)
    {
        Vector3 com = _rb.worldCenterOfMass;
        float Moment(FoilForces.Foil f) { Vector3 fo = f == null ? Vector3.zero : f.lift + f.drag; return fo == Vector3.zero ? 0f : Vector3.Cross(f.centreOfPressure - com, fo).y; }
        Vector3 fwd = Vector3.ProjectOnPlane(_hull.HullForward, Vector3.up).normalized;
        float drive = _cloth != null ? Vector3.Dot(_cloth.SailForce * _cloth.boatForceScale, fwd) : 0f;
        var sw = _rig != null ? _rig.wing : null;
        Vector3 fSail = _cloth != null ? _cloth.SailForce * _cloth.boatForceScale : Vector3.zero;
        Vector3 sailPoint = _rig != null && _rig.WingActive ? _rig.WingPoint : _cloth != null ? _cloth.CentreOfEffort : com;
        float sailYaw = Vector3.Cross(sailPoint - com, fSail).y;
        return string.Join(",",
            System.DateTime.Now.ToString("HH:mm:ss", Inv), F(twa, "F1"), F(kn), F(u), F(_rb.angularVelocity.y * Mathf.Rad2Deg, "F1"),
            F(_foils.rudderAngle, "F1"), F(_rudder != null ? _rudder.angleOfAttackDeg : 0f, "F1"), F(_board != null ? _board.angleOfAttackDeg : 0f, "F1"),
            F(_hull.HeelDeg, "F1"), F(_sailor != null ? _sailor.hike : 0f), F(_rig != null ? _rig.sheetMaxAngle : 0f, "F1"),
            F(_rig != null ? _rig.SignedAngleDeg : 0f, "F1"), F(_rig != null ? _rig.WingFill : 1f), F(sw != null ? sw.flat : 1f), F(sw != null ? sw.twist : 0f),
            _controls.autoSailor ? "1" : "0", _controls.autoTrim ? "1" : "0",
            F(_tRig.Yaw, "F0"), F(sailYaw, "F0"), F(_tMass.Yaw - _tRig.Yaw, "F0"), F(_tHull.Yaw - _tMass.Yaw, "F0"), F(Moment(_rudder), "F0"), F(Moment(_board), "F0"), F(_tWind.Yaw - _tFoils.Yaw, "F0"),
            F(_tHydro.Yaw - _tWind.Yaw, "F0"), F(_tAll.Yaw - _tHydro.Yaw, "F0"), F(_tAll.Yaw, "F0"),
            F(drive, "F0"), F(_hydro != null ? _hydro.ResistanceN : 0f, "F0"), F(_rig != null ? _rig.PushTorque : 0f, "F0"));
    }

    void Finish()
    {
        _active = false;
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "BuoyancyTests"));
        Directory.CreateDirectory(dir);
        string csv = Path.Combine(dir, "hand_tacks.csv"), txt = Path.Combine(dir, "hand_tacks.txt");
        if (File.Exists(csv))
        {
            using (var r = new StreamReader(csv)) if (r.ReadLine() != Header) { r.Close(); File.Move(csv, Path.Combine(dir, $"hand_tacks_before_{System.DateTime.Now:yyyyMMdd_HHmmss}.csv")); }
        }
        if (!File.Exists(csv)) File.WriteAllText(csv, Header + "\n");
        File.AppendAllText(csv, _event.ToString());
        float wind = WeatherController.Instance != null ? WeatherController.Instance.windSpeed / Knot : 0f;
        string line = $"{System.DateTime.Now:yyyy-MM-dd HH:mm:ss}  tack {_id}: {(_crossed ? "through the wind" : "did NOT cross the wind")}, " +
                      $"{_timeNear:F1} s within {nearWindDeg:F0}° of the wind, lowest speed {_minSpeed:F2} kn, lowest forward {_minForward:F2} kn" +
                      $"{(_minForward < -0.1f ? " (went backwards)" : "")}, largest rudder {_maxRudder:F0}°, wind {wind:F1} kn";
        File.AppendAllText(txt, line + "\n");
        Debug.Log("HandTackLogger: " + line, this);
        _event.Clear();
    }

    void OnDisable() { if (_active) Finish(); }

    static string F(float x, string fmt = "F2") => x.ToString(fmt, Inv);
}
