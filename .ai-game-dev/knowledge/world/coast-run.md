# Panama City Beach coast run

Race from the west end of Panama City Beach to the Hathaway Bridge at the east end.
Implemented as a procedural world, not authored art: the saved scene
`Assets/Scenes/PanamaCityBeach.unity` holds only a sun, car, race, chase camera and a
`PcbCoastRunner`; everything else is built at load.

## Decisions and why

**Route compressed from ~21 km to ~6.4 km.** The real strip is Front Beach Road for about
13 miles. At the prototype's 30 m/s top speed a faithful length is an 11+ minute drive and
a huge amount of generated geometry. The compressed course keeps the landmark order
(Carillon Beach → Pineapple Villas → Tidewater → Pier Park → City Pier → Surfside →
Thomas Drive → East End → bridge approach → bay crossing → span) and the shape of the
turn north onto US-98, so it still reads as PCB west-to-east. What it drops is distance
between landmarks.

**One mesh per material per 600 m chunk.** The previous district was cubes as objects. A
6 km corridor with condos, palms and beach furniture that way would be tens of thousands
of objects and draw calls. `PcbMeshBuilder` accumulates world-space triangles per material
and `PcbCityBuilder` emits one mesh per (material, 600 m of route): about 215 static
batches and 508k vertices for the whole city, and frustum culling can reject the sections
behind and ahead of the car. A single 6 km mesh per material was measurably worse because
nothing ever culled. Cost: props cannot be moved or toggled individually, and any future
gameplay that needs per-object buildings must break the batching deliberately.

**Collision is coarse on purpose.** One box for the island, one closed prism MeshCollider
for the bridge deck, two mesh strips as track walls at the kerb line. Buildings have no
colliders. This keeps physics cheap and guarantees the car cannot fall out of the world,
at the cost of not being able to crash into a specific building. Walls are 1.5 m thick so
a 30 m/s car cannot tunnel through them in one physics step.

**Runtime textures instead of imported art.** Small procedural textures (asphalt, sand,
stucco window facades, water, wood, checker) give surface detail with no asset downloads
and let facade windows tile from world-space UVs. Materials set tiling via
`_BaseMap` texture scale, so mesh UVs stay in metres.

**The scene shell is disposable.** Because nothing in `PanamaCityBeach.unity` is
hand-authored, `Drip Kings > World > Rebuild Panama City Beach Scene` can regenerate it.
Do not start hand-placing objects in it without moving the generator first, or a rebuild
will discard them.

## Known constraint: the bridge climb

`ArcadeCarController` freezes X/Z rotation, so the car body cannot pitch on the bridge
grade. The grade is kept near 2% and the coupe visual (not the physics body) is what
should tilt. If the bridge is ever made steeper, the controller needs ground alignment
rather than the world being reshaped.
