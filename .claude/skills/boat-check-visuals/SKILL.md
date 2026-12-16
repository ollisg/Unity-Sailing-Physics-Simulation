---
name: boat-check-visuals
description: Looks at the boat's water visuals (wake foam, crests, spray, splashes) in Play at set speeds and camera angles with a temporary editor script. Use when changing or tuning HullWake, HullSpray, HullSplash, WakeFoamMap or the water shader's foam, or when asked whether the wake or spray looks right.
---

# Check water visuals in Play

Headless runs draw nothing, so these are looked at in the Editor. Steps run 2026-12-16; the script in
[references/TempWakeProbe.cs](references/TempWakeProbe.cs) is a tidied copy of the one used (it compiles; its menu
items were not run again after tidying).

1. Ask for Unity access. Copy the script to `Assets/Simulation/Editor/`, then Assets > Refresh and wait for the compile.
2. Write `Temp/wake_probe.txt`: `wind_kn speed_ms view`, for example `14 5.2 3`. Dinghy speeds used: 1.4 (slow),
   2.8 (medium), 5.2 (planing); SMS 4.
3. Play, click through the menu (screenshot first), Tools > Temp > Go. The boat is towed upright, so heel is not seen.
4. Let it run 10 s, change the view number in the file, Tools > Temp > View (pauses), screenshot and zoom. Change the
   number to 3 and View again to resume.
5. Finish: stop Play, delete the script, the `Editor` folder and both `.meta` files, Refresh. It compiles into
   `Sailing.Simulation`, so a player build would fail with it there.

## Pitfalls met

- The fine foam map covers 64 m round the camera and only updates while running. A camera moved while paused, or one
  that does not follow, shows **no foam** where the map never was; the emitter is not at fault.
- A camera view applied outside Play switches the follow script off in the open scene (not saved). Reopen the scene
  without saving. The script now refuses outside Play.
- The pause toggle can carry into the next Play: the menu appears from above and clicks do nothing. Edit > Play Mode >
  Pause, then continue.
- A compile error leaves the old code running or Play refusing; look for `error CS` in `Logs/Editor.log` (grep only:
  the log holds a token).
- Sun glint on the sea looks like foam. Compare a view from above before tuning it away.
