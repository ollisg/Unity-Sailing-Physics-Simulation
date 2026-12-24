# Changelog

Modelling and benchmark changes, newest first. Repository housekeeping is listed at the end.

## 2026-12-24 Pictures apart from the physics: `Visuals/` and `HullVisuals` (no physics change)

- New folder `Assets/Simulation/Visuals/`: spray, splashes, wake foam, their helpers, gulls and wind streaks, moved from `Environment/`, and `HullWakeSource` from `Water/`.
- `HullBuoyancy` (1067 → 955 lines) no longer knows of any picture. It raises `Floated` when it starts; the new `HullVisuals` puts itself on the hull then and adds `HullSpray`, `HullSplash` and `HullWake`.
  Nothing of it is added in a run without graphics. The settings Foam Amount, Spray, Wake Scale and the bow wave's three moved with it, with the values the ILCA 7 and the SMS had; to change them for one boat, add `HullVisuals` to its prefab.
- **Faster**: the hull's columns sampled the water every step for the old `Simple` wave picture although `Linear` had replaced it. Now only when `Simple` is chosen. `Sailing.Hull.Fixed` 0.7 to 1.0 → 0.19 ms per frame (Editor, towed at 2.5 to 7 m/s, two runs before and one after).
- Checks, Editor, old and new code the same day: Run All 91.9 / 89.3 / 85.7 % both times. Speed test 80.4 %, 6/9, as on 2026-12-23 (largest speed change 0.01 kn). Towed pictures at three speeds alike by eye, drops as many as in two runs of the old code. The headless player builds.
- Not repeated: tack comparison, film and GPS tests, the SMS and Delft tests, a headless run; the `Simple` hull wave model was compiled, not looked at.

## 2026-12-23 Depth in the sky (picture only, no physics change)

- The author: the horizon looked as near as the sky overhead. Causes: the cloud layer met the horizon only about 20 km away, and far heaps were made up to 2.4 × taller and read from a wider pattern, so they did not shrink with distance.
- **Now**: `SkyClouds > Dome Radius` 700 km (180), so the layer reaches the horizon about 40 km away and rows of clouds shrink and close up towards it; far heaps at most 1.5 × taller; they fade over 21 km (26); bases at 1200 m (1300). Near heaps have crisper edges and one more size of frays, far ones not.
- Chosen by eye. GPU of the whole frame in the Editor, one run: 6.8 ms at 10 kn, 11.4 ms at 16 kn. A player builds. Not repeated: the graded tests; motion over time was not measured again.

## 2026-12-23 Smaller, farther clouds and a more open sky in light wind (picture only, no physics change)

- The author found the new clouds too many in light wind, too near and cartoonish. Compared by eye with a photographed sky (Poly Haven, "Kloofendal 48d Partly Cloudy", CC0; not in the repo): real fair-weather clouds are small and flat, frayed at the edges, thin in places and pale towards the horizon.
- **Shape** (`CloudMap.shader`): heaps 560 m high (were 1500), bases at 1300 m (1500), pattern 5.6 km (8), three sizes of lumps (two), of which the smallest frays the edges; groups with open sky between, near as well as far. Lower contrast between lit and shaded sides.
- **Cover against wind** (`SkyClouds`, new `Calm Wind Speed` 3 m/s): 0.10 at 4 kn, 0.16 at 10 kn (was 0.37), 0.35 at 15 kn, 0.70 at 22 kn (was 0.91). The clouds drift at 2 × the surface wind (3).
- **Sky** (`SkyClouds > Haze` 0.65, 0 = the skybox as it was): less saturated blue, paler at the horizon, in the water's reflection too.
- All of it chosen by eye. GPU of the whole frame in the Editor, one run: 7.1 ms at 10 kn (9.0 before), 10.0 ms at 22 kn (12.8). Motion even over 10 s.
- Checks: a player builds. Not repeated: the graded tests (no physics changed).

## 2026-12-23 One sky, gulls, no sample island, 10 kn, a blue SMS (picture and defaults, no physics change)

- **Clouds** (`SkyClouds`, `Resources/CloudMap.shader`, new): one field of 3D heaps with flat bases, so those overhead are seen from below and the same ones on the horizon from the side. Before: a flat layer overhead and a separate painted bank on the horizon, which did not fit together (author). A ray per pixel is marched through the field into a map of the sky, a few rows a frame (a new map every 2.5 s, `Map Seconds`), and the sky and the water's reflection read the last two maps. Chosen by eye: shape, lump size, and that far heaps are up to 2.4 × taller and stand in wider groups. The clouds' shadows on the sea are unchanged and follow the flat noise, so they fit the heaps only roughly.
- Cost of the whole cloud layer, Editor, 10 kn, one run: GPU 9.1 ms a frame with it, 7.7 ms without. Not compared with the old clouds. Motion: the change between pictures 0.25 s apart over 15 s is even, no jump when a map is swapped.
- **Gulls** (`Gulls`, `Resources/Gull.shader`, new): nine in the air and five on the water near the boat; numbers in the Inspector. Hidden in the video tests' view.
- **Sample island removed** with its menu (`Tools > Boat > Seabed`, "Sample island" in Free Sail). Free sail is open water or Nagu. Its sand and grass moved to `Resources/Land` for the levels.
- **Default wind 10 kn** (`WeatherController`, was 4.08 m/s, 7.9 kn). Tests and races set their own.
- **SMS**: navy hull, white stripes, red bottom, sand deck, grey cabin sides, so edges show. `Tools > Boat > Boats > Repaint SMS` applies the colours of `SmsModel` without building the boat again.
- Checks: the speed test (Editor) gives the same 80.4 %, 6 of 9 as before. A player builds. Not repeated: the other tests.

## 2026-12-23 A sea that does not look oily, and a little more spray (picture only, no physics change)

- The author found the sea oily. Cause: the clouds' dark bases mirrored with crisp edges, on water without ripples finer than about a metre.
- **Water** (`GerstnerWaterCommon.hlsl`): a third, hand-sized layer of ripples (4.3 × the normal map's tiling, 0.8 × its strength); near water 0.75 of the far roughness (was 0.45). **Clouds in the reflection** (`CloudLayerSimple`): soft edges, lighter bases.
- **Spray**: about 1.7 times as many clusters at 2.5 m/s, more of them at the bow, from a lower speed (0.15 m/s) and slightly larger. All of this chosen by eye.
- Cost, uncapped in the Editor, one run each, against the entry below: frame + 0.5 ms still, + 0.7 ms at 2.5 m/s, + 1.0 ms at 7.5 m/s; still a little under the version before both changes. Drops inside the hull 0.0 to 0.1 %.
- Not repeated: the tests, a build. `TackVideoView`'s own water colours get the ripples too; not looked at.

## 2026-12-23 Spray, splashes and wake that follow the hull's speed and heel (picture only, no physics change)

- **Spray and splashes start where the water meets the hull as it lies** (`HullWaterline`, new: the hull's sections walked at the pose of the moment, one water lookup shared by `HullSpray`, `HullSplash` and `HullWake`).
  A sheet leaves up along the hull's own surface at 2 × the speed of the water's edge along it, c = v_n / sin(angle between hull and water) (Wagner's wedge). Range and height follow the boat's speed; heel turns the sheet low and far to leeward.
  Dropped: the fixed 35° and the least sideways speed (`outwardShare`), which gave weak spray nearly the same throw at any speed.
- **No water through the hull** (`SprayDrops`, new): one pair of particle systems for both, moved by a Burst job with air drag, wind and the hull as a wall. Drops inside the hull in tows: 1.0 to 4.1 % before, 0.0 to 0.1 % after. A particle is now a small cluster of drops, so there are about a third as many.
- **The wake's foam rolls up** (`WakeEddies`, new; `HullWake.eddies`, 0 = off): the wake's edges shed whirls that carry the foam map and its pattern. Foam is laid in patches, more from the edge that lies deeper (to leeward when heeled). Low froth along the sides on a run (`HullSpray.sideFroth`).
- Theory: the sheet's direction and speed. Chosen by eye against the London 2012 medal race film: whirl sizes and speeds, amounts, sizes, side froth.
- Cost in the Editor, same tows: these scripts about 2.0 → 1.0 ms of main thread per frame at the 60 fps cap; uncapped frame 13.6 → 12.5 ms at 2.5 m/s and 14.7 → 13.5 ms at 7.5 m/s, GPU 0.3 to 0.6 ms less (`docs/performance.md`).
- Check: the video gybe (flag 11) gives the same report as before the change. Not repeated: the graded tests, a player build, the SMS.

## 2026-12-23 One GPS test with four courses (replaces the Miami test of the same day, no physics change)

- **GPS test** (`SpeedTest.gps`, flag 12, `Tools > Boat > Tests > Run GPS Test`, the start menu; 20 min, not graded): upwind, beam reach, broad reach and downwind in 8 to 20 kn on flat water, against 506 race legs of ILCA 7 fleets, each at its own wind and angle (`ReferenceData/ilca7_gps_legs.csv`).
- Result, 1 of 4 within: **upwind +9 % (5.35 kn, fleets 4.90 ± 0.30), beam reach +4 % (8.78, 8.47 ± 0.66, within), broad reach −11 % (7.71, 8.66 ± 0.79), downwind −21 % (5.72, 7.25 ± 0.66)**. Nothing was tuned. `docs/results-log.md`.
- Author's decisions: the downwind gap is accepted as the limit of a steady simulation, with no fixed force for the sailor's work; the two film tests and this one are the final benchmarks for now.
- Kept from the Miami test: the upwind speeds just before a tack, and downwind / upwind speed in the same race, which needs no wind (0.84 against 1.10, 1.00 against 1.26, as before). Dropped: the 20 legs with wind from weather stations (`miami_ilca7_measured_wind_legs.csv`, in git's history).

## 2026-12-23 Why the boat is too slow downwind: a first analysis (diagnostics only, no physics change)

- The sail's steady wake is not the cause: the downwind force is the ILCA 7 tunnel's, wake included; the fleets' speeds would need 2.5 to 4.4 times the wind pressure where the tunnel's best is 1.45.
- Waves with a passive sailor give little (-0.2 to +0.4 kn). As a what-if, 47.5 % more pull (a published calculation of a sailor rocking the boat) in short waves closes 52 to 60 % of the gap. `docs/open-questions.md` 27, `docs/results-log.md`.
- Diagnostics for the GPS comparison: `-speedopt run` (downwind legs only; `speed_run_report.txt`), `fetch=K` (with `waves`: the sea of K km of open water, JONSWAP growth laws). Put back after the run.

## 2026-12-23 Speeds against the GPS of ILCA 7 fleets, with measured wind (new test, no physics change)

- **GPS speed comparison** (`SpeedTest.gps`, flag 12, `Tools > Boat > Tests > Run GPS Speed Comparison`, the start menu; 7 min, not graded): 42 World Cup races on Biscayne Bay, Miami, 2017 to 2019. Upwind at 44° and downwind at 168° in 6 to 21 kn on flat water.
- Two ways, so that it does not hang on one wind reading: legs whose wind two NOAA stations measured (20 of 170), and downwind / upwind speed in the same race, which needs no wind (85 pairs).
- Result, 1 of 4 within: **upwind 4.46 kn against 4.44 ± 0.50; downwind 3.57 against 5.19 ± 0.95**; downwind / upwind 0.84 against 1.10 ± 0.05 and 1.00 against 1.26 ± 0.07. The sim is too slow downwind (`docs/open-questions.md`, 27). Nothing was tuned.
- `ReferenceData/miami_ilca7_measured_wind_legs.csv`, `miami_ilca7_up_down_pairs.csv`: the readings and the rules, without names.

## 2026-12-23 A second filmed manoeuvre: the leeward mark rounding with its gybe (new test, no physics change)

- **Video gybe** (`GybeVideoTest`, flag 11, `Tools > Boat > Tests > Run Video Gybe`, the start menu; 2 min, not graded): Pavlos Kontides (CYP) in the same London 2012 medal race, 36:37 to 36:51. The first gybe test of the simulation. The camera starts as the
  helicopter's and changes to the shore camera's place at the film's cut (5.55 s). Heading, sheet and the sailor's crossing are copied from the video; speed, path and the moment the sail comes across are the physics.
- Result, 0 of 4 within the video's margins: run 3.25 m/s (4.20 ± 0.35), sail across 2.68 s (2.85 ± 0.15), 11.8 m sailed in the turn (14.4 ± 0.9), upwind after it 2.40 m/s (1.79 ± 0.2). Nothing was tuned. The shore camera's direction in the picture was moved 10° after the first run.
- `ReferenceData/london2012_gybe_video.csv`: the readings. `TackVideoView` takes scenes with several cameras; a whole broadcast named `london2012_race.mp4` serves both film tests (not tried with the real film). The video tack was run again with the changed view.

## 2026-12-23 Tack tests: a short summary in plain per cent, and the film beside the simulation (no physics change)

- The tack comparison and the video tack end with a **summary of about four telling numbers** (`tack_paper_summary.csv`, `tack_video_summary.csv`) with their accuracy: 100 % less the error as a share of the measured value. The suite's grade is unchanged; it is a share of the error allowed.
  Which numbers is chosen per test by what its source measures well: the video cannot tell the time back to 80 % (1.5 s to more than 5), so it shows the lowest speed instead.
- **The film plays beside the simulation** in the Game view, in step with it, when the author has put the file into `ResearchMaterial/videos/` (never in git). Checked with a test clip: at most 0.02 s off. The real film has not been played. Editor only.
- Both tests rerun: the same figures as before.

## 2026-12-23 Slower wind near the water is the default; the video tack in the waves of its video

- **Default physics changed (author's choice): Windage > Wind Slows Near Water on.** Tack comparison 84.9 %, 5/6 (81.5 %); **speed test 80.4 %, 6/9 (89.8 %, 9/9)**, upwind 3 to 8 % fast against Day. The reference height is each boat's own sail centre
  (Wind Reference Height 0), so the SMS gets its own.
- New `GerstnerWaveController.HoldWaves` / `ReleaseWaves`: a sea written down wave by wave, the same in every run. `TackVideoWaves`: the waves of the London 2012 tack, read from the video (`ReferenceData/london2012_tack_waves.csv`): 2.1 m long, 0.12 m high
  (height from theory). The video tack sails each kind once, 2.5 min instead of 11.5, and repeats exactly; `-tackopt randomsea` for the old way.
- **The video's speeds corrected** for the foam's own drift, now measured: 5.0, 3.3, 3.9 kn (were 5.2, 4.1, 4.7). All of the sim's are within the margins. Changed after results were seen; the basis is in `docs/results-log.md`.
- `lowwind` is replaced by `evenwind` (`-tackopt`, `-speedopt`): the same wind at every height, as before. Sweep variants 8 to b move, raise or remove the waves.
- Not repeated: hydrostatics, sail aerodynamics, hydrodynamics (held or towed; wind drag plays no part in what they grade), SMS sailing, strong wind legs, helm probe. The runs were in the visible Editor, not headless.

## 2026-12-23 Speed lost in a tack: a likely part of the cause, behind a switch (default physics unchanged)

- **Windage > Wind Slows Near Water** (new, off): hull, mast and sailor meet the slower wind of their own height (logarithmic profile over the sea) instead of the sail's. With it the boat is back at 80 % of its speed after 7.8 s
  (8.2 before, measured 7.6 ± 0.38) and exit / entry is 0.93 (0.88; 0.92), but it sails upwind too fast: speed test 80.5 %, 6/9 (89.8 %, 9/9), tack comparison 85.0 % (81.5), both 5/6 (`docs/results-log.md`).
- The speed is not lost in the calculation: the logged forces add up to the speed change within 0.06 kn. Wind drag is the largest single loss.
- Diagnostics: `-tackopt sweep` or `sweep=034` (the video tack with one thing changed at a time), `lowwind`, `crossflow`, `wind=N` (tack comparison); `-speedopt lowwind,crossflow`. All put back after the run.
- **`docs/open-questions.md` rewritten**: only faults with a measured or calculated disagreement, missing physics, and parts never compared with anything; the tack's speed loss comes first. Numbers brought up to 2026-12-22.
  Taken out: closed (centre of mass drift, Clark's timing, 12 kn upwind within its limit), impressions (low-speed helm "too strong", wake and spray by eye, "would a sailor ease first?"), chosen constants (they are in the evidence ledger), the list of
  2026-12-18's shortening. Four sets of figures found nowhere else were moved to `results-log.md`.
- Not repeated: hydrostatics, sail aerodynamics, hydrodynamics, SMS tests (the switch is off, no default changed).

## 2026-12-22 Clouds overhead end above the horizon clouds (picture only, no physics change)

- The two overlapped near the horizon. The layer overhead now shrinks, thins out and fades between two and one times Horizon Cloud Height (18° to 9° by default; chosen by eye), so only the clouds seen from the side are left below it.
- Render time against the version before, 2560x1440 in the Editor outside Play, one run: 0.00 to 0.04 ms faster. Looked at in still pictures outside Play only. No tests repeated.

## 2026-12-22 More realistic clouds and water (picture only, no physics change)

- **Clouds** (`SailingClouds.hlsl`, `SkyClouds`): heaps with a shaded base and sunlit sides instead of a flat layer, from a 512 px noise with rounded lumps. New settings, chosen by eye: Puff Height 900 m, Edge Crispness 1.8, Self Shadow 0.85.
  Cloud shapes and shadows are not in the same places as before.
- **Clouds on the horizon**, seen from the side (`HorizonClouds` in `SailingClouds.hlsl`): banks and towers with flat bases and lumpy tops, painted by compass direction and elevation; the layer overhead fades out where they begin.
  Settings, chosen by eye: Horizon Clouds 0.8 (0 = none), Horizon Cloud Height 9°. The pattern repeats every 120° round the compass. They are not in the water's reflection.
- **Water** (`GerstnerWaterCommon.hlsl`, material `GerstnerWave1`), still opaque: reflection of a rough sea (Bruneton et al. 2010) in place of a constant 50 %, sun glitter that widens with distance, sea green body colour, crests that glow
  against the sun, softer foam edges, moving ripples. All values chosen by eye. Settings: Roughness, Sun Glitter, Crest Glow, Haze Distance. Smoothness and Sun Specular Power are no longer used.
- Paid for by removing double work: the cloud shadow was computed twice per pixel, an ambient cube map was read and thrown away, and a foam noise ran with no weight. Clouds in the reflection take one read (up to four before).
- Render time, old and new shaders alternating with the same material values, 2560x1440 in the Editor in Play (median of 9 rounds, two runs): views with water 1.4 to 6.7 % faster, sky only 0 to 2 % slower (at most 0.02 ms). Outside Play, sky only with 45 % cover: 0.04 ms slower.
  That was measured before the horizon clouds; they add 0.00 to 0.05 ms (Play, one run, against the version without them).
- Not checked: a build, Nagu, gale waves in Play, the video tack's own water colours (`TackVideoView`) with the new shader. No tests repeated: no physics code changed.

## 2026-12-22 Video tack: speed with its margin of error, and a measured rudder (no physics change)

- Speed read from the video by following the foam of the boat's own wake (`ReferenceData/london2012_tack_video.csv`): 5.2 ± 0.6 kn before the tack, lowest 4.1 ± 1.0, 4.7 ± 1.0 after. The report compares it and says where the margin comes from.
- Two more sailings with the copied crossing and the rudder as in Semb's six starboard tacks (`semb2025_starboard_rudder.csv`): put over as measured and brought back by the test sailor, and the whole movement. Read before the run; nothing tuned.
- The measured rudder turns the hull as in the video (rms 5.9 → 3.8 and 3.5° in the picture) but costs speed. **The sim's lowest speed, 2.0 to 2.5 kn, is under the video's margin with every sailor**, while Semb's GPS lows are 1.9 to 2.7 kn: the references disagree, so nothing was changed.
- The hull's angle at -0.5 s is now taken from the visible turn, as the other times. Other tests not repeated: only the video cases changed.

## 2026-12-22 Video tack: the sailor's crossing copied from the video (no physics change)

- The video tack sails each of its five seas twice: with the test sailor, and with the sailor crossing when Slingsby does (`TackTest.VideoHike`, read by eye from stills, ± 0.2 s; author's choice). Only the hike command follows the video, never the boat.
  Copied, the crossing is an input and is no longer compared. The report also shows a share against limits agreed the same day (0.4 s good, 0.8 s fair); not in the suite's grades.
- Test sailor → copied: heading steady 2.84 → 3.46 s (video 3.3; 1.88 to 4.30 → 3.18 to 3.74 over the seeds), sail changes side 1.31 → 1.14 s (video 1.2), largest leeward heel 28 → 11°. Same two rows: 59.5 → 91.4 %. The bow still turns too fast halfway round.
- Test sailor's row: the video's half-hiked time read again as 2.2 s; the 2.7 s used before is when he hikes out, so the gap is 0.5 s, not 1. Other tests not repeated: the change acts only in the copied cases.

## 2026-12-22 A filmed tack, London 2012 (new ungraded test, no physics change)

- Flag 10, `Tools > Boat > Tests > Run Video Tack`, or the start menu: `TackTest.video` with the helicopter's camera angle (`TackVideoView`). The waves have their own size and direction there. Only the sailor is driven.
- Assumed and fixed before the first run: rudder 42° and bow 40° off the wind (Semb), 80 kg sailor, waves 0.25 m by 5 m. Fitted to the video: camera angle, wind and wave direction. Water colour, foam and light by eye, picture only.
- Result, sim (five wave seeds) / video ± 0.4 s: sail changes side 1.22 to 1.44 / 1.0 to 1.2 s, sailor across 1.66 to 1.82 / 2.7 s, heading steady 1.88 to 4.30 / 3.3 s (`docs/results-log.md`). Nothing was tuned to it.
- Tack comparison and tack test run again in the Editor: flat water the same to the rounding (0.05 kn at most in the series; grade 81.6 % against 81.5 % headless), clean tacks as before, the wave cases move as they do from run to run there. Not repeated: the other tests (their code did not change), a headless run of the new test.

## 2026-12-22 The automatic sailor depowers more calmly

- `AutoSailor.DepowerGain` 0.4, was 1.2 (chosen; set it back to undo): the old one made the boat weave between 37 and 54° upwind in 12 kn. Used by the speed, tack and yacht tests and Boat Controls' auto-trim. No physics changed.
- Benchmark change: the speed test's assertive "course held" check also needs a steady course (standard deviation under 2°, chosen).
- Speed 86.6 → 89.8 % (7/9 → 9/9; 12 kn upwind 4.94 → 5.09 kn, 15 kn 90° 8.87 → 9.00), tack comparison 75.8 → 81.5 % (4/6 → 5/6). Hydrostatics, sail, hydrodynamics grades and the ungraded tack test unchanged; SMS speed legs unchanged,
  its turns to 90° take 3 to 16 % longer (ungraded).
- Not repeated: helm and acceleration probes, SMS stability and tow, hand sailing with auto-trim.

## 2026-12-22 Speed test: two diagnostic options for the test sailor

- `-speedopt ease=G` (depowering gain, 1.2) and `damp=D` (rudder damping, 0.05). Defaults unchanged, the graded run is identical. They showed that the 12 kn upwind leg is slow because the test sailor weaves: 4.94 → 5.09 kn when steady
  (`docs/results-log.md`). No model change. Only the speed test was run.

## 2026-12-22 Benchmark change: weak references shown, not graded

- 13 ILCA checks no longer count in the grades (`TestGrade.Shown`): race upwind VMG (3), hull growth and wetted area change (6), Cp (its reference is made from Cm), the sail's drive at 90° (the same as its lift), Taylor's restoring
  moment, Binns at 12 kn 90°. Semb's exit speed and helm: limit two standard errors of his mean (±0.067, ±2.2°). Reasons: `docs/evidence-ledger.md`. Chosen after the results were seen.
- Hydrostatics 83.8 → 91.9 % (48/49), sail 88.5 → 89.3 % (27/29), speed 81.0 → 86.6 % (7/9), tack comparison 71.7 → 75.8 % (4/6), hydrodynamics 85.7 % (1/2). **Same physics:** every simulated number is identical. Grades before and after are not comparable.
- Not repeated: SMS tests, the ungraded tack test, probes.

## 2026-12-22 Gusts average the set wind (free sail only)

- `WeatherController.Wander` took Unity's Perlin noise to average 0.5; it averages 0.465 (`NoiseMean`). Gusts averaged 2.8 % under the set wind and shifts 1.1° to one side; now −0.1 % over 64 patterns of an hour
  (offline copy, which repeats the sim's own runs). Size and pace of the gusts are the same (sd 10.6 % of the wind, at most ±25 %).
- Tests sail in steady wind: speed, tow and tack comparison data identical, hydrostatics and sail aerodynamics grades the same. SMS tests not repeated. Not sailed by hand.

## 2026-12-22 Speed test: any wind and course for a diagnostic run (no physics change)

- `-speedopt w=N,a=M` made only the listed legs; now any wind and course is sailed. `gust=G` (1 = free sail's), `shift=D`, `seed=N` and `avg=S` add gusts and set the averaging time (`WeatherController.SetGustSeed`). The graded run is identical. Used for the beam reach against wind (`docs/results-log.md`): the sail is on its table and stays as it is, and gusts do not explain the gap.

## 2026-12-22 ILCA hull table: upright drag moved to meet the tank's total

- `ILCA7_hull_cfd.csv` (and `tools/openfoam/make_ilca_table.py`, `GAP`): −0.2, −1.0, −2.0, −1.9, +2.3, +7.2, +9.5, +11.8 N at 2 to 9 kn (3 and 8 kn interpolated). The table held the tank's residuary for 160 kg in
  fresh water, split off with the friction of the wet area at rest; the sim's friction falls with the wet area at speed, so the hull towed 4 to 5 % light at 7 to 9 kn. A calibration, not new physics. It
  goes stale if the hull mesh, mass or friction model changes. To undo it, set `GAP` to zero or revert the table. Above 9 kn the drag still grows with the speed squared, now from the higher end point.
- Headless, before → after: tow force worst 6.0 → 0.5 %, trim 1.05° as before, hydrodynamics 72.0 % (0/2) → 85.7 % (1/2); speed 79.6 % (9/13) → 81.0 % (8/13): 12 kn 90° 8.37 → 8.12 kn (Binns 7.36, +10 %),
  15 kn downwind −4.4 → −4.9 %, the 6 kn race VMG now just out (+5 %); tack comparison 72.1 → 71.7 % (4/6). Hydrostatics and sail aerodynamics the same.
- Strong wind (ungraded, `archive/speed_strong_tank_tow_table_2026-12-22.txt`): 20 kn 120° 12.07 → 11.76 kn (fleet 10.70).
- The switch table `ILCA7_hull_gpu.csv` (off) keeps the old upright drag. Not repeated: the SMS tests (own table), the ungraded tack test, probes and the held-boat forces.

## 2026-12-22 Benchmark change: Clark's tack graded once, by his own measure (no physics change)

- The time until the bow is within 10° of the new course (1.52 s) is shown, not graded: it measures the turn alone, while Clark (2014) timed until the heading was steady (5.75 s).
- The settling time (his measure, ±5° chosen) is graded within his own standard deviation, ±2.18 s, instead of 5 % (±0.29 s). That was its limit when it was written, before its first run on 2026-12-17; it is
  taken back after the results were seen, by the author's choice. It is wide: 3.6 to 7.9 s passes. `TackTest.Check(useSpread)`; the one exception to the 5 % rule.
- Headless tack comparison: 57.6 % (3/7) → **72.1 % (4/6)**: Semb 3/5 as before, Clark 6.14 s, now within (1/1). The rise is the grading, not a better model; grades before and after are not comparable.
- Not repeated: the other tests (only `TackTest.cs` changed).

## 2026-12-22 Fix: error from the wake on the way back to the start menu (no physics change)

- `HullWake.CollectContact` read the hull before `Start` had set it when the waves updated between `OnEnable` and `Start` (a NullReferenceException in the first frame after the scene is reloaded). It now waits until it is ready.
- Built player, back to the menu from open water: 4 errors in 12 returns before, 0 in 24 after. All twelve headless tests give the same data and grades.

## 2026-12-22 Nagu: one version with a random start, and trees (no physics change)

- Start menu: one Nagu entry. The start at the north edge with its windward-leeward course is removed; the start in the middle is now random (at least 5 m deep, 80 m from land), with a line and one mark 400 m on.
  4000 picks and ten starts through the menu checked against the depth map (`docs/level-nagu.md`).
- 334 000 pines, spruces and birches on the land (`LevelTrees`, `TreeModels`, two shaders), made in code, drawn as two mesh steps and a card. Shapes, places and density are chosen by eye. A picture only.
  Cost in a built player at most 0.5 ms CPU and 0.9 ms GPU a frame (M1 Max, 1728 x 1080). To leave them out, remove the `LevelTrees.Plant` call in `NaguLevel`.
- Nagu's grass starts at 0.6 to 1.5 m above the water (was 2.5 to 4 m).
- All twelve headless tests give the same data and grades as before.

## 2026-12-22 Waves are lower in shallow water

- Over a Seabed the significant wave height is held to 0.6 × the depth (`GerstnerWaveController.breakingRatio`, measured on beaches), in the
  drawn water, the foam map and the water the boat feels. In 0.92 m at 15 kn 1.35 → 0.60 m. Height only: no turning or steepening.
- Open water is unchanged: all twelve headless tests (Seabed off) give identical data files. `docs/seabed.md`.

## 2026-12-22 SMS: heeled side force corrected (both corrections on; the ILCA unchanged)

- Zero-lift leeway on for the SMS (`SMS.prefab`, `DelftYachtBuilder`) and the appended Delft tow; `hull_heel_side_force_n` 0 in `Sysser1_full_size_pressure_drag.csv` (the CFD's heel yaw moment is kept).
- SMS appended tow 40.1 % (1/7) → 66.7 % (3/7). Price: side force 7 % low at 20°, tow force with leeway -10.1 → -12.5 % on average, centre 0.54 → 0.57 m. Sailing speeds within 0.01 kn, 0.3° more leeway upwind.
- `tools/openfoam/make_force_table.py` writes both side force lines as the table has them (it still wrote the 0.14 dropped on 2026-12-17).

## 2026-12-22 Two switches for the SMS's heeled side force (off by default, no change to any result)

- `FoilForces.zeroLiftLeeway` (headless `-zeroliftleeway on`): the zero-lift leeway of a heeled hull (Keuning and Verwerft, as Day 2017 gives it). `-hullopt noheelside`: the bare hull's CFD heel side force left out.
- With both on, side force sim / tank at 10 / 20 / 30° of heel 1.18 / 1.16 / 1.21 → 1.03 / 0.93 / 1.05 and the SMS appended tow 40.1 % (1/7) → 66.7 % (3/7). Off: every result compared is identical. `docs/results-log.md`.

## 2026-12-22 SMS turning and speed tests repeat exactly (start height fixed)

- `HullBuoyancy.PlaceAtWaterline` puts the boat at the flat level when `flatWater` is on; it asked the waves, which in the yacht tests were still dying down with random phases. `YachtTest` also snaps the sea flat
  at its start. Three turning and two speed runs are now identical; every ILCA result is unchanged; the Delft tows move by at most 0.05 % in force (grade the same). Cause and numbers: `docs/results-log.md`.
- `TestResults/yacht_turning*` and `yacht_speed*` replaced by the repeatable runs.

## 2026-12-22 Benchmark change: derivative checks in degrees are within 1° (no physics change)

- The author's rule: 5 % of the reference as before, but 1° where the check is in degrees (`TestGrade.DerivativeLimitDegrees`). Three checks: floating trim, dynamic trim in the tow, weather helm before the tack.
  Chosen after the results were seen; 10° was considered and dropped, since the references are 0 to 3.3°. Assertive checks keep their own tolerances.
- Headless, before → after: hydrostatics 81.4 % (48/57) → 83.8 % (49/57); hydrodynamics 35.1 → 72.0 % (0/2, the trim misses by 0.05°); tack comparison 46.6 % (2/7) → 57.6 % (3/7); sail aero, speed and the SMS tow
  the same. Grades before and after are not comparable.
- Seen on the way: the SMS turning test did not repeat from run to run (fixed the same day, entry above).

## 2026-12-19 Water shader: the wake foam map is skipped where it has nothing (no look change)

- `GerstnerWaterCommon.hlsl`: `SampleWake` returns at once beyond the foam map (plus the 0.25 m step of its slope and the ragged edge), which skips seven map samples and two noise lookups for most of the sea.
  `WakeFoam` and the crest flecks run only where the map has foam (wake.x + wake.y > 0) or small waves (wake.a > 0); both terms are exactly 0 otherwise, so the result is the same. The lace texture is sampled with explicit gradients taken before the branch.
- Looks the same by eye in the Nagu channel (wake threads behind the boat). The saving was not measured: the Editor holds 60 fps and its GPU time reading varies 5 to 13 ms in one state, and even removing the water entirely changed no frame time.
- Depth pass: the profiler shows no DepthOnly or depth prepass in this setup, only `CopyDepth` after the opaques, so the water's `DepthOnly` pass (full wave sum again) is not run and a position-only version would change nothing. Left as it is.
  Nothing in the project reads the depth texture (no shader samples it, SSAO is off); turning off `Depth Texture` in PC_RPAsset would drop the `CopyDepth` too. Not changed, not measured.

## 2026-12-19 Performance: the minimap's moving parts are uGUI images, nothing painted on the CPU (no physics change)

- The map layer (GPU, previous entry) is shown by one RawImage; the marks, start line, fleet, next-mark ring, boat, wind arrow and north badge are small pooled Images (disc, ring, arrow sprites made once and tinted, plain rectangles for lines)
  that are moved and turned each frame. The IMGUI texture and its CPU painting are used only without the map shader or with `Minimap.useUi` off. Only the N and grid labels stay IMGUI.
- A/B in the Editor, Nagu tight channel, 4 s each, twice: CPU cost of the minimap per frame (OnGUI + LateUpdate + canvas markers) 0.13 ms with images vs 1.32 ms with the CPU texture. Both phases ran at the 60 fps cap, so only the milliseconds are comparable.
  Looks the same by eye, zoom and rotation work. Not checked: sample island, open water, a race with a fleet, a build.

## 2026-12-19 Performance: the minimap's map layer is drawn on the GPU (no physics change)

- The static part of the minimap (shadow, water, shallows, land with ink coast, dashed world-fixed grid, rims) is now one full-canvas shader pass (`Resources/MinimapMap.shader`) into a small RenderTexture each frame,
  reading the seabed's height texture directly: the coast is exact at any zoom and rotation and the CPU no longer rasterises it. The CPU texture holds only the marks, fleet, arrows and badge on top.
- Nagu tight channel in the Editor: 56.1 fps shown, frame 17.8 ms, GPU 7.3 ms (before this change 51.6 fps, 19.4 ms). Orientation checked against the height data (nearest land lies to the right and behind the boat, as on the map); zoom keys work.
- The CPU path stays as the fallback when `cartoon` is off or the shader is missing. Not measured: sample island, open water, a build.

## 2026-12-19 Performance: the minimap's CPU drawing was the slow part of the HUD; HudRaster 4 times faster (no physics change)

- Symptom: about 20 fps in the Nagu level in the Editor (frame 48 ms, CPU main thread 97 %, GPU 20 ms). One part switched off at a time (temporary probe, 4 s each, not kept):
  terrain renderer 48.6 ms, water clipmap 50.1, polar diagram 46.8, camera far clip 3000 m 49.0, seabed contact 48.8, seabed component 48.6 (baseline 47.8 to 49.7), **minimap off 16.7 (the 60 fps cap)**.
  So the terrain and its depth lookups were not the cause: the minimap's land pass (the only part that reads the seabed) took 0.2 ms.
- Inside `Minimap.OnGUI` (Stopwatch, before): background disc and shadow 15.7 ms, grid 5.4, arrows and rings 9.5, texture upload 1.8, land 0.2: 33 ms. Cause: `HudRaster.Disk` worked out every pixel
  of the disc's bounding box with a square root and a float blend. The same code runs in every level, so the sample island is affected too (not measured there).
- `HudRaster`: `Put` blends with whole numbers (and writes opaque colours directly); `Disk` and `Ring` fill the solid middle of each row as a run and work out only the one pixel edges; smooth `Line` skips pixels
  outside its reach before the square root. After: background 2.4 ms, grid 1.7, arrows and rings 0.9, upload 1.8, land 0.2: 7.6 ms. Editor frame 19.4 ms (51.6 fps shown, GPU 16.5 ms), the look is unchanged by eye.
- Earlier entry: the HUD rewrite (7e30f56) cut draw calls but its CPU cost was never measured; this is the measurement it lacked. Left as is: the 2.4 ms background (a translucent shadow disc and the water disc) and the 1.8 ms texture upload.

## 2026-12-19 Level: Nagu archipelago, a real 10 km square of the Turku archipelago for free sail (no physics change)

- New free-sail entry (start menu: Free Sail > Nagu archipelago): `NaguLevel.cs` builds a terrain from `Resources/Nagu/nagu_height.bytes` and lays a windward-leeward course along the scene's wind in the open
  channel in the north of the square. Same method as the Altea races (terrain moved under the boat, `Seabed.Bake`).
- `tools/fetch_nagu_data.sh` downloads the data (OpenStreetMap coastline, ODbL; EMODnet depth, CC BY 4.0); `tools/nagu_terrain.py` makes the height file: land and sea from the coastline (about 10 m),
  depth from EMODnet (115 m grid). The shore depth profile (0.5 m at the coast to full depth 60 m out) and the land heights are assumed. See `docs/level-nagu.md`.
- Checked by eye in the editor only. Narrow channels and skerries smaller than the 115 m depth grid are not in it.

## 2026-12-19 HUD: polar diagram and minimap each in one GUI texture, cartoon look (no physics change)

- Frame Debugger on the free-sail scene showed 144 of 179 draw calls in a frame coming from the IMGUI HUD, almost all from the polar diagram (rings, spokes, up to 100
  trail dots, labels, each its own `GUI.DrawTexture` or `GUI.Label`). The 3D scene itself is about 35 calls. After the change the HUD part is 49 calls in the same scene
  (the rest is the text of the left-hand readout panels, not touched). Editor FPS is capped at 60 and was already there, so the gain is CPU time only (not measured).
- New `HudRaster.cs`: a small CPU rasteriser into one `Texture2D` (smoothed discs, rings, short lines, rounded rectangles), used by both HUDs. `Apply` converts the colours
  once with a table, because GUI textures came out too bright in this linear colour space project (the minimap water was pale).
- `PolarDiagramHUD.cs`: panel, rings and spokes are drawn once into a cached layer; trail, needle and dot are drawn on top each frame; one `GUI.DrawTexture`.
  The text stays as `GUI.Label`s, now fewer (angle numbers on the right half only). `cartoon` (default on) = ink outline, white inner line, flat colours.
- `Minimap.cs`: the earlier private rasteriser is replaced by `HudRaster`. With `cartoon` on (default): ink rim with a white inner line and a drop shadow, flat bright water,
  round blobby coasts with an ink outline, dashed grid fixed to the world, marks and arrows as outlined stickers, round N badge. `cartoon` off gives the earlier plain look.
- Checked by eye in the editor (free sail, sample island). Not checked: a build, the race level with the fleet, other UI scales.
- Minimap coast (same day): the land and shallow cells were sampled on a grid tied to the map, so a moving boat made the coast flicker. They now sit on a lattice fixed in the
  world (cell size = 2 x range / `landCells`) and are drawn at their smoothly moving map positions. Checked by eye: the island keeps its shape over three frames while the map turns.

## 2026-12-19 Visual: hull spray and splash thrown clear of the hull, more at the bow (no physics change)

- `HullSpray.cs`, `HullSplash.cs`: the hull ran over the drops (they carried only 0.3 to 0.5 of its speed and left slower sideways than the hull widens), so they showed
  inside it. Now each drop leaves sideways at least 0.7 times the boat's speed plus 0.8 m/s, starts 0.18 to 0.2 m clear of the side, the splash direction
  is more sideways (1.4 against 0.6) and its launch angle lower (20 to 55°). The foremost third of the waterline throws up to 4 times as many drops (`bowBoost` 3).
  Checked by eye in the editor at 8 kn; FPS in the editor unchanged (26 before and after).

## 2026-12-19 Diagnostics: sail depowering sweep and heel moment check at 12 kn, 90° (no model change)

- `SpeedTest.cs`: `-speedopt w=N,a=M` sails only that leg, `flat=F` caps the sail's flat; the leg report also logs the sail's heeling moment, side force and
  centre-of-effort height. Nothing is graded.
- Result: 8.37 kn at flat 1.00, 7.27 kn at 0.85 (measured 7.36); the sail's heeling moment (606 N·m about the CoM) is at the full-hike moment (783 N·m), so heel and
  righting are consistent; waves take 0.22 kn. See `docs/research/sail-reaching-data-search-2026-12-19.md`.
- The held-boat and tack comparison were re-run with default arguments (tack grade unchanged 46.9 %, 2/7).

## 2026-12-19 Diagnostic: Munk couple switched off, weather helm unchanged (no code change)

- `-hullopt nosidelift` (editor args file) in the tack comparison: weather helm 4.21° before and after; the held-boat bare hull moment moves 1 to 3 N·m
  (Munk column 0 to -3 N·m). The double-counted Munk couple is ruled out as the cause of open question 8. The heel-induced "rest" moment is the next
  suspect. Runs in the editor (the headless player cannot be started from the Linux shell). Files: `TestResults/archive/tack_paper_*`, `held_boat_*`.

## 2026-12-19 Tests: the graded Delft series tow removed

- Removed `DsyhsTowTest.LaunchSeries`/`RunSeries` (hulls 26, 33, 24, 28), its `Tools > Boat > Tests` item, its start-menu entry, the `DelftSeries` headless name and
  flag 7 of `run_dsyhs.flag`. Reason (author): the sim does not take general hulls; a hull without tank data and a CFD table is not a supported boat, so
  grading the table-free General model on other shapes says nothing about the supported boats. The Sysser 1 tows (model, full size, keel and rudder) stay.
- Kept: reference CSVs `dsyhs_sysser24/26/28/33_bare_hull.csv`, the hull meshes, `tools/dsyhs_hull.py`; the `BoatTest.DelftSeries` enum value (retired).
  Old reports and histories: `TestResults/archive/delft_series_retired_2026-12-19/` (last run 2026-12-19, 9.5 %, 0/13; the new speed-squared default changed nothing).
- Docs: `test-suite.md`, `evidence-ledger.md`, `CLAUDE.md` and the boat-tests skill no longer list it; the finding (pitch 1.7 times the tank's, hump drag +14 to +51 %) stays as
  history in `hydrodynamics.md` and `open-questions.md`. Honest note recorded: its limits were tightened from 15 %/0.5° to 5 % after the first run.

## 2026-12-19 Model: hull drag above the force table's last speed grows with the speed squared (default)

- `HullFaceForces._dragAbove` defaults to 2 (speed squared) instead of Michell's shape; `-hullopt dragmichell` restores the old curve. The ILCA
  table ends at 9 kn, so only legs above it change. Reason: Michell's curve is nearly flat there and the boat ran away at 18 to 20 kn (open question 3).
- Test hook: in the Unity editor `ProjectPaths.CommandLine()` adds the words in `Logs/editor_args.txt` to the command line, so diagnostic runs
  (`-speedopt strong -hullopt ...`) work from Tools > Boat > Tests without a built player. A built player is unchanged (rebuild it before
  using `tools/run_headless.sh`). Editor and headless agree: the unchanged strong legs gave 9.86, 11.24, 11.62, 9.60, 11.76, 14.93 kn in both.
- Strong legs against the limits fixed this morning (`evidence-ledger.md`; fleet medians 9.58, 10.22, 10.47, 10.14 kn; seen before, not untouched):

  | Run | 18 kn 90° | 18 kn 105° | 18 kn 120° | 20 kn 105° | 20 kn 90° (shown) | 20 kn 120° (shown) | Graded within |
  | --- | --- | --- | --- | --- | --- | --- | --- |
  | Before | 9.86 | 11.24 | 11.62 | 11.76 | 9.60 | 14.93 | 1/4 |
  | No thin-ship lift or moment (`nowavelift,nowavepitch`) | 9.46 | 11.13 | 11.74 | 11.69 | 8.53 | 14.07 | 1/4 |
  | Speed squared above 9 kn (now default) | 9.63 | 10.83 | 10.65 | 10.89 | 9.58 | 12.07 | 2/4 |
  | Both | 9.38 | 10.66 | 10.77 | 11.04 | 8.52 | 12.12 | 3/4 |

  Limits: 9.18 to 10.06, 9.39 to 10.74, 9.36 to 10.99, 9.64 to 10.65 kn. Dropping the thin-ship lift and moment alone does little, trims the boat 3 to 4° bow
  down and makes the 20 kn 90° leg slow and unsteady (8.5 kn, sd 0.60); it is **not** made the default. Speed squared alone misses 18 kn 105° by
  0.09 kn and 20 kn 105° by 0.24 kn; 20 kn 120° is still +13 % over the fleet.
- With the new default, headless-equivalent runs in the editor: graded speed test unchanged (9/13, 79.6 %), tack comparison 46.9 % (2/7, was 46.6 %),
  hydrostatics 48/57, sail aerodynamics 27/30, hydrodynamics 0/2 as before.

## 2026-12-19 Benchmark: strong-wind reach limits fixed before the hull fix (draft)

- `tools/strong_reach_limits.py` → `ReferenceData/strong_reach_limits.csv`: from the SAP race legs only, limits for the `-speedopt strong`
  reaches, fleet median −1 sd to +5 %; graded 18 kn at 90, 105, 120° and 20 kn at 105° (6+ races), 20 kn at 90 and 120° shown only.
  Written in `evidence-ledger.md` before any change above 9 kn; seen before, not untouched. Not yet coded into the grade.

## 2026-12-18 Docs: open questions shortened from 50 to 22

- `docs/open-questions.md`: related items merged, non-problems dropped, every chosen value in one item; the file ends with what went where.
- Fixed with it: `-speedopt heel=N` takes at least 1° (at 0° the depowering never wound back); `DsyhsTowTest`'s full-size report
  no longer calls itself independent when the boat's hull table (corrected to the same tank) is on. Neither changes a graded run.

## 2026-12-18 Diagnostic: the heel swing after the roll tack is not the exit loss

- `TackTest` takes `-tackopt stiffexit,presum=N,rollgain=N` (new fields Stiff Exit, Exit Hike Memory 0.8, Roll Flatten Gain 0.10; defaults
  as before). Holding the heel under 9° after the turn gives exit 2.13 m/s against 2.15; a smaller hiking memory is slower; the gain does
  nothing. The windward heel helps the boat out of the tack. Nothing changed (`results-log.md`).

## 2026-12-18 Test sailor: footing 20° after the tack (author's choice)

- `TackTest.footDeg` 10 → 20 (chosen, range now to 30): while slow after the tack the sailor bears away up to 20° below close-hauled.
- Tack comparison: exit 2.06 → 2.15 m/s, mean speed now within, time to 80 % 8.92 → 8.48 s, Clark settling 4.54 → 6.14 s (5.75);
  **46.6 % (2/7)**, was 29.4 %. The ungraded tack test uses the same sailor and was not rerun.

## 2026-12-18 Model: the sailor ducks under the boom in a tack (author's choice)

- `Windage.duckFactor` (0.5, assumed) and `duck` (0..1, set by whoever sails): the sailor's wind drag area times Lerp(1, Duck Factor, duck).
  `TackTest.duckInTurn` (on) ducks from the rudder moving until the new course, at 2 a second; `-tackopt noduck` turns it off. Nothing
  else sets it, so other tests are unchanged.
- Tack comparison: exit 2.05 → 2.06 m/s, lowest 1.13 → 1.18, Clark settling 4.74 → 4.54 s; **29.4 % (1/7)**, was 30.0 %.

## 2026-12-18 Diagnostic: tack comparison exit speed split

- `TackTest` takes `-tackopt nowindturn,exitease=N,foot=N`. Over the tack window wind drag on hull, mast and sailor costs −5.85 kn
  against the sail's +10.50 (hull resistance −2.94); after the roll the slow boat is heel-limited. Footing 20° gives exit 2.14 m/s
  (2.05 now, study 2.24); with no wind drag in the turn too, 2.24 (57.0 %, 4/7). Defaults unchanged (`results-log.md`).

## 2026-12-18 Test sailor: the tack comparison's bow at 40° to the wind (author's choice)

- `TackTest.paperLeewayAllowance` (0): in the comparison the bow is held at the study's 40° (half their 80° course change), not 35°;
  the ungraded tack test keeps its 5° allowance. The report now states the bow angle.
- Headless: **30.0 % (1/7)**, was 53.0 % (3/7). Entry 2.54 m/s against 2.43 (within, was −15 %), course change 84° against 80 ± 7
  (was 69°); exit/entry 0.81, mean 0.82, time to 80 % 8.96 s and helm 4.21° are now out; Clark settling 4.74 s, duration 1.52 s.
  Grades are not comparable with before: the old within-limit checks had been iterated against the slow entry.

## 2026-12-18 Diagnostic: tack comparison entry speed traced to pinching

- `TackTest` takes `-tackopt sheet=N,lee=N,flat=N,twist=N` (Close-Hauled Sheet, Leeway Allowance, sail trim held); the report names them.
- The slow entry (2.07 vs 2.43 m/s) is the test sailor pointing the bow 35° to the wind (the 5° Leeway Allowance). At 40°: entry 2.54 m/s
  (within) and course change 84° (study 80 ± 7), but the exit, recovery and helm checks fall (53.0 → 30.0 %). Defaults unchanged
  (`results-log.md`).

## 2026-12-18 Diagnostic: the strong-wind runaway split by switches

- `HullFaceForces` takes `-hullopt draghold`, `dragsq` (above the force table's last speed: drag held, or grown with the speed squared, instead of
  Michell's shape), `nowavelift`, `nowavepitch` (the thin-ship vertical force or bow-up moment alone left out); its table log line gives the drag at 5 to 8 m/s.
- Result (`results-log.md`, `TestResults/archive/speed_strong_switches_2026-12-18.csv`): at 20 kn 120° the drag above 9 kn is the main lever
  (14.93 → 12.07 kn with speed squared), the thin-ship lift second (−1.35 kn); the bow-down trim is not a cause; the sail plate force is not it.
  The remaining +5 to +17 % matches the 12 kn 90° gap (the wing's reaching drive). Defaults unchanged.

## 2026-12-18 Diagnostic: strong-wind reaches (`-speedopt strong`), the runaway found

- `SpeedTest` takes `-speedopt strong`: 18 and 20 kn at 90, 105 and 120°, nothing graded (`tools/run_headless.sh Speed "" -speedopt strong`, 13 s).
- First run (`TestResults/archive/speed_strong_2026-12-18.txt`): reaches +4 to +15 % over the ILCA 7 race median at 18–20 kn; 20 kn 120°
  runs away to 14.93 kn (+48 %), planing lift 0.34 of the weight, trim −3.6° bow down. Above 9 kn the hull drag is the tank's last value
  scaled by Michell's curve. No model changed (`results-log.md`).

## 2026-12-18 Benchmark data: ILCA 7 race legs in strong wind (not graded)

- `tools/sap_leg_speeds.py` reads the public SAP Sailing Analytics API and writes `ReferenceData/sap_ilca7_race_legs.csv`:
  1112 race legs of ILCA 7 fleets in 10 kn of wind or more (2012 to 2025), each with the race's wind, the leg's angle to it
  and the fleet's median and top-ten GPS speed. No sailor names.
- Compared by hand with the speed test (`results-log.md`): the sim's 120° reach climbs too steeply with wind (−14 % at 12 kn,
  +6 % at 18 kn against the fleet median); the 12 kn 90° reach is +11 %, so the races back Binns. No model or grade changed.
- Open questions: the wind's height is no longer an open item (the author accepts wind that is the same at every height).

## 2026-12-18 Benchmark change: a 15 kn downwind leg graded against Day (untouched)

- New speed test leg, 15 kn at 179.4° (Day's best downwind angle; Day gives no 15 kn polar, only this point: VMG 6.30 kn, `ilca_speed_reference.csv`), board half up as Day assumes.
  Its limit (the 5 % rule) was committed to `evidence-ledger.md` before the leg was coded or run (ae8599a), so it is the speed test's first **untouched** check. `SpeedTest.Check` now takes a note per check.
- First run, headless: **6.02 kn against 6.30 kn (−4.4 %), within**; steady (sd 0.00 kn), sheet 85°, heel 0°. Every other leg unchanged. Speed derivative 79.7 % (8/12) -> **79.6 % (9/13)**
  (iterated 8/12 79.7 %, untouched 1/1 78.1 %); assertive 12/12. Grades not comparable with before. The planing legs are still ungraded; nothing above 15 kn is graded.
- Speed variants: leg indices moved (18 kn now leg 11); not rerun.

## 2026-12-18 Hand sailing: the auto-sailor roll-tacks too

- `BoatControls.rollTack` (on; chosen, the same moves as `TackTest.rollTack`): when you put the helm over to tack (rudder at `Roll Rudder` 15° or more, the bow turning towards the wind
  at `Roll Turn Rate` 8°/s or more, within 50° of it, sheet in) the auto-sailor (H) holds the sailor out on the old side, coming in as the windward roll passes `Roll Heel` (10°); once the bow is
  through the wind it crosses and hikes hard to flatten the boat (up to 3 s), then hands back to its normal hiking. During the roll it moves at full speed, not the slow-boat speed. Off = as before.
- The rudder condition was added after the first try in Play: without it a wave swinging the bow up could start a roll (a heel swing of +16 to −21° was seen 6 to 10 s after the first tack;
  not seen again with the condition, not proven to be the cause).
- Checked in Play (free sail, open water, 7.9 kn, two tacks by hand with A): hike held at 0.43 up to head to wind while the boat rolled from 6° one way to 8° the other, crossed, lowest speed
  2.16 kn, board attack under 8°, no capsize. Not checked in a breeze. No graded test uses Boat Controls, so no grade changed and none was repeated.

## 2026-12-18 Tack tests: the test sailor roll-tacks; the sideways slide is gone

- **Cause of the slide** (series of the graded tack): the old sailor came in at once as the bow went up, so the boat heeled to the old leeward side, crossed slowly
  and at about 1 kn sheeted straight back to 20°. The sail then asked more side force than the board gives at that speed: the board sat at 20 to 30° of attack (stalled) for about 2 s
  and the boat slid, turning its track 130° in the 30° rudder case (study 80°). The foils were not wrong.
- **`TackTest.rollTack`** (on, chosen technique, chosen as default after seeing the result): hold the weight out until head to wind, coming in as the windward roll passes `rollHeel` (10°, chosen),
  then hike hard to flatten (−0.10 per degree of heel, −0.02 per °/s, chosen). The sail's apparent wind includes the boat's roll, so the flatten drives the boat. Off = the sailor before.
  **`easeUntilSpeed`** (off): sheet eased by Exit Ease after the tack until the speed returns. Diagnostic `-tackopt roll,ease,noroll,noease`.
- Tack comparison (headless): before 35.6 % (2/7); ease alone 19.3 % (1/7, the eased sail lost more drive than the side force it saved: my prediction was wrong); roll alone 53.0 % (3/7);
  both 54.6 % (2/7). Kept: roll. Graded tack: exit / entry 0.78 -> 0.84, mean 0.76 -> 0.83, time to 80 % 9.1 -> 7.6 s (within), lowest 0.52 -> 0.80 m/s, track 78 -> 69° (30° rudder: 130 -> 73°;
  in waves 114 -> 90° and 99 -> 59°). The boat rolls up to 33° to the new leeward side mid-turn. Entry speed (−15 %) is unchanged: it is set before the tack.
  **Clark's settling time** (untouched) 5.60 -> 4.98 s, now outside the 5 % rule; it was seen before choosing (roll and ease together gave 5.78 s, but ease was dropped for its own result, not for this check).
- The first roll tack knocked the ungraded tack test's slow, sheet-held turns down (3/5 flat, 1/4 in waves); the `rollHeel` limit restored 5/5 and 4/4. Graded tack unchanged by it.
- Not repeated: the other suites (only test code changed). The hand-sailing auto-sailor (Boat Controls, H / T) does not roll-tack.

## 2026-12-18 The 12 kn 90° leg investigated: no model change

- Checked, no run: the sailor's full-hike moment (782 N·m against Taylor's measured 762 N·m) and the sail area (8.35 m², Day uses 8.31 m²) are right, so neither explains +14 % at 90°.
- Headless diagnostics (one run each; tracked speed outputs restored afterwards): `-speedopt heel=1` 90° 8.37 -> 8.06 kn (still +9.5 %; costs the upwind legs 10 to 25 %); speed variants, sailor 0.45 m aft: 90° +0.04, 120° +0.03 kn.
  `heel=0` is degenerate (the depowering never winds back) and was discarded. Details and predictions: `results-log.md` 2026-12-18.
- Left open: the wing's drive at 50 to 60° apparent (no cat-rig reaching data) or Binns's 90° point. Graded tests not repeated (nothing changed); `speed_variants.txt` is the new variants run.

## 2026-12-18 Benchmark change: the 12 kn 120° reach is no longer graded against Binns

- Research into the reach misses (`results-log.md` 2026-12-18): Binns et al. (2002)'s measured curve is one faired line per wind speed from runs in surfing conditions, method undocumented.
  At 120° a steady flat-water boat would need a drive coefficient of about 1.5 (ORC tables 1.1 to 1.26; arithmetic with Day and Nixon's tank resistance), so the leg is shown, not graded, as 150° already was.
  The author's decision. 90° stays graded (+14 %, open).
- `ReferenceData/ilca_speed_reference.csv`: Binns 12 kn 90° 7.35 -> 7.36 kn, 120° 8.2 -> 8.10 kn, read again from the paper's own figure (measured, read from a plot).
- `SpeedTest.cs`: the header, the check's comment and `evidence-ledger.md` / `test-suite.md` said "shown, not graded" or ±12 %, while the code graded at 5 %; all now say 5 %, upwind and 90° only.
- Speed test headless: every speed unchanged (12 kn 90° 8.37, 120° 6.36); derivative 73.5 % (8/13) -> **79.7 % (8/12)**; assertive 100 % (11/11). Grades before and after are not comparable.
  No other test repeated (nothing else reads this check).

## 2026-12-17 (night, last+10) Less foam, and splashes at the bottom of every plunge (picture only)

- **Foam, the author's request ("just too much").** All chosen by eye: `HullWake` has a new `Wake Foam` (0.55) that scales the stern and beam edge lines, the foam drifting out from them and the specks in the middle (it was 1);
  those lines are also patchier (clump threshold 0.55 -> 0.8); `Contact Gain` 0.85 -> 0.65. `HullSplash`: the impact foam now scales with how hard the hit was (before, every burst laid the same
  7-strength, 0.6 m or larger patch, so a slow entry foamed as much as a slam): size 0.3 + 0.3 per m/s over the threshold, strength `Foam Strength` (7 -> 5) times min(1, excess / 1.2). A burst with
  excess under 0.06 m/s lays none. The sea's own whitecaps (water material) were not touched.
- **Splash trigger** (`HullSplash`, new `Turn Speed` 0.12 m/s): a wet patch of hull whose vertical velocity against the water turns from going down to going up throws a burst, sized by the fastest it
  went down in that plunge; the old trigger (a dry patch reaching the water) is kept. Counters on the component (`Turns Seen`, `Turn Bursts`, `Entry Bursts`): in about a minute of free sail at 2 to 4 kn
  in 7.9 kn of wind, 1230 of 1502 plunges ended in a splash (82 %; the rest were slower than Turn Speed or inside the 0.3 s wait of that patch) and 181 bursts came from the old trigger.
- Seen in Play (free sail, open water, 1.9 to 3.9 kn): two clean foam lines off the stern and small flecks, where an earlier run of the same night showed a solid white band behind the stern; that band
  was not traced to one emitter (it stayed with Foam Amount and Contact Foam at 0 in the Inspector, so it was the splash or spray foam), and I did not see it again after the splash foam was scaled.
  The tests do not draw: no grade changed, none repeated.

## 2026-12-17 (night, last+9) Hand sailing: the auto-sailor reacts slowly at low boat speed

- No model change, hand sailing only (Boat Controls, H). New `Slow Reaction` (0.1), `Slow Speed` (0.5 kn) and `Full Speed` (3 kn): below Slow Speed the auto-sailor keeps a tenth of its normal reaction,
  rising smoothly (smoothstep) to all of it at Full Speed. It scales how fast the sailor moves across and how fast the slow, built-up hike grows; the heel and roll-rate gains are unchanged, so where it
  ends up is the same, only how soon. All three values are chosen (author's request, 2026-12-17), not measured. Set Slow Reaction to 1 for the old behaviour. The HUD shows `slow: N %` while it applies.
- The tests use `AutoSailor`, not this code: no grade changed, no test repeated. Compiled and tried in Play the same night (free sail, open water, 7.9 kn of wind): the HUD read 10 % at 0 kn, 41 % at 1.5 kn, 52 % at 1.7 kn, 61 % at 1.9 kn and showed nothing (full reaction) at 3.7 and 4.3 kn, as the smoothstep gives. The sailor's own movement was not timed.

## 2026-12-17 (night, last+8) Speed test: `-speedopt heel=N,plate=K`

- No model change. Heel limit 10 and 12° leave 12 kn upwind at 4.88 to 4.90 kn (predicted a rise: wrong); sail plate × 1.15 gives +0.14 kn at 120° (6.36 to 6.50), × 1.5 6.86, × 2.0 7.46 (no jump; Binns 8.20).
  The 120° gap is not the sail, hull model, waves or heel limit; predictions and table in `results-log.md`. Tracked speed outputs restored.

## 2026-12-17 (night, last+7) Speed test: diagnostic `-speedopt waves,tank`

- No model change. The speed legs can be sailed in waves or with the Tank hull model (headless argument). Result: the flat water is not why the 120° reach is 21 % under Binns (6.45 kn in waves),
  and the Tank hull closes about a third of the 12 kn upwind gap (4.90 to 4.99 kn); `results-log.md` has the table and the predictions made before. Graded outputs not changed (restored).

## 2026-12-17 (night, last+6) Benchmark change: one 5 % limit for every derivative check

- **Benchmark change (the author's rule, applied after the runs of the same day).** Each derivative check had a hand-set limit (3 to 15 %, an absolute number, a study's
  standard deviation). Now all use `TestGrade.DerivativeLimit` = 5 % of the reference, read as `docs/evidence-ledger.md` says where the reference is zero or a ratio.
  Assertive checks keep their tolerances. No model changed; the grades are **not comparable** with any earlier ones.
- Headless, derivative grade (within limit), before → after: hydrostatics 90.9 % (54/57) → 84.6 % (48/57); sail aero 90.6 % (29/30) → 88.5 % (27/30); hydrodynamics 49.9 % (0/2) → 34.9 % (0/2);
  speed 88.0 % (11/13) → 73.5 % (8/13); tack comparison 81.5 % (5/7) → 36.0 % (2/7); Delft series 42.2 % (3/13) → 9.5 % (0/13); SMS appended tow 80.5 % (5/7) → 40.1 % (1/7).
  Assertive: 100 % everywhere (unchanged). Tack (ungraded) and speed variants not repeated beyond what ran.
- Untouched checks now: Taylor 24.5 % (0/1), Clark 1/2, Delft series 0/13.

## 2026-12-17 (night, last+5) SMS: hull's own net side force set to 0

- **Model change (Delft Sysser 1 / SMS hull table, `hull_side_force_coeff` 0.14 → 0; switch: put 0.14 back in `Sysser1_full_size_pressure_drag.csv`).** The coefficient was
  the bare hull's net side force from OpenFOAM drift runs; the keel's hull carry-over (×2.05, Keuning and Verwerft's regression of hull plus keel) already holds the hull's
  lift, so it was counted twice. Predicted before the test (`results-log.md`) and confirmed: side force sim / tank upright 1.10 → 1.00; heeled 1.27 / 1.25 / 1.31 → 1.18 / 1.16 / 1.21 at 10 / 20 / 30°
  (predicted 1.05 to 1.15: only partly). Delft appended checks 73.3 % (3/7) → 80.5 % (5/7); tow force with leeway mean −8.0 → −10.1 % (rms 12.2 → 12.5 %); centre of the side force 0.56 → 0.54 m.
  SMS speed legs move by 0.01 kn or less (leeway +0.2°). Nothing else changed; the ILCA's table has its own coefficient and was not touched.
- A second prediction failed: switching off the hull's slender-body side lift as well changed the heeled ratios by 0.01 and made the side force centre worse (0.72 m). The remaining
  16 to 21 % heeled excess is the keel falling less with heel than the tank's total (0.98 / 0.86 / 0.69 of its upright slope against the tank's 0.90 / 0.83 / 0.62) plus
  a hull part of 560 to 630 units at 10 and 20° (face cross-flow and the CFD heel table), cause not found.
- New diagnostic `-hullopt` words `nosidecoeff` and `nosidelift`. Not repeated: Run All, speed, tack.

## 2026-12-17 (night, last+4) SMS checks graded

- **Benchmark change:** the full-size keel-and-rudder Delft tow (the SMS's hull, standard keel and rudder, hull force table on) now grades seven
  derivative checks with limits committed before coding (`941ac1a`): upright tow force worst −12.0 % (limit 15 %, iterated against), tow force with heel
  and leeway 12.2 % rms (15 %, tuned to: the carry-over span), side force sim / tank 1.10 / 1.29 / 1.25 / 1.31 at 0 / 10 / 20 / 30° heel (±20 %, iterated against),
  centre of the side force 0.56 m mean absolute difference (0.5 m). 73.3 %, 3/7 within limit. Nothing is called validation: all of these numbers had been
  seen. Physics unchanged. Not repeated: Run All, speed, tack, YachtSpeed (the polar comparison stays by hand).

## 2026-12-17 (night, last+3) Early bow-up investigated, not fixed; accepted as a limit (author's decision)

- No model change. Findings in `results-log.md`: the General hull model's bow-up pitch moment is about 1.7 times the tank's at Fn 0.5 to 0.7 and the
  trim overshoots (3.4° against 1.6° on hull 26); the existing Trim Feedback and Dry Transom switches make the Delft series worse (9.3 % and
  19.7 % against 42.2 %). New diagnostic player argument `-hullopt trimfeedback,drytransom,notrim` (`docs/test-suite.md`). Hulls 3, 23, 27 and 39
  noted as an unseen hold-out for any later fix.

## 2026-12-17 (night, last+2) Clark's settling time

- **Benchmark change:** a second Clark check with his definition (rudder moving to a steady heading, ±5° chosen; limit one sd, 2.18 s;
  definition committed before coding, `2e9a329`; untouched). Sim 5.6 s against 5.75 s (98 %); tack comparison 78.7 % (4/6)
  becomes 81.5 % (5/7). The turn-only check (2.36 s) stays and still fails. Sensitivity to the tolerance, from the series: ±2° 6.5 s,
  ±3° 6.2 s, ±5° 5.7 s, ±8° 2.7 s. Physics unchanged. Not repeated: Run All, speed, the tack test.

## 2026-12-17 (night, last+1) On-water checks graded: Binns, Pan and Sun, Clark

- **Benchmark change:** three ILCA 7 on-water datasets are now derivative checks, with limits written down and committed
  (`0f2da11`) before the first run: Binns et al. 2002 speeds (4 checks, iterated against), Pan and Sun 2022 upwind race VMG (3,
  limit one race sd, iterated against) and Clark 2014 tack duration (1, untouched; a fifth flat-water tack case, rudder 49°,
  12.5 kn). Iterated against because the first two were compared by hand on 2026-12-09 and 10.
- Results, headless: speed 94.4 % (6/6) becomes 88.0 % (11/13): upwind VMG +3, +7, +1 % of the fleet, Binns upwind 0 and −8 %,
  but the reaches miss (90° +14 %, 120° −22 %). Tack comparison 82.2 % (4/5) becomes 78.7 % (4/6): Clark's 5.75 ± 2.18 s against
  the sim's 2.36 s (outside; the sim's measure stops at the bow within 10° of the new course, Clark's at a steady heading).
  Physics unchanged.
- Downwind and reaching race VMG and Binns downwind stay ungraded (surfing, deeper angles, no course angle given).
- Not repeated: Run All, speed variants, the tack test.

## 2026-12-17 (night, last) Two kinds of check: assertive and derivative, with a note on the data

- **Benchmark change** (replaces the prediction / construction split of the entry below, same day, at the author's insistence on two
  categories): every check is **assertive** (the answer is known from a spec, a symmetry or two ways of computing one thing; pass or
  fail, 100 % or a bug) or **derivative** (the answer comes from published data through the model). Fitting is not a category:
  each derivative check carries a note, `untouched`, `iterated against`, `tuned to` or `replays`, and the report splits the
  derivative grade by note. `TestGrade.Book` replaces `Tally` use in the tests.
- New assertive spec checks (ILCA only): all-up mass 167 kg, Rigidbody mass = mass model total, sail area 8.35 m². Sail aero's
  boom, symmetry and luff requirements, hydro's decay, porpoising and push guards, and the speed test's course-held checks are
  assertive, pass or fail.
- Baseline, headless: assertive 100 % in every test; derivative hydrostatics 90.9 % (54/57), sail aero 90.6 % (29/30),
  hydrodynamics **49.9 % (0/2)** (tow 6.1 %, trim 1.05°: the two checks that carried hydrodynamics' 87.7 % are now shown for what they are),
  speed 94.4 % (6/6), tack comparison 82.2 % (4/5), Delft series 42.2 % (3/13). Physics unchanged; the numbers are regrouped.
- `suite_history.csv` and `hydrostatics_history.csv` start 2026-12-17 with assertive / derivative columns (the earlier same-day
  prediction / construction rows were removed); `speed_history.csv` keeps its old columns and adds assertive and derivative ones.
- Not repeated: speed variants, the tack test.

## 2026-12-17 (night, later) Tests split into prediction and construction (superseded by the entry above)

- **Benchmark change:** every check is now one of two kinds, as the author asked: **prediction** (real inputs in, something the
  model was not told out, compared with data it was not fitted to) is the headline; **construction** (the mesh and masses against
  the numbers they were built from, the models against the data they were fitted to, the test sailor holding its course) is
  shown beside it and is not averaged with it. `TestGrade.Tally`; report lines say `PREDICTION` or `construction`.
- **Removed (identities that hold by construction):** displaced volume = mass / density, level float (heel and pitch), centre of
  mass on the centreline, upright balance, the two heave-period checks. **Self-checks** (pass or fail, no grade): GM from the
  curve slope against the waterplane, settled heel against the static curve, mirror symmetry.
- Baseline, headless: hydrostatics prediction 74.8 % (0/1: Taylor's restoring moment, 170 against about 200 N·m, weight 0.5),
  construction 91.2 % (54/56), self-checks 5/5; sail aero construction 94.1 % (51/52); hydrodynamics construction 87.7 % (9/11);
  speed prediction 94.4 % (6/6 speeds against Day), construction 100 % (11/11 course held); tack comparison prediction 82.2 % (4/5).
  The model and the physics did not change: same numbers, regrouped (speed was 98.0 % over all 17 checks).
- `suite_history.csv` and `history.csv` changed meaning: the old rows are in `suite_history_before_2026-12-17.csv` and the
  `history.csv` rows; the new files are `suite_history.csv` (new columns) and `hydrostatics_history.csv`. `speed_history.csv`
  gained construction columns; its grade column is the prediction from this date.
- Not repeated: the Delft series (unchanged), speed variants, tack test.

## 2026-12-17 (night) Evidence ledger and patch audit (documentation only)

- New `docs/evidence-ledger.md`: for the ILCA 7 and the SMS, each model's basis, the check that covers it and its evidence class
  (C calibration, H held-out, X cross-model, S study), what a pass can and cannot say, rules for labelling, and an audit of
  patches (tables, carry-over span, chosen constants, test-sailor settings) with a proposed decision for each. Nothing in the
  code or the grades changed; no test was run.

## 2026-12-17 (evening) Independent benchmark: Delft series tows of four dinghy-like hulls; grade split by what it rests on

- **Benchmark change:** the test suite's report now groups the grade (CALIBRATION: built or fitted from the same data; STUDY-BASED:
  the tack comparison; INDEPENDENT: the new Delft series) and its header names the hull model, buoyancy mode and force table.
  Category grades are unchanged (Run All headless: hydrostatics 91.9, sail aero 94.1, hydro 87.7 %).
- **New graded test, `DelftSeries`** (`DsyhsTowTest.LaunchSeries`; start menu for ILCA 7 and Delft Sysser 1, `Tools > Boat > Tests`,
  `tools/run_headless.sh DelftSeries`, flag `7` in `run_dsyhs.flag`): bare-hull tows of DSYHS hulls 26, 33, 24 and 28 (the nearest the ILCA in
  slenderness and B/T), upright and held heeled 20°, against the tank (CC0). The sim sees the mesh and the volume only: nothing was fitted to
  these hulls. Limits chosen **before** the first run: force 15 %, trim 0.5° over Fn 0.25 to 0.76; force 15 % over Fn 0.25 to 0.55 heeled.
  Result: grade 42.2 %, 3 of 13 within limit (force within limit only on hull 26 and above Fn 0.76 on 24 and 28; trim outside on all).
  Details and triage in `results-log.md`; the model was not changed.
- Tools: `tools/dsyhs_hull.py` now finds the along-hull surface parameter itself (hulls 28 and 33 had no deck or transom before; the
  existing meshes are unchanged); `tools/dsyhs_reference.py` writes a `# spec:` line (size, volume, LCB, tank towing-point height) and reads
  sheets with a per-row temperature. New meshes `Assets/Graphics/Models/DSYHS/Sysser24/26/28/33.obj`, references `ReferenceData/dsyhs_sysser*_bare_hull.csv`.
- Not repeated: speed, tack and tack comparison tests (no model change).

## 2026-12-17 (later) Boats dropped onto the water in the start menu, no mast grab, smaller foam, splashes at low speed (picture only)

- **Start menu:** every time a boat is shown (first, or by browsing to it) it is put upright, head to wind, at rest and
  lifted 0.35 m per metre of its length (0.8 to 2.5 m: ILCA 1.5 m, SMS 2.5 m) above its floating height, and let fall:
  it lands with the splash, foam and waves of the water code. A picture-only hull (the towed test hull) falls the same
  way but makes no splash, as no physics acts on it. A boat leaving the menu for a race or test is put at its floating height at rest.
- **Removed `MenuGrab`** (dragging the shown boat by its mast with the mouse), by the author's choice; the camera now
  always circles. `MenuStage.Mast`, `ShownBody` and `ShownLength` went with it.
- **Contact foam smaller:** gain 1.1 -> 1.0, width 0.17 -> 0.12 m, out 0.85 -> 0.8 (chosen by eye). Then tighter again, as the
  author asked: gain 0.85, width 0.10 m. A lower gain also drops below the shader's froth level sooner (the fresh foam's
  2 s fade is shared with the wake, so it was not changed). Gain 0.7 / width 0.09 left almost no line at the waterline.
- **Splashes at low speed** (`HullSplash`): entry speed that starts a splash 0.7 -> 0.3 m/s, and a slow entry throws a few
  drops (count from `excess + 0.15`). Chosen by eye; the speed limits of the sprays are otherwise as before.
- Seen in the Editor: the ILCA 7 and SMS falling in as the menu opens and when browsed to, and the SMS sailing at about
  7.8 kn with the smaller foam. Not seen: the Delft Sysser 1 test hull falling, low-speed splashes isolated at a set speed.
  Headless tests not run (no graphics).

## 2026-12-17 Foam where the hull touches the water, and water that gives way to the hull (picture only)

- **Contact foam** (`HullWake`): a thin line of foam at every point of the waterline where the hull touches the water,
  also at rest and when sailing heeled, laid on the fine foam map next to the waterline (a dinghy flares out above it,
  so foam at the line itself is hidden from above). Stronger where the water runs fast past that point (the hull's
  point velocity against the water's), where the side closes on the water and where a wave climbs it. It is laid weakly,
  so it dissolves within about a second or two, much sooner than the wake's foam. A side lifted clear lays none.
  Settings on `HullWake`: Contact Foam, Contact Gain / Width / Out, **chosen** by eye (gain 1.1, width 0.17 m, out 0.85).
- **Water displaced by the hull** (`HullWake.GetHullShape`, `GerstnerWaveController.HullShape`, water shader): the
  vertex stage now (a) raises a heap of water along the bow's outline, about the stagnation head u²/2g scaled down and
  capped at 0.24 m; (b) lowers the water slightly beside the hull amidships; (c) calms the sea's waves to the hull's own
  water plane (`SampleFootprint`, the plane the buoyancy uses) near the hull and in its lee, so the crests that reach the
  hull no longer pass through it, and takes the crest foam out of that patch. Setting: Displacement (0 = off). All
  **chosen** by eye; the CPU water the physics samples is unchanged. Up to 4 boats.
- Seen in the Editor, boat towed upright at 0.5 and 2.8 m/s and sailing free in 7.9 kn. Not seen: SMS, planing speed
  with the new heap, turns, a race start with several boats. Headless tests are unaffected (no graphics, not run).
- The visuals skill's probe gained views 5 and 6, a `Tune` item that sets the foam knobs without a recompile, and
  contact diagnostics.

## 2026-12-16 Wake with a smooth middle and foam at its edges; spray that shows at low speed (picture only)

- **The wake was one even carpet of foam:** every waterline column laid foam across the hull's full width. New
  `Environment/HullWake.cs` in its place: the middle, the width of the stern, is left smooth; foam trails from the two
  stern corners and, weaker, from the widest part, breaks into patches and drifts outward; small crests leave the hull
  at about 35° to its course (a fourth channel of the fine map, drawn as slopes and flecks by the water shader). A side
  lifted out of the water leaves none. All of it **chosen** by eye from what a planing dinghy leaves; no flow
  calculation behind it.
- **Spray did not show on a slow boat:** it needed 0.8 m/s of closing speed (about 4 kn of boat speed) and its drops
  were heavily damped. Now from 0.35 m/s, each drop with at least 0.5 m/s of throw and a start clear of the hull, less
  drag, streaked drops, mist in the harder sheets, and foam where the drops land (**chosen**).
- Seen in the Editor with the boat towed upright at set speeds (ILCA 2.7, 5.5 and 10 kn; SMS 7.8 kn). The dinghy's
  speed table is identical. Not seen: heeled sailing and turns with this wake, tried by hand. Frame times read 20 to
  33 ms, as before (not measured side by side).

## 2026-12-16 Finer wake foam that ages; the boat can be taken by its mast in the menu

- Foam the boats lay has a map of its own (`Environment/WakeFoamMap.cs`, `Resources/WakeFoam.shader`): 12.5 cm texels
  over 128 m (before: the 62 cm crest-foam map), drawn as small squares under the boat. It ages: fresh froth with holes
  (about 2 s), then a lacy web that thins (about 18 s), with smoother water in the wake (about 25 s). Times, gains and
  pattern are **chosen** by eye; picture only. Breaking crests and hull waves stay in the old map. Editor frame time at
  the same kind of sailing: about 32 ms before and after (not measured side by side).
- Start menu: the shown boat can be dragged by its mast or lifted out of the water with the mouse (`Menu/MenuGrab.cs`):
  a spring of 0.8 s period at the point taken, at most 3 times the boat's weight (**chosen**), added as a force like any
  other. The hold on the spot and the camera wait meanwhile. Tried with both boats in the Editor.

## 2026-12-16 Splashes where the hull hits the water (picture only)

- New `Environment/HullSplash.cs`: a patch of hull that reaches the water at over 0.7 m/s into it throws drops and mist
  out from the hull's edge and leaves a patch of foam; landing after being airborne and the bow driving into a wave.
  Sizes are **chosen** by eye and grow with the boat. Nothing pushes on the boat; the dinghy's speed table is identical.
- `HullSpray` (the steady sheet off the side) now also sprays when the water is over the deck's edge; before, a buried
  side made none.
- Seen in the Editor by dropping both boats onto the water; in ordinary sailing at 18 kn SMS burst every few seconds
  with a few dozen drops. Cost in the Editor: 0.4 ms per physics step. Not tried: how it looks jumping waves by hand.

## 2026-12-16 SMS's own mast drag; no dinghy lines on its screen

- `Windage` used the ILCA mast's sizes on SMS. The builder now gives SMS its own: 1.81 m below the boom, 0.30 m across,
  and 13.5 m above it, 0.24 m on average, with the bare mast's drag coefficient 0.8 all the way (**assumed**: a round
  mast with the sail on a track, no sleeve). Speed legs, headless: 10 kn 45° 6.10 → 5.92 kn, 15 kn 45° 6.44 → 6.15
  (7.07 → 6.96 with the helm depowering past 28°), other legs within 0.13 kn. Against the reference polar 89 to 100 %
  at 15°, 97 to 101 % at 28°. Turning to 90° takes 15.3 / 9.0 / 6.8 s at 8 / 16 / 24° of rudder (was 13.5 / 7.0 / 5.1):
  the mast stands forward of the centre of gravity, so its drag holds the bow off the wind.
- The on-screen readout of a boat with no sailor leaves out the hike, seat and auto-sailor lines.
- The dinghy's speed test is unchanged (98.0 %, 17/17).

## 2026-12-16 SMS's full sail force, a fixed keel, and gusts in free sail

- **SMS had less than half its sail force in a breeze.** `SailCloth.maxBoatForce`, a 3000 N safety ceiling sized for the
  dinghy, held for every boat; the wing law gives 6330 N close-hauled in 15 kn. The ceiling now grows with the sail's
  area (27 kN on SMS; unchanged on the ILCA). Speed legs, headless: 15 kn 45° 5.73 → 6.44 kn and heel 12.7° → 15°,
  15 kn 90° 7.38 → 7.89, 10 kn 45° 5.81 → 6.10, 10 kn 60° 6.52 → 6.76; other legs as before. Against the reference
  polar 93 to 101 % with the test helm depowering past 15°, **97 to 102 % at 28°**, the reference's own heel
  (was 83 to 100 %: the shortfall was the ceiling). Turning lowest speed 1.3 to 2.0 kn (was 1.2 to 2.1). By hand
  (`-hand yes`): from a moving start it holds 4° to 5° off the beam reach, from rest 9° to 16° (was 4° to 11° together).
- **SMS's keel is fixed** (`FoilForces.fixedKeel`): auto-trim raised it like a centreboard on reaches and downwind, and
  R / F moved it.
- **Gusts and wind shifts in free sail** (G switches them): up to ±25 % of the set speed and ±10° of the set
  direction, smooth noise with swings of about 35 s and 150 s (all **chosen**, not measured). They change the wind with
  time only, the same everywhere: no gust patches on the water, and the sea follows the set wind. Races and tests have
  none: only the boat's controls turn them on, and a test switches those off. The dinghy's grades and speed table are
  unchanged.

## 2026-12-16 SMS looks like a yacht, with its own mast and sail

- New visual model (`Boat/Editor/SmsModel.cs`, meshes and textures in `Assets/Graphics/SMS/`): the Delft hull painted,
  with deck, cockpit, coachroof, wheel, rails and portholes. The water still sees the same Delft hull.
- The scaled-up ILCA rig is replaced by a lower one, **all chosen**: mast 15.3 m above the deck (was 18), raked 3°,
  boom 7.6 m and 1.81 m above the deck, a square-topped mainsail (luff 13.15 m, foot 7.5 m) with its own texture. Sail
  area and masses as before. The mast moved from 5 % to 13 % of the length from the bow, so the sail's force stays
  where it was tested.
- The sail cloth jerked constantly on the first version of this rig: a 44 x 18 cloth grid moved at up to 20 m/s in the
  hand runs (cause taken to be the solver's step, not shown). At 22 x 9 it stays at or under 0.43 m/s. The force on the
  boat comes from the wing model, so speeds did not change.
- Checked, headless: from rest 4° to 11° off the beam reach (was 4° to 9°); turning test lowest speed 1.2 to 2.1 kn
  (was 1.5 to 2.1); trim 0.11° bow down, GM 1.35 m (was 1.29), vanishing at 136° (was 134°).
- The reference polar (`tools/sysser_vpp.py`) now describes this rig too: the sim makes 83 to 100 % of it (84 to 100 %
  before, against the old rig's reference).
- Menu: the bare towed hull is hidden until **Show test hulls** (T). The other sailing boats are built as the menu
  opens, so browsing to SMS no longer stalls (64 ms measured in the Editor; its hull wave tables alone take 1.2 s).

## 2026-12-16 SMS: the sailing Delft renamed, and made sailable by hand

- "Delft Sysser 1 (sailing)" is now **SMS** (files `SMS.asset`, `SMS.prefab`; `-boat SMS` headless).
- The author could not sail it: it turned into the wind and ignored A / D. The hand log showed about 1.5 kn, the keel
  stalled, water meeting the rudder at 65 to 95°, and the rudder's stall limit holding one side at 10°. A new by-hand
  diagnostic (`-hand yes`, `BoatControls.HandStep`) reproduced it: under way the boat held a beam reach within 3°, but from
  rest it could not get going (47° to 67° off the reach after 15 s, steered; backwards at sheet 45°). The one mainsail's
  drive acts about 2 m out to leeward on the 8 m boom, and nothing at low speed held against it.
- Changes, **all chosen after trying variants** (mast only or rudder only left it 34° to 57° off): mast from 15 % to 5 % of
  the length from the bow (the fittings further aft to stay level), rudder 2.3 times as deep (0.41 to 0.95 m², 0.6 to
  1.38 m), sheet starting at 45° instead of hard in. Hull, keel, sail area and masses as before.
- After: from rest 4° to 9° off; reference polar 84 to 100 % (was 83 to 99 %); turning test lowest speed 1.5 to 2.1 kn
  (was 0.2 to 0.9); trim 0.00° and righting curve unchanged. The speed legs' rudder stays; the DSYHS tow tests build their
  own standard blades and are untouched. Not checked by hand in the Editor.

## 2026-12-16 Keel and board: induced drag of the hull's carried-over lift on a span to the waterline

- `FoilForces` multiplies a keel's or centreboard's lift by the hull carry-over 1 + 1.8 T / b (Keuning and Verwerft). It
  charged the induced drag of all that lift on the blade's own aspect ratio. The carried-over lift is made over the hull's
  draft, so the induced drag now uses the aspect ratio × ((b + T) / b)²: a span from the blade's tip to the waterline
  (theory, nothing fitted). Switch: Foil Forces > Carry Over Span (on); headless `-carryoverspan off` turns it off.
- Delft Sysser 1 full-size tow with keel and rudder (`DelftTowAppended`, both ways on the same build), the 47 runs with
  leeway: tow force against the tank mean +16.0 %, rms 36.7 %, largest +97.3 % before; mean −7.9 %, rms 12.2 % after.
  What is left is mostly the hull's own −10 % upright. Side force unchanged (sim / tank 1.10 upright, 1.25 to 1.31 heeled).
- ILCA ((b + T) / b = 1.13, board induced drag −22 %), headless: hydrostatics 91.9 %, sail aero 94.1 %, hydrodynamics
  87.7 % (all unchanged); speed 98.0 % 17/17 (was 97.8 %; 9 kn upwind 4.9 against Day's 4.9 kn, was 4.8); tack comparison
  82.2 % 4/5 (was 78.8 % 3/5; time back to 80 % of the entry speed is still outside).
- Sailing Delft against its reference polar: 83 to 99 % (was 79 to 99 %); 10 kn 45° 5.76 kn (was 5.53), 15 kn 45° 5.66 kn
  (was 5.42). The rudder's downwash still uses the board's own span (not changed, to change one thing at a time).
- Not rerun: both buoyancy modes, speed variants, tack test (diagnostics).

## 2026-12-16 Yacht test helm: steady instead of weaving (yacht speed legs only)

- The yacht speed legs' helm used the dinghy's yaw damping (0.5° of rudder per °/s) and held the course over the ground.
  A new per-second log (`TestResults/yacht_speed_series.csv`) shows the 9.4 t boat weaving 40° to 130° of heading on most
  legs. Upwind it passed head to wind and luffed. Holding the track against leeway made it point higher, slow down and
  slide more.
- New defaults, **chosen after seeing that**: `YachtTest.yawDamping` 3 and `steerByHeading` on. The heading now stays
  within ±6° and the speed within 0.1 kn. Headless options for diagnosis: `-steer ground|water`, `-yawdamping`,
  `-startspeed` (share of the wind speed), `-heellimit`.
- Against the reference polar the sim now makes 79 to 99 % (was 22 to 99 %): 10 kn 45° 5.53 kn (was 2.42), 15 kn 45°
  5.42 (was 1.50), reaches and runs 93 to 99 %. Left upwind: the keel's leeway drag (carry-over lift with the keel's own
  aspect ratio, 1.9 to 2.8 times the tank's), sail drive 5 to 15 % low, and in 15 kn half the reference's heel. Not fixed
  (`results-log.md`).
- Only the yacht speed legs were rerun. The ILCA's tests use their own sailor and the yacht tests are not graded, so no
  grade changes. The turning test keeps its own helm.

## 2026-12-16 Reference polar for the sailing Delft Sysser 1 (offline, nothing in the sim changed)

- The author wanted the yacht to be a real boat with a polar. No real boat has this exact hull and a public polar: the
  First 40.7 polar (Farr VPP, copyrighted) and ORC certificates are for other hulls and may not be republished, and the
  Sysser 1 parent (Standfast 43) has none. Author's choice: keep the exact Sysser 1 hull with one sail and predict the polar.
- `tools/sysser_vpp.py`, a small VPP using none of the sim's force models. Hull, keel and rudder forces are **measured** (Delft
  tank, Sysser 1 with its standard keel and rudder: upright, and heel 0 to 30° over leeway sweeps, Froude-scaled with ITTC
  1957 friction; above Fn 0.45 the bare hull's measured rise, **extrapolated**). The righting arm comes from the hull lines.
  The mainsail's lift and drag table, induced drag and depowering are from the **published** ORC VPP documentation (2025,
  section 5). The boat is the sim's **assumed** one, and the rest is **chosen** (`docs/boats.md`). Output:
  `TestResults/sysser_vpp_polar.csv`, 4 to 20 kn.
- `tools/sysser_polar_compare.py` sets the yacht speed legs beside it. A fresh headless run gives 22 to 99 % of the
  reference speed, worst upwind (10 kn, 45°: 2.42 against 6.18 kn), with far more leeway and, off the wind, more heel and
  rudder than predicted (`results-log.md`).
  With 20 % less effective sail span the reference drops only 2 to 3 % upwind.
- Not graded, and not a validation: the reference is a prediction. Only the yacht speed legs were rerun.

## 2026-12-16 Auto-sailor: the sail-side clamp was backwards

- Hike + puts the sailor on the boat's −X side and boom angle + puts the sail on +X (measured in the Editor: sailor bones
  at x −0.77 / +0.77 for hike ±1, sail centre at x +1.09 for boom +89°). The code assumed they shared a sign, so the clamp
  put the sailor ON the sail's side, both in the older off-wind rule (boom ≥ 30°) and in the entry below, whose check did
  not measure sides. Clamp reversed; the heel controller itself had the right sign.
- Checked with the boom at ±89° on both tacks: hike ≥ 0 with the sail at +X, ≤ 0 with the sail at −X; sheet in, sailor on
  the windward side. Tests drive their own sailor, so no grade changes.

## 2026-12-16 Air layer removed; auto-sailor stays off the sail's side

- The air-under-the-surface layer (pale band astern) is gone at the author's request: foam map back to one channel, water
  shader and material properties as before. Hull waves, spray and foam stay.
- In-game auto-sailor (H, `BoatControls`): never sits on the sail's side. That side is the boom's once it is 2° (chosen,
  `sailSideAngle`) off the centreline, else the wind's once it is clearly on one side; head to wind, either side. Before, the
  boom only decided from 30° (`boomSideAngle`), so close-hauled at low speed the heel controller could move the sailor to
  leeward and back and rock the boat. Checked in the Editor, free sail at 1 to 2 kn in 8 kn of wind: hike +0.07 to +0.26
  on the windward side for 30 s, heel −2° to −7°. The tests drive their own sailor (`BoatControls` off), so no grade changes.

## 2026-12-16 Visual wake, spray and air under the foam (picture only, not physics)

Ideas taken from the MIT-licensed Sierra Water demo (patch.gg/rehan/sierra-water), written anew here (author's request: port and be
ready to revert; one commit, `git revert` takes it all out). No force reads any of it: headless hydrostatics 91.9 %, sail aero
94.1 %, hydrodynamics 87.7 %, speed 97.8 %, with every report and CSV equal to the previous commit apart from timestamps
(headless runs before the two fixes below, which touch only the picture).

- Hull waves, new model `Linear` (`GerstnerWaveController.hullWaveModel`; `Simple` = the old one, the switch). The map now solves
  d²η/dt² = −ω²(k)(η + head) under the hull's pressure head: Kelvin's wave pattern comes out of it, it is not drawn. ω² = g k tanh(kh)
  from a 7-scale Laplacian (hops 1, 2, 5, 8, 13, 21, 34 texels) whose weights are fitted by `tools/fit_hull_wave_stencil.py`
  (phase speed within about 5 % of g/k for waves 3 to 126 texels long, fitted; the error is mostly direction). Longer waves
  run at the stencil's long-wave limit (10.7 m/s on the scene's 0.625 m texels). Waves die over `linearWaveLifetime` (15 s, chosen). Map: R height, G vertical speed,
  B head, A depth.
- The head comes from the hull itself: `HullWakeSource` cuts the physics hull at its resting waterline with `ThinShipHull`'s
  cut (32 stations, 12 rows; read-only accessors added) and weights each row by e^{k₀z}, k₀ = g/U² (thin-ship theory). Blobs
  are at least 1.5 texels wide (chosen), so on the scene's 0.625 m texels the hull's beam is not resolved. `HullBuoyancy.wakeScale`
  (1 = theory, 0 = off). Wave steps take the hull's position at their own time (no 50 Hz / 60 Hz jitter).
- Depth (`hullWaveDepth`): with a Seabed each scale's ω² is scaled by tanh(kh). Dry land is a wall; waves lose 5 % per step
  in very shallow water (chosen).
- Air under the surface (`airLayer`): the foam map's G channel holds air under the surface. It rises into the surface foam
  over `airRiseTime` (1 s, assumed) and is drawn as a pale cloud (`airLook`, material colour `Air Under Surface Color`).
  `hullAirShare` (0.5, chosen) of the hull's foam goes under the surface first. With the Linear model, breaking foam from the
  hull waves is laid only on crests clear of the hull.
- Spray (`HullSpray`, added at Start when `HullBuoyancy.spray` is on, never in a headless player): drops leave the
  waterline where the hull closes on the water faster than 0.8 m/s (chosen), at twice that speed (assumed) and 35° up (assumed),
  then fly under gravity and drag. Light: on flat water at 5 to 8 kn about 10 drops in the air at once.
- Fixes during the Editor check: `tanh` on Metal returned NaN for large arguments and one NaN filled the whole map (argument now
  capped at 10, NaN texels reset). The wake source read the keel row as the waterline (cut rows run up from the keel), which gave
  no spray at all.
- Cost: not measurable in the Editor at 34 fps (CPU bound; GPU 9.5 to 9.8 ms in every scenario). `docs/performance.md`.
- `Tools > Boat > Save Hull Wave Map (diagnostic)`: picture of the map with the 19.47° Kelvin lines, plus heights and bad texels
  in the Console.

## 2026-12-15 ILCA hull table from the GPU solver (in the sim)

- `tools/matrix_gpu_flow.py`: 18 whole-hull runs, 5 to 7 kn, heel 0 and 15°, leeway 0 to 8°. `tools/make_ilca_gpu_table.py`
  makes `Resources/HullTables/ILCA7_hull_gpu.csv` (each run less its speed's upright one, times the ILCA speed factor). The
  ILCA 7 asset used it for a while (author's request), then went back to `ILCA7_hull_cfd.csv` (author's choice, same day):
  speed 97.8 %, tack comparison 78.8 % again. The GPU table stays as the switch.
- Headless: speed 95.0 % (97.8 with OpenFOAM's table; upwind 4 to 6 % slower, 12 kn 45° outside its limit), tack comparison
  77.6 % (78.8), weather helm 4.25° (3.52°); the other categories unchanged. `docs/gpu-flow.md`.

## 2026-12-15 GPU flow: whole hull, heel and leeway (experiment, not in the sim)

- `full=1` drops the centre-plane mirror: the whole hull in a tank across both sides, with `heel=` and `leeway=` and side force,
  yaw and roll in the report. Upright at 6 kn it gives the half model's drag and lift within their spread; side force 9 to 12 N
  where there should be none. For the hull force matrix (author's plan). `docs/gpu-flow.md`.
- First leeway 4° and heel 15° runs at 6 kn: signs right; side force and heeled yaw several times OpenFOAM's, heeled side force the
  other way. Runs are about ten times faster with the Editor in front.

## 2026-12-15 GPU flow: ILCA held at the tank's poses (experiment, not in the sim)

- `hold=1` (author's choice) keeps a floating case at the given pose; `tools/held_gpu_flow.py` runs every upright tank point.
  ILCA 3 to 9 kn on 5 cm: drag 0.6 to 0.8 of the tank at 5.5 to 6 kn, 1.06 to 1.5 times from 6.5 kn; lift half the weight from 6 kn.
  `towdeg=`, `towx=` for an angled tow line (bow tow at 7 kn: trim 0.5° lower). `docs/gpu-flow.md`.
- `GpuFlowSim.IlcaHeldFactor`: the ILCA's drag factor from those runs (8 kn rerun for 18 s), rms 15.5 N over 3 to 9 kn.

## 2026-12-15 GPU flow: speed correction for any hull (experiment, not in the sim)

- New `GpuFlowSim.SpeedFactor`, printed in each report with the cell factor and the corrected drag: S = 1.098 exp(-6.497
  max(0, Lwl/vol^(1/3) - 4.826) (Fn - 0.4812)), fitted by `tools/fit_gpu_flow_speed.py` on the floating Delft (Fn 0.3 to 0.6, solver
  within 2 to 10 % of the tank) and ILCA (5.5 and 6 kn). ILCA runs limited to 6 kn: above it the hull has no balance point.
- Pose step: heave and pitch separately by the hull's stiffness at rest (`newton=1` keeps the old coupled step, which ran away at 9 kn).
- `tools/run_gpu_flow.py` resends a case the Editor took but did not start in 3 minutes.

## 2026-12-15 GPU flow: no fixed hulls, drag corrected by cell size (experiment, not in the sim)

- The runner refuses a hull held at a fixed pose (author's rule: a towed boat floats); hulls run with `free=1`, `update=0`
  is gone, `check=1` marks the two known-answer checks. Fixed-pose tow menu items and `tools/tow_sweep_gpu_flow.py` removed.
- New `GpuFlowSim.DragFactor` = (dx / Lwl / 0.01756)^0.888, printed in each report; fitted by `tools/fit_gpu_flow_drag.py` on
  floating Delft (Fn 0.3 to 0.5, 12 to 40 cm) and ILCA 6 kn runs against the tank's residuary drag, 21 % rms; noisy cases and
  the ILCA at 5 and 7 kn (its trim is wrong there) left out. `docs/gpu-flow.md`.

## 2026-12-14 GPU water flow experiment (Editor only, not in the sim)

- New: `Assets/Experiments/GpuFlow/`, a lattice Boltzmann water tank on the graphics chip with a free surface, run from
  `Tools > Boat > GPU Flow (experiment)` with a live window. Method, results and limits: `docs/gpu-flow.md`.
- Checks with a known answer on 5 cm cells: ILCA at rest 1810 N upward against 1813 N of buoyancy; a smooth body deep
  under water -3 ± 5 N pressure drag against 0; an empty tank at 6 kn ripples 0.6 mm.
- Second round the same day: the water now slides along the hull (sticking walls invented about 60 N of drag on the
  smooth body), pressure is carried to the hull's surface from two distances, dry hull is no longer sucked down, and
  drops stranded on the hull are removed (one had run away to 21 m/s).
- Third round: a flow can be handed to a run with other cell sizes, and a hull can float (moved between runs until lift
  and pitching moment balance). One quick coarse-to-fine run: at the tank's pose the water carries 1036 of 1570 N;
  floating, the hull sits about 1.5 cm lower and 1.5° further bow up, and drag reads 98 to 130 N (tank 72.5).
- Forced air pocket behind the ILCA's transom (2026-12-15, `vent=1`, a probe): the hull floats 11.5 mm up (against 4.8 mm down) and
  trims 5.9° (5.1°); the stern's lift falls further. A dry transom does not explain the missing lift.
- Detailed ILCA hull and the stern (2026-12-15): `Hull1` (6,477 vertices) floats like the simplified physics hull (4.4 mm, 5.5°
  against 4.8 mm, 5.1° in the same box), its volume along the hull within 1 litre per half metre. New key `stern=1` writes the water
  against the hull's underside near the stern: behind the transom the solver holds a raised, nearly still pool, not the hollow of a
  dry transom (transom Froude number 5.3 at the tank pose). Not tested yet: a forced air pocket.
- ILCA in the real tank's 1:1 box (2026-12-15; 12 x 9.6 x 4.48 m, 5.4 cm cells, tow at the centre of mass, `towz=`, `cgfwd=`):
  23 mm, 3.6° bow up, drag 88 N (tank 5 mm, 1.86°, 72.5 N); the tow height (0 or 0.3 m) changes nothing; the centre of mass is the
  paper's (0.533 against 0.532 of the waterline from the bow) and 0.33 m further forward would be needed for the tank's trim,
  then 30 mm deep. Earlier table widths were half widths, corrected.
- Delft Sysser 1 floated freely (2026-12-15, 0.3 to 1.3 million cells, `tools/float_gpu_flow.py`): at Froude 0.4 it settles
  110 to 125 mm deep and 0.5 to 0.9° bow up (tank 93 mm, 0.56°) and its drag climbs with finer cells to 1601 N (tank
  1578 N) at 15 cm; Froude 0.3 at 15 cm: 55 mm, 0.20°, 297 N (41 mm, 0.03°, 270 N); Froude 0.5 at 15 cm: 151 mm, 4.1° (not
  settled), 7033 N (192 mm, 3.19°, 6657 N). The ILCA's error is therefore its mesh or
  its type, not the method. The runner floats any hull (`rest=`, `maxrise=`, `maxtrim=`, `steprise=`, `steptrim=`).
- Study of 2026-12-15 (`docs/gpu-flow.md`): at the tank's pose the drag is 74 ± 19 N on 3.3 cm cells (tank 72.5,
  OpenFOAM 71 to 77) and the lift 1072 N, a third short as in OpenFOAM. The floating hull settles about 2 cm lower and
  3.0 to 3.5° bow up (tank: 5 mm, 1.86°; the sim's theory 2.9°), drag about 100 N. Ruled out: the coarse-to-fine handover,
  eddy damping and sticking walls. Blockiness measured: hull volume -2.4 % at 5 cm, plain cubes +25 % drag. New report
  lines and keys, a smaller tank setting (1.1 million cells, same answer). Not repeated: the boat tests (sim unchanged).
- The 6 kn ILCA tow on 5 cm cells reads 64 ± 29 N drag (tank 72.5 N) and 1053 N upward (weight 1570 N) and has not
  settled with cell size: nothing from it is used by the boat.

## 2026-12-14 ILCA hull force table from OpenFOAM and the tank (on by default, one tick off)

- **Benchmark change:** the ILCA now sails with `Resources/HullTables/ILCA7_hull_cfd.csv`. Untick **Use Hull Force Table** on
  `Resources/Boats/ILCA 7.asset` for the hull model from theory alone (identical results to before: speed 97.3 %, towing
  84.8 %, tack comparison 79.0 %).
- Upright drag is Day and Nixon's residuary resistance itself (**fed, not tested**: the tow check is now a calibration).
  Side force, added drag and yaw moment against heel (15°) and leeway (4°, 8°) at 3, 5 and 7 kn are OpenFOAM's (60k cells,
  12 runs, **no measurement to check them**), less a zero run's 2 N. They replace the theory's sideways terms up to 10° of
  leeway, fading out by 20°; rotation, friction, lift and pitch stay the sim's. Factors for side force and yaw on the asset.
- Before -> after: speed 97.3 -> 97.8 % (17/17), towing and waves 84.8 -> 87.7 % (worst tow error 13.7 -> 6.1 %), tack
  comparison 79.0 -> 78.8 % (3/5), upwind rudder angle about 0.5° larger. Run All otherwise unchanged.
- A drag table no longer lets the thin-ship lift tilt with the trim and push the hull along (it did, 20 to 30 N at 5 to 7 kn).
  The Delft table has its own lift and was already held this way.
- Not repeated: helm probe, hand sailing, tack test, speed variants, DSYHS tows.

## 2026-12-14 OpenFOAM ILCA grid study at 6 kn (offline, not in the sim)

- **Correction:** the first grid study's runs stopped too early (drag still climbing), so its grid-size conclusions are withdrawn. `run_case.py` now runs at least 4000 iterations.
- 6000-iteration runs: even grids of 31k / 59k / 58k cells read 79 / 76 / 74 N pressure drag (tank residuary 72.5); vertical force 1209 to 1398 N against a 1570 N weight.
- Grid variants at 30k and 60k (`tools/openfoam/make_grid_variants.py`): hull layers raise friction from 20 to 29 N; no other recipe is clearly better than the even one.
- Nothing in the sim changed. `docs/openfoam-method.md` sections 5 and 5a.

## 2026-12-14 Headless is the default for tests

- The author's rule: tests run with `tools/run_headless.sh`; the Editor when watching, probes or hand sailing. The speed test
  matched the Editor headless (one leeway value 0.1° apart); the stale-build warning now looks at a file a rebuild touches.

## 2026-12-14 Headless test runs; yacht tests on flat water

- `Menu/HeadlessRun.cs` + `Tools > Boat > Tests > Build Headless Player` + `tools/run_headless.sh`: any start-menu test with no window (Run All 19 s for 310 s, same grades).
- **Benchmark change:** `YachtTest` speed and turning now sail on flat water; earlier yacht speed and turning numbers were taken in random waves and are not comparable. `docs/results-log.md`.
- With no graphics the foam and hull-wave maps are skipped (they are only drawn).

## 2026-12-14 Sailing Delft boat: 75 m2 mainsail (ungraded)

- `DelftYachtBuilder`: rig scale 2.3 to 3.0 (sail 44 to 75 m2), mast at 15 % of the length (20 %), heavier mast, boom and sail, fittings at 1.45 m aft (all assumed). GM 1.29 m, vanishing stability
  134 degrees; faster on most legs, heavy weather helm, 8 and 16 degrees of rudder no longer bear away. `YachtTest` keeps Play running behind other windows during a run. No ILCA test run. `docs/results-log.md`.

## 2026-12-14 Yacht stability test, sailing Delft boat trimmed level

- `YachtTest.LaunchStability` (start menu > Delft Sysser 1 (sailing) > Tests > Stability; `BoatTest.YachtStability`): static righting curve, ungraded. GM 1.47 m, vanishing stability 141 degrees.
- Sailing Delft boat only: fittings mass moved from 0.3 to 1.26 m aft (chosen so it floats level; trim -1.2 to 0.06 degrees). Speed and turning tests not repeated; no ILCA test run. `docs/results-log.md`.

## 2026-12-12 Yacht speed and turning tests, mast moved forward (ungraded)

- `Tests/YachtTest.cs` (start menu > Delft Sysser 1 (sailing) > Tests): speed legs at 10 and 15 kn and turning runs, sailed by an automatic helm. `BoatTest.YachtSpeed`/`YachtTurning`.
  Mast moved from 29.5 % to 20 % of the length from the bow (strong weather helm with the one big sail). Speed 2.5 to 4.6 kn at 10 kn of wind, 3.1 to 6.3 kn at 15 kn; a half turn in 15 to 19 s at
  16 to 24 degrees of rudder. Nothing is graded; no other tests run. `docs/results-log.md`.

## 2026-12-12 A first sailing Delft yacht (new boat in the menu)

- `Boat/Editor/DelftYachtBuilder.cs` (menu `Tools > Boat > Boats > Build Delft Sysser 1 Sailing`) makes `Delft Sysser 1 Sailing.prefab` and its settings asset from the Delft hull, the standard keel
  and rudder and the ILCA's rig scaled 2.3 times; `PrefabDump.cs` lists a prefab's parts. Masses, rig and its position are assumed. Free sail by hand in 8 and 14 kn: it floats and sails slowly; no speed
  or turning test yet. The ILCA and the towed Delft Sysser 1 are unchanged. No grades; no tests run. `docs/boats.md`, `docs/results-log.md`.

## 2026-12-12 Heel yaw moment and side force in the hull model (Delft table)

- `HullFaceForces.heelAnglesDeg / heelYawMomentNm / heelSideForceN / heelRefSpeed`, set by the table's `# hull_heel_*` lines; none for other boats. Full-size keel-and-rudder tow: heeled side-force centre
  error -0.42/-0.23/-0.40 to -0.35/-0.14/-0.21 m at 10/20/30°, side force 1.18/1.13/1.25 to 1.28/1.25/1.29 of the tank's. No ILCA test repeated. `docs/results-log.md`.

## 2026-12-12 OpenFOAM heeled drift tests on the bare Delft hull (offline, not in the sim)

- `run_delft_drift.sh` and `make_delft_stl.py` take a heel. 20 and 30 degrees, Froude 0.3: the hull's slant couple per degree is unchanged by heel (563 to 687 against 607 to 632 N m), but a heeled hull
  has its own yaw moment (789 and 1365 N m at zero slant) and side force (200 to 300 N), which the sim's hull model lacks. Nothing in the sim changed; no Unity tests run. `docs/results-log.md`.

## 2026-12-12 CFD hull side force and couple in the sim (Delft boat's table)

- `HullFaceForces.sideLiftScale` (0.54) and `sideForceCoeff` (0.14), set from a table's `# hull_side_lift_scale=` and `# hull_side_force_coeff=` lines (defaults 1 and 0: other boats
  unchanged). Full-size keel-and-rudder tow: side-force centre error 0.51 m forward to 0.23 m aft on average (upright 1.24 to 0.54 m), tow force mean +94 % to +9 %,
  side force 1.10 / 1.18 / 1.13 / 1.25 of the tank's. No single scale fits upright and heeled. Tests not repeated: every ILCA test. Switch: clear the table or set the lines to 1 and 0.

## 2026-12-12 OpenFOAM drift tests on the bare Delft hull (offline, not in the sim)

- `run_delft_drift.sh`, `delft_drift_case`, `read_drift.py`, `sim_hull_couple.py`; `make_delft_stl.py` takes a yaw and a whole-hull option. Froude 0.3, 0 to 12
  degrees: side force 79 to 95 N per degree, yaw moment about 620 N m per degree, which is 53 to 55 % of the sim's slender-body couple, while the sim's hull side
  force is 14 times too small. Nothing in the sim changed; no Unity tests run. `docs/results-log.md`.

## 2026-12-12 Diagnostic: keel-and-rudder tow without the hull's side force (flags 5 and 6)

- `DsyhsTowTest` flag `5` (model scale) and `6` (full size) run the keel-and-rudder tow with `HullFaceForces.sideLift` off. Model scale, 63 runs:
  centre of the side force +85 mm (on) against -91 mm (off) from the tank's; upright +201 against +15 mm. Side force unchanged. No model change;
  no grades; no other tests run. `docs/results-log.md`.

## 2026-12-12 Hull Force Table: a boat can bring its own wave drag, lift and pitch moment (Delft Sysser 1 has one)

- `HullFaceForces.forceTable` (CSV: speed, drag, optional lift and pitch moment) replaces Michell's wave drag and the thin-ship lift and
  pitch moment; friction stays per face. Fed from `BoatSettings > Hull Force Table` by `BoatIdentity` and `HullBuoyancy`; empty means
  the old behaviour. Table lift acts along the water's normal. Delft Sysser 1's table: `Resources/HullTables`, made by
  `tools/openfoam/make_force_table.py` from the 77k-cell OpenFOAM runs and the tank. Full-size Delft tow: tow force within 5 % of the
  tank at 11 speeds (+18 to +175 % before). **Benchmark change:** that tow is now a calibration for the Delft boat (its table is
  the tank's data), no longer an independent test of the General hull model; the model-scale tow is unchanged.
- ILCA hydrodynamics rerun afterwards (flag 5): 84.8 % (9/11), the same as the baseline; tow forces identical to the committed run (6.7 and
  103.3 N at 2 and 6 kn), the push-in-waves numbers within 0.1 kn; outputs not committed (run-to-run noise). Tests not repeated: the other
  ILCA tests (hydrostatics, sail aero, speed, tack), the model-scale and keel-and-rudder tows. Switch: clear the settings asset's Hull Force Table.

## 2026-12-12 OpenFOAM: a second grid on the Delft hull (offline, not in the sim)

- Froude 0.4: 188k cells give 1402 N pressure drag against 1466 N on 77k (tank residuary 1619 N); the third grid was stopped as too slow.
  `run_delft_speed.sh` takes grid and core options. No sim change; no Unity tests run.

## 2026-12-12 OpenFOAM on the Delft Sysser 1 at 10 m (offline, not in the sim)

- `tools/openfoam/delft_case/`, `make_delft_stl.py`, `run_delft_speed.sh`. Froude 0.3, 0.4, 0.5 at the tank's pose, 77k cells, 3 to 8
  minutes each: pressure drag -15, -9, +11 % against the tank's residuary (+11 % at 0.6; +223 N at 0.2, not understood); vertical force within 8 % of the weight. Nothing in the
  sim changed; no Unity tests run. Details in `docs/results-log.md`.

## 2026-12-12 OpenFOAM on the ILCA: grid aligned with the waterline, stop-when-settled runner (offline, not in the sim)

- ILCA 6 kn: pressure drag 57.7 N (73k-cell grid) and 71.2 N (308k) against the tank's residuary 72.5 N; the first run's -9 % was taken
  while the water level was still relaxing and is withdrawn. `tools/openfoam/run_case.py` added. Nothing in the sim changed;
  no Unity tests run.

## 2026-12-12 First OpenFOAM run on the ILCA (offline, not in the sim)

- `tools/openfoam/`: case template, hull STL script, force reader. ILCA at 6 kn, 321k cells, 10 min on 8 cores: pressure
  drag 65.7 N against the tank's residuary 72.5 N (-9 %), one mesh and one speed, not yet settled (see the correction in `docs/results-log.md`). Nothing in the sim changed; no Unity
  tests were run. Details in `docs/results-log.md`.

## 2026-12-11 Panel method: transom hollow, sinkage and trim (not in the sim)

- `tools/panel_wave.py`; the Dawson variant is removed. Nothing in the sim changed; no Unity tests were run.
- Rms ln error of total resistance: Delft level 0.140 (before 0.154), floating 0.159, Michell 0.455. ILCA at six speeds:
  level 0.29, Michell 0.16; floating unusable from 6 kn. New assumed or chosen numbers: transom edge 25 degrees, hollow
  length U sqrt(2T/g). The ILCA's full 15 speeds were not repeated.

## 2026-12-11 Offline panel method for wave drag (not in the sim)

- `tools/panel_wave.py` (Rankine source panels, needs numpy; Blender's Python has it) and `tools/blender_export_obj.py`.
  Nothing in the sim changed, so no grade changes and no Unity tests were run.
- Total-resistance error against the tank (rms of ln ratio): six Delft hulls 0.15 against Michell's 0.46; ILCA 0.30
  against 0.17 (worse). Details in `docs/results-log.md`.

## 2026-12-11 Sail fit script reports ORC's small-angle points

- `tools/fit_sail_wing.py` now prints ORC's "low lift" mainsail at 7, 9 and 12° (Day 2017 Table 1) beside the wing.
  Reported, not fitted; the force law is unchanged, so no grade changes and no Unity tests were run.
- Compared at attack = apparent wind angle (boom on the centreline, assumed): lift 17, 8 and 5 % low with the boom at
  0°, 20, 12 and 11 % low at 20° (the maximum lift falls with boom angle). Drag agrees within 0.02. Tunnel part still
  22 / 22.

## 2026-12-11 Delft tows put the boat's prefab on the water at its size; transom faces turned outward

- The start menu's Delft Sysser 1 tests now tow the boat's prefab (10 m waterline) instead of the 1.6 m tank model,
  which looked tiny behind a camera set for a dinghy. The length of the prefab's picture over the OBJ's gives the scale
  λ. The water reads the OBJ at that scale on an invisible child. The tank's runs are Froude-scaled in the test
  (speed × √λ, residuary × λ³, ITTC 1957 friction recomputed at that size, side force × λ³, moments × λ⁴); at 6.25
  the bare runs equal `dsyhs_sysser01_full_scale.csv` within 0.01 %. Menu: "Tow the bare hull" (4.5 min) and "Tow with
  keel and rudder" (now full size, about 20 min). The model-scale runs stay under `Tools > Boat > Tests` (flags 1 and
  3; new 4 = keel and rudder at full size). The camera's zoom follows the towed waterline over the scene boat's
  (`MainCamera.Zoom`, the scroll wheel's) and is put back after.
- `Sysser01.obj`: the transom's 19 faces pointed inward (culled from astern: the stern looked open).
  `tools/dsyhs_hull.py` now winds them outward. Vertices and waterline hydrostatics are unchanged; the closed volume
  to the deck rises from 0.173 to 0.182 m³. The transom is dry in every tank case, so no result changes.
- Results (`results-log.md`): the bare tow at full size matches the earlier OBJ-built run (tow force within 0.1 %).
  With keel and rudder at full size, the side-force ratios (1.00, 1.21, 1.21, 1.24) and the centre (81 mm forward at
  model scale) are as at model scale. The tow force is +94 % on average (+74 % at model scale): at full size friction
  is a smaller share and Michell's excess counts for more. Not rerun: the model-scale tows (their code path is
  unchanged), the ILCA suite.

## 2026-12-11 Delft Sysser 1 towed with the standard keel and rudder (benchmark; no physics changed)

- `DsyhsTowTest` gains a third run, "Tow with keel and rudder" (start menu, Delft Sysser 1 > Tests; `Tools > Boat >
  Tests`; `3` in `run_dsyhs.flag`; about 8 min). The DSYHS standard keel and rudder are built as blades from the
  series' appendage table (root and tip chord, span, sweep, thickness, leading-edge positions) and given to
  `FoilForces` with the ILCA's foil settings. The model-scale hull is towed upright at 14 speeds and heeled 0 to 30°
  at the tank's 49 leeway runs, heel and yaw held (yaw with an integral term, within 0.02°), free to heave and pitch,
  with the tank's trimming moment and extra weight. Side force and its centre are read from the sway and yaw holds,
  as the tank reads its two guides.
- Reference `ReferenceData/dsyhs_sysser01_appended.csv` (63 runs) from TU Delft's xlsx files (CC0) by
  `tools/dsyhs_appended.py`: fresh water to sea water as for the bare hull (ITTC 1957 friction on hull, keel and
  rudder), side force, trimming moment and weight × ρ ratio, the centre from the two guides. `dsyhs_reference.py`
  gains 21 °C in its viscosity table (the bare reference is unchanged).
- Assumed: the sweep is the quarter-chord line's; the sheet's "positive to starboard" heel and leeway are read as a
  sailing pair (heeled to leeward, sliding to leeward); ordinate 0 is the aft end of the waterline; diamond sections.
- Results (`results-log.md`): side force upright 0.99 of the tank's (−5 to +7 %); heeled 10 to 30° 1.20 to 1.24
  (per degree of leeway −13 to +6 %, the excess at small leeway); its centre 0.2 m (12 % of the waterline) too far
  forward upright, most likely the bare hull's slender-body turning moment on top of the keel's; drag from leeway about 2.4
  times the tank's; foil drag upright half the tank's appendage share; upright drag Michell's overshoot as before.
  Independent except the keel's hull carry-over (Keuning and Verwerft, fitted to Delft series keels).
- Run twice (the first with a spring-only yaw hold, which let leeway drift 0.1 to 0.5° high). Not rerun: the ILCA
  suite and probes (nothing they use changed), the bare model-scale and full-size tows.

## 2026-12-11 Boats as settings assets with prefabs; Esc back to the start menu

- Boats are `BoatSettings` assets (`Boat/BoatSettings.cs`) in `Assets/Resources/Boats/`, each with its prefab:
  name, kind, description, menu order, stats (with sources), a few settings over the prefab's values (sailor mass,
  clothing mass, sail area; each only when ticked) and the test runs the menu offers (`BoatTest`). The menu lists
  every asset there (`docs/boats.md`). `BoatIdentity` on each prefab's root links it to its asset and applies the
  settings in Awake (-45, after Simulation Settings).
- The scene's `ILCA7` is now an instance of `ILCA 7.prefab`, a variant of `ILCA7.fbx` holding every script that was
  on the scene's boat (`Tools > Boat > Boats > Make Boat Assets`). Its values are unchanged, and the settings asset
  ticks none. `Delft Sysser 1.prefab` is the OBJ hull ×6.25, a picture for the menu.
- `Assets > Create > Sailing > Copy of Selected Boat` copies a boat: a settings asset and a prefab variant to change.
  The menu shows another prefab that sails live on the same spot, and when chosen it replaces the scene's boat until
  the menu again; `MainCamera.MainTarget` now moves its mast-top target to the new boat (and drops it while a test
  follows a hull without one).
- Esc during a race, free sail or test pauses (time stops): Resume, or Back to start menu, which reloads the scene and
  reopens the menu on the same boat (`PauseMenu`, `StartMenu.ReturnToMenu`; the minimap and course tracker are booted
  again). A test left that way stops without its report (from the code: reports are written at the end; not tried).
- The menu puts a boat head to wind when it shows it; back from a run it used to turn there on its springs and heel
  hard for about 6 s as the sail filled.
- No physics changed. Checks (`results-log.md`): ILCA 7 Run all from the menu after several returns to it, hydrostatics
  91.9 % (64/67), sail aero 94.1 % (51/52, tunnel 91.9 %), hydrodynamics 84.8 % (9/11), as before; the Delft model
  tow within 0.003 N; a copy with a 95 kg sailor gave 182.0 kg all-up. Not rerun: speed, tack comparison, tack, speed
  variants, buoyancy modes, the full-size tow, probes.

## 2026-12-11 Start menu: boats, then races, free sail or tests

- Play opens a start menu (`Assets/Simulation/Menu/`, new assembly `Sailing.Menu`, which may use the simulation and
  the tests): browse the boats with the boat on the water beside the menu, select one, then **Races** (the Altea 2025
  races, from any leg), **Free Sail** (the sample island, or open water without the seabed) or **Tests** (the suite's
  categories for the ILCA 7; the tow at full size or model scale for the Delft Sysser 1). Keyboard and mouse.
- Boats (`BoatCatalog`): the ILCA 7, and the Delft Sysser 1 at full size (13.4 m long, 10 m waterline, 9.4 t), shown
  riding the waves; it has no keel, rudder or rig, so its Races and Free Sail are greyed out with that reason.
- While the menu is up the ILCA is held on its spot head to wind by springs (`MenuBoatHold`: forces, not constraints,
  so the Rigidbody check sees nothing hidden; period about 4 s, chosen), the controls, HUDs, chase camera and course
  marks are paused or hidden, and a camera circles the boat. Leaving puts the boat back at its start pose, at rest.
- No physics changed. Tests from `Tools > Boat > Tests` or a `run_*.flag` skip the menu, as does a test set to run on
  Play. `Tools > Boat > Start Menu` turns the menu off (per machine); `Tools > Race` then works as before. `RaceDay`
  no longer starts itself while the menu is on (`RaceDay.Begin`), and `DsyhsTowTest.Launch` starts the tow from code;
  the OBJ reader moved to `Utility/ObjMesh.cs`.
- Run from the menu (`results-log.md`): ILCA 7 Run all, hydrostatics 91.9 % (64/67) and hydrodynamics 84.8 % (9/11)
  as before; sail aero 94.1 % (51/52, tunnel 91.9 %), the same with a flag (menu skipped), so the 0.5-point fall from
  94.6 % belongs to the 2026-12-10 move of the sail's force point, which had not been rerun there. Delft Sysser 1 tows
  at model scale identical, at full size tow force within 0.3 N (sinkage offset 1.7 mm). Not rerun: speed, tack
  comparison, tack, speed variants, buoyancy modes, probes.

## 2026-12-10 Michell's wave-making checked on six Delft hulls (nothing changed)

- `tools/michell_check.py`: the sim's Michell integral offline against the tank for any DSYHS hull. The overshoot grows
  as the hull gets deeper for its beam (2.3 to 4 times the tank at Fn 0.3 to 0.45 for B/T 2.5 to 5; 1.0 to 1.6 for the
  shallow hull 26, like the Laser). Side sources, a weaker stern wave and a faster depth decay were tried offline; none
  fixes the shape (`results-log.md`). No simulation code changed; no test repeated.

## 2026-12-10 DSYHS tow: the General hull on a yacht hull

- New diagnostic `DsyhsTowTest` (ungraded): the Delft Systematic Yacht Hull Series parent hull (Sysser 1, model scale,
  TU Delft data, CC0) towed upright at the tank's speeds. Mesh `Assets/Graphics/Models/DSYHS/Sysser01.obj` from the
  IGES by `tools/dsyhs_hull.py` (with `iges_nurbs.py`, `xlsx_read.py`); reference `ReferenceData/dsyhs_sysser01_bare_hull.csv`
  by `tools/dsyhs_reference.py` (fresh to sea water by ITTC 1957, assumed practice).
- Result: tow force +17 to +170 % (Michell's wave-making too large and early), sinkage within 1.2 mm up to Fn 0.4.
  Nothing in the model changed. `MainCamera.MainTarget` is now settable (the test follows the towed hull).
- Full size: `Tow DSYHS Sysser 1, full size` (or `2` in `run_dsyhs.flag`) scales the hull 6.25 times (10 m waterline,
  9.4 t) against the tank runs Froude-scaled to sea water (`ReferenceData/dsyhs_sysser01_full_scale.csv`, `full` option of
  `tools/dsyhs_reference.py`): tow force +18 to +175 %, the model's picture.
- No other test was repeated (no simulation code changed).

## 2026-12-10 Auto-sailor downwind: the boom's side

- In-game auto-sailor (`BoatControls`, not the tests' `AutoSailor`): with the boom out 30 deg or more (chosen) it takes
  its side from the boom, stays off the boom's side and crosses only when the boom gybes. Dead downwind it used the
  wind's side, which flipped with each wobble of the heading and sent the sailor across: heel swung -13 to +24 deg
  (sd 7.3) on a hand-sailed run; after, -13 to 0 deg (sd 3.2) over 13 s of dead run and a gybe (short test).

## 2026-12-10 Race track log and comparison

- `RaceDay` writes your track (one row a second) to `TestResults/race_tracks/` when Play stops; `tools/race_compare.py`
  compares it with the fleet leg by leg (time, speed, angle to the wind, made good, tacks and their cost, place at the
  mark). First comparison and a gate-position error in race 7 recorded in `docs/race-altea.md`.

## 2026-12-10 Minimap grid

- The minimap is larger (radius 150 px at UI scale 1, was 105) and has a north-aligned grid at fixed world places
  whose cell (25 m to 2 km) steps with the zoom, about 4 cells from the centre to the edge; its size is written at
  the map's corner. A 6.4 km zoom was added. Tried in Play, race 7, at 100 m, 400 m and 1.6 km.

## 2026-12-10 Next mark

- `Levels/CourseProgress`: your own next mark (a race's course from the chosen leg, else the level's buoys then its
  goal), rounded when you come within 30 m (gate: half width + 10 m; level buoy 15 m; chosen, the side is not judged).
  Its lamp turns green, a green marker with name and distance stands over it (at the screen's edge when out of view,
  pointing by its bearing from the camera), and the minimap rings it. N hides the marker. Map start pins now pale.
  Tried in Play: sample scene and race 7 leg 4, on and off screen; a rounding itself was not sailed in Play.

## 2026-12-10 Minimap

- `Controls/Minimap`: a round map in the bottom-left corner, turned with the camera, showing the boat, course marks,
  the race fleet, land and shallow water, north and the wind; M hides it, - / + zoom. Added at Play, draws only.
  Tried in Play in race 7 and in the sample scene.

## 2026-12-10 Altea 2025 races: start at a leg

- `Tools > Race > Start at Leg`: sail one leg (4 to 12 min) with the fleet where it was then; the clock jumps to the
  fleet's median rounding (from the tracks), the boat starts past the mark with the sheet set for the leg. HUD shows
  the current leg and its mark. Tried in Play: race 7, legs 3 (run) and 4 (beat). Leg times are in `altea_races.json`.

## 2026-12-10 Altea 2025 races: the fleet

- The other 48 boats replay their GPS tracks with a hull and a flat sail (no physics); 60 s countdown to the gun.
  Tracks stay local (`ResearchMaterial/altea2025/fleet`, not committed). A log at the gun checks fleet, line and
  marks: race 1 fleet 32 m from the line's middle, marks 1 and 2 passed within 2 m (median).
- Not tried: races 2 to 9, the test suite (RaceDay stays off when a test flag is waiting).

## 2026-12-10 Altea 2025 races

- `Tools > Race`: nine real races (course, wind direction and shifts from the fleet tracks; wind speed chosen),
  real seabed and shores around Altea (`docs/race-altea.md`). Off by default; no physics change.
- Checked: compiles, race 1 loads in Play. Races 2 to 9, grounding and the test suite not tried.

## Model and test suite

- 2026-12-01 hull midship widened +6% peak (35-80% Lwl, waterline only) via Blender/_hull_widen.py; pre-change backups in Blender/_to_delete/ILCA7_before_midship.*
- 2026-12-01 sailor (Character) moved +0.10 m forward in the boat (local z 0 -> 0.10) so the boat floats 0.39° bow-up instead of 0.58° (limit 0.5°). Report now has a MASS block (each mass along the hull vs B). Scene backup before: ~/bak/SampleScene.unity.bak_before_sailor_shift. Flat-water probe plane: trim 0.42 -> 0.22°, speed 1.21 -> 1.22 kn, heel rms 1.5 -> 1.0°.
- 2026-12-01 Laser hull form at the paper's own displacements and trims (Day & Nixon 2014 Tables 1-2), group "Laser hull form ..." in the scorecard, detail in laser_form.csv: the hull is compared at 0.150 / 0.160 / 0.170 m³ displaced (level) and, at 0.160 m³, pitched until its waterline length equals the paper's bow-down / extreme bow-down / stern-down rows (the paper gives no angle). Includes wetted area (new: HullBuoyancy.Hydro.wettedArea, plane mode only) and how the hull grows 150 -> 170 L. Cp and Cm of the trimmed rows are shown but not graded (the paper's values disagree with its own Bwl, Tc, Lwl).
- 2026-12-01 The existing "Real Laser" references are now interpolated at the displaced VOLUME, not the boat's mass: the tank was fresh water (about 999 kg/m³), the sim floats in sea water (1025), so the same mass displaces 2.5 % less volume here.
- 2026-12-03 Hull hydrodynamics (`docs/hydrodynamics.md`), switch Hull Buoyancy > Use Hydrodynamics (off = earlier model): ITTC-57 friction + Day & Nixon (2014) residuary resistance replaces the linear forward drag; added mass (new `AddedMass`, `HullHydrodynamics`); wave radiation damping replaces the vertical column drag; planing lift (steady attitude calibrated from the tank trim and rise on the hull mesh, changes after Savitsky); upthrust leans with the water slope; waves averaged over the hull footprint and sampled on the physics clock; cross-flow drag and slender-hull side force replace the linear side drag; foils: wet-span aspect ratio, downwash on the rudder, added mass. Sailing speed in the probe falls accordingly (6 m/s beam reach 7.2 -> 5.5 kn, 9 m/s broad reach 11.4 -> 7.3 kn).
- 2026-12-03 Benchmark changes: the heave-period check now includes added mass and damping (limit 6 %, was 3 % without them); `HeaveStats` ignores zero crossings smaller than 0.2 mm; new Hydrodynamics category (9 checks). Results: hydrostatics 57/67 (98.8 %, same failures as before), sail aerodynamics 39/49 (93.6 %), hydrodynamics 9/9.
- 2026-12-03 Sailing probe fixed: the rudder controller had the wrong sign, so the boat did not hold its course and the sail made no drive (0.8 kn on flat water with the old model; 7.1 kn once fixed). Earlier probe speeds, including those above, are not comparable. Probe now logs apparent wind angle, drive, boom angle, leeway and vertical acceleration.
- 2026-12-03 Wind over height (`WeatherController`, switch Wind Gradient, default on): Wind Speed now means the speed at 10 m, and the sail and boom get the logarithmic profile u(z) = U10 · ln(z/z0) / ln(10 m/z0), z0 = 0.0002 m (open sea), z measured from the water under the boat, held constant below 0.2 m. At the sail's centre of effort that is about 88 % of the speed and 77 % of the force. Waves, clouds and the wind dial still use the 10 m value. The sail aerodynamics tests run in uniform wind, as the tunnel did, and a new check (C1) compares the force with the profile on: ratio 0.77, expected 0.78. Results: hydrostatics 57/67, sail aerodynamics 40/50 (tunnel score 93.6 %, unchanged), hydrodynamics 9/9. The dead-downwind held case moved 223 -> 213 N between runs; it is a flapping, symmetric case and the cause was not tracked down.
- 2026-12-03 Sailing probe at 8 m/s from 90°, sheet 20°, automatic hiking (no capsize in any run). Flat sea, uniform -> profile: sail side force 280 -> 217 N, speed 6.2 -> 5.6 kn, heel rms 5.5 -> 0.5°, max heel 21 -> 18°. In waves: 276 -> 216 N, 6.1 -> 5.4 kn, heel rms 9.8 -> 6.1°, max 34 -> 29°. Close-hauled (from 45°, sheet 12°, flat, profile): side force about 160 N steady, 3.5 kn.
- 2026-12-03 Known weakness found with it: close-hauled the held-sheet force coefficient is only about 0.54 (160 N at 8.3 m/s apparent, AWA 34°, 7.06 m²). Day (2017) quotes lift coefficients of 1.30 to 1.36 (wind tunnel, Laser rig) and 1.35 (ORC table) at 28° for a fully powered sail. The upwind sail is therefore much weaker than a real one; the tunnel benchmark only covers AWA 150° to 190° and does not catch this. Not changed.
- 2026-12-03 Upwind sail investigated (temporary held-boat sweep, uniform 6 m/s, data in `BuoyancyTests/upwind_sweep.csv`; coefficients on 7.06 m²). Best lift over all sheet angles at AWA 30 / 40 / 60 / 90 / 120°: 0.62 / 0.75 / 0.80 / 0.80 / 0.80, against 1.34 / 1.31 / 1.24 / 1.13 / 0.84 for the ORC low-lift mainsail (Day 2017, Table 1). Best drive: 0.08 / 0.18 / 0.40 / 0.80 / 1.15. Cause: the force on each cloth triangle acts only along its normal and depends only on its own angle to the wind, so lift cannot exceed 0.74 x area and camber gives no lift (AWA 30°, sheet 30°: lift 0.000). Also found: the modelled sail mesh is 8.08 m² (8.33 m² with camber and stretch) against 7.06 m²; the downwind tunnel agreement currently includes that excess. Nothing changed in the model.
- 2026-12-03 Sail force from a wing model (new `SailWing`, `docs/sail-model.md`), switch Boom Rig > Wing > Use Wing Model (off = the earlier pressure on the cloth). The whole sail is one cambered wing: lift and drag from the angle of attack, camber moving the zero-lift angle, maximum lift falling with the boom eased, a curved plate past the stall, luffing below 10°; force at a fixed centre of effort, which also drives the boom. The cloth is now only the picture. Upwind numbers fitted to the ORC mainsail table (Day 2017), plate values to the ILCA 7 tunnel: calibration, not validation. Offline copy and fit: `BuoyancyTests/reference/fit_sail_wing.py`.
- 2026-12-03 Benchmark changes: new Test D, lift and drive at apparent wind 28 / 60 / 90 / 120° against the ORC table (8 checks). Results with the wing model: hydrostatics 57/67 (98.8 %; the settled heel at 25 % hike reads 7.9°, 8.2° with the wing off, against 8.9° ± 1.5°), sail aerodynamics 58/58, wind tunnel 26/26 (was 16/26), hydrodynamics 9/9.
- 2026-12-03 Sailing probe: new options wing|cloth sail and hold|trim sheet (trim eases the sheet with heel); file names now include the options and the wind angle. 8 m/s, automatic hiking, 40 s runs, no run capsized. Close-hauled (from 45°, sheet 12°), cloth held -> wing trimmed (mean sheet 21°): flat 3.3 -> 5.7 kn, side force 130 -> 314 N, heel rms 0.3 -> 16°; waves 3.6 -> 5.8 kn, 131 -> 309 N, 2.8 -> 16°. Wing with the sheet held at 12°, flat: 4.3 kn, heel swinging between about 18 and 45° with the swing still growing at the end. Beam reach (from 90°, sheet 20°), flat, held: cloth 5.6 kn / 218 N, wing 8.5 kn / 303 N (heel rms 9.8°). Beam reach in waves, wing: held 6.5 kn, heel rms 33°, max 56°, heading error 24°; trimmed 9.7 kn, 17°, 26°, 3°. Speeds not compared with real sailing data.
- 2026-12-03 `Resources/BuoyancySettings` renamed to `SimulationSettings` (class and file moved to `Simulation/Utility`), with a new switch **Use Wing Sail**.
- 2026-12-03 Waves: wave damping, planing lift and heave added mass now act along the water surface's normal instead of straight up / along the mast (added mass turns to the hull axis between 40 and 70° of hull to water angle). Pushed into a head sea (8 m/s wind, the force for 5 kn in flat water, 40 s): mean 5.15 -> 4.82 kn, lowest 2.42 -> 2.16, 5 % below 4.04 -> 3.39, highest 6.69 -> 7.25; the average force besides the wave slope 13 -> 1 N. An unphysical forward push is gone; the dips did not shrink (they follow the wave slope). Close-hauled probe in the same wind: mean 5.78 -> 5.70 kn, lowest 4.44 -> 4.47. Hydrostatics scores nearly unchanged.
- 2026-12-03 Test suite shortened, 669 s -> 331 s: shorter settling and traces, old-model tows and towed waves off by default, tow speeds 3 and 8 kn cut, one mirrored sail case and the AWA 190° tunnel cases cut, repeated heel cases and hull cutting reused. Results: hydrostatics 57/67 (98.8 %), sail aerodynamics 53/53, wind tunnel 22/22, hydrodynamics 11/11 (includes the new push into a head sea). Details in `docs/test-suite.md`.
- 2026-12-03 New speed test (`SpeedTest`, own menu item, about 3 min) with an automatic sailor, against Day (2017) and Binns et al. (2002) (`reference/ilca_speed_reference.csv`). 12/13: upwind -4 to +6 % of Day's flat-water prediction at 6 to 15 kn; broad reach -16 % (9 kn) and -13 % (12 kn). One-off run with uniform wind instead of the height profile: 13/13, all within 6 %.
- 2026-12-03 Wind speed is shown and edited in knots (Inspector via the new `[Knots]` attribute, HUD, wind dial, which now sets whole knots). Stored values, physics, tests and probe flags stay in metres per second.
- 2026-12-03 Strong wind checked (`BuoyancyTests/strong_wind_report.txt`, `docs/sail-model.md`): on flat water the automatic sailor sails close-hauled at 16 to 30 kn without capsizing, but only with the sheet between about 24 and 31°; held at 12° in 17.5 kn the heel reaches 49°. Cause: the sheet is the only way to depower and a few degrees of it span the whole righting moment. Nothing changed in the model.
- 2026-12-03 New controls: W / S move the sailor forward / aft (new `SailorPose.foreAft`, 0.35 m forward to 0.55 m aft of the starting spot, a guess at the room in the cockpit), the mainsheet moved to Up / Down arrow (gamepad: right stick). HUD shows the seat position and the drag change. The test suite resets and restores the position.
- 2026-12-03 Hull resistance now changes with the sailor's fore-aft position (switch Hull Hydrodynamics > Trim Resistance): ratios of Day & Nixon's bow-down and stern-down tows to level trim, linear in the static trim the move gives. The starting spot counts as level trim, so benchmark results are unchanged there (12 kn upwind still 5.44 kn; Run All not repeated).
- 2026-12-03 One-off speed run against a race-course pace table (`BuoyancyTests/pace_table_report.txt`): upwind made good -11 to +14 %, 120° reach -24 to -32 %, run -13 to -29 %.
- 2026-12-03 The centreboard can be raised (`FoilForces.boardUp`, R / F, d-pad, up to 75 %): immersed span, area and aspect ratio shrink with it. The HUD shows it, and the wind at the sail beside the 10 m wind. The test suite resets and restores it.
- 2026-12-03 Benchmark change: the speed test now raises the board off the wind (25 % from 60°, 50 % from 120°, the latter as Day 2017 assumes). 13/13 (was 12/13): 9 kn 150° 3.73 -> 3.84 kn (-13 %), 12 kn 90° 6.46 -> 6.59, 12 kn 150° 4.71 -> 4.81 (-12 %); upwind unchanged.
- 2026-12-03 Downwind speed investigated with an offline balance (`docs/test-suite.md`): against Day's setup the gap is mostly wind over height (+8 to +17 % with uniform wind), then the board (+2 to +5 %) and hull and crew windage (not added).
- 2026-12-03 Test checks are graded in per cent instead of pass / fail (new `TestGrade`, one rule: 100 % on target, 75 % at the limit, 0 % at four times it; requirements 100 or 0 %; under 75 % is marked OUTSIDE LIMIT). Benchmark change: hydrostatics and the wind tunnel no longer give 100 % to everything inside its limit, so from the same measurements hydrostatics reads 86.5 % (was 98.8 %) and the tunnel 93.8 % (was 100 %). Limits and pass counts unchanged: hydrostatics 57/67, sail aerodynamics 53/53 (96.0 %), hydrodynamics 11/11 (97.0 %), speed 13/13 (93.7 %). History files gained grade columns.
- 2026-12-04 Dynamic sinkage corrected (reference CSV and `HullHydrodynamics`): the old rows were the trim curve of Day & Nixon's Figure 5 read off the sinkage axis; the new ones come from the marker positions in the paper's PDF. The hull now sinks up to 14 mm at 4.5 to 5 kn (was 0) and rises 30 mm at 9 kn (was 18). Tow forces and trim unchanged. Hydrodynamics 11/11, 96.9 % (was 97.0 %); head-sea push mean 4.82 kn as before, lowest 2.16 -> 1.94. Speed 13/13, 93.2 % (was 93.7 %): upwind 12 kn 5.44 -> 5.48, 15 kn 5.56 -> 5.64 (further above Day's 5.25), other legs within 0.01 kn. Side effect: the hull-shape part of the heel stiffness is now about 25 to 30 % higher than at rest at 4.5 to 5.5 kn and 18 to 27 % lower at 8 to 9 kn (worked out, not measured; `docs/hydrodynamics.md`), probably behind the 15 kn change (leeway 3.0 -> 2.3°), which was not isolated. Hydrostatics, sail aerodynamics, the probe and the strong-wind runs not repeated.
- 2026-12-04 Checked whether the tank resistance data explain the slow downwind speeds: they do not. The model was towed floating (bare upright hull, level trim with the transom just touching), the sim reproduces the tows, and Day (2017) uses the same data.
- 2026-12-04 New tack test (`TackTest`, menu item or run flag 7, about 4½ min, diagnostic, not graded): 16 kn, an automatic sailor, rudder 15 to 30°, flat water and waves. All nine tacks got through head to wind (one stalled and backed round); full rudder does not stall, because the boat turns with it (4 to 8° to the water). Hull resistance takes most speed. The weight is the delicate part: left hiked out, or hiked hard before the sail fills, the boat capsizes. No model change (`FoilForces` now records each foil's centre of pressure for the test). Table in `docs/test-suite.md`.
- 2026-12-04 Blade size from the meshes (`FoilForces`): area, chord and quarter-chord line measured strip by strip, the centreboard only below the hull (8.9 cm of its mesh is inside). Board 0.352 -> 0.264 m² (span 0.80 -> 0.709 m, aspect ratio 2.9 -> 3.0), rudder 0.193 -> 0.152 m² (aspect ratio 3.8 -> 4.8). The old chord came from the raked blade's bounding box.
- 2026-12-04 Mass: 6.5 kg of fittings (cockpit floor, position assumed, chosen to keep the trim) and 5 kg of sailor's clothing, after Day (2017): boat without sail 79.5 kg, 80 + 5 kg crew. All-up 155.5 -> 167.0 kg. Added mass heave 637 -> 660 kg, pitch 413 -> 434 kg·m²; steady planing forces recalibrated.
- 2026-12-04 Wind drag on hull topsides, mast and sailor (new `Mass/Windage.cs`; Day 2017 section 2.5, hull Cd 0.816 from ORC VPP 2023): 7 N against the boat close-hauled in 6 kn, 15 N in 9 kn, 35 N in 15 kn. Off in the hydrostatics, sail and hydrodynamics test categories.
- 2026-12-04 Depowering after Day (2017): **Flat** (0.6 to 1, E / Q) and **Twist** (0 to 0.3, C / Z; lowers the centre of effort, induced drag x (1 + 8 t²)) on the wing model, also in `fit_sail_wing.py` (tunnel 22/22 unchanged). Mast bend: the force acts 29 cm further aft close-hauled (rake at the centre of effort 3.9° in the model, 10.6° used), fading out between boom angles of 25 and 70° (assumed).
- 2026-12-04 Heel: hull friction follows the wetted area of the heeled mesh (91.6 % at 10°, 80.3 % at 20°; the change of wave-making resistance with heel is left out), and the hull's turning moment at leeway is topped up to Day's eq. 13-14.
- 2026-12-04 Test changes: speed and tack tests sail with wind drag; the speed test's sailor flattens, then twists, then eases to hold 8° of heel; the tack test's sailor holds flat 0.7, twist 0.19; the hiking-moment check compares per sailor mass (782 N·m against 712 · 85/79.4 = 762; unadjusted +10 % on Taylor). New ungraded **speed variants** run (menu or flag 8): three legs with one thing changed at a time.
- 2026-12-04 Full test round after the changes (graded; old values in brackets): hydrostatics 86.6 %, 57/67 (86.5 %); sail aerodynamics 96.0 %, 53/53, tunnel 93.8 % (same); hydrodynamics 97.1 %, 11/11 (96.9 %); speed 91.4 %, **11/13** (93.2 %, 13/13): 6 kn 45° 3.55 -> 3.18 kn (-14 % on Day), 9 kn 45° 4.75 -> 4.36 (-11 %), 9 kn 150° 3.84 -> 3.87, 12 kn 45° 5.48 -> 5.15, 12 kn 90° 6.59 -> 6.21, 12 kn 150° 4.81 -> 4.82, 15 kn 45° 5.64 -> 5.17. Mostly the wind drag (without it 9 kn upwind is 4.73 kn); with the same wind at every height (one-off run, `speed_report_uniform_wind.txt`) all 13 checks are within limit (94.2 %), 2 to 9 % below Day. Buoyancy modes: columns 83.7 %, plane 86.5 %. Tack test 4/5 clean on flat water, 4/4 in waves, slower through the wind at 15° of rudder. Capsize drill run, not graded. Tables in `docs/test-suite.md`.
- 2026-12-04 New helm probe (`HelmProbe`, Tools > Boat > Tests > Run Helm Probe and its slow-boat variants, diagnostic, not graded): yaw moment of each part at 14 kn, read from the Rigidbody's torque between the force scripts (`HelmTapAfter*`). Found: steady weather helm is mild (2.8 to 6.3°, a third of the rudder's stall moment), full rudder bears away to 90° in 1 to 2 s; the problem was a trap once the boat rounded up and slowed with the sheet in: rudder moment falls with speed squared, the sheeted sail turns it back towards the wind. With the mast-bend shift off the boat sailed out of it. Table in `docs/test-suite.md`.
- 2026-12-04 Mast bend grows with the sail force (`BoomRig`, `SailWing.bendFullForce` = 300 N, assumed): the shift of the force aft is the full 29 cm from 300 N (about close-hauled, sailor fully hiked) and that share of it below, smoothed over 0.3 s. Steady sailing at 12 to 15 kn unchanged (28 to 29 cm). Nearly stopped at 20° to the wind, sheet in: 10° of rudder now sails out to 41° at 4.7 kn (was stuck at 30°, 1.9 kn), 30° of rudder to 52° at 4.0 kn (27°, 1.1 kn). Overpowered at 20° of heel with the sheet in it still rounds up. Speed test 91.5 %, 11/13 (91.4 %): speeds within 0.01 kn; rudder at 6 kn 1.2 -> 0.1°, 9 kn 1.8 -> 1.3°, 12 and 15 kn 3.2° unchanged.
- 2026-12-04 Hull resistance acts at the hull (`HullHydrodynamics.dragAtHull`, new `HullBuoyancy.CentreOfBuoyancy`): it acted straight below the centre of mass, which moves to windward when the sailor hikes, so it gave no turning moment. Now it acts across the hull at the centre of the displaced water (same height, so the pitch moment is unchanged) and turns the bow away from the wind by 38 to 77 N·m in the helm probe (14 kn, flat water). Helm probe, steady helm before -> after: 45° flat 2.8 -> 2.0°, 13° heel 4.6 -> 3.4°, 70° 2.8 -> 1.8°, 70° at 21° heel 6.3 -> 4.8°. At 21° of heel with the sheet at 14° the boat now sails at 4.6 kn with 12.9° of helm and bears away to 90° in 2.8 s; before, it was stuck with full rudder at 3.1 kn. At 30° of heel it still rounds up and stops. Speed test 91.6 %, 11/13 (91.5 %): speeds within 0.01 kn, rudder upwind at 12 and 15 kn 3.2 -> 2.2°, 9 kn 1.3 -> 0.7°. The probe reports the resistance's moment (new column `m_hull_resistance`). Both runs had Wind Gradient ticked by hand, as in the baselines: `SampleScene` has it off since commit 5422e45 (kept off by the author's choice), and a first run that way (uniform wind) was discarded and its history rows removed. Tack test, hydrostatics and sail aerodynamics not repeated (the change acts only when the hull moves through the water).
- 2026-12-04 Controls changed (`BoatControls`): boat on WASD (A / D rudder, W / S ease / pull in the sheet), sailor on the arrows (left / right hike, up / down fore and aft). The rudder no longer centres itself; its rate builds from 25 to 120°/s while a key is held (was a constant 60). The sailor now speeds up (6 /s²) to at most 1.8 hike units per second (was a constant 0.7) and brakes (8 /s²) on letting go and near fully out; chosen for feel, not measured. Renamed settings, so the old values stored in the scene no longer apply. The tests keep their own rates (rudder 60°/s, hike 0.7); no tests rerun.
- 2026-12-04 New tack comparison (`TackTest` paper mode, menu item or run flag 9, about 2 min, not in Run All) against an on-water ILCA 7 study (Semb et al. 2025): flat water, 17.9 kn at 10 m with wind gradient, rudder 42°. Graded 86.6 %, 5/5 within limit: entry speed 2.75 / 2.43 m/s, exit/entry 0.73 / 0.92, mean/entry 0.83 / 0.87, back to 80 % 7.1 / 7.6 s, steady weather helm 2.1 / 3.3° (sim / study). The first run timed the recovery from the rudder moving instead of the start of the study's window (3.4 s, 4/5, 73.2 %); fixed and rerun. The speed drops below 80 % again afterwards. New digitized data `reference/ilca_manoeuvre_reference.csv`. No model change. Details in `docs/test-suite.md`.
- 2026-12-04 Tack comparison, benchmark change: its sailor now sails close-hauled 40° off the wind over ground (half the study's mean course change; was an assumed 45°) and looks 0.35 s ahead coming out of the turn, so it no longer swings about 20° past the new course. Chosen after the first result, run once. Grade 86.6 -> 93.1 %, 5/5 within limit: entry 2.27 m/s, exit/entry 0.93, mean/entry 0.87, back to 80 % 7.8 s; weather helm got worse, 2.1 -> 0.8° (study 3.3). One wave case now nearly stops head to wind. No model change; the other tack test is unaffected.
- 2026-12-04 New offline hand calculation of weather helm (`reference/yaw_balance.py`): 0.6 to 1.8° below the sim's steady helm from the same sail force; 2.2° (0.5 to 4.2°) from assumed inputs for the study's conditions. Downwind the sim's sail turning moment is 2.2 to 3.6 times the ILCA 7 tunnel's (unresolved).
- 2026-12-04 Helm probe corrected: it took each step's forces about the centre of mass from after the step. Moments only (motion and helm unchanged): the false "hull cross-flow" -11 to -18 N·m is gone and the sail's moment is that much lower. Rudder stall moment now uses the wet blade's aspect ratio. New series columns (wet rudder, downwash, apparent wind, force positions, resistance arm, controller states; new read-only getters `FoilForces.Wake`, `SailWing.AttackDeg`). `yaw_balance.py` part 1 uses the logged wet rudder: within 0.7° of the sim (was 0.6 to 1.8° low). Run with Wind Gradient ticked by hand and unticked after. The tack tests' moments are not yet corrected.
- 2026-12-04 New held-boat force test (`HeldBoatTest`, menu item or `run_captive.flag`, about 2½ min, not graded; taps now also read force). Rudder side force within 2 % of measured Finn rudders at 2.3 m/s (other class); bare hull reproduces Day's formula and has no heel-only moment besides the resistance's (-8 to -11 N·m, away from the wind); hull plus blades' side force acts 0.05 hull lengths behind mid-waterline (470 tank: 0.02 to 0.05 ahead of its hull centre); sail moment rises with heel as 0.90 / 0.81 / 0.73 of drive x height x sin(heel) at 10 / 20 / 30°. No model change.
- 2026-12-04 Correction to the helm probe entry above: the "12.9° of helm" at 21° heel is the average of a rudder swinging between 3 and 26°, not a steady helm.
- 2026-12-04 Helm assumption sweeps (`HelmProbe` run 3, menu item or `3` in `run_helm.flag`, about 7 min, not graded): three steady cases at 14 kn with one assumption changed at a time. Steady helm spans 0.2 to 3.2° (45° flat, model 2.0), 1.3 to 4.6° (13° heel, model 3.4) and 0.8 to 2.5° (70°, model 1.8); speed differs by 0.11 kn at most. Table in `docs/test-suite.md`. To make it possible: `SailWing.centreAft` and `bentRakeDeg` now take effect during Play (`BoomRig`), new `FoilForces.rudderInflow` (default 1) and test-only `rudderAllWet`. Defaults unchanged: the unchanged cases reproduced the earlier helm. Run with Wind Gradient ticked by hand and unticked after.
- 2026-12-04 Controls: the rudder keys are gentler (start 25 -> 18°/s, fastest 120 -> 80°/s, build-up 300 -> 180°/s²; a 0.1 s tap about 2.7° instead of 4°, hard over in about 0.5 s), and let go the rudder centres again at 15°/s (`rudderCentringRate`, was 0; 45°/s before this morning's remap), so holding against weather helm means holding the key or tapping it. New auto-sailor (`BoatControls.autoSailor`, H or the gamepad north button, off by default): hikes for 5° of heel to leeward and moves to the seat with the least drag in the tank's trimmed tows (new `HullHydrodynamics.CrewTrimDegAt`); the arrows switch it off. Steering and sail trim stay with the player. Chosen gains, not a model of a sailor. Tried once in waves with a temporary helmsman script (removed): at 8 kn heel averaged 5° (standard deviation about 2°), including a tack; at 14 kn it swung widely (-12 to 48° upwind), the boat ended stuck near the wind after the tack, and the sheet was not trimmed. The later phases of that run started from the stuck boat. Tests not rerun (they switch the controls off).
- 2026-12-04 Sail picture: with the wing model on, a sail the wing calls full is now held out on its leeward side (`SailCloth.fullSailPress` = 0.35, chosen). Before, the curved front of the drawn cloth caved in below about 20° of attack. Looked at once with the boat held still, 8 kn at 12°: the dented, folded front before is smooth after. The "flap speed" readout hardly separates the two (a steady value in a still sail). Not looked at while sailing in waves. Picture only: sail forces unchanged.
- 2026-12-05 Sail luffing: the range is now settable (`SailWing.luffEmptyDeg` / `luffFullDeg`, kept at 0 / 10°, chosen; replaces `fullAtDeg`) and a sail that has luffed fills again with a 0.3 s time constant (`refillTime`, assumed; 0 = the earlier behaviour, which reproduced the sail aerodynamics baseline). With the delay: sail aerodynamics 96.0 % (53/53), hydrodynamics 97.1 % (11/11), hydrostatics 86.6 % (57/67), speed 91.6 % (11/13), tack comparison 93.1 -> 91.8 % (5/5). Helm probe: the 45° / 20° heel case got worse (4.6 -> 3.9 kn, helm 13 -> 24°). Wider ranges were tried and not kept: tack comparison 67.3 % (0 to 15°) and 19.9 % (0 to 20°), its sailor's 20° sheet leaving the sail part full (`docs/sail-model.md`). Not run: speed variants, tack test, helm sweeps, held-boat forces, sailing probe; nothing in waves by hand.
- 2026-12-05 Wind gradient removed (author's choice: it added confusion). The wind is the same at every height: `WeatherController` loses Wind Gradient, reference height and roughness, `WindAt` and `SpeedFactor`; sail, windage, probes and tests use `WindVector`. Benchmark changes: sail aerodynamics loses check C1 (the height profile), 53 to 52 checks; the sailing probe's `gradient|uniform` flag slot is gone; the speed variants lose their two uniform-wind variants. Results (graded; with the gradient in brackets): sail aerodynamics 95.9 %, 52/52 (96.0 %, 53/53), hydrostatics and hydrodynamics unchanged; speed 94.3 %, **13/13** (91.6 %, 11/13), every leg 2 to 9 % below Day; tack comparison **47.6 %, 1/5** (91.8 %, 5/5): its 17.9 kn now reaches the sail in full (0.88 of it before); the approach is slow and high, 3.1 kn with 7.5° leeway, not overpowered (heel 0°) (`docs/test-suite.md`). The author keeps the study's 17.9 kn. Helm probe not rerun.
- 2026-12-05 Speed test: four reaching legs added for planing (12 kn 120°, 15 kn 90° and 120°, 18 kn 120°; course-held check only, Day gives no reaching speeds), and trim, planing lift and Froude number in the report (`HullHydrodynamics.TrimFromRestDeg`, `FroudeNumber`). 17 checks, 95.7 %, 17/17. Findings: 15 kn beam reach 9.5 kn, 18 kn broad reach 10.1 kn (resistance above 9 kn extrapolated); bow up only 0.3 to 1.2° against the tank's 3°; 12 kn at 120° 6.0 kn against 8.2 measured (-26 %, waves there), slower than the beam reach. No model physics changed.
- 2026-12-05 Hull carry-over of the centreboard's lift (`FoilForces.hullCarryOver`, on): the board's C_L × (1 + 1.8 T / b), T the hull's draft, b the wet span (1.24 with the board down), with the induced drag that goes with it; Keuning and Verwerft's yacht regression as Day (2017) uses it for the Laser (`docs/hydrodynamics.md`). Results: speed 95.5 %, 17/17, speeds within 0.02 kn, upwind leeway 0.7 to 0.8° less and rudder 0.7 to 0.9° more; tack comparison **79.7 %, 3/5** (47.6 %, 1/5): the approach leaves its slow, high state (4.0 kn, was 3.1) and the steady weather helm is 4.05° (1.2°; study 3.3 ± 3.0); hydrostatics 86.5 % (heave and roll noise), sail aerodynamics and hydrodynamics unchanged. Helm probe not rerun.
- 2026-12-05 Auto-trim (T, gamepad west button) in `BoatControls`: Flat, Twist and the centreboard set themselves, as the speed test's sailor sets them (board up 25 % from 60° and 50 % from 120° off the wind; flatten, then twist, once the heel passes 8°). Checked by hand in 17 kn: flattened to 83 % at 8.7° heel, full again at 4.8°.
- 2026-12-05 Helm probe rerun in uniform wind with the carry-over, and once with it off (`docs/test-suite.md`). 14 kn, 13° heel: helm 3.6° (off 3.7°; with the gradient 3.4°). The carry-over adds 0.4 to 0.8° elsewhere. The 20° heel cases (45° and 70° off the wind) now round up and stall with full rudder, with the carry-over on or off: an effect of the uniform wind. No model change.
- 2026-12-05 Controls: auto-sailor and auto-trim are on at start, and the rudder goes to 60° either side (was 30°, chosen; past about 14° to the water the blade stalls and turns mostly by braking). Tests and probes switch the controls off and set the rudder themselves, so no benchmark changes.
- 2026-12-05 Ocean GPU cost measured in the Editor (`docs/performance.md`): the ocean is about 7 of 11 ms per frame and not limited by pixels there. Two tries gave no measurable gain and were not kept (foam and hull-wave maps updated only near their sources; camera depth texture off). No change.
- 2026-12-05 Tack test series: running impulse of every force along the velocity (read with the `HelmTap` scripts), and the
  centreboard's angle. No physics change. Tack comparison rerun 79.4 %, 3/5 (79.7 % before). Flat 42° tack, rudder to
  slowest point: wind on hull, mast and sailor takes 2.9 of the 3.2 kn lost (net), hull resistance 0.4 kn
  (`docs/test-suite.md`). Tack test, other suites not repeated.
- 2026-12-05 Boat Rigidbody angular damping 0.05 -> 0 (`SampleScene`; set by the author; 0.05 was Unity's default and not
  part of the model). Benchmark change for moving-boat tests. Tack comparison 79.4 -> 83.8 %, 3/5 -> 5/5 (mean speed
  only just inside). Tack test rerun: 4/5 clean flat, 4/4 in waves (counts as on 2026-12-04, slower, many changes in
  between). Not repeated: hydrostatics, sail aerodynamics, hydrodynamics, speed, probes.
- 2026-12-05 Benchmark change: the hull's inertia is that of a thin shell over its mesh (`BoatMassModel`, switch **Hollow
  As Mesh Shell**, on; off = the earlier box x 1.6). Geometry (11.7 m², 5.1 kg/m², even thickness assumed), not fitted.
  The centre of mass stays at the box's centre (the shell's own centroid is 26 cm further aft; not applied). Whole boat,
  sailor at the starting pose: pitch / yaw / roll 285 / 215 / 111 -> 209 / 136 / 98 kg·m². Tack comparison 84.0 %, 5/5
  (old settings rerun) -> **65.2 %, 3/5**: the boat turns faster, the test sailor overshoots (course change 84 -> 99°,
  study 80°) and the speed is not back to 80 % within the window, although it is higher head to wind (2.45 -> 2.61 kn)
  and 10 s after the turn (3.14 -> 3.80 kn). Speed 95.5 %, 17/17, unchanged. Hydrodynamics 97.2 %, 11/11; pitch period
  1.11 -> 1.05 s, roll 1.91 -> 1.84 s, lowest speed pushed into a head sea 2.13 -> 3.29 kn. Sail aerodynamics 95.9 %,
  unchanged. Hydrostatics read 83.0 % (56/67) in the runs with the final defaults: the displaced volume check failed
  (+2.6 to 2.8 %), as it did once earlier that day before this change; the same code had read 86.5 % (cause not found).
- 2026-12-05 New switch **Sailor Reaction** (`BoatMassModel`, **off** by default): when the sailor moves, the boat gets
  the force and torque that keep the momentum of boat and sailor together (the sailor as one mass; limbs' own turning
  left out; speed smoothed over 0.1 s, chosen). Checked with water, gravity and boom off (temporary script): hiking out,
  the combined centre of mass moved 7 mm (496 mm without it), the boat ended at rest, angular momentum balanced to about
  5 to 10 %. With it on (and the shell) the tests' sailors, who move instantly, cannot cope: speed 67.0 %, 10/17
  (downwind legs heel 47 to 56°), tack comparison 56.5 %, 2/5, knocked down to windward in the graded tack. Hence off.
- 2026-12-05 The sailor's pose is updated in the physics step instead of once per drawn frame (`SailorPose`), so the
  sailor's mass no longer moves in frame-rate-sized jumps (the reaction's peak force fell from about 900 to 500 N).
  Not repeated after these three changes: tack test, speed variants, probes, held-boat forces.
- 2026-12-05 With the wing sail the boom now pushes back on the boat (`BoomRig`, switch **Reaction With Wing**, on; off =
  as before). `SailCloth` gives the boat the whole sail force at the centre of effort, and the Rigidbody carries the
  boom's mass as if fixed, so the boom's swing relative to the boat was missing: a freely swinging boom turned the boat
  with the full sail moment, and a boom hitting the sheet did not kick it. The boat now takes minus the change of that
  swing's angular momentum (about the mast, plus the part of the sail swinging high up the mast, as a triangle) and of
  its linear momentum (force at the gooseneck); torques of the air on the swinging boom are added back. Resting on the
  sheet nothing changes. Physics, nothing fitted; masses and sheet bounce as before (estimates). Before, the reaction
  was skipped whenever the wing model was on. Tack comparison 65.2 %, 3/5, unchanged; graded flat-water tack exit /
  entry speed 0.70 (0.71 with the switch off), course change 96° (98°), speed 10 s after the turn 3.35 kn (3.80);
  two runs with it on gave the same flat-water numbers. In waves (ungraded) the runs differ a lot between repeats with
  the switch off as well; the second wave case went backwards in both runs with it on and in neither of two with it off.
  Speed 95.5 %, 17/17, every leg within 0.01 kn. Not repeated: hydrostatics, sail aerodynamics, hydrodynamics (held or
  steady boom, expected unchanged), tack test, speed variants, probes, capsize drill. No gybe test exists.
- 2026-12-05 Wind drag on hull, mast and sailor checked against Day (2017) section 2.5 (`docs/sail-model.md` section 6;
  no model change, no test run). The code matches Day term for term and a hand calculation reproduces the speed test's
  logged drag. Day's prediction carries the same drag in uniform wind, so it is not the cause of the gap to Day; it may
  be part of the gap to the measured upwind points. Weakest parts: the hull topsides (half the drag; ORC's |sin β| blend,
  all of it along the wind, where a cross-flow estimate gives about half as much along the boat), and a sailor taken
  from standing people with constant area when hiked.
- 2026-12-05 New switch **Hull Cross Flow** (`Windage`, off; diagnostic) and a speed variant with it: the topsides'
  front area meets the wind along the hull and the side area the wind across it, each pushing its own way (cross-flow
  principle, not measured). Speed variants rerun (447 s, wind the same at every height; first run since the gradient
  was removed): cross flow +0.16 kn at 9 kn upwind (4.77; Day 4.90, measured 4.88), -0.04 at 9 kn 150°, +0.45 at 15 kn
  upwind (5.49; Day 5.25). No wind drag at all +0.60 / -0.08 / +1.20. Depowering with the sheet alone is now -0.28 kn
  at 15 kn (was 0.00). Default model unchanged; graded tests not rerun.
- 2026-12-05 Sail lift bends over to its maximum instead of stopping dead at it (`SailWing.liftKnee` = 2, chosen; 0 =
  the hard cap, with its old fitted values in the tooltip; `docs/sail-model.md` section 2). With the hard cap the side
  force close-hauled hardly changed between sheet 0 and 20° and then collapsed in the last few degrees before the luff,
  so the sheet barely depowered. Now, at 32° apparent wind, side force falls 1.35 -> 1.04 -> 0.94 at sheet 0 / 16 /
  20° while drive stays 0.54 -> 0.50 -> 0.45. Refit to the ORC table (fitted): CLmax 1.67 (was 1.47), loss 0.0105 per
  degree (0.0082), stall 20° (14°), width 45° (50°), CDv 0.032 (0.042); upwind fit error 0.14 (0.46), tunnel 22/22.
  The refit range of the loss was widened to 0.016 (the best fits sat at the old limit 0.010). Results: sail
  aerodynamics 96.0 %, 52/52, tunnel 93.4 % (was 95.9 %, 93.8 %); offline copy within 0.007 of Unity. Speed 95.4 %,
  17/17 (95.5 %); legs within 0.12 kn, the automatic sailor now trims 1 to 2° tighter upwind. Tack comparison 65.1 %,
  2/5 (65.2 %, 3/5), run together with the two test-sailor changes below: largest heel after the flat-water tack 11°
  (32°), no flat-water or second wave case went backwards, weather helm before the tack 3.2° (4.1°), but exit / entry
  speed 0.67 (0.70) and the course change 89° (96°; study 80°). The second flat-water case (rudder 30°, ungraded)
  turned 109°. The sail-only change was not run on its own.
- 2026-12-05 Test sailors: the automatic sailor (`BoatControls.crossOnTack`, on) moves its weight to the new windward
  side when the wind crosses the bow instead of hiking out on the old side until the heel builds; the tack
  comparison's sailor crosses at 1.8 per second (`TackTest.hikeRate`, was 0.7, chosen). Before, the boat lay over 25 to
  32° after the tack while the sailor was still crossing. Results are in the entry above. Not repeated: hydrostatics,
  hydrodynamics, tack test (7), speed variants (8), probes.
- 2026-12-07 Tried, not kept: the tack comparison's sailor looking 0.7 s ahead coming out of the turn (the whole time
  the rudder takes to come back; 0.35 s kept), to stop the shell-inertia boat overshooting. Run once: 65.1 -> 58.3 %,
  2/5; the graded 42° tack ends its turn at head to wind (furthest 2° past it, was 22°), yet the course still changes
  107° (89°) and exit / entry speed falls 0.67 -> 0.49. So the overshoot is not the sailor straightening too late. No
  code or model change. Prompted by a generic sailing-sim checklist; the rest of it was already covered
  (`docs/test-suite.md`, tack comparison).
- 2026-12-07 Controls: the keyboard rudder goes to 35° either side (`BoatControls.maxRudderAngle`, was 60°, chosen;
  35° is also `FoilForces.rudderAngle`'s own range). Six logged hand tacks (3 at 16 kn, 3 at 13 kn, 4 went backwards)
  showed the rudder at 50 to 60° near head to wind giving 0 to 43 N·m of turning moment, often less than the
  centreboard's 74 to 84 N·m, while braking; one tack at 16 kn stuck 8.7 s head to wind with the sail two-thirds full.
  Checked by hand once (7.9 kn): through the wind, no going backwards, rudder 35°. Tests and probes are unaffected
  (they drive the rudder themselves).
- 2026-12-07 Diagnostic: `HandTackLogger` splits the yaw moment of rig and hull buoyancy into rig, the sail force alone,
  mass model and hull buoyancy (its sideways water force), using two new force taps (`HelmTapAfterRig` -120,
  `HelmTapAfterMass` -60). A log with other columns is renamed `hand_tacks_before_<time>.csv`. Four hand tacks at 16 kn
  (sheet fully in): the rig's moment is the sail's; the turn is resisted at head to wind by the sail refilling with the
  boom on the centreline and turning the bow back up while the boat has no speed, not by the hull. No model change; no
  tests run (the logger is off during tests).
- 2026-12-07 Backing the sail: the sailor can push the boom out by hand (keys J / L, `BoomRig.pushToDeg`, a torque on
  the boom of at most 200 N·m, assumed; stiffness and damping chosen). Boat Controls eases the sheet to 60° (chosen) while
  pushing. The push is internal (boat takes it back through the boom's swing). Hands off it adds exactly zero, so tests
  and probes are unchanged; none were rerun. Tried once at 16 kn in irons: the bow went through the wind in about 4 s
  at up to 26°/s, the boat went backwards to 4.9 kn and capsized after letting go (`docs/test-suite.md`). The hand-tack
  log gains `boom_push_Nm`.
- 2026-12-07 Controls, tried and reverted the same day: the auto-sailor hiking for the heel predicted 0.6 s ahead, then
  also following its aim 2.5 times as fast. In short traces at 14 kn it moved with the heel instead of 0.2 to 0.5 s after
  it, but the author found the rocking far worse when sailing, so the auto-sailor is back to its earlier controller
  (0.04 per degree of heel and 0.015 per °/s of roll rate, crossing at a tack 6° past the wind). Also tried: averaging
  the heel over 0.8 s and slowing the sailor's aim; both capsized the boat. On a slow reach with the sheet eased to 75°
  the sail empties and refills every 2.5 s and the boat rocks and capsizes even with the sailor held still.
- 2026-12-07 Diagnostic: the held-boat forces gain E, turning: the boat held at 0.3 to 2.5 m/s and turned at 5 to
  30°/s, its turning moment split by part. The turn's sideways flow reaches the foils as it should (rudder flow angle
  within 15 % of the geometry); the rudder and board damp a turn hard at speed (2200 N·m·s at 2.5 m/s, 290 at 0.3 m/s);
  the hull alone gives 16 N·m·s, against about 470 from Clarke's ship formula (an estimate). No model change.
  `HullHydrodynamics.YawAddedInertia` is now public.
- 2026-12-07 Benchmark change: the hull resists turning (`HullHydrodynamics.hullYawDamping`, off = before):
  N = −N_r × yaw rate, N_r after Clarke, Gedling and Hine (1983), a regression of ships' hulls extrapolated to this
  hull's B/T of 12 (theirs 2 to 4), from the measured floating draft, waterline beam and length; 271 N·m·s at 2.5 m/s,
  growing with speed. Held turning, 2.5 m/s, 15°/s: total 575 → 646 N·m; foils off 4 → 75 N·m. Tack comparison 65.8 %
  (3/5) → 53.5 % (2/5): the graded 42° tack turns at up to 39°/s (was 45), reaches the new course in 3.0 s (was 1.9)
  and leaves at 0.40 of its entry speed (was 0.68). Speed 95.3 → 95.2 % (17/17). Hydrostatics, sail aerodynamics and
  hydrodynamics not rerun (calm and held cases; the hydrodynamics test has no turning).
- 2026-12-07 Benchmark change: turning terms of the added mass (`AddedMass.turningTerms`, off = before; Kirchhoff's
  equations, theory): the water the hull and foils drag sideways turns with the boat instead of being swung round the
  turn like extra boat, and its sideways momentum is handed into surge. Heave added mass held to the water surface and
  the Munk moment are left out of it (`docs/hydrodynamics.md`). Tack comparison 53.5 % -> 56.1 % (2/5): exit / entry
  0.40 -> 0.47, lowest forward speed 0.40 -> 0.59 kn, the board's share of the speed lost in the first 1.5 s 1.26 -> 1.00 kn.
- 2026-12-07 Benchmark change: the sailor's wind drag takes the sailor as facing across the boat (`Windage.sailorFacesAcross`,
  off = before; assumed, Day gives the areas but not the direction): 0.30 m² from ahead (was 0.51), 0.51 m² from abeam
  (was 0.30), the same at 30° off the bow. Tack comparison 56.1 -> 57.5 % (2/5): exit / entry 0.47 -> 0.50, lowest
  forward 0.59 -> 0.85 kn. With both changes: speed 95.2 -> 95.3 % (17/17, legs within 0.02 kn), hydrodynamics 97.1 %
  (11/11, unchanged). Hydrostatics and sail aerodynamics not rerun (the boat is at rest or held there).
- 2026-12-07 Benchmark change: the intermittent hydrostatics failure (displaced volume +2.6 to +2.8 %, 83 to 85 %) found:
  the static stage did not stop the boat, so a drift left from the scene start (about 0.5 kn, which barely decays below
  2 kn) brought the hull's low-speed squat force (-43 N). The stage now starts with the boat stopped and the report shows
  the drift. Model: below 2 kn the squat force grows with speed² (Bernoulli; was a straight line from 0 to the tank's
  2 kn value, -161 N), so 0.5 kn gives about -10 N instead of -40. Hydrostatics 88.7 % (59/67, the baseline; drift
  0.00 kn, hull hydrodynamics 0 N at rest). Tack comparison 57.7 % (graded tack unchanged). Speed, sail aerodynamics and
  hydrodynamics not rerun (the change acts only between 0.2 and 4 km/h).
- 2026-12-07 Benchmark change: second hull-lines fit (`Hull1` in `Blender/ILCA7.blend` and
  `Assets/Graphics/Models/ILCA7.fbx`; the hull before it in `Blender/backup/ILCA7_before_hull_lines_2026-12-07b.*`).
  Seven smooth shape strengths (fitted) against every hull-shape check of the hydrostatics test, computed offline by
  cutting the mesh at the water plane exactly as the test does (reproduces Unity to 3 to 4 decimals), plus the trim at
  rest and, in a second round, the hull's restoring moment at 7.5° heel (the first round narrowed the bilge and pushed it
  from 176 to 167 N·m, limit 170; offline reads it 2 to 3 % high, so it is scaled by 0.968). Shape: bow end of the
  waterline 30 % finer and stern end 19 % fuller (fading out over 25 cm of topside), forefoot 3.0 cm deeper, bilge 5 %
  narrower at mid-depth, midship waterline 1.2 % narrower, mid bottom 4 mm deeper, aft bottom 4 mm higher; largest vertex
  move 5.0 cm, deck, rig and foils unchanged. Two strengths stopped at their bounds (bow end, forefoot; bounds chosen).
  Results: hydrostatics 92.5 %, 67/67 (88.7 %, 59/67): Laser hull form 45/45 (38/45; the 170 L draught, the bow-down rows'
  wetted area, draught and wetted change, and the stern-down centre of flotation now pass), Real Laser 11/11 (restoring
  moment 171 N·m), physics laws 11/11 (floats 0.72° bow up against the transom-touching 0.25°: 0.47° off, limit 0.5°).
  Margins are thin (Cp 0.563, Cm 0.722, heel moment and trim all near 0.95 of their limits). Hydrodynamics 97.3 %, 11/11
  (97.1 %); speed 95.3 %, 17/17, legs within 0.01 kn (resistance comes from the tank tables, not the mesh); sail
  aerodynamics 96.0 %, 52/52, unchanged; tack comparison 57.5 %, 2/5 (57.7 %). Calibration, not validation: the checks
  are the data the shape was fitted to. Scripts, fit log and before / after pictures in
  `Blender/archive/hull_lines_2026-12-07b/`. Not repeated: speed variants, tack test, probes, held-boat forces.
- 2026-12-07 Diagnostic, no model change: the tack comparison's large course change (113° reaction off, 167° on; study
  80°) is not the test sailor overshooting. It is course over ground; the bow peaks at 44 to 45° off the wind (aim 40°).
  The boat nearly stops head to wind and slides sideways with the centreboard stalled (leeway 23 to 35° off, 58 to 100°
  on at the window's end); with the reaction on the sailor's crossing already pushes it 35 to 62° sideways in the turn.
  The entry below that says "swings further past the new course" is wrong in that sense. One run with the reaction on
  (51.0 %, same as before); outputs not kept (`docs/test-suite.md`).
- 2026-12-07 The sailor's body has a top speed (`SailorPose.hikeMaxSpeed`, 2 = across in 1 s, assumed: no measured
  crossing time found; 0 = no limit as before). Test sailors made gentler so they can sail with Sailor Reaction
  (`BoatMassModel.sailorReaction`, still off by default). Speed test: hike 0.015 per degree of heel (was 0.04), against
  the roll rate 0.005 per °/s (none before), at most 1.8 per second (unlimited before); tack tests after the turn the
  same, balancing in the turn 0.03 / 0.01 (was 0.08 / 0.03), hike reset to 0.8 on the new side when the turn ends (0.2);
  all chosen. Why: with the reaction on, the sailor throwing their weight out first rolls the boat the other way and
  pushes it sideways, and the old sailors, whose weight was stiffer than the hull's own righting, pumped the roll (speed
  test 78.6 %, death roll at 150°: 85° of heel). Results, reaction off (default): speed 95.3 % (17/17, unchanged), tack
  comparison 56.0 %, 2/5 (57.5 %), 4/4 tacks clean. Reaction on: speed 95.4 % (17/17), tack comparison 51.0 %, 2/5,
  3/4 clean, exit / entry 0.32 (off 0.51): the boat swings further past the new course (167°, off 113°). Two stiffer
  tack sailors with the reaction on read 76.6 % and 84.8 % but knocked the boat down after the tack, so the tack
  comparison grade depends on the test sailor as much as on the boat (`docs/test-suite.md`). Not repeated:
  hydrostatics, sail aero, hydrodynamics (sailor held still), tack test, probes.
- 2026-12-07 Tried, not kept: a roll tack for the tack comparison's test sailor (ungraded case). Best version
  (sheet eased for heel) exit / entry 0.59 (0.50) and lowest 0.53 m/s (0.28), but 40° of heel on the new side and slow
  afterwards; with the sheet held the boat rolled over to 86° and 54°. The test sailor crosses too slowly (hike rate 1.8
  per second, chosen) for a roll tack (`docs/test-suite.md`). Also checked: all the tack's force impulses add to the
  change of momentum within 2 %, so no speed is lost outside the named forces. Outputs not kept; code reverted.
- 2026-12-07 Diagnostic, no model change: where the graded tack loses speed (`docs/test-suite.md`). New `TackTest`
  switches with neutral defaults: `exitEase` (sheet eased past the held angle after head to wind, 12°, chosen, as before)
  and `windDragInTurn` (on, as before). One-off runs: sheet not eased: exit / entry 0.50 -> 0.52; no wind drag during
  the turn (a bracket): 0.69, mean 0.66 -> 0.78, course change 106 -> 84° (study 80°). Wind drag (about 52 N head to
  wind) and the centreboard each cost about 1 kn up to head to wind; the tack report's "other" holds the wind drag.
  The test sailor does not roll tack. Outputs of the variant runs not kept; graded results unchanged (57.5 %).
- 2026-12-07 Diagnostic, no model change: new acceleration probe (`AccelProbe`, menu or `run_accel.flag`,
  `docs/test-suite.md`), prompted by hand tacks that stay slow after the turn. Close-hauled from 1 kn at 45° the boat
  is back to 80 % of its 5.3 kn in 7.1 s; from 0.5 kn at 25° it takes 10.3 s, sliding sideways at 49° of leeway while it
  bears away (board stalled; board and rudder drag 125 N against 100 N of sail drive). Sail luffing, foil stall angle
  18° and easing the sheet each change it by at most 0.7 s, so none of them is the cause. Not repeated: graded tests (no
  model change).
- 2026-12-07 The gyroscopic term −ω×Iω of Euler's equations, which Unity's Rigidbody leaves out, is added in the
  AddedMass solve (`AddedMass.gyroscopic`, off = before; theory). Tack comparison 57.5 -> 57.7 % (2/5; the graded tack
  unchanged within 0.01), hydrodynamics 97.1 % (11/11, unchanged). Speed, hydrostatics and sail aerodynamics not rerun
  (steady or held; the term is at most 16.5 N·m in the tack).
- 2026-12-07 Diagnostic, no model change: `RigidbodyCheck` (added by `AddedMass`) compares each step's change of
  velocity, spin and kinetic energy with the forces the scripts applied. Tack comparison run: Unity adds 0.000 N,
  0.000 N·m and 0.000 W of its own, turning included; it leaves out the gyroscopic term −ω×Iω (mean 0.8 N·m, at most
  16.5 N·m in yaw). Tack comparison unchanged at 57.5 %.
- 2026-12-07 Diagnostic, no model change: hand tacks at 17 to 18 kn read from `hand_tacks.csv` (`docs/test-suite.md`);
  the loss after head to wind is the boat crabbing with the sheet in at low speed. Checked in Play that Unity keeps the
  centre of mass's velocity when `centerOfMass` moves (momentum conserved). `docs/physics-overview.md` cut to one line
  per item.
- 2026-12-07 New `docs/physics-overview.md`: every implemented piece of physics in one or two lines, with its switch.
- 2026-12-07 Benchmark change: the trim-at-rest check ("Floats level in flat water: pitch", target 0° of the hull mesh's
  axes) now targets Day and Nixon's (2014) level trim, the attitude where the transom just touches the water (their
  definition, chosen from sailing experience; no measured trim at rest exists), found on the hull at this boat's displaced
  volume. The transom point is the lowest centreline vertex where the bottom turns up into the raked transom; that rounded
  corner spans about 2.5 cm of height, so the target is uncertain by about ±0.5°. Result: target +0.25° bow up, the boat
  floats at +0.78° (transom 1.6 cm under), error 0.54°, still outside the 0.5° limit (was 0.78° from 0°). Hydrostatics
  88.6 %, 59/67 (88.4 %). The masses were checked first and not changed: the boat without sailor sits at Day's (2017)
  swing-test landmark, the forward end of the cockpit (`docs/test-suite.md`). Only hydrostatics was rerun.
- 2026-12-07 Benchmark change: new hull lines below the waterline (`Hull1` in `Blender/ILCA7.blend` and
  `Assets/Graphics/Models/ILCA7.fbx`; the earlier files in `Blender/backup/`). Ends finer at the waterline (bow 16 %, stern
  30 % narrower at the very ends, fading out over 25 cm of topside), bilges fuller (up to 11 % wider at mid-depth), bottom
  lifted up to 3 cm aft, midship waterline 2.7 % wider. Fitted to Day (2017) Table 2 at 162.9 L, level trim (five
  parameters, script in `Blender/archive/hull_lines_2026-12-07/`); deck, rig and foils unchanged (checked vertex by
  vertex). Results: hydrostatics 88.4 %, 59/67 (86.6 %, 57/67): Real Laser 11/11 (6/11), Laser hull form 38/45 (40/45),
  physics laws 10/11 (11/11: floats 0.78° bow up, limit 0.5°; the centre of mass was not moved). Sail aerodynamics 96.0 %,
  52/52, unchanged; hydrodynamics 97.1 %, 11/11 (97.2 %); speed 95.3 %, 17/17, every leg within 0.01 kn (the friction
  does not follow the mesh's smaller wetted area); tack comparison 65.8 %, 3/5 (65.1 %, 2/5). Not repeated: speed
  variants, tack test, probes, held-boat forces. New `HandTackLogger` (added by Boat Controls; records tacks sailed by
  hand, `docs/test-suite.md`); checked once by hand.
- 2026-12-07 Foils going astern (`FoilForces.asternFlow`, on; off = before): with water from behind the centre of
  pressure moves to a quarter chord from the trailing edge (0.5 wet mean chord aft; thin-aerofoil theory, not fitted) and
  the centreboard's wake no longer reaches the rudder. Tack comparison 65.1 %, 2/5, unchanged (flat cases identical).
  Tack test (16 kn, ungraded) on and off: 9/9 clean both times, flat tacks within 0.01 kn, wave cases differ as they do
  between runs. Prompted by a hand tack at 16 kn stuck in irons; this is not its cause (likely the sheet held in and the
  60° keyboard rudder, `docs/test-suite.md`, tack comparison). Hydrostatics now splits the vertical force at rest by
  script (two new taps, `HelmTapAfterRig`, `HelmTapAfterMass`): buoyancy 1638 N, every other script 0; two runs 86.6 %,
  57/67, displaced volume 0.0 % (the 83.0 % failure did not recur). Not repeated: sail aerodynamics, hydrodynamics,
  speed, speed variants, probes.
- 2026-12-08 Benchmark change: one automatic sailor (`Controls/AutoSailor.cs`) replaces the five copies in `SpeedTest`,
  `TackTest`, `AccelProbe`, `HelmProbe` and Boat Controls' auto-trim, whose gains had drifted apart (the acceleration
  probe said "as the tack test after its turn" but still used that sailor's old 0.08 / 0.03 gains). Steering, hiking,
  depowering (Day's order) and the leeward heel are shared; gains are chosen, named (`HikeGains.Gentle`: 0.015 per
  degree, 0.005 per °/s, 0.02 built-up, 1.8 per s) and shown per test in `docs/test-suite.md`. The helm probe keeps its
  stiff sailor (it only holds a set heel); Boat Controls keeps its own hiking. Switch `TackTest > Stiff Approach` (off)
  restores the tack tests' earlier sailor before the turn. Runs: with the switch on every grade repeats the baseline
  (hydrostatics 92.5 % 67/67, sail aerodynamics 96.0 % 52/52, hydrodynamics 97.3 % 11/11, speed 95.3 % 17/17 with the
  same speeds, tack comparison 56.0 % 2/5, graded tack identical). With it off (now): **tack comparison 49.4 %, 1/5**:
  the gentle sailor sits the boat flat (heel -0.5°, was +2.4°) and the approach falls into the slow, high state
  (3.5 kn at 33.6° off the wind, was 4.1 kn at 35.3°); entry 1.82 m/s (2.15), exit / entry 0.43 (0.51), course change
  133° (113°), helm 3.38° (3.20). Acceleration probe: 80 % of speed after 8.7 s from 1 kn at 45° (7.1) and 11.1 s from
  0.5 kn at 25° (10.3); settled speed unchanged. No model physics changed. Not repeated: tack test, speed variants,
  helm probe (its sailor is unchanged), held-boat forces, sailing probe.
- 2026-12-08 Rudder stall limit for hand steering (`BoatControls > Rudder Stall Limit`, on; author's request): the
  rudder is kept within its blade's stall, the first peak of its own lift curve at its wet aspect ratio (about 16°;
  theory), for the flow it met last step (speed, leeway, yaw rate, the board's wake), so the limit moves with speed and
  turn instead of being set per speed; 10° each side is always allowed (`Rudder Min Reach`, chosen). The HUD shows it.
  New `FoilForces.RudderStallRange`, also used by two new acceleration probe cases (stall limit): from 1 kn 80 % of
  the speed after 8.6 s (9.1 s without), from 0.5 kn at 25° 10.7 s (11.1). Graded tests set the rudder themselves and
  are unchanged; not rerun. New `docs/design-principles.md`: the author's aims (general physics that extrapolates to
  boats with no tank data, forces per face of a simple hull with one velocity per face, fitted models kept as
  switches), linked from `CLAUDE.md`, the docs and the model-change skill.
- 2026-12-08 Tried, not kept (switch `HullFaceForces > Dry Transom`, off; rerun with it off: hydrodynamics 84.8 %): the
  hollow behind a dry transom as sources behind it (bottom rising as T cos(k₀s) over πU²/(2g), theory; at most one
  hull length, and dry from a depth Froude number of 2.5 to 4.5, chosen), a wet transom closing the sheet at low speed.
  Alone 84.5 % (9/11); with Trim Feedback 69.6 % (8/11): the bow-up moment grows with trim at 4 to 5 kn and the hull
  trims itself up. The start-up calculation is about twice as fast (phases turned step by step instead of sine and
  cosine per cell). Not run: speed, tack comparison (default unchanged).
- 2026-12-08 Tried, not kept (switches off, results unchanged: hydrodynamics 84.8 %, rerun): thin-ship tables at
  trims −1 to 4.5° read at the boat's own trim (`HullFaceForces > Trim Feedback`), with the source sheet closed at the
  transom (`ThinShipHull` closeEnds). Hydrodynamics fell to 69.4 % (8/11; tow +40 to +190 %): the trimmed hull wets
  its wide transom, which thin-ship theory overstates. Open transom: 2 kn tow 2.7 times the tank's.
- 2026-12-08 Benchmark change: the author's simplified hull (`Graphics/Models/ILCA7simplifiedhull.fbx`, 604 triangles,
  mirrored in its file) is the physics hull: buoyancy and the general hull model use it, the visual `Hull1` stays for
  the picture and the mass model. New menu Tools > Boat > Physics Hull (`Boat/Editor/PhysicsHullSetup.cs`) switches
  between the two and saves the scene; the FBX is imported readable. Fix found on the way: `HullBuoyancy` took the bow
  from the sign of the mesh's long axis, which the formula does not fix; with the simplified mesh the boat was stern
  first (sail aerodynamics 46.1 %, hydrostatics measured from the stern). The bow is now the boat object's +z. Results
  with the simplified hull: hydrostatics 91.9 % (64/67; Cp 0.58, Cm 0.69, heel moment 170 N·m just outside), sail
  aerodynamics 95.8 % (52/52), hydrodynamics 84.8 % (9/11), speed 94.5 % (16/17), tack comparison 66.0 % (3/5). Not
  repeated: tack test, speed variants, probes, the visual hull after the bow fix (its axis already pointed forward).
- 2026-12-08 Benchmark change: the General hull model is the default (`SimulationSettings > Hull Model`, author's
  choice); Tank stays for comparison. Run All with it: hydrostatics 92.5 % (67/67) and sail aerodynamics 96.0 % (52/52),
  as with Tank; hydrodynamics 84.2 % (9/11). Speed 94.0 % (15/17) and tack comparison 65.7 % (2/5) from the runs below
  (same code). Not repeated with it: tack test, speed variants, held-boat forces, helm probe, acceleration and sailing
  probes; their recorded results are of the Tank hull.
- 2026-12-08 General hull model: sinkage and trim from thin-ship theory (`HullFaceForces > Wave Trim`, on;
  `Water/ThinShipHull.cs`, was `MichellResistance.cs`). The same centre-plane sources as Michell's integral give the
  pressure on the wet hull, double-body part plus free-surface part, as a vertical force and bow-up moment against
  speed (theory, nothing fitted). Check: its drag has Michell's sign and size. With the general hull: hydrodynamics
  84.2 % (9/11; was 78.5 %; tow −12 to +3 %, bow up 1° early at 5 to 7 kn, sinks 1.9 cm at 5 kn), speed 94.0 % (15/17;
  was 91.0 %; tank model 95.3 %), tack comparison 65.7 % (2/5; course change 88°). Default stays Tank, unchanged. Not
  run with it: hydrostatics, sail aerodynamics, held-boat forces, helm probe, tack test, probes.
- 2026-12-08 General hull model, a switch (`SimulationSettings > Hull Model`, default Tank = unchanged): the hull's
  moving-water forces from the hull mesh alone, for any hull (`Water/HullFaceForces.cs`, `Water/MichellResistance.cs`;
  `docs/hydrodynamics.md` section 7). Per-face friction (ITTC 1957), per-face cross-flow push and suction (push 1 theory,
  suction 0.5 chosen), Michell wave-making from the mesh, slender-body side force; slender-body vertical lift written
  but off (destabilising in pitch). Replaces, when on: tank resistance, planing, hull as a wing with Day's Munk moment,
  Clarke turning resistance, column cross-flow drag. Nothing fitted to the Laser; with it on: hydrodynamics 78.5 % (9/11;
  tow +12 / +35 / +4 % at 2 / 5 / 9 kn, trim too flat at speed), speed 91.0 % (13/17; 79.2 % with the vertical lift on,
  which dived the bow at 15 to 18 kn), tack comparison 64.7 % (2/5; exit / entry 0.70, course change 93°). Reports in
  `TestResults/archive/*_general_2026-12-08.txt`. Not run with it: hydrostatics (unchanged forces at rest), sail
  aerodynamics, held-boat forces, helm probe, tack test, probes.
- 2026-12-08 `TackTest > Stiff Approach` on by default (author's choice, after the comparison above): the tack tests'
  sailor hikes stiffly before the turn and gently after it, as before today. Tack comparison back to 56.0 %, 2/5 (the run
  above with the switch on). Nothing rerun; the acceleration probe keeps the gentle sailor.
- 2026-12-09 Weather helm at low speed, investigation only (no model or test change; `results-log.md`, "Weather
  helm at low speed"). Steady helm in the speed test is small at every wind (0.6 to 1.7°). The excess is in slow,
  sliding states: from the acceleration probe's series, the centreboard's downwash still turns the rudder's flow by 6 to
  7° at 1 to 3 kn, where the board is stalled (28 to 54°) and its wake passes 1 to 4 m to leeward of the rudder; and the
  foils stall at 14° of geometric attack (chosen), which lifting-line theory puts near 20 to 27° for aspect ratio 3.
  Nothing rerun.
- 2026-12-09 Foils, two switches in `FoilForces` (both on; `hydrodynamics.md` section 6): **Downwash Geometry**, the
  board's downwash on the rudder × s² / (s² + z²), z = the rudder's distance from the board's wake along the board's
  lift, s = the board's wet span (theory, a vortex pair); **Section Stall**, the foils stall where their lift reaches
  the section's maximum, `sectionMaxLift` 1.1 (assumed): 16.7° board, 17.2° part-wet rudder, 14.2° whole rudder (was 14°
  for all). Tack comparison 66.0 % (3/5) -> **85.6 % (5/5)** (stall only 84.4 %, downwash only 66.5 %); speed test
  94.5 % (16/17, same, legs within 0.01 kn); hydrodynamics 84.8 % (9/11, same); acceleration probe from 1 kn 80 % after
  8.2 s (9.1). `HelmProbe`'s rudder stall moment and `AccelProbe`'s fixed-stall cases follow the switch. Not run:
  hydrostatics, sail aerodynamics, helm probe, held-boat forces, tack test, speed variants.
- 2026-12-09 General hull: heel no longer tips the thin-ship sinkage force and trim moment (`HullFaceForces > Wave Trim
  Level`, on; theory: each cross-section's pressure acts along the water's normal whatever the heel, while trim adds
  lift × tan(trim) along the hull, so trim still tips them). Before, the bow-up moment's part M sin(heel) turned a
  heeled boat's bow away from the wind (−230 N·m at 12° of heel). Helm probe (14 kn): helm at 12° of heel −0.3° →
  4.3°, flat 2.1° → 3.1°, 70° at 22° of heel −0.4° → 5.9°. Hydrodynamics 84.8 % (9/11, flat tows exact repeats);
  speed 94.5 → 93.8 % (16/17; heeled upwind legs 0.07 to 0.19 kn slower, upright legs unchanged); tack comparison
  85.6 → 85.4 % (5/5). A fully level version (trim removed too) was tried and dropped: tow +35 % at 5 kn. Not run:
  hydrostatics, sail aerodynamics, helm sweeps, acceleration probe, held-boat forces, tack test, speed variants.
- 2026-12-09 Seabed and shallow water (`docs/seabed.md`). New `Seabed` reads a Unity Terrain into a depth grid
  (switch: the component; off or absent = open sea, bit for bit as before). Over it each wave keeps its open-sea
  wavelength and direction but, from linear wave theory, grows by the shoaling factor √(cg₀/cg), swings coth(kh) times
  further to and fro, and the sea's significant height is capped at 0.6 × depth (Thornton and Guza's surf-zone value,
  measured on real beaches, used as a cap; `GerstnerWaveController > Depth Effects`, `Breaking Ratio`). One table of
  factors (64 depths) drives both the drawn water and the sampling the hull and foils feel. The shader tints shallow
  water and foams the surf. No refraction, diffraction or reflection. New `SeabedContact` (order −20, added by
  `HullBuoyancy`): hull and foil faces pushed out of the bottom, stiffness 10⁵ N/m² per m and damping 3000 N/m² per
  m/s (chosen, about 100 × softer than sand so the step stays stable), friction 0.4 (assumed). HUD shows the depth and
  AGROUND near a seabed. `Tools > Boat > Seabed > Create Sample Seabed`: a made-up island and sand bank north of the
  start (z ≥ 150 m), now in `SampleScene`. The test suite switches the Seabed off while it runs. Run All unchanged:
  hydrostatics 91.9 % (64/67), sail aerodynamics 95.8 % (52/52, tunnel 93.1 %), hydrodynamics 84.8 % (9/11; head-sea
  push lowest 3.38 → 3.42 kn, run-to-run noise of that case). Grounding checked by eye only (0.75 m of water, board
  down: 2 → 0.3 kn in about 5 s, steady). Not run: speed, tack, tack comparison, speed variants, probes.
- 2026-12-09 Wave refraction over the seabed (`docs/seabed.md`, switch `GerstnerWaveController > Refraction`, on). New
  `WaveRefraction` solves each wave's phase over a grid on the terrain (eikonal |∇S| = k(h), fast marching, worker
  thread): in shallow water the crests close up to the dispersion-relation wavelength, turn to face the shallows and
  wrap round the island; ray spreading and focusing scale the height by Kr = √(b₀/b) (theory), cut at 2.5 at a focus and
  smoothed over two cells (both chosen). The shader and the hull's sampling read the same fields (texture array). The
  breaking cap now sees the sea's energy-weighted Kr. Checked offline against a straight beach (theory): wavenumber
  within 0.5 % (2.6 % at 1.4 m), direction within 0.5° of Snell's law, Kr within 2 %. In Play the boat sailed in 3.6 m
  off the island with no errors; wave heights are not compared with any measurement. Not modelled: diffraction,
  reflection, crossing seas in the lee. Run All (Seabed switched off by the suite): hydrostatics 91.9 % (64/67), sail
  aerodynamics 95.8 % (52/52, tunnel 93.1 → 93.0 %), hydrodynamics 84.8 % (9/11), unchanged. Not run: speed, tack, tack
  comparison, speed variants, probes.
- 2026-12-09 Surf drawing (look only, no physics change): surf foam now forms white rollers on the tops of the larger
  breaking waves (surface above about half the local significant amplitude) instead of covering the whole surf zone;
  the trail-foam map uses the same shoaled, refracted waves as the drawn water and injects foam at the rollers (shared
  `Graphics/GerstnerShallow.hlsl`). Shallow tint depth 3 → 1.5 m (chosen). Checked by eye at 17 kn off the sample
  beach. Tests not rerun (shader and look settings only; the suite runs with the Seabed off).
- 2026-12-09 Surf foam switched off for now (author's choice, the look is not right yet): new `Seabed > Draw Surf`, off.
  The waves still shoal, refract and lose height to breaking; only the white surf is not drawn. Look only.
- 2026-12-09 Shore chop: in the shallows the short waves (under 1.5 m long fully, fading out at 3 m; chosen) keep
  their open-sea height whatever breaking, the depth cap and an island's shadow do to the swell, so the sea is never
  flat up to the waterline (basis: the wind regrows chop within a few metres; used as a rule, not modelled).
  `GerstnerWaveController > Shore Chop` (1; 0 = as before) and `Shore Chop Wavelength`. Same rule for the drawn water
  and the hull's sampling. Checked by eye in 1 m of water at 7.9 kn. Tests not rerun: the suite runs with the Seabed off,
  where nothing changes.
- 2026-12-09 Shallow-water tint darker: `Seabed > Shallow Color` (0.25, 0.62, 0.58) → (0.10, 0.36, 0.38) (chosen, look only).
- 2026-12-09 Shallow-water waves removed (author's choice: odd waves ran back off the shoreline). Taken out: shoaling,
  breaking on the depth, refraction (`WaveRefraction`), shore chop and surf foam; `GerstnerWaveController` and the foam
  map shader are back to their state before the seabed, and the water shader keeps only the shallow tint. Kept: the
  Seabed (depth, HUD), grounding (`SeabedContact`), the tint and the sample island. Code in the history. Tests not
  rerun: the wave code is the version the baseline was measured with, and the suite runs with the Seabed off.
- 2026-12-09 Speed-up, no model change (`docs/performance.md`): in Plane mode `HullBuoyancy` no longer samples the
  waves for columns that are out of the water, nor for wet columns whose water velocity nothing uses. It also no longer
  applies the zero column drag force under the General hull model. The forces are the same as before, not just close.
  Hydrodynamics rerun: 84.8 %, 9/11 (same as the baseline); every flat-water value unchanged, the push into an 8 m/s sea
  within its usual run-to-run spread (lowest speed 3.42 → 3.41 kn). Not rerun: hydrostatics, sail aero, speed, tack
  comparison. Time saved (Editor PerfProbe, old against new code): hull step 1.44 → 0.63 ms, main thread 4.05 → 3.50 ms
  per frame; measured with the probe's boat knocked down, so an upright boat saves less.

- 2026-12-09 Speed variants: two new ones move the test sailor along the boat (0.3 m forward upwind in 6 and 9 kn,
  0.45 m aft on the reaches in 12, 15 and 18 kn; chosen distances), and the variants table shows the trim. Fixed: a
  variant that skipped the leg setting a new wind sailed in the previous wind; a leg now sets its wind whenever it
  differs from the last one (the graded speed test runs its legs in order and is unchanged). Results
  (`docs/results-log.md`): forward 0.05 and 0.10 kn slower; aft bow up 1.0 to 1.2° more (planing legs 1.1 to 1.2°
  against the tank's 3°), speed −0.06 to +0.22 kn. No model physics changed; graded tests not rerun (no model change).
- 2026-12-09 New ungraded reference: race leg VMG by wind band from 63 Laser races (Pan and Sun 2022, Heliyon,
  `ReferenceData/pan_sun_2022_race_vmg.csv`, measured GPS, race wind bands only). Compared by hand with the speed test
  of 12:28 (`docs/results-log.md`): upwind −8 % (below 8 kn), −3 to +6 % (8 to 12), −7 % (above 12); downwind 8 to 12 kn
  −22 to −2 %; the strong-wind downwind band (7.8 kn) needs waves and pumping. No model change; no tests rerun.
- 2026-12-10 Speed gap to Day, investigation only (no model or test change; `results-log.md`, "Speed gap to Day: an
  offline force balance"). New `tools/speed_gap_balance.py`: an offline upwind force balance with the sim's own sail,
  wind-drag and foil laws (reproduces the speed test to 0.03 kn at 6 and 9 kn). Found: at Day's speeds the water drag
  matches Day's and the sail pushes about a quarter less; the ORC-fitted sail force is put on 7.06 m² (the luff × foot
  triangle) where the ORC coefficients are per cloth area with the roach (about 8.35 m² from the class sail plan,
  measured; mesh 8.08 m²), and the General hull drags 11 to 16 % more than the tank while sailing upwind. Both corrected
  offline: within about 5 % of Day at 6 to 15 kn. `sail-model.md`: the Flay tunnel comparison mixed the two areas and
  is corrected. No Unity tests run.
- 2026-12-10 Benchmark change: the sail force is put on the sail's cloth area with its roach, 8.35 m² (measured from
  the class sail plan by Simpson's rule; `BoomRig.ClothArea`), not the 7.06 m² luff × foot triangle. Switch: Simulation
  Settings > Sail Area (Cloth; Triangle = before), which sets Boom Rig > Sail Area at Play. The ORC-fitted wing numbers
  are unchanged (ORC's coefficients are on the cloth area); the tunnel-fitted plate is multiplied by 7.06 / 8.35 (new
  `SailWing.tunnelArea`, `Coefficient` takes the area) so its force in newtons stays the tunnel's. The tunnel benchmark
  divides by the tunnel's area. `tools/fit_sail_wing.py` changed the same way (tunnel 22/22, 0.009 from Unity; `--refit`
  could not do better without CLmax at its range limit, so the fit is kept); `tools/speed_gap_balance.py` defaults to
  the cloth area, its heel cap pinned to the 2026-12-09 state. Results (`results-log.md`): sail aerodynamics 95.8 →
  94.6 % (52/52 → 51/52: Test D's 120° drive is now 12 % below ORC per cloth area; tunnel 93.1 % unchanged); speed
  93.8 → 97.3 % (16/17 → 17/17; upwind 6 and 9 kn −13 / −10 % → −3 / −3 %, 12 kn −8 → −7 %, 15 kn −8 → −1 %, downwind
  unchanged; 12 kn beam reach 7.22 → 8.20 kn, 12 % above the measured point; 18 kn reach 10.30 → 11.39 kn);
  hydrodynamics 84.8 % (9/11) unchanged; helm probe weather helm 4.3° unchanged. Tack comparison 85.4 → 64.0 % (5/5 →
  2/5) with the test sailor's trim as before: overpowered after the turn. The tack test's sail is now held flat 0.60
  instead of 0.70 (chosen after seeing that result; the speed test's sailor sets 0.60 at 15 kn): 79.0 % (3/5). Not
  rerun: hydrostatics (no wind), tack test (flag 7), speed variants, other probes. The cloth model's placeholder boom
  torque (wing off) also uses Sail Area.
- 2026-12-10 Tack comparison's test sailor steers by the wind, and a lift lag for the foils (switch, off). Before and
  after the turn the test sailor held a track over the ground and learnt the leeway: when the boat slowed, it slid more,
  the sailor pointed higher to hold the track, the drive fell and the boat slowed again. The approach sat just above that
  spiral; with a lift lag on the foils it fell in (3.92 -> 3.35 kn at the rudder after 16 s, stalled to a stop after 40 s
  from a 4 kn start; steady speeds in the speed test unchanged within 0.03 kn). `TackTest > Steer By Wind` (on; off =
  before): the bow is held 35° off the true wind, Close-Hauled 40° less `Leeway Allowance` 5° (chosen: the leeway the
  approach settled at before). The approach now lasts 24 s (`settle`, was 16 s; steady within 0.01 kn by then). Tack
  comparison 79.0 % (3/5) -> 84.3 % (5/5): exit / entry 0.77 -> 0.81, mean / entry 0.74 -> 0.76, back to 80 % 9.52 ->
  8.58 s, course change 84 -> 76° (study 80), entry 2.04 m/s and helm 3.0° unchanged; all four tacks clean. Kept after
  seeing the result; it grades the test sailor as before. `FoilForces > Lift Lag` (new, off): Wagner's lift lag (Jones'
  two-term fit; lift and drag follow the lagged attack, assumed past stall). With the sailor steering by the wind it
  raised the tack's lowest speed (0.41 -> 0.53 m/s) and the speed 10 s after the turn (2.95 -> 3.43 kn), but the test
  sailor's roll to windward 6 to 8 s after the turn then held the speed under 80 % of entry (84.6 -> 66.6 %), so it is
  off. Research notes behind it (measured tacks, water and air forces in a tack) are summarised in `results-log.md`.
  Not rerun: tack test (flag 7), hydrostatics, sail aero, hydrodynamics, speed variants, probes (none uses Tack Test;
  the lift lag is off).
- 2026-12-10 Dynamic stall on the centreboard and rudder (`FoilForces > Dynamic Stall`, on; off = before): the share of
  separated flow that blends attached lift into the flat plate's lags its steady value by 4 chords travelled (Øye 1991;
  theory), so the stall comes late while the angle grows fast; lift is capped at 2 × the section's 1.1 (assumed). Steady
  lift unchanged. Asked for by the author after the low-speed weather helm. Graded tack, 4.5 to 5.5 s after the rudder
  moves (2.4 to 3.0 kn): rudder −2 to +2° instead of 5 to 11° (the study's sailor stays within about ±5° after the
  turn, measured), board attack 23° instead of 29°, speed 10 s after the turn 2.95 -> 3.73 kn. Tack comparison 84.3 %
  (5/5) -> 77.3 % (3/5): exit / entry 0.81 -> 0.73, mean / entry 0.76 -> 0.74 (outside), back to 80 % 8.58 -> 9.78 s
  (outside), course change 76 -> 79°; the boat is a little slower 4.5 to 6 s after the rudder moves, where the exit
  speed is read. Speed 97.3 % (17/17) unchanged, every leg within 0.01 kn. Not rerun: hydrostatics (no flow), sail aero
  (sail only), hydrodynamics (towed in waves; board within its stall), tack test (flag 7), probes.
- 2026-12-10 The sail's force moves aft as its flow separates (`SailWing > Centre Moves Aft`, on; off = before): with the
  same weight that blends the wing into the plate (20° to 65° of attack), the point goes from Centre Aft (33 % of the
  foot, Day) to a flat plate's centre, 0.25 + 0.25 sin α of the chord (0.75 − 0.25 sin α past 90°; a fit to Fage and
  Johansen's 1927 measurements), never forward. Upwind the sail stays attached, so nothing changes there: the graded
  tack is identical to the step before (the sail's attack stays under 20° after the turn). Running (60 to 70° of attack)
  the force sits at about 48 % of the foot: speed test 97.3 % (17/17), every leg within 0.02 kn, rudder within 0.4°.
  And the tack comparison's test sailor foots after the tack (`TackTest > Foot Deg`, 10°, chosen; 0 = before): steering
  by the wind it bears away by up to 10° below its heading while slower than the entry speed. Why: with dynamic stall
  the rudder no longer lets the boat swing to 46° off the wind after the tack, so at 3 to 4.5 s it sails at 37 to 40°
  with 45 N·s less drive (board drag 28 N·s less, wind 14 N·s more). Tack comparison 77.3 % (3/5) -> 79.0 % (3/5): exit /
  entry 0.73 -> 0.75, mean / entry 0.74 (outside), back to 80 % 9.78 -> 9.48 s (outside), course change 81°, speed 10 s
  after the turn 3.73 -> 4.22 kn. Not rerun: hydrostatics, sail aero (force unchanged, its point not graded there),
  hydrodynamics, helm probe (upwind attack under 20°), tack test (flag 7), probes.

- 2026-12-04 Camera rewritten (`MainCamera`): it now swings round behind the bow (some course over ground, a lead into turns), so it no longer ends up beside or in front of the boat after a tack. The look-ahead is in metres from seconds of travel (2 to 10 m), the distance grows to keep every target on screen, and buoys, start pins and the goal near the boat and ahead are added and faded out automatically. Right mouse drag looks around, scroll zooms. No effect on the physics or tests.

- 2026-12-02 Sail aerodynamics test made repeatable: each steady case starts from a neutral boom and cloth, the boat is placed and checked before the run (and the run stops if it cannot be placed), the tunnel's CFy is measured towards the sail's side, and the standalone test menu items set a flat sea and no wind. Two runs now agree to 0.1 N. Sail aerodynamics 39/49, wind tunnel 16/26 (93.6 %); hydrostatics unchanged at 57/67. Open: the boat goes NaN on the first physics step in some runs (see `docs/performance.md`).

- 2026-12-02 Performance pass at 120 fps (details and numbers in `docs/performance.md`): `PerfProbe` / `PerfMarkers` / `Tools > Boat > Perf > Build Probe Player` for measuring in a fullscreen player; `RigWaterContact` skips water lookups above the highest wave; wave sampling on a packed wave list; sail cloth solver and drawn mesh on Burst (`SailCloth.useBurst`, `SailClothNative`); foam map advanced at `foamUpdateRate` (60 Hz) instead of every frame; HUD text and styles cached. Physics step 4.4 to 1.9 ms, cloth mesh 1.0 to 0.06 ms per frame, no more dropped frames at a 120 fps cap.

- 2026-12-08 Reorganisation, no change to any result (Run All, speed and tack comparison repeated, see above):
  scripts grouped by physics in `Assets/Simulation/` (`Mass/` split into `Boat/` and `Air/`; Rigidbody check and
  helm taps to `Diagnostics/`); three assemblies (`Sailing.Simulation`, `Sailing.Tests`, `Sailing.Editor`); shared
  constants in `Utility/Physical.cs` (water and air density, viscosity, gravity, knot: these were separate Inspector
  fields in up to three scripts, all equal; the test floater used fresh water, now sea water) and folders in
  `Utility/ProjectPaths.cs`. `BuoyancyTests/` became `TestResults/` (54 one-off outputs to `TestResults/archive/`),
  `ReferenceData/` and `tools/`; `reports/` and `research_notes/` moved to `docs/research/`. Docs: `physics-overview.md`
  gives every model its basis and check; `test-suite.md` now says how the tests work and its dated results moved
  unchanged to `results-log.md`; open items from `CLAUDE.md` to `open-questions.md`; `architecture.md` rewritten.
- 2026-12-02 Repository tidy-up: README, `docs/`, `CITATION.cff`; ignore rules for `.DS_Store`, `.idea/`, `*.blend1` and `ResearchMaterial/` (third-party papers stay out of the public repo); one-off Blender scripts moved to `Blender/archive/`; `TEST_SUITE.md` moved to `docs/test-suite.md`; seven loose scripts moved from `Assets/` into `Simulation/Environment` and `Simulation/Utility`, and the test implementations and menus into `Simulation/Tests` (GUIDs unchanged).
- 2026-12-05 Claude Code project skills in `.claude/skills/` (`boat-tests`, `boat-model-change`, `boat-add-test`, `boat-record-change`), with rules in `CLAUDE.md` for using and extending them; background in `reports/Claude skills for sailing sim repo.md`. Run All repeated on the then current code while writing the test skill (344 s): hydrostatics 86.6 % (57/67), sail aerodynamics 96.0 % (53/53, tunnel 93.8 %), hydrodynamics 97.1 % (11/11), all as on 2026-12-04. No model change.
- 2026-12-17 Cleanup (no model or test change; the graded reports are identical line for line after it, headless: hydrostatics, sail aero, hydrodynamics, speed, tack comparison, Delft series, SMS appended tow). Removed unused assets: `Assets/TutorialInfo/` (the Unity template's, with a local path in its layout file), `Textures/Caustic.png`, `Textures/PerlinNoise.png`, `Graphics/LightRed.mat`, the `WaterGridMesh` script and the early `Tools > Water > Create Test Spheres` editor tool. Found by checking every asset's GUID and every script's type name for references from scenes, prefabs, assets and other scripts (nothing referenced them; the by-name loads of Resources, STL, OBJ and reference CSVs were checked separately). New `Utility/SimFormat.cs` holds `Inv`, `D` and `Flat`, which 16 scripts had each copied. The five compiler warnings are fixed (obsolete `FindObjectsSortMode`, `FindFirstObjectByType`, an unused field). Two long "Open" entries moved unchanged from `CLAUDE.md` to `docs/open-questions.md`. Not touched: `TestResults/` (every file is rewritten by a test), `tools/` (all 26 scripts are referenced), `Blender/backup` (the hull-refit skill needs it), `Assets/Experiments/GpuFlow` (the author wants it developed). `CLAUDE.md` is 116 lines against its own limit of about 60.
- 2026-12-22 Tidy-up (no model or test change; headless Run All, speed and tack comparison before and after: every data file identical byte for byte, reports differ only
  in dates and the corrected footer). Removed unused fields, locals and parameters, among them the speed and sail tests' own tolerance fields, which nothing had read since the 5 % rule.
  Corrected stale paths and menu names in comments and messages (the suite report's footer still named the removed Delft series tow), malformed code comments, unused Python imports, broken links in
  `docs/history/`, and outdated lines in the docs (scripts missing from `architecture.md`, gusts and roll tacking listed as not in the sim, the centre of mass check listed as still to do). Yacht test and probes: compiled, not run.
- 2026-12-22 `DsyhsTowTest`: the last code of the removed Delft series tow is gone (the loader for other hulls, the held heel of the bare tow, the result rows). The three Sysser 1 tows
  (model scale, full size, keel and rudder) give identical data files before and after, headless. Kept as decided 2026-12-19: the hulls' reference CSVs and meshes, and the retired `BoatTest.DelftSeries` number.
