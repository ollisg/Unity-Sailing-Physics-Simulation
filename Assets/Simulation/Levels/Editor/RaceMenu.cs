using UnityEditor;
using UnityEngine;

/// <summary>Tools > Race: which Altea 2025 race RaceDay builds at the next Play (stored per machine, no scene change).
/// Only while the start menu is off (Tools > Boat > Start Menu); with it on, the race is chosen in the menu.</summary>
public static class RaceMenu
{
    const string Root = "Tools/Race/";

    static void Set(int race)
    {
        PlayerPrefs.SetInt(RaceDay.PrefKey, race);
        PlayerPrefs.Save();
        Debug.Log(race == 0 ? "Race: off." : StartMenuGate.Enabled
            ? $"Race: Altea 2025 race {race}, used only with the start menu off (Tools > Boat > Start Menu); with it on, choose the race in the menu."
            : $"Race: Altea 2025 race {race} at the next Play.");
    }

    static bool Mark(string item, int race)
    {
        Menu.SetChecked(Root + item, PlayerPrefs.GetInt(RaceDay.PrefKey, 0) == race);
        return !EditorApplication.isPlaying;
    }

    [MenuItem(Root + "Off", priority = 0)] static void Off() => Set(0);
    [MenuItem(Root + "Off", true)] static bool OffOk() => Mark("Off", 0);
    [MenuItem(Root + "Altea 2025 race 1", priority = 20)] static void R1() => Set(1);
    [MenuItem(Root + "Altea 2025 race 1", true)] static bool R1Ok() => Mark("Altea 2025 race 1", 1);
    [MenuItem(Root + "Altea 2025 race 2", priority = 21)] static void R2() => Set(2);
    [MenuItem(Root + "Altea 2025 race 2", true)] static bool R2Ok() => Mark("Altea 2025 race 2", 2);
    [MenuItem(Root + "Altea 2025 race 3", priority = 22)] static void R3() => Set(3);
    [MenuItem(Root + "Altea 2025 race 3", true)] static bool R3Ok() => Mark("Altea 2025 race 3", 3);
    [MenuItem(Root + "Altea 2025 race 4", priority = 23)] static void R4() => Set(4);
    [MenuItem(Root + "Altea 2025 race 4", true)] static bool R4Ok() => Mark("Altea 2025 race 4", 4);
    [MenuItem(Root + "Altea 2025 race 5", priority = 24)] static void R5() => Set(5);
    [MenuItem(Root + "Altea 2025 race 5", true)] static bool R5Ok() => Mark("Altea 2025 race 5", 5);
    [MenuItem(Root + "Altea 2025 race 6", priority = 25)] static void R6() => Set(6);
    [MenuItem(Root + "Altea 2025 race 6", true)] static bool R6Ok() => Mark("Altea 2025 race 6", 6);
    [MenuItem(Root + "Altea 2025 race 7", priority = 26)] static void R7() => Set(7);
    [MenuItem(Root + "Altea 2025 race 7", true)] static bool R7Ok() => Mark("Altea 2025 race 7", 7);
    [MenuItem(Root + "Altea 2025 race 8", priority = 27)] static void R8() => Set(8);
    [MenuItem(Root + "Altea 2025 race 8", true)] static bool R8Ok() => Mark("Altea 2025 race 8", 8);
    [MenuItem(Root + "Altea 2025 race 9", priority = 28)] static void R9() => Set(9);
    [MenuItem(Root + "Altea 2025 race 9", true)] static bool R9Ok() => Mark("Altea 2025 race 9", 9);

    // Start at leg: the course is U R D U D R (beat, reach, run, beat, run, reach to the finish).
    const string Leg = Root + "Start at Leg/";

    static void SetLeg(int leg)
    {
        PlayerPrefs.SetInt(RaceDay.LegKey, leg);
        PlayerPrefs.Save();
        Debug.Log($"Race: start at leg {leg} at the next Play.");
    }

    static bool LegMark(string item, int leg)
    {
        Menu.SetChecked(Leg + item, PlayerPrefs.GetInt(RaceDay.LegKey, 1) == leg);
        return !EditorApplication.isPlaying;
    }

    [MenuItem(Leg + "1 Start and first beat", priority = 40)] static void L1() => SetLeg(1);
    [MenuItem(Leg + "1 Start and first beat", true)] static bool L1Ok() => LegMark("1 Start and first beat", 1);
    [MenuItem(Leg + "2 Reach", priority = 41)] static void L2() => SetLeg(2);
    [MenuItem(Leg + "2 Reach", true)] static bool L2Ok() => LegMark("2 Reach", 2);
    [MenuItem(Leg + "3 Run", priority = 42)] static void L3() => SetLeg(3);
    [MenuItem(Leg + "3 Run", true)] static bool L3Ok() => LegMark("3 Run", 3);
    [MenuItem(Leg + "4 Second beat", priority = 43)] static void L4() => SetLeg(4);
    [MenuItem(Leg + "4 Second beat", true)] static bool L4Ok() => LegMark("4 Second beat", 4);
    [MenuItem(Leg + "5 Second run", priority = 44)] static void L5() => SetLeg(5);
    [MenuItem(Leg + "5 Second run", true)] static bool L5Ok() => LegMark("5 Second run", 5);
    [MenuItem(Leg + "6 Reach to the finish", priority = 45)] static void L6() => SetLeg(6);
    [MenuItem(Leg + "6 Reach to the finish", true)] static bool L6Ok() => LegMark("6 Reach to the finish", 6);
}
