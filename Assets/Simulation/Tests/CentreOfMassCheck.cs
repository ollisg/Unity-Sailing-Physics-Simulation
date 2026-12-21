using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using static SimFormat;

/// <summary>
/// Diagnostic, not graded: does the boat's centre of mass stay where it should when mass moves inside the boat, with no
/// force on it at all? Run: Tools > Boat > Tests > Run Centre Of Mass Check (diagnostic), or put a line in
/// TestResults/run_com.flag and press Play. About 1 min. Output: TestResults/com_report.txt, com.csv (one line per case),
/// com_series.csv.
///
/// Why: BoatMassModel sets the Rigidbody's centerOfMass and inertia every physics step, and a forum report says that
/// can make the body drift with nothing pushing it (seen with an offset on two or more axes, Unity 2020.3; not known
/// for Unity 6). Separately, Unity keeps the velocity when the centre of mass is moved, so a sailor who moves pulls no
/// weight against the boat unless Sailor Reaction is on (the model's choice, `BoatMassModel`). Both would show in a
/// zero-force test: the centre of mass of a boat that nothing pushes must stay put whatever moves inside it.
///
/// Set-up: the boat is lifted 300 m (no water, no seabed), gravity and wind off, controls off, so every force script
/// reads zero; the report states the residual of the first case, so a leftover force would show there. Each case starts
/// at rest, settles 1 s, then changes one thing:
///   rest                     nothing moves: the forum claim (the centre of mass is set every step), 10 s
///   hike 0 to 1, reaction off / on       the sailor crosses to the side (SailorPose.hike)
///   sailor 0.5 m aft, reaction off / on  the sailor moves along the boat (SailorPose.foreAft)
///   boom placed at 25°       the boom jumps (BoomRig.ResetState): nothing reacts to it
/// Read from the world centre of mass: how far it moved (zero for a boat that nothing pushes), its speed, and how far
/// the boat's origin and rotation moved. 'Moved inside the boat' is the change of the centre of mass in the boat's frame.
/// </summary>
[DisallowMultipleComponent]
public class CentreOfMassCheck : MonoBehaviour
{
    public const string RequestKey = "CentreOfMassCheck.RunOnce";

    [Tooltip("How far above the water the boat is held for the run (m).")]
    [Min(10f)] public float liftMetres = 300f;
    [Tooltip("Rest time before each case, with the boat held still (s).")]
    [Min(0.5f)] public float settleTime = 1f;
    [Tooltip("Time watched after the change (s). The rest case watches 10 s.")]
    [Min(1f)] public float caseTime = 4f;
    [Tooltip("The centre of mass of a boat nothing pushes may move at most this far (m) and this fast (m/s) to count as still.")]
    public float stillLimitM = 0.001f, stillLimitSpeed = 0.001f;

    class Case
    {
        public string name;
        public bool reaction;
        public float seconds = float.NaN;           // NaN = caseTime
        public Action<CentreOfMassCheck> change;
        public bool mustStay;                       // nothing moves: the centre of mass must stay
        public Action<CentreOfMassCheck, float> each;   // called every step with the time since the change (a slow movement)
        public Vector3 v0;                          // the boat is given this velocity (world, m/s) at the change; the centre of mass must then keep it
        public float yawDegS;                       // and this spin about the vertical (deg/s)
        public bool keepWindage;                    // Windage is switched off unless this is set
        public Type[] off;                          // force scripts switched off for this case (to find what a divergence needs)
    }

    // every script that pushes the boat from air or water: a moving boat meets air in them (the apparent wind of 3 m/s on the sail pushed it about 4 N)
    static readonly Type[] AllForces = { typeof(BoomRig), typeof(SailCloth), typeof(FoilForces), typeof(HullHydrodynamics), typeof(HullFaceForces), typeof(RigWaterContact), typeof(AddedMass) };

    static readonly Case[] Cases =
    {
        new Case { name = "rest (nothing moves)", seconds = 10f, mustStay = true, change = c => { } },
        new Case { name = "hike 0 to 1, reaction off", change = c => c._sailor.hike = 1f },
        new Case { name = "hike 0 to 1, reaction on", reaction = true, change = c => c._sailor.hike = 1f },
        new Case { name = "sailor 0.5 m aft, reaction off", change = c => c._sailor.foreAft = -0.5f },
        new Case { name = "sailor 0.5 m aft, reaction on", reaction = true, change = c => c._sailor.foreAft = -0.5f },
        new Case { name = "boom placed at 25 deg", change = c => { c._rig.sheetMaxAngle = 40f; c._rig.ResetState(25f * Mathf.Deg2Rad); } },   // ResetState clamps to the sheet, which is in (0°) without BoatControls
        // where does the creep of the rest case come from? (found 2026-12-21: 0.1 to 8.8 mm in 10 s at zero velocity)
        new Case { name = "rest 5 s, BoatMassModel off (centre of mass not rewritten)", seconds = 5f, mustStay = true, off = new[] { typeof(BoatMassModel) }, change = c => { } },
        new Case { name = "rest 5 s, hull force scripts off", seconds = 5f, mustStay = true, off = new[] { typeof(HullHydrodynamics), typeof(HullFaceForces) }, change = c => { } },
        new Case { name = "rest 5 s, all force scripts off", seconds = 5f, mustStay = true, off = new[] { typeof(BoomRig), typeof(SailCloth), typeof(FoilForces), typeof(HullHydrodynamics), typeof(HullFaceForces), typeof(RigWaterContact), typeof(AddedMass) }, change = c => { } },
        // slow movements of the sailor (2 s), which the reaction can follow (a jump is a placement and gets no force)
        new Case { name = "hike ramp 0 to 1 over 2 s, reaction off", seconds = 4f, each = (c, t) => c._sailor.hike = Mathf.Clamp01(t / 2f), change = c => { } },
        new Case { name = "hike ramp 0 to 1 over 2 s, reaction on", seconds = 4f, reaction = true, each = (c, t) => c._sailor.hike = Mathf.Clamp01(t / 2f), change = c => { } },
        new Case { name = "sailor aft ramp 0.5 m over 2 s, reaction on", seconds = 4f, reaction = true, each = (c, t) => c._sailor.foreAft = -0.5f * Mathf.Clamp01(t / 2f), change = c => { } },
        // the boat already moving and turning, nothing pushing it: the centre of mass must keep its straight line ('moved' is then the
        // distance from that line, 'speed' the change from the start speed)
        new Case { name = "moving 3 m/s, hike ramp, reaction off", seconds = 4f, off = AllForces, v0 = new Vector3(0f, 0f, 3f), each = (c, t) => c._sailor.hike = Mathf.Clamp01(t / 2f), change = c => { } },
        new Case { name = "moving 3 m/s, hike ramp, reaction on", seconds = 4f, reaction = true, off = AllForces, v0 = new Vector3(0f, 0f, 3f), each = (c, t) => c._sailor.hike = Mathf.Clamp01(t / 2f), change = c => { } },
        new Case { name = "moving 3 m/s and turning 30 deg/s, hike ramp, reaction on", seconds = 4f, reaction = true, off = AllForces, v0 = new Vector3(0f, 0f, 3f), yawDegS = 30f, each = (c, t) => c._sailor.hike = Mathf.Clamp01(t / 2f), change = c => { } },
        // Windage anchors the hull's wind force at the water level, 300 m below the lifted boat: a lever that turns a tiny spin
        // into a huge torque. Found 2026-12-21; it is a set-up artefact, so Windage is off in every case but this one.
        new Case { name = "hike 0 to 1, reaction on, Windage left on (artefact)", reaction = true, keepWindage = true, change = c => c._sailor.hike = 1f },
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        int req = PlayerPrefs.GetInt(RequestKey, 0);
        string flag = Path.Combine(ProjectPaths.Results, "run_com.flag");
        if (req <= 0 && File.Exists(flag)) { req = 1; File.Delete(flag); }
        if (req <= 0) return;
        PlayerPrefs.DeleteKey(RequestKey); PlayerPrefs.Save();
        var h = FindAnyObjectByType<HullBuoyancy>(FindObjectsInactive.Include);
        if (h == null) { Debug.LogError("CentreOfMassCheck: no HullBuoyancy in the scene."); return; }
        var p = h.GetComponent<CentreOfMassCheck>(); if (p == null) p = h.gameObject.AddComponent<CentreOfMassCheck>();
        p.StartCoroutine(p.Run());
    }

    AddedMass _added; Rigidbody _rb; BoomRig _rig; SailorPose _sailor; BoatMassModel _mass; WeatherController _weather; BoatControls _controls;
    string _stage = "";
    readonly StringBuilder _rep = new StringBuilder(), _table = new StringBuilder(), _series = new StringBuilder(), _steps = new StringBuilder();

    static string N(float v, string fmt = "F4") => float.IsNaN(v) ? "" : v.ToString(fmt, Inv);
    void Line(string s) { _rep.AppendLine(s); }
    static string Q(string s) => "\"" + s + "\"";   // case names have commas

    void OnGUI()
    {
        if (string.IsNullOrEmpty(_stage)) return;
        GUI.Label(new Rect(10, Screen.height - 30, 900, 24), "Centre of mass check · " + _stage);
    }

    void Hold()
    {
        _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
    }

    IEnumerator Run()
    {
        yield return new WaitForSeconds(0.5f);
        _rb = GetComponent<Rigidbody>(); _rig = GetComponentInChildren<BoomRig>(true); _sailor = GetComponentInChildren<SailorPose>(true);
        _mass = GetComponent<BoatMassModel>(); _weather = WeatherController.Instance; _controls = GetComponent<BoatControls>(); _added = GetComponent<AddedMass>();
        string dir = ProjectPaths.Results;
        Directory.CreateDirectory(dir);
        if (_rb == null || _rig == null || _sailor == null || _mass == null || _weather == null)
        {
            File.WriteAllText(Path.Combine(dir, "com_report.txt"), "CENTRE OF MASS CHECK: cannot run, a part of the boat or the weather is missing\n");
            yield break;
        }

        // keep what the editor had
        Vector3 oG = Physics.gravity; bool oUseG = _rb.useGravity, oKin = _rb.isKinematic, oCtl = _controls != null && _controls.enabled;
        Vector3 oPos = _rb.position, oV = _rb.linearVelocity, oW = _rb.angularVelocity; Quaternion oRot = _rb.rotation;
        float oWindSpeed = _weather.windSpeed, oWindDir = _weather.windDirection;
        float oSheet = _rig.sheetMaxAngle, oHike = _sailor.hike, oFore = _sailor.foreAft, oTheta = _rig.Angle; bool oReaction = _mass.sailorReaction;

        if (_controls != null) _controls.enabled = false;
        _weather.SetWind(0f, oWindDir);
        Physics.gravity = Vector3.zero; _rb.useGravity = false; _rb.isKinematic = false;
        _rb.position = oPos + Vector3.up * liftMetres; transform.SetPositionAndRotation(_rb.position, _rb.rotation);
        Physics.SyncTransforms();
        Hold();
        Vector3 basePos = _rb.position; Quaternion baseRot = _rb.rotation;   // every case starts from here

        Line("   BoomRig is one of the mass model's moving parts: " + (System.Array.IndexOf(_mass.movingParts.ToArray(), (MassSource)_rig) >= 0 ? "yes" : "NO"));
        Line("CENTRE OF MASS CHECK  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "   (diagnostic, nothing is graded)");
        Line($"   boat {_rb.mass:F0} kg held {liftMetres:F0} m above the water, gravity and wind off, controls off, step {Time.fixedDeltaTime:F3} s, " +
             $"Unity {Application.unityVersion}. Each case: {settleTime:F1} s held at rest, then one change, then {caseTime:F0} s watched (the rest case 10 s).");
        Line("   Reading: a boat nothing pushes keeps its centre of mass still whatever moves inside it. 'moved' is the world centre of mass; 'inside' is how far");
        Line("   the centre of mass moved in the boat's own frame; 'origin' is the boat's transform. Sailor Reaction off is the model's default (the mass just");
        Line("   moves, so the centre of mass jumps by 'inside'); on, the boat is pushed back so that it should stay.");
        _table.AppendLine("case,reaction,inside_m,moved_final_m,moved_max_m,speed_final_mm_s,speed_max_mm_s,origin_moved_m,rotated_deg,spin_max_deg_s");
        _series.AppendLine("case,t_s,moved_m,speed_mm_s,origin_moved_m,boom_deg");
        _steps.AppendLine("case,t_s,reaction_force_N,reaction_torque_Nm,speed_m_s,spin_deg_s,inside_m,I_x,I_y,I_z,torque_x,torque_y,torque_z,omega_x,omega_y,omega_z,accum_force_N,accum_torque_Nm,added_mass_turning_force_N");

        for (int i = 0; i < Cases.Length; i++)
        {
            Case c = Cases[i];
            _stage = $"{i + 1}/{Cases.Length}: {c.name}";
            _mass.sailorReaction = c.reaction;
            var switchedOff = new System.Collections.Generic.List<Behaviour>();
            var offTypes = new System.Collections.Generic.List<Type>(c.off ?? new Type[0]);
            if (!c.keepWindage) offTypes.Add(typeof(Windage));
            {
                foreach (var ty in offTypes)
                    foreach (var comp in GetComponentsInChildren(ty, true))
                        if (comp is Behaviour b && b.enabled) { b.enabled = false; switchedOff.Add(b); }
            }
            _rb.position = basePos; _rb.rotation = baseRot; transform.SetPositionAndRotation(basePos, baseRot); Physics.SyncTransforms();
            Hold();
            _rig.sheetMaxAngle = oSheet; _rig.ResetState(0f); _sailor.hike = 0f; _sailor.foreAft = 0f;
            for (float t = 0f; t < settleTime; t += Time.fixedDeltaTime) { Hold(); yield return new WaitForFixedUpdate(); }
            Hold();

            Vector3 com0 = _rb.worldCenterOfMass, pos0 = _rb.position, loc0 = _mass.CenterOfMassLocal; Quaternion rot0 = _rb.rotation;
            c.change(this);
            if (c.v0 != Vector3.zero) _rb.linearVelocity = c.v0;
            if (c.yawDegS != 0f) _rb.angularVelocity = Vector3.up * (c.yawDegS * Mathf.Deg2Rad);
            float seconds = float.IsNaN(c.seconds) ? caseTime : c.seconds;
            float movedMax = 0f, speedMax = 0f, spinMax = 0f, nextRow = 0f, insideMax = 0f;
            Vector3 moved = Vector3.zero, v = Vector3.zero, origin = Vector3.zero;
            bool diverged = false; float divergedAt = float.NaN, xformGap = 0f;
            for (float t = 0f; t < seconds; t += Time.fixedDeltaTime)
            {
                c.each?.Invoke(this, t);
                yield return new WaitForFixedUpdate();
                moved = _rb.worldCenterOfMass - com0 - c.v0 * (t + Time.fixedDeltaTime); v = _rb.linearVelocity - c.v0; origin = _rb.position - pos0;
                if (c.reaction && t < 0.6f)
                    _steps.AppendLine(string.Join(",", Q($"{i + 1} {c.name}"), N(t, "F2"), N(_mass.SailorReactionForce.magnitude, "G4"), N(_mass.SailorReactionTorque.magnitude, "G4"),
                        N(v.magnitude, "G4"), N(_rb.angularVelocity.magnitude * Mathf.Rad2Deg, "G4"), N((_mass.CenterOfMassLocal - loc0).magnitude, "G4"),
                        N(_rb.inertiaTensor.x, "G4"), N(_rb.inertiaTensor.y, "G4"), N(_rb.inertiaTensor.z, "G4"),
                        N(_mass.SailorReactionTorque.x, "G4"), N(_mass.SailorReactionTorque.y, "G4"), N(_mass.SailorReactionTorque.z, "G4"),
                        N(_rb.angularVelocity.x, "G4"), N(_rb.angularVelocity.y, "G4"), N(_rb.angularVelocity.z, "G4"),
                        N(_rb.GetAccumulatedForce().magnitude, "G4"), N(_rb.GetAccumulatedTorque().magnitude, "G4"),
                        N(_added != null ? _added.TurningForce.magnitude : float.NaN, "G4")));
                insideMax = Mathf.Max(insideMax, (_mass.CenterOfMassLocal - loc0).magnitude);
                xformGap = Mathf.Max(xformGap, (transform.position - _rb.position).magnitude);
                if (!(moved.magnitude < 100f) || !(v.magnitude < 1000f))   // also catches NaN
                { diverged = true; divergedAt = t; break; }
                movedMax = Mathf.Max(movedMax, moved.magnitude); speedMax = Mathf.Max(speedMax, v.magnitude);
                spinMax = Mathf.Max(spinMax, _rb.angularVelocity.magnitude * Mathf.Rad2Deg);
                if (t >= nextRow)
                {
                    _series.AppendLine(string.Join(",", Q($"{i + 1} {c.name}"), N(t, "F2"), N(moved.magnitude), N(v.magnitude * 1000f), N(origin.magnitude), N(_rig.Angle * Mathf.Rad2Deg, "F2")));
                    nextRow += 0.1f;
                }
            }
            if (diverged) { moved = Vector3.zero; v = Vector3.zero; origin = Vector3.zero; movedMax = speedMax = spinMax = 0f; }
            foreach (var b in switchedOff) if (b != null) b.enabled = true;
            float inside = diverged ? float.NaN : (_mass.CenterOfMassLocal - loc0).magnitude;
            float rotated = Quaternion.Angle(rot0, _rb.rotation);
            if (diverged) Line($"      (case {i + 1} diverged; its numbers below are zeroed)");
            _table.AppendLine(string.Join(",", Q($"{i + 1} {c.name}"), c.reaction ? "on" : "off", N(inside), N(moved.magnitude), N(movedMax),
                                          N(v.magnitude * 1000f, "F3"), N(speedMax * 1000f, "F3"), N(origin.magnitude), N(rotated, "F3"), N(spinMax, "F3")));
            string verdict;
            if (diverged)
                verdict = $"DIVERGED at {divergedAt:F2} s: the boat flew off (more than 100 m or 1000 m/s); the case was stopped and the boat put back";
            else if (c.mustStay)
                verdict = movedMax <= stillLimitM && speedMax <= stillLimitSpeed ? "STILL: nothing drifts"
                    : speedMax <= stillLimitSpeed ? $"CREEPS: moved {movedMax * 1000f:F1} mm while the velocity read at most {speedMax * 1000f:F3} mm/s, so something moves the boat without giving it speed (transform gap {xformGap * 1000f:F2} mm)"
                    : "DRIFTS (or a force is left): the centre of mass gains speed with nothing moving inside the boat";
            else if (inside < 0.005f) verdict = "the centre of mass hardly moved inside the boat, so nothing to read";
            else
                verdict = moved.magnitude < 0.1f * inside ? "the centre of mass stays (momentum kept)"
                    : moved.magnitude > 0.9f * inside ? "the centre of mass jumps by what it moved inside (nothing pushes the boat back)"
                    : "in between";
            Line($"   {i + 1}. {c.name,-34} inside {inside * 1000f,6:F1} mm (max {insideMax * 1000f:F1}, boom {_rig.Angle * Mathf.Rad2Deg:F1}° at the end)   moved {moved.magnitude * 1000f,6:F1} mm (max {movedMax * 1000f:F1})   " +
                 $"speed {v.magnitude * 1000f,6:F2} mm/s (max {speedMax * 1000f:F2})   origin {origin.magnitude * 1000f,6:F1} mm   " +
                 $"turned {rotated:F2}° (spin max {spinMax:F2}°/s)   → {verdict}");
        }

        // put everything back
        _stage = "";
        Physics.gravity = oG; _rb.useGravity = oUseG;
        _mass.sailorReaction = oReaction;
        _weather.SetWind(oWindSpeed, oWindDir);
        _rig.sheetMaxAngle = oSheet; _sailor.hike = oHike; _sailor.foreAft = oFore; _rig.ResetState(oTheta);
        _rb.position = oPos; _rb.rotation = oRot; transform.SetPositionAndRotation(oPos, oRot); Physics.SyncTransforms();
        _rb.linearVelocity = oV; _rb.angularVelocity = oW; _rb.isKinematic = oKin;
        if (_controls != null) _controls.enabled = oCtl;

        Line("   The rest case is the forum claim: STILL means setting the centre of mass every step does not drift in this Unity; a first case that drifts also catches");
        Line("   any force that was not switched off by the set-up. Not tested: a sailor moving while the boat is already moving or turning, and the water's forces.");
        File.WriteAllText(Path.Combine(dir, "com_report.txt"), _rep.ToString());
        File.WriteAllText(Path.Combine(dir, "com.csv"), _table.ToString());
        File.WriteAllText(Path.Combine(dir, "com_series.csv"), _series.ToString());
        File.WriteAllText(Path.Combine(dir, "com_reaction_steps.csv"), _steps.ToString());
        Debug.Log(_rep.ToString(), this);
        Destroy(this);
    }
}
