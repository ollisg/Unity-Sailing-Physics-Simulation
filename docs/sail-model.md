# Sail force: the wing model

What the wind does to the sail, how it is modelled here, and how much to trust it. Written to learn from: each section
gives the idea first, then the formula, then what is assumed.

Code: `Simulation/Air/SailWing.cs` (the force law), `BoomRig.cs` (where it acts, boom swing), `SailCloth.cs` (applies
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
apparent wind includes the boat's motion at the centre of effort and the boom's own swing.

Forces follow from two coefficients: **lift** across the wind and **drag** along it.

    force = ½ ρ V² A · (CL · lift direction + CD · wind direction)          A = 8.35 m²

**The area A (since 2026-12-10).** The sail's cloth area with its roach, 8.35 m², by Simpson's rule over the class
sail plan (luff 5.12 m, foot 2.75 m, widths 2.345 / 1.76 / 0.99 m at a quarter, half and three quarters of the leech;
measured from the plan; the sim's sail mesh is 8.08 m², Day uses 7.06 / 0.85 = 8.31 m²). The ORC coefficients the wing
is fitted to are on this area: ORC measures a mainsail with its roach. The ILCA 7 tunnel's coefficients are on the
7.06 m² triangle (luff × foot / 2), so the plate of section 3 is multiplied by 7.06 / 8.35 and keeps the tunnel's
force in newtons. Before 2026-12-10 A was 7.06 m² for both, which left the upwind force about 15 % low
([`results-log.md`](results-log.md), "Sail force on its cloth area"). Switch: Simulation Settings > Sail Area
(Cloth, or Triangle for the earlier model).

## 2. Attached flow: the wing (small α)

    L  = slope · (α + k · 2 · depth)              the straight-line lift
    CL = L · CLmax / (L² + CLmax²)^½ · filled     (n = 2, below; before 2026-12-05: min(L, CLmax) · filled)
    slope = 2π · AR / (AR + 2)                    = 4.35 per radian with AR = 4.5
    CD = CDv + CL² · (1/(π AR) + 0.005) + 0.08 · (1 − filled)

Ideas to learn:

- **Lift slope.** A thin wing of infinite span gains 2π of lift coefficient per radian of angle of attack. A wing of
  finite span gains less, because air leaks round its ends. The *aspect ratio* AR (span² / area) says how much.
- **Camber, the curvature correction.** A curved sail lifts even at zero angle of attack. Thin-wing theory for a circular
  arc says its zero-lift angle moves by −2 x depth (depth / chord, here 0.10, taken from the cloth's `draftDepth`). The
  factor k = 0.65 keeps only part of that, because the mast disturbs the flow on a real sail.
- **Maximum lift** falls as the boom is eased: `CLmax = 1.67 − 0.0105 · boom angle in degrees`. This stands in for twist,
  the top of the sail opening up and doing less.
- **A rounded top** (2026-12-05, `liftKnee` n = 2, **chosen**; 0 = the hard cap used before). The lift bends over to its
  maximum gradually, `CL = L · CLmax / (Lⁿ + CLmaxⁿ)^(1/n)`, instead of following the straight line and stopping dead at
  CLmax. With the hard cap the line reached CLmax at about 11° of attack, so from there to 30° the side force hardly
  changed, and below 10° the sail luffed: easing the sheet did almost nothing until the sail suddenly emptied. On a real
  soft sail the top twists off and parts of the sail reach their best angle at different sheet settings, so the total
  bends over gently. Held boat, apparent wind 32°, 8 m/s (offline copy), side / drive coefficient against sheet angle:

  | Sheet | 0° | 8° | 16° | 20° | 24° | 28° |
  | --- | --- | --- | --- | --- | --- | --- |
  | hard cap (before) | 1.36 / 0.49 | 1.30 / 0.57 | 1.23 / 0.56 | 1.20 / 0.55 | 0.96 / 0.44 | 0.31 / 0.08 |
  | rounded, n = 2 | 1.35 / 0.54 | 1.21 / 0.56 | 1.04 / 0.50 | 0.94 / 0.45 | 0.73 / 0.35 | 0.27 / 0.06 |

  Now each degree of sheet takes off some heeling force while the drive stays near its best for the first 10°, as a
  sailor expects. The shape of the curve below the best trim is not measured: the ORC table gives only the trimmed sail
  and the tunnel only downwind cases. ORC's points at 7 to 12° are reported against the wing, not fitted: 5 to
  20 % more lift than the wing's ([`results-log.md`](results-log.md), "Sail lift at small angles").
  n = 3 was also tried offline (fit error 0.19, a sharper knee).
- **Induced drag** (the CL² term) is the price of lift on a finite wing.
- **Luffing.** At small angles the soft sail cannot hold its shape: `filled` goes smoothly from 1 at 10° of attack
  (`luffFullDeg`) to 0 at 0° (`luffEmptyDeg`). A wing would still lift there; a sail flaps. Lift goes with `filled`; some
  drag remains.
- **Refilling takes a moment** (2026-12-05). A sail that has luffed empties at once but fills again with a time constant
  of 0.3 s (`refillTime`, **assumed**; 0 = at once): each step it goes the share 1 − e^(−Δt/τ) of the way to what its
  angle gives. A boat just placed by a test starts settled. The drawn sail follows the same value.

### Luffing ranges tried (2026-12-05)

The range is **chosen**; nothing measures it on this sail. A real cambered mainsail may well start to give way above
10°, so wider ranges were tried (one-off runs, outputs not kept), each with the 0.3 s refill:

| Range (empty to full) | Tack comparison | Speed test | Tunnel and ORC fit (offline) |
| --- | --- | --- | --- |
| 0 to 10°, no refill delay (before) | 93.1 %, 5/5 within limit | 91.6 %, 11/13 | 22/22, fit error 0.46 |
| **0 to 10° (kept)** | 91.8 %, 5/5 | 91.6 %, 11/13 | the same |
| 0 to 15° | 67.3 %, 1/5 | not run | not worked out |
| 0 to 20° | 19.9 %, 0/5 | 91.5 %, 11/13 | 22/22, fit error 0.51 |

The wider ranges fail the tack comparison because its automatic sailor is sheeted at 20° close-hauled (it eases from
there, never pulls further in). With the sail then only part full the boat is slow before the tack starts (0.5 m/s at
0 to 20° against 2.3) and goes backwards. The speed test chooses its own sheet and hardly notices. So this shows that a
wider range and that fixed sheet do not go together; it does not show which is right for a real sail. In the helm probe
0 to 20° let the boat hold on a little better when rounding up (rudder in the middle, sheet held: 29° to the wind after
12 s against 25°; at 30° of heel with the rudder let go, largest heel 41° against 90°).

## 3. Separated flow: the curved plate (large α)

When the air can no longer follow the curve, the sail behaves like a curved plate: a force across the chord, plus a
smaller pull along the chord towards the mast.

    across the chord  CN = 1.378
    towards the mast  CT = 0.094 at 4 m/s apparent wind, 0.23 at 7 m/s (linear between)

Beyond 130° of attack (wind coming in from the leech) the force fades with sin α. Between 20° and 65° of attack the two
regimes are blended smoothly. This wide range is a fit, not a picture of where one real sail stalls.

## 4. Where it acts

36.4 % of the sail's height above the boom and 33 % of the foot aft of the mast, about 2.8 m above the water (Day 2017).
As the flow separates (since 2026-12-10, `Centre Moves Aft`) it moves aft with the same weight that blends the wing into
the plate (20° to 65° of attack), towards a flat plate's centre of pressure, 0.25 + 0.25 sin α of the chord (0.5 at 90°;
a fit to Fage and Johansen's 1927 measurements), never ahead of 33 %. Upwind the sail stays attached and the point does
not move; running it sits at about 48 % of the foot. The force goes to the hull at that point, and its torque about the mast swings the
boom; the boom's own swing changes the wind it meets, which damps it. Twist and mast bend move the point (below).

**The boom's push back** (switch Boom Rig > Reaction With Wing, on since 2026-12-05). The boat is one Rigidbody that
carries the boom's mass as if it were fixed, and it gets the whole sail force. What that leaves out is the boom swinging
relative to the boat. Boat and boom together can only change their momentum from outside, so the boat takes minus the
change of the swing's momentum each step: while the boom swings freely the sail's turn goes into the boom, not the boat,
and when it hits the sheet the boat gets the kick. The sail part swinging high up the mast also gives a roll and pitch
kick. Resting on the sheet nothing changes. The sheet is a hard stop with a small bounce (0.15, estimated), so the kick
arrives in one physics step; a real sheet stretches and spreads it.

**Mast bend.** The ILCA mast has no wires, so the sheet bends it and the sail's force sits further aft than on a straight
mast. Day (2017) reads an equivalent rake of 11° at the height of the centre of effort from photographs. The model's mast
rakes 3.9° there; the sim uses 10.6° (11° less the 0.4° the boat floats bow up), which carries the force 29 cm further
aft close-hauled. A beam bends in proportion to its load, so the shift is full only from a sail force of 300 N (about
close-hauled with the sailor fully hiked; the photographs give no wind or load, so this is assumed) and that share of it
below, the force smoothed over 0.3 s. The bend comes out between boom angles of 25 and 70° (assumed), and lessens as twist
lowers the force. The drawn mast does not bend. Effect in the speed test: about 2° more rudder to hold a course at 12 to
15 kn (weather helm), 0.1 to 1.3° at 6 and 9 kn, almost no change of speed.

Why it scales with the load: with the full shift at any load, a boat that had rounded up and slowed with the sheet in
could not bear away again, because the sail's force then acts about 0.33 m behind the centreboard's (helm probe,
`docs/test-suite.md`). Before 2026-12-04 afternoon the shift was full at any load.

### The picture: keeping a full sail full

The drawn cloth is still pushed triangle by triangle with the flat-plate law. Its front curves about 20° away from the
boom (10 % camber, deepest at 45 %), so below about 20° of attack that law pushes the front from the wrong side and it
caves in, while the wing model already calls the sail full from 10°. With the wing model on, the picture is therefore
pressed towards the leeward side in proportion to the wing's "filled" value, each part at least as if the air met it at
a sine of 0.35 (`SailCloth.fullSailPress`, chosen for looks; 0 = off). Below 10° the sail still flaps. Forces on the boat
are unaffected.

## 5. Flattening and twisting: depowering without easing the sheet

When the wind is too much for the sailor's weight, a real ILCA sailor first changes the sail's shape. Two numbers stand
for that, after Day (2017):

- **Flat** (1 down to 0.6; outhaul and cunningham): keeps that share of the lift of the attached flow. The induced drag
  goes with lift², so it falls faster than the lift: flattening is cheap.

      CL* = Flat · CL

- **Twist** (0 up to 0.3; vang): the top of the sail falls off and stops loading. The centre of effort comes down by
  that share of its height above the boom, which cuts the heeling lever, and the induced drag per lift² goes up
  (Jackson 2001, as used by Day):

      Z* = Z (1 − t)          induced factor = (1 + 8 t²) / (π AR) + 0.005

Backing the sail: `BoomRig.pushToDeg` (keys J / L) is the sailor's hand holding the boom at an angle, a spring and
damper on the boom angle limited to Push Max Torque (200 N·m, assumed: about 200 N by one hand 1 m behind the
gooseneck). It is a force between boat and boom, so the boat takes it back through the boom's swing, as with the sheet.
Pushed out to windward, the wind meets the sail's other face; the force law is the same on both faces (the cloth turns
inside out), so nothing else changes.

Keys: E / Q flatten / fill, C / Z twist off / close (gamepad: d-pad right / left, shoulders). Neither acts on the
separated flow downwind. Day's sailor uses a twist of 0.186 at 15 kn; the speed test's sailor flattens to 0.6 first,
then twists to 0.19, then eases the sheet (the order is assumed).

*Calculated* from Day's formulas; nothing here was measured on this sail. In the speed variants at 15 kn upwind,
depowering with flat and twist and depowering with the sheet alone gave the same speed (5.17 kn, both holding 8° of
heel). So in this sim they are another way to hold the boat down, with the sheet left in; they are not faster. Whether
they widen the narrow sheet range below enough for the keyboard has not been tried by hand.

## 6. Wind on everything else (`Air/Windage.cs`)

Hull topsides, mast and sailor are in the wind too. Each is a drag area (drag coefficient × projected area):

    F = ½ ρ V² · CdA, along the apparent wind at the part's own height
    CdA = front + (side − front) · |sin β|          β = apparent wind angle off the bow

| Part | Area | Cd | Basis |
| --- | --- | --- | --- |
| Hull topsides | front: beam × freeboard; side: length × (freeboard + ½ beam × 0.73 × sin heel) | 0.816 | areas and blend Day (2017), Cd ORC VPP 2023 table 5.10; freeboard 25.6 cm, length 4.34 m, beam 1.45 m measured on the mesh |
| Mast below the boom | 0.64 m × 63.5 mm | 0.8 | Day (2017) |
| Mast in the sleeve | 5.17 m × 57 mm | 0.15 | Day (2017); fades out between 60 and 120° apparent (assumed), where the tunnel data already include it |
| Sailor | skin area (DuBois) × 0.326 front, × 0.219 side | 1.075, 0.954, then −10 % clothing, −20 % cockpit | Penwarden et al. (1978) as used by Day; the blend and the sailor facing across the boat are assumed |

Sailor: 0.30 m² from ahead, 0.51 m² from abeam. Day gives the two areas but not which way the sailor faces. Since
2026-12-07 (switch Windage > Sailor Faces Across, assumed) the sailor sits on the side deck facing across the boat,
so wind from ahead meets the side of the body; before, it met the front (0.51 m² from ahead). At 30° off the bow the
two give the same area, so steady upwind sailing hardly changes; head to wind in a tack it is 40 % less drag. Not included: sheet, boom, vang, rigging lines, and the way hull, sailor
and sail shade each other. The sailor's area does not change with hiking. Ducking (2026-12-18, Windage > Duck Factor 0.5,
assumed): while the tack comparison's sailor crouches under the boom in the turn, the sailor's area is halved; nothing else sets it.

Close-hauled this holds the boat back by 7 N in 6 kn, 15 N in 9 kn and 35 N in 15 kn; downwind it gives 1 to 2 N of push.
It is the largest single change to the sim's upwind speed (+0.37 kn at 9 kn and +0.66 kn at 15 kn without it).

Two comparisons, worked out from the formulas with the same wind at every height, not logged by the sim:

- At 15 kn upwind hull, mast and sailor make about 60 % of the total aerodynamic drag. Day reports more than 60 % there.
  With the wind weaker near the water the share is nearer half.
- Near an apparent wind of 28°, sail plus hull and mast (no sailor) come to a drag coefficient of about 0.28 upright.
  Flay's scale-model tunnel test, quoted by Day, measured about 0.27; Day's own prediction for that condition is 0.20.
  Day's inputs for that figure are not all given, so the difference could not be traced.
  **Corrected 2026-12-10:** Flay's 0.27 is on the sail's cloth area with its roach (about 8.35 m²), the sim's 0.28 on
  7.06 m² (luff × foot / 2). On 7.06 m² Flay's figures are drag 0.32 and lift 1.53 to 1.61, against the sim's 0.28 and
  1.37 to 1.40: the sim's sail force is about 15 % low upwind, because the ORC coefficients it was fitted to are per
  cloth area too ([`results-log.md`](results-log.md), "Speed gap to Day"). Changed the same day (section 1): on the
  cloth area the sim's lift at 28° is 1.36 against Flay's 1.30 to 1.36, and the drag about 0.26 against 0.27.

**Checked on 2026-12-05** (no model change). The code follows Day's section 2.5 term for term (topsides areas with the
heel correction and the |sin β| blend, centre at 0.66 of the freeboard, mast 0.8 / 0.15, crew from DuBois and
Penwarden with -10 % and -20 %), and a hand calculation from the speed test's upwind legs reproduces the logged drag
(6 and 9 kn: 11.8 and 24.9 N against 11.8 and 25.1). Split along the boat, from that calculation (upright areas; the
8° of heel at 12 and 15 kn adds about 30 % to the hull):

| Wind | Apparent wind | Hull | Sailor | Mast | Logged total | Sail drive |
| --- | --- | --- | --- | --- | --- | --- |
| 9 kn | 27° | 13 N | 10 N | 2 N | 25 N | 88 N |
| 15 kn | 30° | 30 N | 20 N | 4 N | 61 N | 141 N |

What this means and where it is weak:
- Day's prediction carries the same wind drag in the same uniform wind (his paper states no gradient; his apparent wind
  upwind is 27 to 33°, the sim's 26 to 30°). So wind drag does **not** explain the gap to Day. It can explain part of
  the gap to the measured 9 and 12 kn points (6 and 10 % slow), where no one's method has been checked.
- The **hull topsides** are half of it. Their drag area grows with |sin β| and all of it acts along the apparent wind:
  at 27° that is 1.6 times the frontal value. For a long, low body nearly in line with the wind, cross-flow theory
  would make the sideways part grow with sin² β and push mostly sideways, leaving about 6 N along the boat at 9 kn and
  13 N at 15 kn instead of 13 and 30 (calculated, not tried in the sim). The ORC formula it comes from was made for
  yachts, where topsides are a small share of the drag. Untested either way; the hull mesh is also 3 to 4 % longer
  and wider than an ILCA (4.34 x 1.45 m).
- The **sailor** comes from people standing in a wind tunnel in everyday clothes (Day: no sailing data exist), with
  the lowest drag coefficient measured. The area does not change with hiking, and the 20 % cockpit shelter is kept
  when the sailor is hiked outside the boat.
- Before 2026-12-23, with the wind the same at every height (chosen), hull and sailor at 0.2 to 0.8 m above the water get the same wind
  as the sail at 2.8 m. A sea-surface profile would give them about 50 to 70 % of the sail-height force on the true
  wind, and less of a reduction on the apparent wind (calculated).
- Tried as a speed variant on 2026-12-05 (switch Windage > Hull Cross Flow, off by default): wind drag along the boat
  25 -> 18 N at 9 kn and 61 -> 39 N at 15 kn upwind, speed +0.16 kn (4.77) and +0.45 kn (5.49). That brackets the
  hull's share; neither law is measured for this hull ([test-suite.md](test-suite.md#speed-variants-diagnostic)).
- Since 2026-12-23 the profile is on by default (Windage > Wind Slows Near Water): each part gets the true wind of its own height, W ln(h/z0) / ln(sail centre/z0), 2.90 m on the ILCA, with z0 = 0.0002 m; the sail keeps the stated wind. About 0.71 of the
  wind for the hull and 0.85 for the sailor. It mends the recovery after a tack and makes the boat 3 to 8 % fast upwind ([results-log.md](results-log.md)).
- Only one outside check exists: Flay's 1/6-scale tunnel model (sail, mast and topsides, no sailor), above. On the
  same area it was about 15 % above the sim in both lift and drag (corrected 2026-12-10; it seemed to agree before).
  With the sail force on its cloth area since then, both agree within about 5 %. The split between hull and sail is
  not measured.

## Where the sail's numbers come from

| Value | Number | Basis |
| --- | --- | --- |
| Aspect ratio AR | 4.5 | Chosen (effective value for a small mainsail) |
| Lift slope | 4.35 /rad | Lifting-line theory from AR |
| Camber factor k | 0.65 | Chosen: the data cannot determine it (fits gave 0.03 to 0.81 with the same quality) |
| Luffing range (empty, full) | 0°, 10° | Chosen (15° and 20° tried, above) |
| Refill time | 0.3 s | Assumed |
| Rounding of the lift's top n | 2 | Chosen (2026-12-05; 0 = hard cap) |
| CLmax, its loss with the boom, stall start and width, CDv | 1.67, 0.0105, 20°, 45°, 0.032 | Fitted to the ORC "low lift" mainsail, Day (2017) Table 1, with n = 2 (hard cap: 1.47, 0.0082, 14°, 50°, 0.042). Four fit seeds gave 1.59 to 1.67, 0.0089 to 0.0105, 20 to 26°, 37 to 45°, 0.032 to 0.050 |
| Plate force CN, pull CT | 1.378, 0.094 / 0.23 on 7.06 m², times 7.06 / A | Fitted to the ILCA 7 wind tunnel, Magnander & Larsson (2023), on its area |
| Sail area A | 8.35 m² (7.06 before 2026-12-10) | Measured from the class sail plan (cloth area with the roach) |
| Centre of effort | 0.364, 0.33 | Day (2017) |
| Flat, twist and their limits; mast rake upwind | 0.6 to 1, 0 to 0.3; 10.6° | Day (2017) |
| Where the mast bend comes out | boom 25 to 70° | Assumed |
| Sail force for the full bend | 300 N | Assumed |

`tools/fit_sail_wing.py` is a copy of the force law in Python: it prints the tables below without
Unity, and `--refit` repeats the fit of the upwind numbers. Keep it in step with `SailWing.cs`.

## How it is checked

`Tools > Boat > Tests > Run Sail Aerodynamics Only` (see [test-suite.md](test-suite.md)).
Results of 2026-12-10, boat held still (flat 1, twist 0, no windage), each case at the sheet angle that gives most
drive, coefficients on the cloth area:

| Apparent wind angle | Sheet | Lift sim / ORC | Drag sim / ORC | Drive sim / ORC | Side |
| --- | --- | --- | --- | --- | --- |
| 28° | 2.5° | 1.36 / 1.35 | 0.18 / 0.17 | 0.48 / 0.48 | 1.28 |
| 60° | 29.5° | 1.21 / 1.24 | 0.19 / 0.23 | 0.95 / 0.96 | 0.77 |
| 90° | 51° | 1.05 / 1.13 | 0.30 / 0.48 | 1.05 / 1.13 | 0.30 |
| 120° | 64° | 0.80 / 0.84 | 0.79 / 1.02 | 1.09 / 1.24 | 0.28 |

At 90 and 120° most of the force is the separated-flow plate, which keeps the tunnel's newtons, so per cloth area it
drives 7 and 12 % less than the ORC table (the 120° drive is outside its limit). On 2026-12-04, with both on 7.06 m²,
the four rows matched within 0.05. Refitting the upwind numbers on the cloth area (`--refit`, 2026-12-10) pushed CLmax
to the end of its range (1.9) and still left 120° 10 % low, so the fitted values were kept: on the same area the ORC
table and the ILCA tunnel disagree by about this much, here and at 150 and 180° below.

ILCA 7 wind tunnel: all 22 values the suite now runs are within tolerance. Before the suite was shortened it ran 26
(apparent wind 150 to 190°): wing model 26 of 26, earlier model 16 of 26.

**Read this as calibration, not validation.** The upwind numbers were fitted to the ORC table, and the plate values to
the tunnel (the final upwind fit also looked at the tunnel values). A match shows the model can represent those data,
not that it predicts something independent of them. The ORC table is itself a rating-rule model of a typical mainsail,
not a measurement of an ILCA sail.

Where it does not match: at 150° the ORC table gives much less lift (0.30) than the model has at its best sheet (0.56
on the cloth area), and at 180° it gives a little negative lift (−0.11) where the model has none. On the same area the
tunnel's force at 150 and 180° is 9 to 13 % below the ORC table's (drive 1.17 against 1.29 and 1.35, offline copy);
the model follows the tunnel.

## Sailing with it

The table and probe runs in this section and the next are of 2026-12-03: 156 kg, no wind drag, no flat or twist, and the
larger centreboard and rudder of that day. They have not been repeated.

Close-hauled (apparent wind 32°) the side force responds to the sheet like this (coefficient on 7.06 m²):

| Sheet | 0° | 12° | 20° | 24° | 28° | 32° |
| --- | --- | --- | --- | --- | --- | --- |
| Side | 1.36 | 1.26 | 1.20 | 0.96 | 0.31 | 0.06 |
| Drive | 0.49 | 0.57 | 0.55 | 0.44 | 0.08 | −0.10 |

- The sail is far stronger upwind than before. In 8 m/s (15.5 kn) the boat has to be depowered by easing the sheet, as a
  real ILCA does (Day 2017 has the ILCA starting to depower upwind at about 9 kn).
- From 0° to 20° of sheet the side force changes little; most of the change happens between 20° and 28°. Flat and twist
  (section 5) are the other way to bring it down.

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

Trim that the speed test's automatic sailor ended up with (2026-12-04, flat water; sheet = largest boom angle):

| Course to the wind | Wind | Sheet | Flat / twist | Hiking |
| --- | --- | --- | --- | --- |
| 45° | 6 to 9 kn | 7° | 1 / 0 | 0.4 to 0.8 |
| 45° | 12 kn | 7° | 0.93 / 0 | full |
| 45° | 15 kn | 7° | 0.67 / 0.09 | full |
| 90° | 12 kn | 31° | 1 / 0 | 0.5 |
| 150° | 9 to 12 kn | 70° | 1 / 0 | 0.2 |

## Strong wind: why the boat gets knocked down

(Worked out for the 156 kg boat of 2026-12-03 with the sheet as the only control. The sailor with 5 kg of clothing now
holds 782 N·m.) Hiking fully, the boat can hold about 1000 N·m (hull and sailor). With the sail's
centre of effort about 3.2 m above the centreboard, that is about 300 N of side force, **in any wind**. Everything above
that has to be got rid of, here with the sheet alone.

| Wind | Side coefficient the boat can hold | Sheet that gives it (boat upright) | Change per degree of sheet |
| --- | --- | --- | --- |
| 16 kn | 0.80 | 26° | 210 N·m |
| 20 kn | 0.56 | 29° | 280 N·m |
| 25 kn | 0.39 | 32° | 340 N·m |
| 30 kn | 0.29 | 34° | 380 N·m |

Calculated from the force law and the righting curve (close-hauled, 5.3 kn boat speed). A sheet at 8° gives a
coefficient of about 1.3, and the sail goes from there to almost nothing within a narrow range of boom angles. In practice
heel takes some load off, so the values the automatic sailor settled on are 2 to 3° less.

Measured in the sim (`TestResults/archive/strong_wind_report.txt`):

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
holding limit (130 to 180 N), because the loaded part of the sail is lower and not every height luffs at once. The Twist
control (section 5) lowers the centre of effort and adds drag but still treats the sail as one wing, so it does not
spread the luffing over height.

## Not modelled

- The sail controls themselves (outhaul, cunningham, vang): only their effect, as Flat and Twist.
- Camber and twist do not react to wind strength, sheet tension or mast bend; the drawn sail does not change shape with
  Flat, Twist or mast bend.
- Spilling wind (Day's third depowering step).
- A centre of effort that moves with the angle of attack.
- The force follows the wind instantly (no delay in building up lift, so pumping is not represented).
- Wind drag of sheet, boom and rigging, and the hull, sailor and sail shading each other.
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
