# Published sail-force data for a Laser / ILCA 7 at reaching angles: search of 2026-12-19

Question (open-questions.md item 2): is the wing's drive at 50 to 80 degrees apparent wrong, and is there measured data to settle it?
Short answer: no public data covers the Laser rig between 60 and 150 degrees apparent wind in a form we can use. What exists, and what it says:

| Source | What it covers | Usable here? |
| --- | --- | --- |
| Flay 1992, Southampton Ship Science Report 55 ("Wind tunnel tests on a 1/16th scale laser model"; Day 2017 calls it 1/6 scale) | Laser rig and hull, **30 and 60 deg** apparent wind, heel 0 to 30 deg, smooth and turbulent sheared flow | Best fit for a 60 deg check. Open PDF on the Southampton eprints record 46414 ("055.pdf", 3 MB). Not read: my fetch of the file failed. Has to be downloaded by hand. Scale (1/6 or 1/16) to be settled from the report itself |
| Bossett and Mutnick 1997, 13th Chesapeake Sailing Yacht Symposium, SNAME-CSYS-1997-003 | Full-scale Laser rig on an outdoor sailing dynamometer; driving and heeling coefficients up to about 150 deg | Day 2017 found the data scattered, the coefficients high and the area basis unclear, and did not use it. Not read (publisher page would not load) |
| Magnander and Larsson 2023, J. Sailing Technology 8(1) 118-142 (open access) | ILCA 7 Mk II sail, 1/7 scale tunnel, 6 degrees of freedom; light wind 5 apparent angles, strong wind dead downwind | Downwind only (150 to 190 deg). The thesis itself says detailed cat-rig dinghy data are scarce. No help at 50 to 80 deg |
| Day 2017, Ocean Engineering, "Performance prediction for sailing dinghies" | Laser VPP on ORC "low lift" mainsail coefficients | Upwind speeds (9 and 12 kn) agree well; dead downwind it predicts somewhat lower speeds than measured; **no reaching legs are compared**. So it does not validate reaching drive |
| ORC VPP documentation 2023, sections 5.2 and 5.4 | Mainsail lift and drag tables, effective span, depowering | The 2023 low set has MORE lift at reaching angles than the 2013 table (below) |
| Marchaj, Sail Performance / Aero-hydrodynamics of Sailing | Finn sail wind tunnel coefficients | Book, not available online; not read |

## ORC mainsail "low lift" lift coefficient, 2013 table (as printed in Day 2017) against the 2023 documentation

| Apparent wind (deg) | 60 | 90 | 120 | 150 |
| --- | --- | --- | --- | --- |
| CL 2013 | 1.239 | 1.125 | 0.838 | 0.296 |
| CL 2023 | 1.353 | 1.267 | 0.931 | 0.388 |
| 2023 / 2013 | +9 % | +13 % | +11 % | +31 % |

Viscous drag is the same in both. The wing was fitted to the 2013 table, so moving to the 2023 table would make the sail stronger, not weaker.

## The "span shrinks as the sail eases" idea

ORC's effective span factor falls from 1.45 at 20 deg to 0.80 at 80 deg apparent wind (2023 documentation, section 5.4.3, figure 5.14). The reason ORC gives is that the hull and jib lose their sealing as sails are eased and the sail interaction becomes less favourable (stated in the 2012 documentation; the 2023 text introduces the factor "with jib"). Nothing in what I found says the same loss applies to a mainsail-only rig, so the proposed switch has no Laser evidence behind it. Treat it as a hypothesis with a borrowed mechanism, not a fix.

## Cross-check from our own sail test (back of the envelope, not a new run)

`TestResults/sail_wind_report.txt`, test A (boat held still, 6 m/s, sail area 8.35 m^2, air density assumed 1.2 to 1.225): resultant force coefficient about 1.26 at 60 deg, 1.14 at 90 deg, 1.17 at 120 deg. The ORC 2013 low table gives a resultant of about 1.24, 1.19 and 1.28 at the same angles. Drive coefficient (along the boat) about 0.90 at 60 deg and 0.93 at 90 deg in the sim, against about 1.02 and 1.13 from the table. So in the static test the sim sail is at or BELOW its own source table at reaching angles, and the drive is 12 to 17 % lower, not higher. The +14 % at 12 kn, 90 deg therefore cannot come from the sail's raw coefficients alone. Candidates: how the sail is trimmed and twisted at the real operating point (sheet angle, twist, the heel and hiking state), the apparent wind actually met, or the hull. This needs a check at the operating point of the speed test, not a change to the coefficients.

## What would settle it

1. Download Flay 1992 (Southampton eprints 46414, free) and compare drive and side force at 60 deg, 0 deg heel, with our test A at 60 deg. One afternoon, no code.
2. Log the sail's drive, side force, sheet angle and twist during the 12 kn, 90 deg speed-test leg and compare with the static table at the same apparent angle and speed.
3. Try to get Bossett and Mutnick 1997 (SNAME / OnePetro) for the 90 to 120 deg range, with Day's caveat on its quality.

## Operating-point check, 12 kn, 90 deg leg (2026-12-19, from `TestResults/speed.csv`; no new run, no code change)

The speed test already logs the sail's state at every leg, so the check needed no logging code.

- Sim: boat 8.37 kn, heel 2.1 deg, sheet 24 deg, hike 1.00, flat 1.00, twist 0.00 (fully powered), sail drive 267 N, windage -28 N.
- Apparent wind there: 55.1 deg, 7.53 m/s. Dynamic pressure times the 8.35 m^2 cloth area is about 290 N (rho 1.225), so the sail's drive coefficient is about **0.92**.
- ORC 2013 low table at 55 deg: CL about 1.26, CD about 0.10 before induced drag, so the drive coefficient is about 0.97 without induced drag and about 0.89 with a plausible induced drag (aspect ratio assumed, not taken from the sim). The sim sail sits inside that range: it is on the table, not above it.
- At the measured 7.36 kn (Binns, waves present) the apparent wind is 58.5 deg, 7.24 m/s. The drive needed to hold that speed, with the hull and other drag scaled as speed^1.7 (rough), is about 214 N, a coefficient of about **0.80**. So the real boat behaves as if its sail were about 13 % weaker than both the table and the sim, or as if drag in waves were that much higher. Flat water in the sim, waves in Binns's data.
- Upright hull drag from the force table: 107 N at 7.36 kn, 122 N at 8.37 kn.

Reading: the +14 % is not a sail-coefficient error that a span switch can be justified for. It is either a real-world depowering the table does not hold (twist, gusts, a sailor easing, mast bend) or waves. Both are open, and the next step is a depowering sweep on this leg (flat 1.00 down to 0.85), not a change to the lift table.

Headless build from a terminal (editor closed): `Unity -batchmode -quit -projectPath <project> -executeMethod HeadlessBuildMenu.Build` with the 6000.6.10f1 editor binary. Not run from here.

## Depowering sweep, 12 kn, 90 deg leg (2026-12-19, Unity editor, flat water, General hull)

New diagnostic switches in `SpeedTest.cs` (diagnostic only, nothing graded): `-speedopt w=12,a=90` sails only that leg, `flat=F` caps the sail's flat parameter at F (the auto-sailor can still lower it). Same start for every run.

| flat cap | speed kn | heel deg | sheet deg | hike | rudder deg |
|---|---|---|---|---|---|
| none (1.00, control) | 8.37 | 2.1 | 24.0 | 1.00 | -1.7 |
| 0.95 | 8.09 | 0.2 | 24.6 | 0.97 | -1.6 |
| 0.90 | 7.73 | 0.1 | 25.0 | 0.86 | -1.6 |
| 0.85 | 7.27 | 0.0 | 26.0 | 0.75 | -1.6 |

Binns measured 7.36 kn (waves), fleet median 7.54 kn. The control reproduces the earlier 8.37 kn, so the single-leg run is the same as the full run.

Reading: the speed is very sensitive to sail power, about 0.07 kn per 1 % of flat. About 13-14 % less sail power matches the measurement, which is the same 13 % weaker sail seen in the operating-point check above. The diagnostic does not say why the real boat sails with less power. One observation to check next: in the sim the boat heels only 2 deg with the sailor fully hiked at 12 kn, so the sim sailor has no reason to depower, while a real Laser sailor at 12 kn on a reach heels and depowers (cunningham, vang, outhaul). That points at the heeling moment or the righting moment, not at the sail coefficients.

## Heeling and righting moment, 12 kn, 90 deg leg (2026-12-19, editor, `-speedopt w=12,a=90`, logging added to `SpeedTest.cs`)

| | flat water | in waves (`waves`) |
|---|---|---|
| speed kn | 8.37 | 8.15 (sd 0.49) |
| sail side force N | 257 | 239 |
| sail heeling moment about the forward axis through the CoM N·m | 606 | 564 |
| centre of effort above the water m | 2.79 | 2.77 |
| hike (1.00 = full) / heel deg | 1.00 / 2.1 | 0.96 / 3.2 |

- Full hike is 783 N·m in the sim for the 85 kg sailor (Taylor 712 +/- 38 N·m at 79.4 kg, 762 N·m scaled to our mass). The sail's heeling moment (606 N·m about the CoM, about 720 N·m about the waterline with the 257 N side force at 2.79 m) plus the hull's small righting moment at 2 deg is of the same size as the hiking moment, so the boat is at the limit of full hike, as a real Laser would be at 12 kn. Heel moment and righting moment are consistent with each other and with the one reference we have (Taylor's hiking moment). Nothing points at them as the cause of the +14 %.
- Waves alone take 0.22 kn (2.6 %) off the speed. The remaining gap to the measured 7.36 kn is about 11 %, so waves explain about a fifth of it.
- Not available: a measured heel angle for a Laser on a 12 kn beam reach, so the 2 deg cannot be checked against data.
- Open: gusts, an imperfect sailor (twist, sheet easing, mast bend) and the sail's real power at reaching angles. All three can only be argued, not tested, with the references we have.
