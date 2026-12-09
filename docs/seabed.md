# Seabed and shallow water

Added 2026-12-09. A sea bottom made from a Unity Terrain, waves that change with the depth over it, and a boat that can
run aground. Code: `Environment/Seabed.cs`, the shallow-water part of `Environment/GerstnerWaveController.cs`,
`Graphics/GerstnerWaterCommon.hlsl`, `Water/SeabedContact.cs`; sample bottom from `Tools > Boat > Seabed`.

Without a Seabed (or with the component switched off) everything is as before: the shallow-water factors are exactly 1,
so open-sea waves and forces come out bit for bit the same. The test suite switches the Seabed off while it runs.

## The bottom (`Seabed`)

The terrain's heights are read into a grid (one sample per heightmap point; 513 × 513 for the sample, 2.3 m apart) and a
GPU texture. The depth anywhere is the calm water level minus the bottom, interpolated between samples. Outside the
terrain the sea is deep. The outer **Edge Fade** band (100 m, chosen) is blended to deep water, so a terrain that ends
at 40 m does not make a step in the long swell at its edge. Painting the terrain re-reads the grid.

## Waves over the bottom (linear wave theory)

What changes with the local depth h is each wave's height and the shape of the water's orbits (this section) and,
with **Refraction** on, its wavelength, direction and a second height factor (next section). The effects here are
textbook linear (Airy) wave theory:

| Effect | What it does | Basis |
| --- | --- | --- |
| Shoaling | A wave carries its energy at the group speed cg. In shallow water cg drops, the energy bunches up and the wave grows: height × Ks = √(cg₀ / cg). Ks dips to 0.91 at kh ≈ 1.2, passes 1 again at kh ≈ 0.6 and rises without limit towards the shore. | Theory (energy flux kept; crests meeting the depth contours head on; no bottom friction) |
| Flat orbits | The water near the surface swings coth(kh) times further to and fro than it moves up and down, so the hull feels a stronger surge. | Theory |
| Breaking on the depth | The sea's significant height cannot exceed **Breaking Ratio** × h (0.6). Where shoaling (and refraction's focusing) would push it higher, every wave is scaled down by the same factor; that share is shown as surf foam. | Thornton and Guza (1983): rms height 0.42 h in the surf zone, × 1.42 for the significant height. Measured on real beaches, applied here as a cap |

k h comes from the dispersion relation ω² = g k tanh(k h) with the open-sea ω² = g k₀ (Newton's method from Eckart's
estimate). The factors depend only on the wave and the depth, so they are worked out for 64 depths, spaced evenly in
√h up to one longest wavelength (deeper than that every wave is a deep-water one: k h > 2π), and looked up. The same
table drives the drawn surface (GPU) and the sampling the hull and foils use (CPU), so what you see is what the boat
feels. A last factor keeps the crests from folding over where the orbits flatten (the sum of Q k a stays within the
Choppiness).

Example, 7.9 kn of wind: significant height 0.44 m, peak wavelength 13.7 m. The peak waves start to feel the bottom
at about half their length (7 m deep), are at their lowest (Ks 0.91) at 2.2 m, back to open-sea height at 0.8 m, and the
sea breaks where it is shallower than about 0.7 m (0.44 / 0.6), on the sample beach the last 8 m or so before the sand.

## Refraction (`WaveRefraction`, added 2026-12-09)

Switch: `GerstnerWaveController > Refraction` (on), grid `Refraction Resolution` (128 nodes per side, chosen: 9.4 m
apart on the sample terrain, so features smaller than about 20 m are smoothed out).

A wave keeps its frequency as it runs into shallow water, so by the dispersion relation its wavenumber grows to k(h):
the crests close up and slow down. The part of a crest in shallower water lags, so the crest swings round to face the
shallows. This is geometric optics for water waves (theory): the crests are lines of equal phase S with |∇S| = k(h)
(the eikonal equation), and the wave travels along ∇S. For each wave, S is solved over a grid on the terrain with the
fast marching method, starting from the open-sea plane wave at the edges it enters through. It gives the first wave to
arrive, so behind the island the wave that wrapped round its ends wins and the two fronts meet in a line in the lee.

Where neighbouring rays spread apart the same energy covers a longer crest and the wave gets lower; where they converge
it gets higher: refraction factor Kr = √(b₀ / b) for ray spacing b (theory; energy flux kept between rays). It is
integrated along the rays from d(ln b)/ds = ∇·n. At a focus (caustic) theory gives infinite height; there Kr is cut at
2.5 (chosen) and smoothed over two grid cells (chosen), standing in for the diffraction that keeps real waves finite.
The breaking cap then sees the energy-weighted Kr of the whole sea, so focusing also brings breaking forward.

The wavelength comes from the dispersion relation at each node and the direction from ∇S (where the fronts from two
sides of the island meet, the phase has a kink and its slope is not the local wavenumber). Each wave's field (phase
offset from the open-sea plane wave, local wavevector, Kr) is uploaded as one slice of a texture array; the shader and
the hull's sampling read the same fields. The edge band blends back to the open-sea wave. Fields are worked out on a
worker thread (6 ms per wave at 128 × 128, measured offline) whenever a wave is born on a new heading or its wavenumber
moves by 1 %; until a wave's field is ready it is drawn unrefracted.

Checks (offline, the solver alone, 2026-12-09):
- Straight beach, depth 20 → 1 m, 6 s wave at 45°: wavenumber within 0.5 % of the dispersion relation (2.6 % at
  1.4 m), direction within 0.5° of Snell's law (k sin θ constant), Kr within 2 % of √(cos θ₀ / cos θ). Theory vs theory:
  this checks the numerics, not the physics.
- Sample island, 13.7 m wave from the south: the crests turn to face each shore (on the west shore 52° from the open-sea
  heading), the lee 20 m off the north shore gets waves running south at Kr 0.28, and 180 m off they are back to the
  open-sea heading and height.

**Shore chop** (`GerstnerWaveController > Shore Chop` 1, `Shore Chop Wavelength` 3 m; both chosen, 2026-12-09): the
short waves keep their open-sea height in the shallows whatever breaking, the depth cap or an island's shadow does to
the swell (still shoaled, never above Ks = 1, and gone where the bottom is dry). Basis: the wind raises chop again within
a few metres of fetch, so real water is never flat up to the waterline; this is that idea used as a rule, not a model
of wind-wave growth. Waves shorter than 1.5 m count fully, fading out to none at 3 m. The drawn water and the sampling
the hull feels use the same rule.

**How the surf is drawn** (look only, no effect on the physics; 2026-12-09). Switched off for now by the author's choice
(`Seabed > Draw Surf`, off: the look is not right yet); the waves still shoal, refract and break, only the foam is gone: the shallow tint fades to a third at
1.5 m deep (`Seabed > Shallow Color Depth`, chosen; it was 3 m and washed the whole shelf pale), colour (0.10, 0.36, 0.38)
(chosen; was (0.25, 0.62, 0.58), too light against the water's own colour). Where the sea is
breaking on the depth, the tops of the larger waves turn white: a point is a roller where the surface stands more than
about half the local significant amplitude above calm water, so the rollers follow the refracted crests along the
shore. The foam map (the foam that trails behind crests and fades over 3 s) injects foam at the same rollers and uses
the same shoaled, refracted waves as the drawn surface (shared code in `Graphics/GerstnerShallow.hlsl`). Before this,
every point in the surf zone was foamed whatever its place on the wave, which drew a white blanket, and the trail foam
came from the open-sea crests, which are not there over the bottom.

**Not modelled:** diffraction (the shadow edges are sharper than real, softened only by the grid and the smoothing),
reflection off the shore, wave–wave crossing in the lee (only the first arrival), bottom friction, set-up of the mean
level in the surf, currents, and the hull's own wave-making in shallow water (the thin-ship model assumes deep water).

## Running aground (`SeabedContact`)

Every face of the physics hull and of the centreboard and rudder meshes is a contact point with its face's area. A point
below the bottom is pushed out along the bottom's normal by a pressure of **Stiffness** (10⁵ N/m² per metre in) plus
**Damping** (3000 N/m² per m/s into the bottom); it never pulls. Sliding is resisted by Coulomb friction, coefficient 0.4
(assumed, glass fibre on wet sand), faded in linearly below 0.1 m/s of slip so a resting boat does not jitter.

All four numbers are chosen or assumed, not measured. The stiffness is far below real sand (roughly 100 × stiffer) so
that the 0.02 s step stays stable with the whole bottom aground: the boat's weight on 0.5 m² sinks about 3 cm into it.
Nothing is checked while the bottom is more than 6 m below the boat. The HUD shows the depth under the boat near a
seabed, and AGROUND while any point touches.

Checked 2026-12-09 by eye only: the boat put in 0.75 m of water off the sample beach with the board down stopped from
2 kn to 0.3 kn within about 5 s, sat steady on its board and heeled a few degrees, with no bouncing.

## Sample bottom

`Tools > Boat > Seabed > Create Sample Seabed` builds a made-up 1.2 km square north of the start (z 150 to 1350 m,
40 m deep at its edges): an island 240 m across at (100, 650) with a 17 m hill, a beach that shelves gently at first
(depth = 0.15 d^(2/3) + 0.0005 d², d metres from the shore, shaped like a sandy beach's equilibrium profile near the
shore) and a sand bank 0.5 m deep at (-220, 380). The start and the test course stay in open water. The terrain data and
textures are in `Assets/Graphics/Terrain`.
