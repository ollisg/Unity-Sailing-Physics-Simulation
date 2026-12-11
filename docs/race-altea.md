# Altea 2025 races

Copa de España ILCA 7 2025, Altea, 19 to 21 September, 9 races. Choose in the start menu (Play, ILCA 7, Races; the
first row sets the leg), or with the start menu off (`Tools > Boat > Start Menu`) with `Tools > Race` and Play
(`Levels/RaceDay.cs`; nothing in the scene changes; `Off` returns to the sample seabed).

| What | Source | Basis |
|---|---|---|
| Tracks (position, ~3 s) | TracTrac, via github.com/OrionGG/ilca-spain2025-sail-analyzer (no licence: not committed) | measured |
| Gun, wind direction and shifts | fleet speeds and tacking headings | inferred |
| Marks, start line | where the fleet rounded and started | inferred |
| Finish | fleet position 100 s after the last gate | assumed |
| Wind speed (5 to 10.5 kn) | between Open-Meteo models and the fleet's speed in the sim's speed test | **chosen, not measured** |
| Land | IGN Spain MDT25, © Instituto Geográfico Nacional, CC BY 4.0 | measured, 25 m |
| Depth | EMODnet Bathymetry, EMODnet Bathymetry Consortium, CC BY 4.0 | ~115 m grid |
| Depth within 150 m of shore | 0.3 m rising as (d/150)^(2/3) | assumed |

Not included: current, measured waves. Do not use the wind speed to validate boat speed.

## The race in Play

- The clock starts 60 s before the gun (chosen); your boat starts 30 m below the middle of the line on starboard.
- **Start at Leg** (the menu's first row, or `Tools > Race > Start at Leg`): to sail one leg instead of the whole race (about 50 min). The legs
  are beat, reach, run, beat, run, reach to the finish; a beat takes the fleet about 12 min, a reach 4, a run 9 to 10.
  The clock starts 15 s before the fleet's median rounding of the mark before the leg (from the tracks), and your boat
  starts 20 m past that mark pointing at the next one (close-hauled on the nearer tack upwind), moving at 2 m/s with
  the sheet at 0.75 (TWA - 57 deg), the speed test's settings. All chosen. Steer at once: no one holds the helm, and the
  boat rounds up into the wind within about 20 s (seen on 2026-12-10, race 7 legs 3 and 4).
- The HUD's second line gives the leg the fleet is on, its mark and the mark's distance and bearing from you.
- Marks: the windward mark 1, the wing mark 2 (2a/2b when it was moved), the leeward gate Gl/Gr, the two start
  pins and the finish (red, 20 m radius). They are buoys of real size, so far ones are hard to see; the HUD gives the
  nearest mark and its distance.
- The fleet (`Levels/FleetReplay.cs`): all 49 boats sail their GPS tracks, with no physics. Each has your boat's hull
  and a flat sail; the boom is set from the true wind angle (TWA / 2 - 8 deg, 4 to 85 deg, chosen) to leeward. Position
  is a smooth curve through the 2 s samples, heading is the course over ground, and the boats ride the waves. No
  collisions with them.
- The tracks are third-party data with the sailors' positions, so they stay on this machine in
  `ResearchMaterial/altea2025/fleet` (ignored by git). Without them the race runs alone.
- Check at the gun (Console, `RaceDay: at the gun`): race 1, 2026-12-10: 49 boats, their middle 32 m from the middle of
  the 272 m line; median closest pass 2 m to marks 1 and 2, 43 to 45 m to each gate mark (each boat rounds one of
  the two, so this is about half the gate's width).
- **Your track** is written when Play stops to `TestResults/race_tracks/race<N>_leg<L>_<time>.csv` (git-ignored): one
  row a second of race time with your position in race metres, speed, heading, wind, angle to the wind, sheet, heel,
  next mark and the auto switches. `python3 tools/race_compare.py` (newest track, or give a file) prints for each leg
  you sailed your time, speed, angle to the wind, speed made good, tacks or gybes with what each cost (metres made good
  lost over -10 to +30 s against the 30 s before, in seconds), your place at the mark, and the fleet's numbers for the
  same leg. Angles and speeds are over the ground every 10 s, for both. Tried 2026-12-10 on a 90 s test.
- First comparison, 2026-12-10 (race 7 leg 4, the second beat, by hand; from the tack log and speed series, before
  the track log existed): the fleet sailed 4.96 kn at 40 deg to the wind, 3.8 kn made good, 3 tacks, 10.4 min. The
  sim's speed test at 9 to 12 kn gives 4.8 kn at 45 deg, 3.4 kn made good, about 12 min for the leg; Day's
  prediction for 12 kn matches the fleet, so race 7's chosen 10 kn may be low. The sailor pointed 20 to 35 deg off
  the wind with the sheet 12 deg out and tacked 11 times (most to under 0.5 kn): about 17 min.
- Second comparison, 2026-12-10 (race 7 from leg 4, by hand with the auto-sailor and auto-trim, `race_compare.py`): the
  beat took 12.5 min against the fleet's 10.4 (43rd of 49 at mark 2); 3.84 kn at 35 deg heading, 3.11 kn made good,
  sheet 0, 14 tacks (fleet 3). Steady upwind the sim's made good was flat at 3.3 to 3.46 kn from 20 to 40 deg
  heading: the sailor was near the sim's best, which is about 8 % below the fleet's 3.77 kn. On the run (1 min
  sailed) 4.24 kn at 157 deg against the fleet's 6.06 kn at 173 deg: the fleet ran about 40 % faster, as the measured
  on-the-water speeds (Binns et al., waves) are about 35 % above Day's flat-water numbers; the sim has no pumping
  and its runs match Day. Wind 10 kn chosen for race 7; the fleet's upwind made good suggests about 12 kn.
- Known error: in race 7 the fleet's first leeward rounding was 140 to 250 m from the inferred gate marks (which fit
  the second rounding), so a start at leg 4 is about 160 m from where the fleet rounded.

## Rebuild

Clone the tracks into `ResearchMaterial/altea2025/repo`, download both grids to one folder, then run the scripts.

    curl "https://servicios.idee.es/wcs-inspire/mdt?service=WCS&version=2.0.1&request=GetCoverage&coverageId=Elevacion4258_25&subset=Lat(38.53,38.66)&subset=Long(-0.10,0.06)&format=application/asc" -o mdt.asc
    curl "https://ows.emodnet-bathymetry.eu/wcs?service=WCS&version=2.0.1&request=GetCoverage&coverageId=emodnet__mean&subset=Lat(38.53,38.66)&subset=Long(-0.10,0.06)&format=text/plain" -o emod.txt
    python3 -I tools/altea_terrain.py mdt.asc emod.txt Assets/Resources/Race/altea_height.bytes
    python3 -I tools/race_conditions.py ResearchMaterial/altea2025/repo results.json Assets/Resources/Race/altea_races.json ResearchMaterial/altea2025/fleet
