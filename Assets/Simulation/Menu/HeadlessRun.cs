using System.Collections;
using UnityEngine;

/// <summary>
/// Runs one test with no window and no Editor, in a built player (Tools > Boat > Tests > Build Headless Player, then
/// tools/run_headless.sh):
///   -batchmode -nographics -sailtest (a BoatTest) [-boat "(BoatSettings asset name)"] -project (project folder)
/// The boat and the test are picked as the start menu picks them. Game time runs one physics step a frame
/// (Time.captureDeltaTime), as fast as the machine goes, and the player quits when the test has written its report.
/// Nothing is drawn. Does nothing in the Editor or without -sailtest.
/// </summary>
[AddComponentMenu("")]
public class HeadlessRun : MonoBehaviour
{
    const float TimeoutMinutes = 60f;      // wall clock: a test that threw never says it is done

    string _test, _boatName;
    float _started;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        string test = ProjectPaths.Argument("-sailtest");
        if (Application.isEditor || test == null) return;
        var run = new GameObject("Headless run").AddComponent<HeadlessRun>();
        run._test = test; run._boatName = ProjectPaths.Argument("-boat");
    }

    IEnumerator Start()
    {
        _started = Time.realtimeSinceStartup;
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
        // drawn frames per physics step ("-frames", default 1) and the Rigidbody's interpolation ("-interpolation off"):
        // switches to see whether a result depends on them
        int frames = int.TryParse(ProjectPaths.Argument("-frames"), out int n) && n > 0 ? n : 1;
        Time.captureDeltaTime = Time.fixedDeltaTime / frames;

        if (!System.Enum.TryParse(_test, true, out BoatTest id))
        {
            Fail($"no test called {_test}; one of: {string.Join(", ", System.Enum.GetNames(typeof(BoatTest)))}");
            yield break;
        }
        BoatSettings boat = _boatName != null ? Resources.Load<BoatSettings>($"{BoatCatalog.Folder}/{_boatName}") : null;
        if (_boatName != null && boat == null) { Fail($"no boat called {_boatName} in Resources/{BoatCatalog.Folder}"); yield break; }
        var stage = gameObject.AddComponent<MenuStage>();
        stage.enabled = false;             // its camera has nothing to do
        if (!stage.Enter()) { Fail("no boat in the scene"); yield break; }
        if (boat == null) boat = stage.SceneSettings;
        stage.Show(boat);
        for (int i = 0; i < 50; i++) yield return new WaitForFixedUpdate();   // a second held, as in the menu: its scripts have started
        var hull = stage.Exit(boat);
        Destroy(stage);
        if (hull != null && ProjectPaths.Argument("-interpolation") == "off") hull.GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.None;
        var info = BoatCatalog.Info(id);
        if (info.start == null || (hull == null && info.sailsTheBoat)) { Fail($"{id} can't be run on this boat"); yield break; }
        Debug.Log($"HeadlessRun: {boat.Title}: {info.name}.");
        info.start(hull, boat);
        yield return null;
        while (Running()) yield return null;
        Debug.Log($"HeadlessRun: done in {Time.realtimeSinceStartup - _started:F0} s ({Time.time:F0} s of game time).");
        Application.Quit(0);
    }

    static bool Running()
    {
        foreach (var t in FindObjectsByType<YachtTest>()) if (!t.Done) return true;
        foreach (var t in FindObjectsByType<BoatTestSuite>()) if (t.Running) return true;
        foreach (var t in FindObjectsByType<DsyhsTowTest>()) if (!t.Done) return true;
        return false;
    }

    void Update()
    {
        if (Time.realtimeSinceStartup - _started > 60f * TimeoutMinutes) Fail($"not done after {TimeoutMinutes:F0} minutes");
    }

    static void Fail(string why)
    {
        Debug.LogError("HeadlessRun: " + why);
        Application.Quit(1);
    }
}
