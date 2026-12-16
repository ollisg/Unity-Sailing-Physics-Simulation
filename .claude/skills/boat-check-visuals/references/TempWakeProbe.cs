// Temporary: copy to Assets/Simulation/Editor/, delete it (with the folder and .meta files) before any build.
// Reads Temp/wake_probe.txt in the project folder: "wind_kn speed_ms view"
// view: 0 game camera, 1 from above, 2 raised behind, 3 resume, 4 close at the bow.
using System.IO;
using UnityEditor;
using UnityEngine;

static class TempWakeProbe
{
    static string[] Cmd => File.ReadAllText(Path.Combine(Application.dataPath, "../Temp/wake_probe.txt")).Split(' ');
    static EditorApplication.CallbackFunction _tow;

    static BoatControls Boat()
    {
        foreach (var c in Object.FindObjectsByType<BoatControls>()) if (c.isActiveAndEnabled) return c;
        return null;
    }

    [MenuItem("Tools/Temp/Go")]
    static void Go()
    {
        if (!EditorApplication.isPlaying) return;
        var t = Cmd;
        float kn = float.Parse(t[0]), v = float.Parse(t[1]);
        var c = Boat();
        Vector3 f = Vector3.ProjectOnPlane(c.transform.forward, Vector3.up).normalized, to = -Vector3.Cross(Vector3.up, f);
        WeatherController.Instance.SetWind(kn * 0.514444f, Mathf.Atan2(to.z, to.x) * Mathf.Rad2Deg);   // across the boat
        c.rig.sheetMaxAngle = 38f;
        var rb = c.GetComponent<Rigidbody>();
        // tow it upright at that speed on that heading
        EditorApplication.update -= _tow;
        _tow = () =>
        {
            if (!EditorApplication.isPlaying || rb == null) { EditorApplication.update -= _tow; return; }
            if (EditorApplication.isPaused) return;
            rb.linearVelocity = f * v + Vector3.up * rb.linearVelocity.y;
            rb.angularVelocity = Vector3.zero;
            rb.rotation = Quaternion.LookRotation(f, Vector3.up);
        };
        EditorApplication.update += _tow;
    }

    [MenuItem("Tools/Temp/View")]
    static void View()
    {
        // never outside Play: it would switch off the camera's follow script in the open scene
        if (!EditorApplication.isPlaying) return;
        int view = int.Parse(Cmd[2].Trim());
        var c = Boat();
        var cam = Camera.main;
        var chase = cam.GetComponent<MainCamera>();
        if (view == 0) { chase.enabled = true; EditorApplication.isPaused = false; return; }
        if (view == 3) { EditorApplication.isPaused = false; return; }
        chase.enabled = false;
        var rb = c.GetComponent<Rigidbody>();
        Vector3 f = Vector3.ProjectOnPlane(rb.linearVelocity, Vector3.up).normalized, side = Vector3.Cross(Vector3.up, f);
        Vector3 p = c.transform.position; p.y = 0f;
        float zoom = c.name.Contains("SMS") ? 2.2f : 1f;
        Vector3 from, look;
        if (view == 1)
        {
            cam.transform.SetPositionAndRotation(p + (-f * 7f + Vector3.up * 20f) * zoom, Quaternion.LookRotation(Vector3.down, f));
        }
        else
        {
            from = view == 4 ? p + (f * 3.5f + side * 3.8f + Vector3.up * 1.3f) * zoom : p + (-f * 13f + side * 3f + Vector3.up * 7f) * zoom;
            look = view == 4 ? p + f * 0.3f + Vector3.up * 0.2f : p - f * (3.5f * zoom);
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from));
        }
        string parts = "";
        foreach (var ps in Resources.FindObjectsOfTypeAll<ParticleSystem>())
            if (ps.name.StartsWith("Hull")) parts += $" {ps.name} {ps.particleCount};";
        Debug.Log($"TempWake: {c.name} speed {rb.linearVelocity.magnitude:F1} m/s frame {1000f * Time.smoothDeltaTime:F1} ms{parts}");
        EditorApplication.isPaused = true;
    }
}
