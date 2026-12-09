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

Each of the sea's waves keeps its open-sea wavelength, direction and speed; what changes with the local depth h is its
height and the shape of the water's orbits. All three effects are textbook linear (Airy) wave theory:

| Effect | What it does | Basis |
| --- | --- | --- |
| Shoaling | A wave carries its energy at the group speed cg. In shallow water cg drops, the energy bunches up and the wave grows: height × Ks = √(cg₀ / cg). Ks dips to 0.91 at kh ≈ 1.2, passes 1 again at kh ≈ 0.6 and rises without limit towards the shore. | Theory (energy flux kept; crests meeting the depth contours head on; no bottom friction) |
| Flat orbits | The water near the surface swings coth(kh) times further to and fro than it moves up and down, so the hull feels a stronger surge. | Theory |
| Breaking on the depth | The sea's significant height cannot exceed **Breaking Ratio** × h (0.6). Where shoaling would push it higher, every wave is scaled down by the same factor; that share is shown as surf foam. | Thornton and Guza (1983): rms height 0.42 h in the surf zone, × 1.42 for the significant height. Measured on real beaches, applied here as a cap |

k h comes from the dispersion relation ω² = g k tanh(k h) with the open-sea ω² = g k₀ (Newton's method from Eckart's
estimate). The factors depend only on the wave and the depth, so they are worked out for 64 depths, spaced evenly in
√h up to one longest wavelength (deeper than that every wave is a deep-water one: k h > 2π), and looked up. The same
table drives the drawn surface (GPU) and the sampling the hull and foils use (CPU), so what you see is what the boat
feels. A last factor keeps the crests from folding over where the orbits flatten (the sum of Q k a stays within the
Choppiness).

Example, 7.9 kn of wind: significant height 0.44 m, peak wavelength 13.7 m. The peak waves start to feel the bottom
at about half their length (7 m deep), are at their lowest (Ks 0.91) at 2.2 m, back to open-sea height at 0.8 m, and the
sea breaks where it is shallower than about 0.7 m (0.44 / 0.6), on the sample beach the last 8 m or so before the sand.

**Not modelled** (each needs the phase of every wave integrated over the bottom, not a local factor): the shorter
wavelength and slower speed in shallow water, the crests turning to face the shore (refraction), waves bending round
the island (diffraction) and bouncing off it (reflection). Also no bottom friction, no set-up of the mean level in the
surf, no currents, and no change to the hull's own wave-making in shallow water (the thin-ship model assumes deep water).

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
