# Sail force: the wing model

What the wind does to the sail, how it is modelled here, and how much to trust it. Written to learn from: each section
gives the idea first, then the formula, then what is assumed.

Code: `Simulation/Mass/SailWing.cs` (the force law), `BoomRig.cs` (where it acts, boom swing), `SailCloth.cs` (applies
it to the boat; the cloth itself is now only the picture).
Switch: **Use Wing Sail** in `Assets/Resources/SimulationSettings`. Off gives the earlier model (pressure on each cloth triangle), for
comparison.

## The earlier model, and why it was not enough

The wind pressed on every triangle of the cloth along the triangle's own normal, with a strength set by that triangle's
angle to the wind. Downwind this works: a sail there is close to a flat plate. Upwind it cannot:

- A real sail is a **wing**. Air bends around its curved shape, and most of the force comes from low pressure on the
  leeward side. A pressure law on flat triangles has none of that: its lift could not exceed about 0.74 x area, and at
  zero angle a curved sail gave no lift at all.
- A held-boat sweep measured the best lift at apparent wind angles of 30 / 60 / 90° as 0.62 / 0.80 / 0.80, against
  1.31 / 1.24 / 1.13 for a real mainsail. The best drive at 30° was 0.08, about a sixth of what it should be.

Simulating the air flow around the cloth would be far too expensive. Instead the whole sail is treated as **one wing**
whose coefficients are known from theory and measurements.

## 1. Angle of attack

The angle α between the apparent wind and the chord (the line of the boom), both taken in the plane across the mast.
Because it is taken across the mast, heeling the boat reduces the wind the sail meets without any extra rule. The
apparent wind includes the boat's motion at the centre of effort, the boom's own swing and the weaker wind near the
water (see `WeatherController`, Wind Gradient).

Forces follow from two coefficients: **lift** across the wind and **drag** along it.

    force = ½ ρ V² A · (CL · lift direction + CD · wind direction)          A = 7.06 m²

## 2. Attached flow: the wing (small α)

    CL = min( slope · (α + k · 2 · depth),  CLmax ) · filled
    slope = 2π · AR / (AR + 2)                    = 4.35 per radian with AR = 4.5
    CD = CDv + CL² · (1/(π AR) + 0.005) + 0.08 · (1 − filled)

Ideas to learn:

- **Lift slope.** A thin wing of infinite span gains 2π of lift coefficient per radian of angle of attack. A wing of
  finite span gains less, because air leaks round its ends. The *aspect ratio* AR (span² / area) says how much.
- **Camber, the curvature correction.** A curved sail lifts even at zero angle of attack. Thin-wing theory for a circular
  arc says its zero-lift angle moves by −2 x depth (depth / chord, here 0.10, taken from the cloth's `draftDepth`). The
  factor k = 0.65 keeps only part of that, because the mast disturbs the flow on a real sail.
- **Maximum lift** falls as the boom is eased: `CLmax = 1.47 − 0.0082 · boom angle in degrees`. This stands in for twist,
  the top of the sail opening up and doing less.
- **Induced drag** (the CL² term) is the price of lift on a finite wing.
- **Luffing.** Below 10° of attack the soft sail cannot hold its shape: `filled` goes smoothly from 1 to 0 at 0°. A wing
  would still lift there; a sail flaps.

## 3. Separated flow: the curved plate (large α)

When the air can no longer follow the curve, the sail behaves like a curved plate: a force across the chord, plus a
smaller pull along the chord towards the mast.

    across the chord  CN = 1.378
    towards the mast  CT = 0.094 at 4 m/s apparent wind, 0.23 at 7 m/s (linear between)

Beyond 130° of attack (wind coming in from the leech) the force fades with sin α. Between 14° and 64° of attack the two
regimes are blended smoothly. This wide range is a fit, not a picture of where one real sail stalls.

## 4. Where it acts

36.4 % of the sail's height above the boom and 33 % of the foot aft of the mast, about 2.8 m above the water. It does
not move with the angle of attack. The force goes to the hull at that point, and its torque about the mast swings the
boom; the boom's own swing changes the wind it meets, which damps it.

## Where the numbers come from

| Value | Number | Basis |
| --- | --- | --- |
| Aspect ratio AR | 4.5 | Chosen (effective value for a small mainsail) |
| Lift slope | 4.35 /rad | Lifting-line theory from AR |
| Camber factor k | 0.65 | Chosen: the data cannot determine it (fits gave 0.03 to 0.81 with the same quality) |
| Luffing range | 0 to 10° | Chosen |
| CLmax, its loss with the boom, stall start and width, CDv | 1.47, 0.0082, 14°, 50°, 0.042 | Fitted to the ORC "low lift" mainsail, Day (2017) Table 1 |
| Plate force CN, pull CT | 1.378, 0.094 / 0.23 | Fitted to the ILCA 7 wind tunnel, Magnander & Larsson (2023) |
| Centre of effort | 0.364, 0.33 | Day (2017) |

`BuoyancyTests/reference/fit_sail_wing.py` is a copy of the force law in Python: it prints the tables below without
Unity, and `--refit` repeats the fit of the upwind numbers. Keep it in step with `SailWing.cs`.

## How it is checked

`Tools > Boat > Tests > Run Sail Aerodynamics Only` (see [test-suite.md](test-suite.md)).
Results of 2026-12-03, boat held still, each case at the sheet angle that gives most drive:

| Apparent wind angle | Sheet | Lift sim / ORC | Drag sim / ORC | Drive sim / ORC | Side |
| --- | --- | --- | --- | --- | --- |
| 28° | 8° | 1.40 / 1.35 | 0.19 / 0.17 | 0.48 / 0.48 | 1.33 |
| 60° | 32.5° | 1.22 / 1.24 | 0.21 / 0.23 | 0.95 / 0.96 | 0.79 |
| 90° | 49.5° | 1.12 / 1.13 | 0.47 / 0.48 | 1.12 / 1.13 | 0.47 |
| 120° | 63.5° | 0.92 / 0.84 | 0.99 / 1.02 | 1.29 / 1.24 | 0.40 |

ILCA 7 wind tunnel: all 22 values the suite now runs are within tolerance. Before the suite was shortened it ran 26
(apparent wind 150 to 190°): wing model 26 of 26, earlier model 16 of 26.

**Read this as calibration, not validation.** The upwind numbers were fitted to the ORC table, and the plate values to
the tunnel (the final upwind fit also looked at the tunnel values). A match shows the model can represent those data,
not that it predicts something independent of them. The ORC table is itself a rating-rule model of a typical mainsail,
not a measurement of an ILCA sail.

Where it does not match: at 150° the ORC table gives much less lift (0.30) than the model has at its best sheet (0.69),
and at 180° it gives a little negative lift (−0.11) where the model has none. At 150° the tunnel and the ORC table
disagree; the model follows the tunnel.

## Sailing with it

Close-hauled (apparent wind 32°) the side force responds to the sheet like this (coefficient on 7.06 m²):

| Sheet | 0° | 12° | 20° | 24° | 28° | 32° |
| --- | --- | --- | --- | --- | --- | --- |
| Side | 1.36 | 1.26 | 1.20 | 0.96 | 0.31 | 0.06 |
| Drive | 0.49 | 0.57 | 0.55 | 0.44 | 0.08 | −0.10 |

- The sail is far stronger upwind than before. In 8 m/s (15.5 kn) the boat has to be depowered by easing the sheet, as a
  real ILCA does (Day 2017 has the ILCA starting to depower upwind at about 9 kn).
- Because the model has no way to flatten the sail, easing the sheet is the only way to depower. From 0° to 20° the side
  force changes little; most of the change happens between 20° and 28°.

Sailing probe, 8 m/s, automatic rudder and hiking, 40 s runs (averages after the first 8 s). "Trimmed" eases the sheet
by 1.5° for every degree of heel above 10°.

| Case | Sail force, sheet | Speed | Heel rms / max | Sail side force |
| --- | --- | --- | --- | --- |
| Close-hauled, flat | earlier, held 12° | 3.3 kn | 0.3 / 14° | 130 N |
| Close-hauled, flat | wing, held 12° | 4.3 kn | 35 / 45° | 258 N |
| Close-hauled, flat | wing, trimmed (mean 21°) | 5.7 kn | 16 / 22° | 314 N |
| Close-hauled, waves | earlier, held 12° | 3.6 kn | 2.8 / 20° | 131 N |
| Close-hauled, waves | wing, trimmed (mean 21°) | 5.8 kn | 16 / 22° | 309 N |
| Beam reach, flat | earlier, held 20° | 5.6 kn | 0.5 / 18° | 218 N |
| Beam reach, flat | wing, held 20° | 8.5 kn | 9.8 / 20° | 303 N |
| Beam reach, waves | earlier, held 20° | 5.4 kn | 6.1 / 29° | 216 N |
| Beam reach, waves | wing, held 20° | 6.5 kn | 33 / 56° | 206 N |
| Beam reach, waves | wing, trimmed (mean 30°) | 9.7 kn | 17 / 26° | 286 N |

No run capsized, but close-hauled with the sheet held the heel swings between about 18 and 45° and the swing is still
growing at the end, and the held beam reach in waves loses its course (mean heading error 24°). Flat-water speeds are
compared with a published prediction in the [speed test](test-suite.md#speed-test).

Sheet and hiking that the speed test's automatic sailor ended up with (flat water; sheet = largest boom angle):

| Course to the wind | Wind | Sheet | Hiking |
| --- | --- | --- | --- |
| 45° | 3.1 to 4.6 m/s | 6 to 7° | 0.4 to 0.9 |
| 45° | 6.2 to 7.7 m/s | 19 to 22° | full |
| 90° | 6.2 m/s | 31° | 0.6 |
| 150° | 4.6 to 6.2 m/s | 70° | 0.2 |

## Strong wind: why the boat gets knocked down

Hiking fully, the boat can hold about 1000 N·m (hull and sailor; the sailor's 736 N·m agrees with a published
measurement). With the sail's
centre of effort about 3.2 m above the centreboard, that is about 300 N of side force, **in any wind**. Everything above
that has to be got rid of with the sheet, the only depowering control in the sim.

| Wind | Side coefficient the boat can hold | Sheet that gives it (boat upright) | Change per degree of sheet |
| --- | --- | --- | --- |
| 16 kn | 0.80 | 26° | 210 N·m |
| 20 kn | 0.56 | 29° | 280 N·m |
| 25 kn | 0.39 | 32° | 340 N·m |
| 30 kn | 0.29 | 34° | 380 N·m |

Calculated from the force law and the righting curve (close-hauled, 5.3 kn boat speed). A sheet at 8° gives a
coefficient of about 1.3, and the sail goes from there to almost nothing within a narrow range of boom angles. In practice
heel takes some load off, so the values the automatic sailor settled on are 2 to 3° less.

Measured in the sim (`BuoyancyTests/strong_wind_report.txt`):

- Flat water, automatic sailor, close-hauled: no capsize at 16 / 20 / 25 / 30 kn with the sheet at 24 / 27 / 30 / 31°
  and full hike (5.6 / 5.6 / 5.2 / 4.6 kn, largest heel 16°). Broad reach at 16 and 25 kn: upright, 5.9 and 9.9 kn.
- 17.5 kn, sheet held at 12 / 22 / 27°: largest heel 49 / 25 / 20°.
- Waves at 17.5 kn, sheet held at 27°: largest heel 31° instead of 20°. At 23 kn with the sheet eased by heel, waves made
  little difference to heel or speed. The sea there is large (open-sea formula: about 1.6 m significant height at
  17.5 kn, 2.6 m at 23 kn, 4 m at 30 kn).
- Bow: on flat water it stayed up (0.3 to 1.2°). At 9.9 kn on the 25 kn broad reach it was 0.8° up, against 3.2° when
  towed at 9 kn: the sail pushes high up and tips the bow down, and in those runs the sailor could not slide aft (W/S
  does that now). Downwind in 23 kn waves the bow averaged 1.1° down.

A rough what-if, **not in the sim**: applying the same force law to horizontal slices of the sail, with the top opened by
24° of twist, at 20 kn halves the heeling change per degree of sheet (290 to 140 N·m) and gives more drive at the
holding limit (130 to 180 N), because the loaded part of the sail is lower and not every height luffs at once. A real
sailor gets this from the vang, and flattens the sail with cunningham and outhaul (Day 2017 describes sailors spilling
wind and controlling twist with the vang).

## Not modelled

- Sail controls: outhaul, cunningham, vang (kicker). Flattening the sail would be the most useful addition. Twist exists
  only as the loss of maximum lift with the boom.
- Camber and twist do not react to wind strength, sheet tension or mast bend.
- A centre of effort that moves with the angle of attack.
- The force follows the wind instantly (no delay in building up lift, so pumping is not represented).
- Wind drag of hull, mast and sailor.
- A boom that stops hard does not push back on the hull (as with the earlier boom torque).
- Heel enters only through the wind across the mast.

## References

- A. H. Day, "Performance prediction for sailing dinghies", *Ocean Engineering* (2017). ORC mainsail
  coefficients, centre of effort, depowering.
- G. Magnander, L. Larsson, "Wind-tunnel investigation of the ILCA 7 MKII sail in downwind conditions", *Journal of
  Sailing Technology* 8(1) (2023) 118-142; data set Zenodo 7905074.

## To read further

- C. A. Marchaj, *Aero-Hydrodynamics of Sailing*: sails as wings, with measurements.
- J. D. Anderson, *Fundamentals of Aerodynamics*: thin-airfoil theory (camber) and lifting-line theory (aspect ratio).
- L. Larsson, R. Eliasson, *Principles of Yacht Design*: sail coefficients in performance prediction.
