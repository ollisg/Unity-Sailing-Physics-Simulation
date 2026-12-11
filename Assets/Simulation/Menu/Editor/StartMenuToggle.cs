using UnityEditor;

/// <summary>Tools > Boat > Start Menu: whether Play opens the start menu (on) or sails at once (off). Stored per machine
/// (StartMenuGate), no scene change. Tests from Tools > Boat > Tests or a run flag skip the menu either way.</summary>
public static class StartMenuToggle
{
    const string Item = "Tools/Boat/Start Menu";

    [MenuItem(Item, priority = 0)]
    static void Toggle()
    {
        StartMenuGate.Enabled = !StartMenuGate.Enabled;
        UnityEngine.Debug.Log(StartMenuGate.Enabled ? "Start menu: on. Play opens it." : "Start menu: off. Play sails at once (or the Tools > Race race).");
    }

    [MenuItem(Item, true)]
    static bool ToggleOk()
    {
        Menu.SetChecked(Item, StartMenuGate.Enabled);
        return !EditorApplication.isPlaying;
    }
}
