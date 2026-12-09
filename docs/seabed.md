# Seabed and shallow water

Added 2026-12-09. A sea bottom made from a Unity Terrain that the boat can run aground on, with shallow water tinted.
The waves do not change with depth (tried and removed, below). Code: `Environment/Seabed.cs`, `Water/SeabedContact.cs`,
the tint in `Graphics/GerstnerWaterCommon.hlsl`; sample bottom from `Tools > Boat > Seabed`.

The test suite switches the Seabed off while it runs.

## The bottom (`Seabed`)

The terrain's heights are read into a grid (one sample per heightmap point; 513 × 513 for the sample, 2.3 m apart) and a
GPU texture. The depth anywhere is the calm water level minus the bottom, interpolated between samples. Outside the
terrain the sea is deep. The outer **Edge Fade** band (100 m, chosen) is blended to deep water, so a terrain that ends
at 40 m does not make a step at its edge. Painting the terrain re-reads the grid.

## Waves over the bottom: tried and removed (2026-12-09)

The waves do not change with depth: the open-sea waves run up to the shore, and the shoreline is where the water surface
meets the terrain. Over 2026-12-09 these were built and then removed by the author's choice, because the result looked
wrong (odd waves running back off the shoreline):

- shoaling (Ks = √(cg₀/cg)), the flattened orbits (coth kh) and depth-limited breaking (Hs ≤ 0.6 h, Thornton and Guza),
  from linear wave theory, on a 64-depth table shared by the shader and the hull's sampling;
- refraction: each wave's phase solved over the terrain (eikonal |∇S| = k(h), fast marching), with the ray-tube height
  factor; offline it matched Snell's law on a straight beach (direction within 0.5°, wavenumber within 0.5 %);
- surf foam on the breaking crests, and a floor that kept short chop in the shallows.

The code is in the history (commits "Add a seabed", "Refract waves over the seabed", "Keep short chop in the
shallows"). A likely cause of the backward-running waves was the phase field near the shoreline: the grid (9 m) is
coarse there and interpolates between water and land nodes, and first-arrival fronts that wrapped round the island
meet the shore from behind. Not investigated further.

**Shallow tint** (look only): the water takes on `Seabed > Shallow Color` (0.10, 0.36, 0.38) where shallow, fading to a
third at `Shallow Color Depth` (1.5 m); both chosen.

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
