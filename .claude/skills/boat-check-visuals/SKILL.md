---
name: boat-check-visuals
description: Looks at the boat's water visuals (wake foam, crests, spray, splashes) in Play at set speeds and camera angles with a temporary editor script. Use when changing or tuning HullWake, HullSpray, HullSplash, WakeFoamMap or the water shader's foam, or when asked whether the wake or spray looks right.
---

# Check water visuals in Play

## Towed pictures and numbers by themselves (worked 2026-12-23, the first choice)

[references/TempWakeShots.cs](references/TempWakeShots.cs) tows the boat at set speeds and heels, saves five views of each and reports drops inside the hull, reach
and height of the drops, frame and GPU time and the `Sailing.*` markers. It starts and stops Play by itself; only Unity in front is needed.

1. Copy it to `Assets/Editor/` and refresh once (Assets > Refresh, or bring Unity to the front). Later edits: `touch Temp/wake_refresh.flag`.
2. Write `Temp/wake_shots.flag`: line 1 the output folder (`Temp/shots_new`), then one case a line, `name wind_kn speed_ms heel_deg yaw_deg_s seconds [bow_up_deg]`.
   Used: `up 12 2.5 12 0 12`, `upheel 14 2.6 28 0 10`, `run 12 3.8 0 0 10`, `reachtrim 17 5.5 8 0 10 2.5`, `planeheel 20 7.0 20 0 9 3`, `turn 12 2.8 6 45 12`.
3. Wait for `report.txt` in that folder; pictures are `<case>_heli|top|lee|wind|stern.jpg`. Run the old code first for a comparison.
4. Times: `touch Temp/wake_perf.flag` first (uncapped, no pictures, no drop count; 15 s cases). Delete it afterwards.
5. `Temp/wake_play.flag` starts Play (with `11` in `TestResults/run_suite.flag`: the video gybe, stills in `Logs/gybe_video/`), `Temp/wake_stop.flag` stops it.
6. Delete the script and its `.meta` from `Assets/Editor/`; put trial outputs in `TestResults/` back with git.

- After changing code, `touch Temp/wake_refresh.flag` and check that `Library/ScriptAssemblies/Sailing.Simulation.dll` has a new time **before** writing `wake_shots.flag`:
  with both waiting, the shots ran on the old code (2026-12-24).
- `HullVisuals` puts the spray, splash and wake on the hull (2026-12-24); its Foam Amount and Spray are the per-boat settings.
- Unity behind another window runs at 10 fps and every time is wrong (frame 100.0 ms); bring it to the front.
- The drop count tests every drop against every hull triangle and makes the picture stutter in the second half of a case; it is the probe, not the game.
- The video gybe stays in Play after its report; stop it before editing `Assets/`.
- It switches the start menu off for its own start and always on again.
- Its turns are logged in `TestResults/hand_tacks.csv` and race tracks, as hand sailing would be.

## By hand

Headless runs draw nothing, so these are looked at in the Editor. Steps run 2026-12-16 and again 2026-12-17 (contact
foam and hull displacement); the script in [references/TempWakeProbe.cs](references/TempWakeProbe.cs) is the one used on
2026-12-17 (views 5 and 6, Tune, contact diagnostics; it compiled and its menu items ran).

1. Ask for Unity access. Copy the script to `Assets/Simulation/Editor/`, then Assets > Refresh and wait for the compile.
2. Write `Temp/wake_probe.txt`: `wind_kn speed_ms view`, for example `14 5.2 3`. Dinghy speeds used: 1.4 (slow),
   2.8 (medium), 5.2 (planing); SMS 4.
3. Play, click through the menu (screenshot first; keys worked: Return, Down Return, Down Return = ILCA 7, Free Sail,
   open water), Tools > Temp > Go. The boat is towed upright, so heel is not seen. Without Go it sails itself
   (auto-sailor), heeled; View then still works.
4. Let it run 10 s, change the view number in the file, Tools > Temp > View (pauses), screenshot and zoom. Change the
   number to 3 and View again to resume. Views: 1 from above, 4 close at the bow, 5 low from the side (shows the
   waterline, heap and foam line best), 6 low from ahead.
   The Temp submenu lists Go, Tune, View: click Tools, click Temp, key Right, then Down for Tune, Down Down for View.
   Tune applies `Temp/wake_tune.txt` (`gain width out foam displacement`) to the boat's HullWake at once and resumes,
   so foam strength can be tried without a recompile; put the chosen values in the code afterwards.
   Maximise the Game view (mouse over it, shift+space) for a larger picture; zoom into the hull.
5. Finish: stop Play, delete the script, the `Editor` folder and both `.meta` files, Refresh. It compiles into
   `Sailing.Simulation`, so a player build would fail with it there.

## Without the open Editor: a copy of the project (worked 2026-12-22, Nagu's trees)

The author's Editor stays free, and nothing in the working tree changes.

1. `cp -Rc` (instant on APFS) `Assets Library Packages ProjectSettings ReferenceData TestResults` to a scratch folder. Edit there.
2. A temporary script in the copy's `Simulation/Menu/` that starts on a command line word, opens the menu's entry, sets the camera and saves pictures.
   With `-batchmode` the camera must be given a `targetTexture` and `Render()` called in a late `LateUpdate`.
3. Run it both ways: in the Editor (`Unity -batchmode -projectPath <copy> -executeMethod ...` that calls `EditorApplication.EnterPlaymode()`, no `-quit`)
   and in a built player (take the switched-off SSAO out of the copy's `PC_Renderer.asset`, or it draws nothing). For frame times run the player with a window, alone.
4. Remove the script, restore the copy's settings, build the headless player there and run the tests; then copy the sources and their `.meta` files back.

- The two differ: `Graphics.Render...` with `RenderParams.camera` set drew in the player and **nothing in the Editor**. Leave it unset, and look at both.
- In the player the marks are magenta and there is no spray (shaders not in the build); in the Editor they are right.

## Pitfalls met

- Foam laid at the waterline is **hidden from above**: a dinghy flares out above it, so the deck covers the first
  0.25 m. Lay it a hand's width outside the line (`HullWake.contactOut`). 2026-12-17.
- The shader shows fresh foam only where the map holds about 1 or more (the froth threshold) and the map caps at 1.3.
  Gains that look sensible on paper (steady value gain x 2 s) can read as no foam at all, as the first try did; the
  stern trails are 10 to 20 times stronger per second. Raise the gain until a band shows, then back off. 2026-12-17.
- A side trough in the water beside the hull made the hull look to hover; keep it shallow (now 15 % of the heap).
- Do not edit files under `Assets/` while in Play: stop Play first, edit, Refresh, Play again (a menu pick takes
  about 35 s end to end).
- The fine foam map covers 128 m round the camera and only updates while running. A camera moved while paused, or one
  that does not follow, shows **no foam** where the map never was; the emitter is not at fault.
- A camera view applied outside Play switches the follow script off in the open scene (not saved). Reopen the scene
  without saving. The script now refuses outside Play.
- The pause toggle can carry into the next Play: the menu appears from above and clicks do nothing. Edit > Play Mode >
  Pause, then continue.
- A compile error leaves the old code running or Play refusing; look for `error CS` in `Logs/Editor.log` (grep only:
  the log holds a token).
- Sun glint on the sea looks like foam. Compare a view from above before tuning it away.
- Quicker than the probe for a first look (2026-12-17): in Play, select the boat, scroll the Inspector to the bottom, then up:
  the runtime-added `HullSplash` and `HullWake` show their settings and the splash counters (Turn Bursts, Entry Bursts, Turns Seen),
  and a value typed there takes effect at once (lost on stop). Typing into the Inspector during a run once ended with a thrown boat
  (49 kn, a null reference): restart Play after such edits and look again.
- When Unity is not in front it may not compile an edit: Assets > Refresh (or `open -a` the Editor) before Play, and check that a
  new field shows in the Inspector. Holding keys (the sheet: S in, W out) needs full-screen control; a mouse moved by the user stops the batch.
