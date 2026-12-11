using UnityEngine;

/// <summary>
/// Whether Play opens the start menu (Assets/Simulation/Menu: choose a boat, then a race, a free sail or a test). On by
/// default; Tools > Boat > Start Menu turns it off on this machine, and Play then sails at once, or sails the race set in
/// Tools > Race. Tests started from Tools > Boat > Tests or a TestResults/run_*.flag never see the menu.
/// Code that would otherwise start by itself at Play (RaceDay) asks here first, so that the menu decides.
/// </summary>
public static class StartMenuGate
{
    /// <summary>PlayerPrefs key: 1 = Play opens the menu (default), 0 = Play sails at once.</summary>
    public const string PrefKey = "Sailing.StartMenu";

    public static bool Enabled
    {
        get => PlayerPrefs.GetInt(PrefKey, 1) != 0;
        set { PlayerPrefs.SetInt(PrefKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }
}
