---
name: boat-add-boat
description: Adds, copies or changes a boat of the start menu (a BoatSettings asset with its prefab in Assets/Resources/Boats) and checks it in Play. Use when asked to add a boat, mod or copy one, change a boat's settings, stats or tests, or swap a boat's prefab.
---

# Add or change a boat

How boats work, which value wins and the limits: [`docs/boats.md`](../../../docs/boats.md). Script order and the
menu: `CLAUDE.md`. Not in Play while editing anything under `Assets/`.

## Copy a boat (run 2026-12-11)

1. In the Project window select the boat's asset in `Assets/Resources/Boats/` (a click on it), then
   **Assets > Create > Sailing > Copy of Selected Boat** (`app_menu` works; `app_release` before full-screen
   actions again). It writes `<name> copy.asset` and `<name> copy.prefab` (a variant of the original's prefab).
2. Change values in the Inspector, or in the `.asset` YAML (a setting is `use: 1` with `value:`), then
   Assets > Refresh. Both were done on 2026-12-11 (Sailor Mass 95 kg by YAML).
3. Play: the menu shows `n / N`; browse to it. A prefab that sails is made live beside the menu and the scene's boat
   hidden; the facts show the measured all-up mass and sail area (95 kg sailor: 182.0 kg). Choose Free Sail, then Esc,
   Back to start menu: the menu reopens on the copy.
4. Throwaway copies: delete the `.asset`, the `.prefab` and both `.meta` files before committing.

Pitfalls met: the copy tool once warned about unapplied changes on the scene's `ILCA7` because of its water
reference (`HullBuoyancy.waves`, a scene object); `BoatAssetsSetup.Unapplied` now leaves such references out (that
fix compiled; a copy after it was not made).

## Rename or vary a boat that a script builds (run 2026-12-16, SMS)

- SMS comes from `Boat/Editor/DelftYachtBuilder.cs` (`Tools > Boat > Boats > Build SMS`): change its constants, not the
  prefab (colours alone: `SmsModel`, then `Repaint SMS` in the same menu). To rename: change `Name`, `displayName` and the menu item, `git rm` the old files, build, and update `-boat`
  uses in `tools/` and `docs/`.
- To compare designs, add a temporary menu item that sets the constants (made `static`) and calls `Build()` once per
  variant under its own name, build the headless player once, run each boat (they share report files: copy each out),
  then delete the variants and the temporary code.
- Sailing by hand headless: `tools/run_headless.sh YachtSpeed SMS -hand yes` (`yacht_hand_report.txt`), from rest and
  under way. The speed and turning tests start moving and do not show a boat that cannot get going.

## Change what a boat offers

- Tests: the asset's Tests list (`BoatTest`); a new run needs the `boat-add-test` skill (step A7).
- A new setting over the prefab: a `Setting` field in `Boat/BoatSettings.cs`, applied in `BoatIdentity.Apply` with
  the prefab's own value read in `Read()`, shown in `MenuStage.Measured` and `BoatSettingsEditor`. Not tried yet.
- New physics belongs on the prefab's components (`boat-model-change`), not in the settings.

## A new sail mesh (SMS, 2026-12-16)

`SailCloth` runs on the modelled vertices and draws a subdivided surface, so model the sail coarse (SMS: 22 x 9 cells).
At 44 x 18 it jerked constantly. To check without watching, run `tools/run_headless.sh YachtSpeed <boat> -hand yes` and
read the `flap` column (mean cloth speed, m/s): 0.4 or less was calm, 2 to 20 was the fault.

## Check

- The menu shows the boat and its facts; a boat that cannot sail has Races and Free Sail greyed with its reason.
- For a sailing boat: one free sail and one Back to start menu, then the Rigidbody check (`TestResults/rigidbody_check.txt`,
  written when Play stops). Graded tests grade any boat against the Laser data: say so with the results.
