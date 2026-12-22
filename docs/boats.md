# Boats

How a boat is defined, how the start menu shows and uses it, and how to make or change one. Since 2026-12-11.

## A boat is a settings asset and a prefab

Every `BoatSettings` asset in `Assets/Resources/Boats/` is a boat in the start menu, by **Menu Order**, then name.

| Field | What it does |
| --- | --- |
| Display Name, Kind, Description | The menu's title, the line under it and the paragraph below |
| Menu Order | Place in the menu, lowest first (ILCA 7 0, Delft Sysser 1 10, SMS 20) |
| Test Hull | A hull for tank comparisons (Delft Sysser 1): not listed until **Show test hulls** (T) on the menu's boat page |
| Prefab | The boat. Empty: the boat already in the scene |
| Menu Look Height | Height above the waterline the menu camera looks at (m), about mid-mast |
| Use Hull Force Table | Tick: the General hull model reads the table below. Off: theory from the mesh only |
| Hull Force Table | Optional CSV (`Resources/HullTables`): pressure drag against speed, and optionally dynamic lift and pitch moment (`tools/openfoam/make_force_table.py`, Delft Sysser 1, full size only) or heel and leeway rows (`make_ilca_table.py`, ILCA 7). In place of Michell and, for what it holds, the thin-ship and slender-body terms |
| Hull Table Side / Yaw Factor | Tuning: multiplies the table's side force and yaw moment from heel and leeway (1 = the CFD's) |
| Cannot Sail | Why the boat cannot race or free sail, shown in the menu. Empty: it can if its prefab sails |
| Stats | Lines shown in the menu, each with where it comes from. Hull length and beam, all-up mass, sail area and hull model are measured from the boat and shown as well |
| Settings | Sailor Mass, Clothing Mass, Sail Area: with the box ticked, the value replaces the prefab's |
| Tests | The test runs the menu offers for this boat (`BoatTest`; the runs themselves are in `Menu/BoatCatalog.cs`) |

The physics is on the prefab's components: hull, foils, rig, mass parts, controls. Change those on the prefab.
The settings only put a few numbers over them.

The three boats:

- **ILCA 7** (`ILCA 7.prefab`): the scene's boat saved as a prefab, a variant of `Graphics/Models/ILCA7.fbx` with every
  force script, the physics hull and the sailor. The scene's `ILCA7` is an instance of it. An edit made on the scene's
  boat stays there until you apply it to the prefab (Overrides > Apply All).
- **Delft Sysser 1** (`Delft Sysser 1.prefab`): the DSYHS hull mesh (`Graphics/Models/DSYHS/Sysser01.obj`) at full
  size, ×6.25 on a child named `Hull`, with no scripts. Its menu tows (2026-12-11) put this prefab on the water at its
  size: the length of its picture over the OBJ's sets the scale, the water reads the OBJ at that scale on an invisible
  child, and the tank's runs are Froude-scaled to it. Scale the prefab and the tows follow; swap its picture for another
  hull and they still tow Sysser 1. The 1.6 m tank model runs only from `Tools > Boat > Tests`.

- **SMS** (`SMS.prefab`; "Delft Sysser 1 (sailing)" from 2026-12-12 until renamed 2026-12-16): a sailing version of the same hull, built by `Tools > Boat > Boats > Build
  SMS` (`Boat/Editor/DelftYachtBuilder.cs`; it rewrites the prefab, the settings asset and the two blade meshes each time) from parts that
  exist: the Delft hull (the DSYHS OBJ x 6.25: what the water sees), the series' standard keel and a rudder 2.3 times as deep as the series' as lofted blades (`FoilForces`), and its own look and rig
  (`Boat/Editor/SmsModel.cs`, since 2026-12-16; assets in `Graphics/SMS/`): painted hull, deck, cockpit and coachroof (picture only), a mast 15.3 m above the deck, a 7.6 m boom 1.81 m above it and a
  square-topped mainsail of 75 m2, mast at 13 % of the length from the bow, sheet starting eased to 45 degrees. Before that it carried the ILCA's rig scaled 3.0 times (mast 18 m, boom 8.2 m, mast at 5 %).
  **Sail cloth mesh:** keep it coarse (22 x 9 cells here); at 44 x 18 `SailCloth` jerked constantly (2026-12-16).
  The keel is fixed (`FoilForces.fixedKeel`), and the ceiling on the sail's force (`SailCloth.maxBoatForce`, 3000 N for
  the ILCA) grows with the sail's area; until 2026-12-16 it did not, and SMS sailed on less than half its force in 15 kn.
  It has the settings of the ILCA's `HullBuoyancy`, `BoomRig` (rigid mast, no bend; the wing's plate force on this sail's area), `FoilForces` and `BoatControls`
  (no sailor: no hiking), and the Delft hull force table (`Resources/HullTables`). **Assumed, not measured:** the masses (hull 2900, keel 3600, mast 250, rudder 60, boom 80, sail 35 kg,
  2488 kg of fittings, aft so it floats level: 9413 kg, the DSYHS displacement), the rig and its position, the centre of gravity. Menu: free sail, races and three ungraded tests (stability, speed legs, turning; `Tests/YachtTest.cs`; stability 2026-12-16: GM 1.35 m, vanishing at 136 degrees, trim 0.11 degrees bow down).
  **Reference polar** (2026-12-16, author's choice: this exact hull, one sail): no real boat with this hull has a published polar (its parent, the Standfast 43,
  is only "closely related"), so `tools/sysser_vpp.py` predicts one offline with none of the sim's force models: hull, keel and rudder forces **measured**
  (the Delft tank's Sysser 1 with its keel and rudder, upright and at heel 0 to 30 degrees over leeway sweeps, Froude-scaled), the righting arm from the hull
  lines, the mainsail's lift and drag, induced drag and depowering from the **published** ORC VPP method (2025 documentation, section 5), and the same
  assumed boat (mass, centre of mass, 75.2 m2 main, mast). **Chosen** there: boom height, centre of effort at 0.39 of the luff, side force centre at 0.45 of the
  draft, windage, leeway cap 15 degrees, heel cap 30 degrees (the tank's). It writes `TestResults/sysser_vpp_polar.csv`; `tools/sysser_polar_compare.py` sets the
  yacht speed legs beside it. A prediction, not a measured boat: the comparison is not graded (`results-log.md`, 2026-12-16). With the yacht test's steady helm (yaw damping 3, steering by heading, 2026-12-16) the sim makes 79 to 99 % of it, 83 to 99 % with the keel's carry-over span, and 84 to 100 % as SMS; with the new, lower rig in both sim and reference 83 to 100 % (all 2026-12-16; the reference
  keeps the series' standard rudder). Those four figures were all made under the dinghy's 3000 N force ceiling. Without
  it (2026-12-16) the sim makes **93 to 101 %** of the reference with the test helm depowering past 15 degrees of heel, and
  **97 to 102 %** with `-heellimit 28`, near the reference's own heel in 15 kn. With SMS's own mast drag (later the same
  day; the ILCA's thin mast had been used): **89 to 100 %** at 15 degrees, **97 to 101 %** at 28.
  **By hand** (headless `-hand yes`, 2026-12-16): under way it holds a beam reach within a few degrees. From rest, steered with A / D and
  the sheet at 45 degrees, it gets going (within 4 to 11 degrees of the reach after 15 s, moving starts included); sheeted hard in from rest it only slides sideways,
  and with the helm let go it rounds up to a close reach. Without the force ceiling: 4 to 5 degrees off the reach from a
  moving start, 9 to 16 from rest. A second
  boat of the same hull: the towed `Delft Sysser 1` above is left as it was (its tow tests build their own hull).

`BoatIdentity`, on each prefab's root, names its `BoatSettings` and applies the settings that are on.

## Which value wins

At Play the boat starts with its prefab's values. Then `HullBuoyancy`'s Awake (-50) applies
`Resources/SimulationSettings` (sail model, sail area basis, hull model, buoyancy mode). Then `BoatIdentity`'s Awake
(-45) applies the boat's settings that are on. A setting that is off leaves the value as Simulation Settings set it.
The start menu applies them again when it shows a boat, so one prefab can be shown under several settings assets.

## How the menu uses a boat

- A boat **sails** when its prefab's root has `HullBuoyancy`, a `Rigidbody` and `BoatControls`. It can race, free sail
  and run the test suite. Any other prefab is a picture: it rides the waves in the menu and offers only the tests that
  do not sail it (the Delft tows).
- The scene's own boat is shown for its prefab, and for settings with no prefab.
- Another prefab that sails is made on the same spot, unseen, as the menu opens (`MenuStage.Preload`, so browsing to
  it does not stall); while it is shown the scene's boat is hidden. Choose it
  and it replaces the scene's boat until you go back to the menu: the camera, the HUDs and the race find it.
- **Esc** during a race, a free sail or a test pauses: time stops. **Back to start menu** reloads the scene and opens
  the menu on the same boat. A test left that way stops without its report (reports are written at the end; not tried). The reload runs again the start-up hooks a fresh
  Play runs for these modes (minimap, course tracker, menu: `StartMenu.Reloaded`). A new hook they need goes there too.
- Tests started from `Tools > Boat > Tests` or a `run_*.flag` skip the menu and use the scene's boat with its own settings.

## Make or change a boat

1. Select a boat's settings asset in `Assets/Resources/Boats/`, then **Assets > Create > Sailing > Copy of Selected
   Boat**. You get `<name> copy.asset` and `<name> copy.prefab`. The new prefab is a variant of the original, so it
   follows later changes to the original until you change the same thing on it. It is in the menu at once.
2. Rename it (Display Name), and change the prefab and the settings. The asset's Inspector lists what the prefab holds:
   whether it sails, its sailor and sail area, its physics hull's size, and its hull model.
3. A new hull needs two meshes. `Hull1` is the picture and the mass model's hull shell. The physics hull (`Hull Buoyancy >
   Hull`) is what the water sees, and must be closed below the deck. Use the **General** hull model (Simulation
   Settings) for any hull but the Laser's: the Tank model is the Laser's towing-tank data
   ([hydrodynamics.md](hydrodynamics.md)).
4. To remove a boat, delete its asset and prefab.

**Assets > Create > Sailing > Boat Settings** makes an empty one; give it a prefab.
**Tools > Boat > Boats > Make Boat Assets** made the two boats from the scene. It keeps what exists, so running it
again only adds what is missing.

## Limits

- The graded tests compare with Laser data. On a changed boat they grade that boat against the Laser.
- Probes, held-boat forces and the setup menus (`Tools > Boat > ...`) act on the scene's boat only.
- Changes on the scene's `ILCA7` that were not applied to `ILCA 7.prefab` are not in copies. The copy tool warns when
  there are any, leaving out the water reference, which a prefab cannot hold.
