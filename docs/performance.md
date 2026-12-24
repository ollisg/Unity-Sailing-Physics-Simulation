# Performance diagnostics

Measured 2026-12-02 on a MacBook Pro (Apple M1 Max, Metal), fullscreen 3456 x 2160, physics at 50 Hz, target 120 fps. The
simulation itself runs at the fixed step; rendering and the cloth drawing run every frame, so a higher frame rate costs
more per second in everything that is not physics.

## How to measure

1. `Tools > Boat > Perf > Build Probe Player` builds a development player (write the output path on line 1 of
   `Temp/build_perf.flag` first). Use a player, not the Editor: the Editor's Game view cannot switch VSync off on macOS and adds its own overhead.
2. Run it fullscreen: `open -n -W Sailing.app --args -screen-fullscreen 1 -perf-out <folder> [-perf-scenarios a,b] [-perf-measure 10]`.
   Start it with `open`, otherwise macOS does not give the window a surface to render to.
3. `PerfProbe` sails the boat on autopilot (beam reach, 6 m/s) and writes `perf_report.json`: frame time statistics, where the CPU
   time goes (the `Sailing.*` Profiler markers from `PerfMarkers`), GC allocations, and one scenario per feature switched off
   (`water_off`, `foam_off`, `gui_off`, `cloth_off`, ...). `baseline` is uncapped, `cap120` and `cap60` are capped. The
   `diag_*` scenarios change the picture on purpose to show what the GPU is limited by.
4. The same file ends with exactness checks (see below). The Editor route also works: create `Temp/run_perf.flag`
   (line 1 output folder, line 2 `all`, line 3 seconds per scenario) and press Play.

A player of this project draws nothing as it is (see Known problems); the build menu works around it for the probe build only.

## Frame spikes in the Editor: the Profiler window

Measured 2026-12-04 in the Editor (Unity 6000.6.10f1), in Play with the Game view docked and the 60 fps cap. Symptom: most
frames normal, but spikes of about 40 ms or more several times a second, seen as a long `RenderLoop` bar in the Profiler.

**Cause: a visible Profiler window that is recording redraws its own charts every 0.5 s**
(`ProfilerWindow.RepaintAllProfilerWindows`, about 30 ms on the frames it lands on). It is not the simulation.

In a 34 s Play capture (2000 frames, 81 over 22 ms, mostly 0.50 s apart), main thread means:

| | Normal frames | Frames over 22 ms |
|---|---|---|
| `PlayerLoop` (simulation and its rendering) | 4.9 ms | 4.9 ms |
| `EditorLoop` (the Editor, including its waiting) | 11.2 ms | 32.5 ms |

Check, 25 s of Play each, frame times logged from `Time.unscaledDeltaTime` by a temporary editor script (not kept):

| Profiler | Frames over 22 ms | Frames over 30 ms | 99th percentile | Worst |
|---|---|---|---|---|
| Tab visible, recording | 242 of 1434 | 55 | 47.0 ms | 59.0 ms |
| Tab hidden, recording | 423 of 1501 | 0 | 26.4 ms | 28.9 ms |
| Tab hidden, not recording | 15 of 1501 | 0 | 21.1 ms | 26.6 ms |

- To profile: record with another tab in front of the Profiler, stop recording, then open the Profiler to read it.
  `Window > Analysis > Profiler (Standalone Process)` should also avoid it (not tried).
- Reading the timeline: the `RenderLoop` bar on the Render Thread includes waiting for the main thread, so it stretches when
  anything stalls the main thread. Compare `PlayerLoop` and `EditorLoop` on the Main Thread. To see inside `EditorLoop`, set
  the Profiler target to Edit Mode.
- Not explained: the smaller 22 to 27 ms frames in the last two rows (uneven pacing under the cap is a guess), and single
  very long frames (one of 400 ms in the 34 s capture).

## Laptop heat in the Editor: where the GPU time goes

Measured 2026-12-05 in the Editor, in Play, Game view 1610 x 1157, PerfProbe Editor route (10 s per scenario, GPU time per
frame). The ocean is most of it, and in the Editor it is not limited by pixels:

| Scenario | GPU per frame |
|---|---|
| baseline, uncapped (Scene view tab also visible) | 12.2 to 12.7 ms |
| baseline, uncapped, Scene view tab hidden | 11.0 ms |
| capped at 60 fps, Scene view tab hidden | 10.1 ms (the GPU busy about 60 % of the time) |
| water off | 4.0 to 4.5 ms (the ocean costs about 7 ms) |
| foam map off | 11.6 ms (foam 0.6 to 1.2 ms) |
| render scale 0.5 | 11.2 ms (only 1.3 ms less) |
| 16 px triangles / 32 waves / clouds off | 11.9 / 12.5 / 12.7 ms (little or nothing) |

Tried and dropped, no measurable gain: updating the foam and hull-wave maps only inside a box around the sources, and switching
off the pipeline's camera depth texture (nothing in the project reads it; 11.1 ms against 11.0).

What helps, without changing the look:
- A lower frame cap. The GPU work is per frame, so 30 fps about halves the heat; the physics step is unchanged at 50 Hz.
- Hide the Scene view tab during Play (about 1.5 ms per frame) and do not keep the Ocean object selected (its Inspector repaints every frame).
- Fewer `WaterClipmap` rings or cells would cut the tessellated draws, but changes the far water (not measured).

## Visual wake, air layer and spray (2026-12-16)

Measured in the Editor, in Play, Game view and Scene view both visible, PerfProbe Editor route, 10 s per scenario, uncapped. The
boat sails slowly in the probe's sea (1.1 to 1.7 kn), so the wake is small. The Editor was CPU bound (main thread 26 to 27 ms) and
the differences are within run-to-run noise:

| Scenario | Frame | GPU per frame |
|---|---|---|
| baseline (Linear waves, air layer, spray) | 29.0 ms | 9.5 ms |
| hull waves Simple (before 2026-12-16) | 30.2 ms | 9.8 ms |
| hull waves off | 29.8 ms | 9.6 ms |
| air layer off (layer removed later the same day) | 30.0 ms | 9.6 ms |
| spray off | 30.3 ms | 9.5 ms |

The Linear step reads 4 neighbours for each of 7 scales plus the centre per texel (29 reads against the Simple model's 5) on a
128² map, 60 times a second, plus one pass that draws the hull's head. Not measured in a player.

## Spray, splashes and wake with whirls (2026-12-23)

Editor in front, boat towed at a set speed and heel by the script of the skill `boat-check-visuals`, one run each (2.5 m/s twice, equal within 0.1 ms; GPU
within 0.25). Uncapped, old = the version before:

| Tow | Frame, old | Frame, new | GPU, old | GPU, new |
|---|---|---|---|---|
| lying still | 12.6 ms | 11.4 ms | 12.3 ms | 11.8 ms |
| 2.5 m/s, heel 12° | 13.6 ms | 12.5 ms | 13.3 ms | 12.8 ms |
| 7.5 m/s, heel 5°, bow up 3° | 14.7 ms | 13.5 ms | 14.1 ms | 13.5 ms |

Main thread at the 60 fps cap, 2.5 m/s and 12° (markers `Sailing.Spray.Late`, `Sailing.Splash.Fixed`, `Sailing.Wake.Fixed`, `Sailing.Wake.FoamMap`):
0.66 + 0.67 + 0.08 + 0.55 ms before, 0.10 + 0.41 + 0.09 + 0.42 ms after. The gain is mostly fewer water lookups (one set of 32 points for all three, where
each had its own) and fewer particles. The foam map went from 1024² over 128 m to 1536² over 96 m, with a 512² map of the whirls' speed.

## Result

The player measurements of 2026-12-02. Same scene, same autopilot, development player (Mono, not IL2CPP). Before = the code
as it was, after = that change.

| | before | after |
|---|---|---|
| Capped at 120 fps: achieved | 117.3 fps | 119.1 fps |
| Capped at 120 fps: 99th percentile frame | 16.7 ms (dropped frames) | 9.1 ms |
| Capped at 120 fps: main thread CPU per frame | 4.4 ms | 2.3 ms |
| Uncapped (GPU bound) | 182 fps (5.5 ms) | 203 fps (4.9 ms) |
| Cost of one physics step | 4.4 ms | 1.9 ms |
| Sail cloth drawn mesh, per rendered frame | 1.04 ms | 0.06 ms |
| GC allocations per frame | 190 (14 KB) | 103 (11 KB) |

The frames that missed 120 fps were the ones that contained a physics step: 4.4 ms of physics on top of a 4 ms frame. Now a
physics frame is about 4.2 ms.

### What changed

| Change | Where | Saves | Same result? |
|---|---|---|---|
| A sail clear of the water needs no water lookup: skip anything above the highest wave | `RigWaterContact` | 1.7 ms per physics step | identical (a skipped triangle was skipped before, after the lookup) |
| Water sampling on a packed list of the waves it uses, and cosine only in the 4 fixed-point passes (the sine was thrown away) | `GerstnerWaveController` | about a third of every `SampleWater` / `GetHeight` call (7.0 to 4.5 us) | equal to 1e-6 m (float rounding), checked on 400 points against the old algorithm |
| Cloth solver and drawn mesh on Burst jobs | `SailCloth`, `SailClothNative` | 0.4 ms per physics step, 1.0 ms per frame | equal to 1e-6 m per step, drawn mesh 7e-7. Over hundreds of steps a flapping sail drifts like any two runs would. `useBurst` off runs the old code |
| Foam map and hull waves advanced at 60 Hz (`foamUpdateRate`, 0 = every frame) instead of every frame | `GerstnerWaveController` | 0.5 ms GPU per frame at 120 fps | the foam is a slow field, the hull waves already stepped at 60 Hz; set 0 to restore |
| HUD: styles and texts built once, labels only on repaint | `BoatControls`, `PolarDiagramHUD` | about half the garbage; little CPU | identical text (rebuilt when a shown digit changes) |
| `WaterClipmap` reuses its array | `WaterClipmap` | 1 allocation per frame | identical |
| `PerfMarkers` | the scripts above | nothing measurable | markers only, also visible in the Unity Profiler |

### Where the rest goes (120 fps, per frame)

CPU: render submission about 2.4 ms (URP camera render 1.4, finishing the frame 1.0; about 200 set-pass calls; the water material keeps its wave arrays outside the CBUFFER, so it is not
SRP Batcher compatible), IMGUI 0.8 ms (about 100 allocations; the polar diagram drew up to about 120 textures per repaint until 2026-12-19, now one texture, see CHANGELOG), physics step
1.9 ms on 41 % of frames (up to 160 hull columns, each with its own water sample: 1.3 ms of that).

GPU, from the ablations (4.9 ms uncapped): the water about 2.9 ms (render scale 0.5 takes it from 4.9 to 2.9 ms, so it is fragment
bound, not tessellation or wave count: 32 waves or 16 px triangles change almost nothing), clouds 0.6 ms, foam map 0.5 ms, shadows,
bloom and cloth nothing measurable.

### Not done, with the estimate

- 2026-12-09, partly done: in Plane mode the columns' wave lookups were only used for their water velocity (the fitted
  plane gives the height). Dry columns are now skipped, and under the General hull model so are wet columns that need no
  velocity. With 138 columns and up to 128 bow-wave sources, almost every wet column still needs one, so the saving is
  mostly the dry columns. The forces are the same as before. Measured in the Editor (PerfProbe `baseline`, 20 s, 1000
  physics steps, old code then new): `Sailing.Hull.Fixed` 1.44 → 0.63 ms per physics step, all FixedUpdate scripts
  4.0 → 2.7 ms, main thread 4.05 → 3.50 ms per frame, 134 → 145 fps. Caveat: in both runs the probe's boat was knocked
  down (heel rms 68° and 53°, 1.8 kn), so many columns were dry. An upright boat saves less, not measured.
- The probe's autopilot no longer holds the boat upright (2026-12-09: heel rms 53 to 68° at 6 m/s on a beam reach). Its
  numbers are still comparable between code versions, but not with an upright boat. Not investigated.
- Done another way, 2026-12-24: under the General hull model the columns sampled the water only for the old `Simple` wave picture,
  which the `Linear` one had replaced. That now lives in `HullVisuals` and runs only when `Simple` is chosen. `Sailing.Hull.Fixed`
  0.7 to 1.0 → 0.19 ms per frame (Editor, boat towed at 2.5 to 7 m/s, two runs before and one after). The Tank model and columns
  mode still sample every wet column; a Burst job would help only those.
- Replace the IMGUI HUD with UI Toolkit, or draw its static layers once: about 0.5 ms per frame and no per frame garbage.
- The water fragment shader (sky reflection plus cloud layer per pixel) is the largest GPU item and only a GPU capture can say
  which part. Anything there changes the look, so it was left.
- `FrameRateCap.TargetFps` is still 60. Set 120 for the 120 fps target; the probe sets its own cap per scenario.

## Known problems found on the way

- **A standalone build of this project renders nothing.** The renderer asset lists a `ScreenSpaceAmbientOcclusion` feature that is
  switched off; the player strips its shaders and URP still calls `Create()` on it, which throws every frame ("Couldn't find the
  required resources for the ScreenSpaceAmbientOcclusion render feature"). Remove the feature from `PC_Renderer` (and
  `Mobile_Renderer`) or enable it. `PerfBuildMenu` takes it out for the duration of the probe build.
- **The sail aerodynamics test was not repeatable (fixed, see `docs/test-suite.md`).** Two runs of the same code gave side forces of
  -100 N and +106 N. Each case started from the state the previous case left: a luffing sail can rest with the boom backwinded on the
  wrong side, so the result depended on the order. Each case now starts from a neutral boom and cloth, and two runs agree to 0.1 N.
- **The boat sometimes goes NaN on the first physics step** (4 of 7 runs of *Sail Aerodynamics Only*, none of 4 runs of *All*): the boom
  rotation becomes NaN, the mass drops to the sailor and boom alone, the boat has no buoyancy and flies off at 270 kn. The cause is not
  found; `BoomRig` now logs every torque input the first time one is NaN, and the sail test places and checks the boat and stops with
  a failed check instead of reporting numbers for a boat in the wrong place.
