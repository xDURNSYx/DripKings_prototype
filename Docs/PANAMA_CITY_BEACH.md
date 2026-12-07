# DRIP KINGS — Panama City Beach Coast Run

Status: procedural world and race wiring implemented and compiling; **visual and driving
verification in the Unity Editor is still required** (see Validation below). Unity
6000.3.2f1, branch `feature/mvp-driving-sprint`.

## What this is

A single race from the **west end of Panama City Beach** to the **east end bridge**.
The route follows Front Beach Road east along the Gulf, turns north at the east end onto
US-98, and finishes on the span of the **Hathaway Bridge** over St. Andrew Bay.

The real strip is roughly 21 km. The game course keeps the landmark order, coastline
shape and bridge finale at **~6.4 km** so it is a race, not a road trip.

## Route and gates

Start banner at 60 m, then twelve checkpoint arches, each named for the place it stands at:

| # | Station | Landmark |
|---|---------|----------|
| — | 60 m | WEST END · CAMP HELEN (start banner) |
| 1 | 480 m | Carillon Beach |
| 2 | 980 m | Pineapple Villas |
| 3 | 1480 m | Tidewater Condos |
| 4 | 1980 m | Pier Park (SkyWheel) |
| 5 | 2480 m | City Pier |
| 6 | 2980 m | Surfside Boardwalk |
| 7 | 3450 m | Thomas Drive |
| 8 | 3850 m | East End · St. Andrews |
| 9 | 4220 m | Hathaway Bridge Approach |
| 10 | 4800 m | Bay Crossing |
| 11 | 5400 m | Hathaway Span |
| 12 | 6000 m | FINISH · EAST END BRIDGE |

## What is in the world

Everything is generated at load time by `PcbCoastRunner` / `PcbCityBuilder`; the saved
scene is a small shell (sun, car, race, camera, runner) with no baked geometry, so it can
be regenerated at any time.

- **Road**: 14 m four-lane boulevard with double-yellow centre line, dashed lane dividers,
  white edge lines, kerbs and sidewalks, following a 6.2 km Catmull-Rom centreline.
- **Beach**: sand beach sloping into the Gulf, dune line with sea oats, beach access
  walkovers, lifeguard towers, umbrellas, and a moving water plane.
- **Gulf front**: high-rise condo towers with balcony slabs, glass railings, a setback
  crown, a parapet ring and rooftop mechanical plant; low-rise gulf-front motels and pool
  decks between them.
- **Inland**: strip retail with awnings, shop signage, hotels, a gas station with canopy,
  parking lots, parked cars with wheels, palms with round tapered trunks, streetlights,
  cross streets with signals and zebra crossings, billboards.
- **Landmarks**: start gantry, "Panama City Beach" welcome sign, spinning SkyWheel,
  City Pier out over the water, and the Hathaway Bridge: girder deck, piers, parapets,
  deck lighting, twin pylons and stay cables.
- **Lighting**: late-afternoon sun, procedural sky, linear haze fog, trilight ambient,
  shadow distance raised to 220 m while this scene is loaded (restored on exit).

Surface detail comes from small procedural textures (asphalt, concrete, sand, dune grass,
water, wood, roof gravel, stucco window facades, checkers) generated at runtime — no
imported art, no external downloads.

The player car is not part of this scene's generator: `RaceCarVisuals` lofts its shell
(`CarBodyMesh`) over the shared physics cube, with wheels that spin and steer, glazing and
lit lamps. It belongs to the MVP rather than the coast run, so the test track gets the same
car.

## Look and lighting

The grade lives in `Assets/Settings/VolumeProfiles/PCB_CoastRun.asset` and is regenerated
from code by `Drip Kings > World > Rebuild Coast Run Look` (`Assets/Editor/PcbLook.cs`),
so it is reproducible and reviewable rather than hand-tuned YAML:

- **ACES tonemapping** with +0.45 exposure, contrast +14, saturation +10 and a warm
  white balance. ACES holds the sunlit sand and the shaded shopfronts in one exposure.
- **Bloom** 0.6 at a 0.82 threshold with a warm tint — the low sun on chrome, glass and
  the water is most of the late-afternoon read.
- **Vignette** 0.24.
- **SSAO** is active on `PC_High_Renderer` (radius 0.55 m, intensity 0.55).
- **MSAA 4x** is on in `PC_High`; the cables, spokes and lane lines were aliasing badly
  at 1x.

Every textured material also gets a **procedural tangent-space normal map** built from
its own albedo luminance at the same tiling, so asphalt grain, concrete stipple, sand,
plank gaps, facade window reveals and the water chop have real relief. The meshes carry
per-face tangents from the UV gradient (`PcbMeshBuilder.TangentOf`) so the maps have a
frame to work in.

## Performance shape

Geometry is accumulated into **one mesh per material per 600 m of route** (~211 draw
batches, ~474k vertices for the whole city) rather than thousands of GameObjects, and
split by distance so frustum culling rejects the sections the camera cannot see.
Collision is deliberately coarse:

- one box collider for the island,
- one mesh collider for the bridge deck,
- two mesh colliders for the track walls either side of the carriageway.

Buildings, palms and street furniture carry no colliders: the track walls at the kerb line
keep the car on the course. Reported batch/vertex counts are logged as
`DRIP_KINGS_PCB_CITY`.

## How to open and regenerate

1. `Drip Kings > World > Create Panama City Beach Scene` (refuses if the scene exists)
   or `Drip Kings > World > Rebuild Panama City Beach Scene` (regenerates).
2. Open `Assets/Scenes/PanamaCityBeach.unity` and press Play.
3. From the title menu: `START > COAST RUN` loads the same scene (it is in Build Settings
   after the menu and the test track).

Headless scene generation:

```powershell
& "<UNITY_EDITOR_EXE>" -batchmode -nographics -quit -projectPath (Get-Location).Path `
  -executeMethod DripKings.EditorTools.CreatePanamaCityBeachScene.Rebuild -logFile ".\\pcb-scene.log"
```

## Controls

WASD / arrows drive, SPACE e-brake, SHIFT foot brake, R restart, ESC menu.
The coast run has its own HUD (next landmark, distance, gate count, timer, route rail);
the stock four-gate readout is hidden in this scene.

## Validation

Run `Drip Kings > World > Run Panama City Beach Smoke Tests`. It checks the route maths
(length, continuity, elevation, east-end turn), landmark spacing, palette materials, that
the full city builds, that one trigger exists per gate, and that twelve gates finish the
run exactly once. Success logs `DRIP_KINGS_PCB_SMOKE_PASS` with route length, batch,
vertex and gate counts.

Recorded run (Unity 6000.3.2f1, Editor):

```
DRIP_KINGS_PCB_SMOKE_PASS: coast run route, city, gates and race wiring verified.
route=6432m batches=211 vertices=473706 triangles=157132 gates=12
```

The scene was also played in the Editor and inspected from rendered screenshots at the
start line, Pier Park, the bridge approach and mid-span: the road, kerbs, markings,
palms, condo facades, gate banners, SkyWheel, beach, sea and HUD all render, and the car
sits on the road at the start (y 0.5) rather than falling through. Kerbs and sidewalks
stop at the bridge approach, so no pavement hangs over the bay.

Still to be verified by a human: how it actually drives, frame cost in a standalone
build on the target machine (Editor play mode measured ~20-23 fps while the Editor was
also busy, which is not a build measurement), the feel of the bridge climb, and whether
the HUD reads well at 1080p.

## Known limitations

- Landmark buildings are procedural masses, not modelled real properties; names are
  place-based, signage is generic.
- The bridge climb relies on the visual coupe tilting to the road; the physics body stays
  level (rotation is frozen by `ArcadeCarController`). The grade is gentle (about 2%).
- No traffic, pedestrians, or AI opponents.
- Water is a scrolling textured plane, not simulated.
- The coastline is compressed to a race-able length, and the bay crossing is simplified
  to a straight span with two pylons.
