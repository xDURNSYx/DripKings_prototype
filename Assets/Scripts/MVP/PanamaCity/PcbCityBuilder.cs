using System;
using System.Collections.Generic;
using UnityEngine;

namespace DripKings.MVP.PanamaCity
{
    public sealed class PcbCityResult
    {
        public int Renderers;
        public int Vertices;
        public int Triangles;
        public readonly List<Transform> Spinners = new List<Transform>();
    }

    /// <summary>
    /// Builds the Panama City Beach barrier island along the route: Front Beach Road,
    /// the Gulf beach and dune line, gulf-front condo towers, inland strip retail,
    /// piers, the SkyWheel, and the Hathaway Bridge bay crossing.
    ///
    /// Geometry is accumulated into one mesh per material, so the whole corridor is a
    /// couple of dozen draw calls instead of tens of thousands of objects. Solid
    /// collision is authored separately (one land box, one bridge deck mesh and two
    /// track-wall meshes) so the car never falls through the world.
    /// </summary>
    public static class PcbCityBuilder
    {
        public static PcbCityResult Build(PcbRoute route, PcbPalette palette, Transform parent, int seed)
        {
            var context = new Context(route, palette, parent, seed);
            return context.Build();
        }

        private enum Face
        {
            Up,
            Down,
            Inland,
            Gulf
        }

        private sealed class Context
        {
            private const float Step = 4f;
            private const float RoadSurface = 0.02f;
            private const float KerbTop = 0.16f;

            /// <summary>
            /// Geometry is emitted one mesh per (material, 600 m of route) so frustum
            /// culling can reject most of the corridor. A single 6 km mesh per material
            /// would always be drawn in full.
            /// </summary>
            private const float ChunkLength = 600f;
            private const int MaxChunk = 32;

            private readonly PcbRoute route;
            private readonly PcbPalette palette;
            private readonly Transform parent;
            private readonly System.Random rng;
            private readonly Dictionary<long, PcbMeshBuilder> builders = new Dictionary<long, PcbMeshBuilder>();
            private readonly PcbMeshBuilder deckCollider = new PcbMeshBuilder();
            private readonly PcbMeshBuilder wallCollider = new PcbMeshBuilder();
            private readonly PcbCityResult result = new PcbCityResult();
            private float bridgeStart = float.MaxValue;
            private int currentChunk;

            private static readonly float[] BeachLaterals = { -12.5f, -15.5f, -20f, -25f, -32f, -70f, -120f, -152f };
            private static readonly float[] BeachHeights = { 0.16f, 1.02f, 1.10f, 0.62f, 0.28f, 0.06f, -0.55f, -1.30f };

            public Context(PcbRoute route, PcbPalette palette, Transform parent, int seed)
            {
                this.route = route;
                this.palette = palette;
                this.parent = parent;
                rng = new System.Random(seed);
            }

            public PcbCityResult Build()
            {
                for (float s = 0f; s < route.Length; s += 10f)
                {
                UseChunk(s);
                    if (route.SampleAt(s).Position.y > 0.35f)
                    {
                        bridgeStart = Mathf.Max(0f, s - 60f);
                        break;
                    }
                }

                BuildLand();
                BuildRoad();
                BuildBeach();
                BuildStreetscape();
                BuildLandmarks();
                BuildBridge();
                BuildWater();
                BuildCollision();
                Emit();
                return result;
            }

            // ---------------------------------------------------------------- helpers

            private PcbMeshBuilder M(PcbRole role)
            {
                long key = (long)currentChunk * 100L + (int)role;
                if (builders.TryGetValue(key, out PcbMeshBuilder builder)) return builder;
                builder = new PcbMeshBuilder();
                builders.Add(key, builder);
                return builder;
            }

            private static int ChunkOfStation(float station)
                => Mathf.Clamp(Mathf.FloorToInt(station / ChunkLength), 0, MaxChunk);

            private void UseChunk(float station) => currentChunk = ChunkOfStation(station);

            /// <summary>Props placed by world position pick the chunk they stand in.</summary>
            private void UseChunkAt(Vector3 worldPoint) => UseChunk(route.ClosestStation(worldPoint));

            private void Box(PcbRole role, Vector3 center, Vector3 size, Quaternion rotation)
                => M(role).AddBox(center, size, rotation);

            private void Box(PcbRole role, Vector3 center, Vector3 size)
                => M(role).AddBox(center, size, Quaternion.identity);

            /// <summary>Quad strip along the route between two cross-section points.</summary>
            private void Strip(PcbMeshBuilder mesh, PcbRouteSample a, PcbRouteSample b,
                float latA, float latB, float hA, float hB, Face face)
            {
                Vector3 p0 = a.Offset(latA, hA);
                Vector3 p1 = a.Offset(latB, hB);
                Vector3 p2 = b.Offset(latB, hB);
                Vector3 p3 = b.Offset(latA, hA);
                Vector3 inland = (a.Inland + b.Inland).normalized;
                Vector3 outward = face == Face.Up ? Vector3.up
                    : face == Face.Down ? Vector3.down
                    : face == Face.Inland ? inland : -inland;

                bool alongLateral = Mathf.Abs(latB - latA) >= Mathf.Abs(hB - hA);
                float v0 = alongLateral ? latA : hA;
                float v1 = alongLateral ? latB : hB;
                mesh.AddQuad(p0, p1, p2, p3,
                    new Vector2(a.Distance, v0), new Vector2(a.Distance, v1),
                    new Vector2(b.Distance, v1), new Vector2(b.Distance, v0), outward);
            }

            private void Strip(PcbRole role, PcbRouteSample a, PcbRouteSample b,
                float latA, float latB, float hA, float hB, Face face)
                => Strip(M(role), a, b, latA, latB, hA, hB, face);

            private float Rand(float min, float max) => min + (float)rng.NextDouble() * (max - min);

            private int RandInt(int min, int maxExclusive) => rng.Next(min, maxExclusive);

            private PcbRole PickFacade() => rng.Next(3) switch
            {
                0 => PcbRole.FacadeLight,
                1 => PcbRole.FacadeWarm,
                _ => PcbRole.FacadePink
            };

            private static Font BuiltinFont() => PcbFonts.Builtin();

            private void Sign(string text, Vector3 position, Quaternion rotation,
                float characterSize, Color color)
            {
                var go = new GameObject("Sign " + text);
                go.transform.SetParent(parent, true);
                go.transform.SetPositionAndRotation(position, rotation);
                var text3D = go.AddComponent<TextMesh>();
                text3D.text = text;
                text3D.anchor = TextAnchor.MiddleCenter;
                text3D.alignment = TextAlignment.Center;
                text3D.characterSize = characterSize;
                text3D.fontSize = 64;
                text3D.fontStyle = FontStyle.Bold;
                text3D.color = color;
                Font font = BuiltinFont();
                if (font == null) return;
                text3D.font = font;
                var renderer = go.GetComponent<MeshRenderer>();
                if (renderer != null) renderer.sharedMaterial = font.material;
            }

            // ------------------------------------------------------------------ land

            private void BuildLand()
            {
                float landEnd = Mathf.Min(PcbRoute.LandEndStation, route.Length);
                for (float s = 0f; s < landEnd; s += Step)
                {
                UseChunk(s);
                    float e = Mathf.Min(s + Step, landEnd);
                    PcbRouteSample a = route.SampleAt(s);
                    PcbRouteSample b = route.SampleAt(e);
                    Strip(PcbRole.Concrete, a, b, 12.5f, 46f, 0.05f, 0.05f, Face.Up);
                    Strip(PcbRole.DuneGrass, a, b, 46f, 150f, 0.04f, 0.02f, Face.Up);
                    Strip(PcbRole.Sand, a, b, 150f, 170f, 0.02f, -1.30f, Face.Up);
                }
            }

            // ------------------------------------------------------------------ road

            private void BuildRoad()
            {
                float length = route.Length;
                for (float s = 0f; s < length - Step; s += Step)
                {
                UseChunk(s);
                    PcbRouteSample a = route.SampleAt(s);
                    PcbRouteSample b = route.SampleAt(s + Step);

                    Strip(PcbRole.Asphalt, a, b, -PcbRoute.RoadHalfWidth, PcbRoute.RoadHalfWidth,
                        RoadSurface, RoadSurface, Face.Up);

                    foreach (int side in new[] { -1, 1 })
                    {
                        float inner = side * PcbRoute.RoadHalfWidth;
                        float outer = side * PcbRoute.KerbOuter;
                        Face innerFace = side < 0 ? Face.Inland : Face.Gulf;
                        Face outerFace = side < 0 ? Face.Gulf : Face.Inland;

                        // On the bridge deck the concrete shoulders and parapets take over;
                        // kerbs and sidewalks there would float past the edge of the deck.
                        if (s < bridgeStart)
                        {
                            Strip(PcbRole.Kerb, a, b, inner, outer, KerbTop, KerbTop, Face.Up);
                            Strip(PcbRole.Kerb, a, b, inner, inner, RoadSurface, KerbTop, innerFace);
                            Strip(PcbRole.Kerb, a, b, outer, outer, KerbTop, 0.06f, outerFace);

                            float walkOuter = side * PcbRoute.SidewalkOuter;
                            Strip(PcbRole.Sidewalk, a, b, outer, walkOuter, KerbTop, KerbTop, Face.Up);
                            Strip(PcbRole.Sidewalk, a, b, walkOuter, walkOuter, KerbTop, side < 0 ? 0.06f : 0.05f, outerFace);
                        }

                        // Edge lines sit on the asphalt side of the kerb.
                        Strip(PcbRole.PaintWhite, a, b, side * 6.62f, side * 6.86f, 0.035f, 0.035f, Face.Up);
                    }

                    // Double yellow centre line.
                    Strip(PcbRole.PaintYellow, a, b, -0.17f, -0.05f, 0.035f, 0.035f, Face.Up);
                    Strip(PcbRole.PaintYellow, a, b, 0.05f, 0.17f, 0.035f, 0.035f, Face.Up);
                }

                // Dashed lane dividers, 3 m of paint every 9 m.
                for (float s = 2f; s < route.Length - 4f; s += 9f)
                {
                UseChunk(s);
                    PcbRouteSample a = route.SampleAt(s);
                    PcbRouteSample b = route.SampleAt(s + 3f);
                    foreach (float lane in new[] { -3.5f, 3.5f })
                        Strip(PcbRole.PaintWhite, a, b, lane - 0.09f, lane + 0.09f, 0.035f, 0.035f, Face.Up);
                }
            }

            // ----------------------------------------------------------------- beach

            private void BuildBeach()
            {
                float beachEnd = Mathf.Min(PcbRoute.LandEndStation - 60f, route.Length);
                for (float s = 0f; s < beachEnd; s += Step)
                {
                UseChunk(s);
                    float e = Mathf.Min(s + Step, beachEnd);
                    PcbRouteSample a = route.SampleAt(s);
                    PcbRouteSample b = route.SampleAt(e);
                    for (int i = 0; i < BeachLaterals.Length - 1; i++)
                    {
                        PcbRole role = i == 1 ? PcbRole.DuneGrass : PcbRole.Sand;
                        Strip(role, a, b, BeachLaterals[i], BeachLaterals[i + 1],
                            BeachHeights[i], BeachHeights[i + 1], Face.Up);
                    }
                    Strip(PcbRole.Foam, a, b, -152f, -159f, -1.30f, -1.40f, Face.Up);
                }

                // Dune vegetation tufts.
                for (float s = 6f; s < beachEnd; s += Rand(5f, 11f))
                {
                UseChunk(s);
                    for (int i = 0; i < 3; i++)
                    {
                        PcbRouteSample sample = route.SampleAt(s + Rand(-3f, 3f));
                        Vector3 ground = sample.Offset(Rand(-16f, -24f), 0.9f);
                        Box(PcbRole.DuneGrass, ground + Vector3.up * 0.32f,
                            new Vector3(Rand(0.9f, 1.8f), Rand(0.5f, 0.95f), Rand(0.9f, 1.8f)),
                            Quaternion.Euler(0f, Rand(0f, 180f), 0f));
                    }
                }

                // Beach umbrellas and towels on the dry sand.
                for (float s = 30f; s < beachEnd; s += Rand(24f, 46f))
                {
                UseChunk(s);
                    PcbRouteSample sample = route.SampleAt(s);
                    Vector3 spot = sample.Offset(Rand(-46f, -96f), 0f);
                    float groundHeight = SpotHeight(sample, spot);
                    Vector3 basePoint = new Vector3(spot.x, groundHeight, spot.z);
                    Box(PcbRole.Metal, basePoint + Vector3.up * 1.05f, new Vector3(0.08f, 2.1f, 0.08f));
                    // A cone reads as a beach umbrella; a flat slab read as a table.
                    M(PcbRole.CarPaintA).AddCylinder(basePoint + Vector3.up * 1.95f, 1.5f, 0f, 0.8f, 7, 1f);
                    Box(PcbRole.PaintYellow, basePoint + Vector3.up * 0.04f, new Vector3(1.0f, 0.06f, 1.9f),
                        Quaternion.Euler(0f, Rand(0f, 180f), 0f));
                }

                // Lifeguard towers at the water line.
                for (float s = 180f; s < beachEnd; s += 260f)
                {
                UseChunk(s);
                    LifeguardTower(route.SampleAt(s), -78f);
                }

                // Wooden beach access walkovers from the sidewalk.
                for (float s = 90f; s < beachEnd; s += 165f)
                {
                UseChunk(s);
                    PcbRouteSample sample = route.SampleAt(s);
                    Vector3 start = sample.Offset(-12.5f, 0.2f);
                    Vector3 mid = sample.Offset(-20f, 1.12f);
                    Vector3 end = sample.Offset(-30f, 0.4f);
                    Box(PcbRole.Wood, (start + mid) * 0.5f + Vector3.up * 0.06f,
                        new Vector3(3.4f, 0.16f, 8.2f), sample.Rotation);
                    Box(PcbRole.Wood, (mid + end) * 0.5f + Vector3.up * 0.02f,
                        new Vector3(3.4f, 0.16f, 8.4f), sample.Rotation);
                }
            }

            private float SpotHeight(PcbRouteSample sample, Vector3 worldPoint)
            {
                // The beach slopes; approximate by interpolating the profile at the
                // world offset from the sample. Used only to sit props on the sand.
                float lateral = Vector3.Dot(worldPoint - sample.Position, sample.Inland);
                float absolute = Mathf.Abs(lateral);
                for (int i = 0; i < BeachLaterals.Length - 1; i++)
                {
                    float a = Mathf.Abs(BeachLaterals[i]);
                    float b = Mathf.Abs(BeachLaterals[i + 1]);
                    if (absolute < a || absolute > b) continue;
                    float t = Mathf.InverseLerp(a, b, absolute);
                    return Mathf.Lerp(BeachHeights[i], BeachHeights[i + 1], t);
                }
                return 0.1f;
            }

            private void LifeguardTower(PcbRouteSample sample, float lateral)
            {
                Vector3 basePoint = sample.Offset(lateral, -0.15f);
                UseChunkAt(sample.Position);
                float rotation = Rand(-8f, 8f);
                for (int i = 0; i < 4; i++)
                {
                    float sideX = (i % 2 == 0) ? -1.2f : 1.2f;
                    float sideZ = (i < 2) ? -1.2f : 1.2f;
                    Quaternion rotationQuaternion = sample.Rotation * Quaternion.Euler(0f, rotation, 0f);
                    Vector3 post = basePoint + rotationQuaternion * new Vector3(sideX, 1.6f, sideZ);
                    Box(PcbRole.Wood, post, new Vector3(0.18f, 3.2f, 0.18f), rotationQuaternion);
                }
                Quaternion hutRotation = sample.Rotation * Quaternion.Euler(0f, rotation, 0f);
                Box(PcbRole.Wood, basePoint + Vector3.up * 3.3f, new Vector3(3.6f, 0.24f, 3.6f), hutRotation);
                Box(PcbRole.StuccoCream, basePoint + Vector3.up * 4.3f, new Vector3(2.6f, 1.8f, 2.6f), hutRotation);
                Box(PcbRole.Roof, basePoint + Vector3.up * 5.4f, new Vector3(3.2f, 0.22f, 3.2f), hutRotation);
                Box(PcbRole.CarPaintA, basePoint + Vector3.up * 5.2f, new Vector3(0.5f, 0.3f, 0.5f), hutRotation);
            }

            // ---------------------------------------------------------- streetscape

            private void BuildStreetscape()
            {
                // Gulf-front condo towers, the signature look of Panama City Beach.
                for (float s = 120f; s < PcbRoute.LandEndStation - 120f; s += Rand(96f, 136f))
                {
                UseChunk(s);
                    float lateral = Rand(-30f, -24f);
                    float depth = Rand(26f, 34f);
                    float width = Rand(24f, 40f);
                    int floors = RandInt(9, 20);
                    CondoTower(s, lateral, depth, width, floors, PickFacade());

                    // Low-rise gulf-front motels fill the gaps between towers.
                    if (rng.NextDouble() < 0.55)
                        StreetBuilding(s + Rand(30f, 55f), Rand(-22f, -18f), Rand(14f, 20f),
                            Rand(16f, 26f), RandInt(2, 4), PickFacade(), false, null);
                }

                // Inland side: strip retail, restaurants, hotels, arcades.
                for (float s = 150f; s < PcbRoute.LandEndStation - 150f; s += Rand(62f, 96f))
                {
                UseChunk(s);
                    float lateral = Rand(24f, 34f);
                    float depth = Rand(18f, 30f);
                    float width = Rand(18f, 34f);
                    float roll = (float)rng.NextDouble();
                    if (roll < 0.30f)
                    {
                        StreetBuilding(s, lateral, depth, width, RandInt(1, 3), PickFacade(), true,
                            PickShopSign());
                    }
                    else if (roll < 0.55f)
                    {
                        StreetBuilding(s, lateral + 12f, depth, width, RandInt(4, 8), PickFacade(), true,
                            rng.NextDouble() < 0.5f ? "BEACH HOTEL" : "SUITES");
                    }
                    else if (roll < 0.68f)
                    {
                        GasStation(route.SampleAt(s), lateral + 6f);
                    }
                    else
                    {
                        StreetBuilding(s, lateral + 8f, depth * 1.4f, width * 1.4f, RandInt(2, 4),
                            PickFacade(), true, null);
                    }

                    // Parking lot asphalt behind the shops.
                    PcbRouteSample sample = route.SampleAt(s);
                    Box(PcbRole.Asphalt, sample.Offset(lateral + depth * 0.5f + 12f, 0.06f),
                        new Vector3(depth, 0.08f, width * 1.6f), sample.Rotation);
                }

                // Street trees, palms and lamps.
                for (float s = 30f; s < route.Length; s += 27f)
                {
                UseChunk(s);
                    PcbRouteSample sample = route.SampleAt(s);
                    if (sample.Position.y > 1.5f) continue;
                    if (rng.NextDouble() < 0.62) Palm(sample.Offset(-14.5f, 0.2f), Rand(0.85f, 1.3f));
                    if (rng.NextDouble() < 0.55) Palm(sample.Offset(14.2f, 0.2f), Rand(0.85f, 1.3f));
                }

                for (float s = 20f; s < route.Length - 20f; s += 42f)
                {
                UseChunk(s);
                    PcbRouteSample sample = route.SampleAt(s);
                    StreetLight(sample, -13.4f);
                    StreetLight(sample, 13.2f);
                }

                // Parked cars along the inland kerb and in beach parking.
                for (float s = 60f; s < PcbRoute.LandEndStation - 80f; s += Rand(34f, 70f))
                {
                UseChunk(s);
                    PcbRouteSample sample = route.SampleAt(s);
                    ParkedCar(sample.Offset(Rand(-28f, -20f), 0f), sample.Rotation, Rand(-8f, 8f));
                    if (rng.NextDouble() < 0.5f)
                        ParkedCar(route.SampleAt(s + 6f).Offset(Rand(18f, 26f), 0f), sample.Rotation, Rand(-10f, 10f));
                }

                // Cross streets to the inland side.
                for (float s = 340f; s < PcbRoute.LandEndStation - 200f; s += 620f)
                {
                UseChunk(s);
                    CrossStreet(route.SampleAt(s));
                }
            }

            private string PickShopSign()
            {
                string[] signs =
                {
                    "SURF SHACK", "SUNSPOT", "BEACH BURGER", "T-SHIRTS", "SEAFOOD",
                    "DONUTS", "SALT LIFE", "ARCADE", "TATTOO", "SNACK BAR"
                };
                return signs[RandInt(0, signs.Length)];
            }

            private void CondoTower(float station, float lateral, float depthAcross, float widthAlong,
                int floors, PcbRole facade)
            {
                UseChunk(station);
                PcbRouteSample sample = route.SampleAt(station);
                Quaternion rotation = sample.Rotation;
                Vector3 basePoint = sample.Offset(lateral, 0f);
                float height = floors * 3.2f;
                Vector3 center = basePoint + Vector3.up * (height * 0.5f);
                Vector3 gulfDirection = rotation * Vector3.right;
                bool gulfFront = lateral < 0f;
                Vector3 balconyDirection = gulfFront ? gulfDirection : -gulfDirection;

                Box(facade, center, new Vector3(depthAcross, height, widthAlong), rotation);
                Box(PcbRole.Glass, basePoint + Vector3.up * 2.4f,
                    new Vector3(depthAcross + 1.2f, 4.8f, widthAlong + 0.8f), rotation);
                Box(PcbRole.Concrete, center + Vector3.up * (height * 0.5f + 0.7f),
                    new Vector3(depthAcross + 0.7f, 1.4f, widthAlong + 0.7f), rotation);

                // A setback crown, a parapet ring and real rooftop plant: one flat box on
                // another is what makes a procedural skyline read as placeholders.
                float crownHeight = Rand(4.5f, 9f);
                Vector3 crownCentre = basePoint + Vector3.up * (height + crownHeight * 0.5f);
                Box(facade, crownCentre,
                    new Vector3(depthAcross * 0.60f, crownHeight, widthAlong * 0.64f), rotation);
                Box(PcbRole.Concrete, crownCentre + Vector3.up * (crownHeight * 0.5f + 0.3f),
                    new Vector3(depthAcross * 0.64f, 0.6f, widthAlong * 0.68f), rotation);

                float halfDepth = depthAcross * 0.5f + 0.1f;
                float halfWidth = widthAlong * 0.5f + 0.1f;
                Vector3 parapetBase = basePoint + Vector3.up * (height + 0.55f);
                Box(PcbRole.StuccoWhite, parapetBase + rotation * new Vector3(0f, 0f, halfWidth),
                    new Vector3(depthAcross + 0.4f, 1.1f, 0.3f), rotation);
                Box(PcbRole.StuccoWhite, parapetBase - rotation * new Vector3(0f, 0f, halfWidth),
                    new Vector3(depthAcross + 0.4f, 1.1f, 0.3f), rotation);
                Box(PcbRole.StuccoWhite, parapetBase + rotation * new Vector3(halfDepth, 0f, 0f),
                    new Vector3(0.3f, 1.1f, widthAlong + 0.4f), rotation);
                Box(PcbRole.StuccoWhite, parapetBase - rotation * new Vector3(halfDepth, 0f, 0f),
                    new Vector3(0.3f, 1.1f, widthAlong + 0.4f), rotation);

                for (int unit = 0; unit < 2; unit++)
                {
                    Vector3 plant = basePoint + Vector3.up * (height + 2.4f)
                        + rotation * new Vector3(Rand(-depthAcross * 0.22f, depthAcross * 0.22f), 0f,
                            Rand(-widthAlong * 0.25f, widthAlong * 0.25f));
                    Box(PcbRole.Metal, plant,
                        new Vector3(Rand(2.2f, 3.4f), Rand(2.4f, 3.6f), Rand(2.2f, 3.4f)), rotation);
                }

                Box(PcbRole.NeonTeal, basePoint + Vector3.up * (height - 0.9f),
                    new Vector3(0.5f, 0.35f, widthAlong + 0.5f), rotation);

                if (gulfFront)
                {
                    Vector3 face = basePoint + balconyDirection * (depthAcross * 0.5f);
                    for (int floor = 1; floor < floors; floor++)
                    {
                        float y = floor * 3.2f;
                        Box(PcbRole.StuccoWhite, face + Vector3.up * y + balconyDirection * 1.05f,
                            new Vector3(2.1f, 0.22f, widthAlong * 0.98f), rotation);
                        Box(PcbRole.Glass, face + Vector3.up * (y + 0.62f) + balconyDirection * 2.0f,
                            new Vector3(0.1f, 1.15f, widthAlong * 0.98f), rotation);
                    }
                }

                // Pool deck between the tower and the sand.
                if (gulfFront && rng.NextDouble() < 0.7)
                {
                    Vector3 poolCenter = basePoint + balconyDirection * (depthAcross * 0.5f + 7f);
                    Box(PcbRole.Sidewalk, poolCenter + Vector3.up * 0.12f,
                        new Vector3(14f, 0.22f, widthAlong * 0.8f), rotation);
                    Box(PcbRole.Water, poolCenter + Vector3.up * 0.2f,
                        new Vector3(8f, 0.16f, widthAlong * 0.45f), rotation);
                }
            }

            private void StreetBuilding(float station, float lateral, float depthAcross, float widthAlong,
                int floors, PcbRole facade, bool shopFront, string label)
            {
                if (station > route.Length - 40f) return;
                UseChunk(station);
                PcbRouteSample sample = route.SampleAt(station);
                Quaternion rotation = sample.Rotation;
                Vector3 basePoint = sample.Offset(lateral, 0f);
                float height = Mathf.Max(3.4f, floors * 3.4f);
                Vector3 center = basePoint + Vector3.up * (height * 0.5f);
                Vector3 gulfDirection = rotation * Vector3.right;
                Vector3 towardRoad = gulfDirection * Mathf.Sign(lateral);

                Box(facade, center, new Vector3(depthAcross, height, widthAlong), rotation);
                Box(PcbRole.Concrete, center + Vector3.up * (height * 0.5f + 0.35f),
                    new Vector3(depthAcross + 0.5f, 0.8f, widthAlong + 0.5f), rotation);

                if (floors > 1)
                {
                    // Rooftop plant: air handlers and a stair head, so the roof line is not
                    // a single clean slab when the car looks down from the bridge.
                    Vector3 roof = basePoint + Vector3.up * height;
                    Box(PcbRole.Metal, roof + Vector3.up * 1.3f
                            + rotation * new Vector3(Rand(-depthAcross * 0.2f, depthAcross * 0.2f), 0f,
                                Rand(-widthAlong * 0.25f, widthAlong * 0.25f)),
                        new Vector3(1.8f, 2.2f, 1.8f), rotation);
                    Box(PcbRole.Roof, roof + Vector3.up * 0.95f
                            + rotation * new Vector3(Rand(-depthAcross * 0.25f, depthAcross * 0.25f), 0f,
                                Rand(-widthAlong * 0.3f, widthAlong * 0.3f)),
                        new Vector3(2.4f, 1.4f, 2.4f), rotation);
                }

                if (shopFront)
                {
                    Vector3 face = basePoint + towardRoad * (depthAcross * 0.5f);
                    Box(PcbRole.Glass, face + towardRoad * 0.12f + Vector3.up * 1.7f,
                        new Vector3(0.16f, 3.0f, widthAlong * 0.86f), rotation);
                    Box(PcbRole.CarPaintA, face + towardRoad * 1.15f + Vector3.up * 3.35f,
                        new Vector3(2.4f, 0.2f, widthAlong * 0.92f), rotation);
                    Box(PcbRole.NeonTeal, face + towardRoad * 0.2f + Vector3.up * 4.4f,
                        new Vector3(0.12f, 0.6f, widthAlong * 0.8f), rotation);
                    if (!string.IsNullOrEmpty(label))
                    {
                        // TextMesh reads from the side opposite its forward axis, so the
                        // sign faces away from the street it advertises to.
                        Vector3 signPoint = face + towardRoad * 0.55f + Vector3.up * 5.4f;
                        Sign(label, signPoint, Quaternion.LookRotation(-towardRoad, Vector3.up),
                            PcbFonts.FitCharacterSize(label, 8f), new Color32(255, 226, 146, 255));
                    }
                }
            }

            private void GasStation(PcbRouteSample sample, float lateral)
            {
                UseChunkAt(sample.Position);
                Quaternion rotation = sample.Rotation;
                Vector3 basePoint = sample.Offset(lateral, 0f);
                Box(PcbRole.Concrete, basePoint + Vector3.up * 0.08f, new Vector3(30f, 0.16f, 22f), rotation);
                Vector3 canopy = basePoint + Vector3.up * 5.2f;
                Box(PcbRole.StuccoWhite, canopy, new Vector3(22f, 0.9f, 14f), rotation);
                Box(PcbRole.CarPaintB, canopy - Vector3.up * 0.55f, new Vector3(20f, 0.18f, 12f), rotation);
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 pillar = canopy + rotation * new Vector3(side * 7.5f, -2.6f, 0f);
                    Box(PcbRole.Metal, pillar, new Vector3(0.7f, 5.2f, 0.7f), rotation);
                }
                // The kiosk sits at the back of the lot, away from the road.
                Vector3 gulfDirection = rotation * Vector3.right;
                Vector3 towardRoad = gulfDirection * Mathf.Sign(lateral);
                Vector3 shop = basePoint - towardRoad * 15f + Vector3.up * 3f;
                Box(PcbRole.StuccoCream, shop, new Vector3(12f, 6f, 16f), rotation);
                Box(PcbRole.Glass, shop + towardRoad * 6.1f + Vector3.up * 0.4f,
                    new Vector3(0.2f, 3.2f, 12f), rotation);
            }

            private void ParkedCar(Vector3 position, Quaternion rotation, float yaw)
            {
                UseChunkAt(position);
                Quaternion carRotation = rotation * Quaternion.Euler(0f, 90f + yaw, 0f);
                PcbRole paint = rng.Next(3) switch
                {
                    0 => PcbRole.CarPaintA,
                    1 => PcbRole.CarPaintB,
                    _ => PcbRole.CarPaintC
                };
                Vector3 body = position + Vector3.up * 0.72f;
                Box(paint, body, new Vector3(1.85f, 0.72f, 4.35f), carRotation);
                Box(PcbRole.Glass, body + Vector3.up * 0.62f, new Vector3(1.6f, 0.55f, 2.1f), carRotation);
                Box(PcbRole.DarkMetal, position + Vector3.up * 0.28f, new Vector3(2.0f, 0.3f, 4.2f), carRotation);
                // Four wheels and a raked screen: without them a parked car is a coloured box.
                foreach (int side in new[] { -1, 1 })
                foreach (int axle in new[] { -1, 1 })
                {
                    Box(PcbRole.DarkMetal, position + carRotation * new Vector3(side * 0.92f, 0.34f, axle * 1.35f),
                        new Vector3(0.26f, 0.62f, 0.62f), carRotation);
                }
                Box(PcbRole.Glass, body + Vector3.up * 0.60f + carRotation * new Vector3(0f, 0f, 1.24f),
                    new Vector3(1.5f, 0.5f, 0.12f), carRotation);
            }

            private void CrossStreet(PcbRouteSample sample)
            {
                UseChunkAt(sample.Position);
                Quaternion rotation = sample.Rotation;
                Vector3 start = sample.Offset(12.5f, 0.06f);
                Box(PcbRole.Asphalt, start + rotation * Vector3.right * 0f + sample.Inland * 45f,
                    new Vector3(80f, 0.1f, 13f), rotation);
                Box(PcbRole.PaintWhite, sample.Offset(14.2f, 0.12f), new Vector3(0.4f, 0.02f, 12f), rotation);
                // Signal mast on the far corner.
                Vector3 mast = sample.Offset(13.6f, 0f);
                Box(PcbRole.Metal, mast + Vector3.up * 3.4f, new Vector3(0.22f, 6.8f, 0.22f));
                Box(PcbRole.DarkMetal, mast + Vector3.up * 6.5f + sample.Inland * 2.4f,
                    new Vector3(0.4f, 0.5f, 4.6f), rotation);
                Box(PcbRole.CarPaintA, mast + Vector3.up * 6.5f + sample.Inland * 2.4f,
                    new Vector3(0.42f, 0.22f, 0.3f), rotation);

                // Zebra bars across the junction: the car reads road markings far better
                // than it reads any amount of facade detail.
                for (int bar = -9; bar <= 9; bar++)
                {
                    Box(PcbRole.PaintWhite, sample.Offset(bar * 1.15f, 0.045f),
                        new Vector3(0.62f, 0.02f, 3.6f), rotation);
                }
            }

            private void Palm(Vector3 basePoint, float scale)
            {
                UseChunkAt(basePoint);
                float lean = Rand(-0.18f, 0.18f);
                float height = Rand(6.5f, 11f) * scale;
                Vector3 trunkBase = basePoint;
                // Tapered round trunk: stacked boxes read as a stack of boxes from 10 m away.
                const int segments = 7;
                for (int i = 0; i < segments; i++)
                {
                    float t0 = i / (float)segments;
                    Vector3 start = trunkBase + new Vector3(lean * height * t0, height * t0, lean * 0.5f * height * t0);
                    float radius = 0.24f - t0 * 0.09f;
                    M(PcbRole.PalmTrunk).AddCylinder(start, radius, radius - 0.012f,
                        height / segments + 0.05f, 7);
                }

                Vector3 crown = trunkBase + new Vector3(lean * height, height, lean * 0.5f * height);
                M(PcbRole.PalmTrunk).AddCylinder(crown - Vector3.up * 0.25f, 0.30f, 0.18f, 0.55f, 7);
                int fronds = 13;
                for (int i = 0; i < fronds; i++)
                {
                    float angle = i * 360f / fronds + Rand(-10f, 10f);
                    // A few low fronds hang below horizontal: that skirt is the palm read.
                    float rise = i % 5 == 0 ? Rand(-24f, -4f) : Rand(14f, 46f);
                    float length = Rand(3.4f, 4.8f) * scale;
                    Quaternion frondRotation = Quaternion.Euler(rise, angle, 0f);
                    Vector3 direction = frondRotation * Vector3.forward;
                    Vector3 side = Vector3.Cross(direction, Vector3.up).normalized;
                    // Each frond bends over: a broad base blade and a narrow drooping tip.
                    Vector3 mid = crown + direction * (length * 0.5f);
                    Vector3 tip = mid + direction * (length * 0.5f) + Vector3.down * (length * 0.42f);
                    float wide = 0.62f * scale;
                    float narrow = 0.24f * scale;

                    M(PcbRole.PalmLeaf).AddQuad(
                        crown - side * (wide * 0.5f), crown + side * (wide * 0.5f),
                        mid + side * (narrow * 0.5f), mid - side * (narrow * 0.5f),
                        new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                        Vector3.up);
                    M(PcbRole.PalmLeaf).AddQuad(
                        mid - side * (narrow * 0.5f), mid + side * (narrow * 0.5f),
                        tip + side * 0.05f, tip - side * 0.05f,
                        new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                        Vector3.up);
                }
            }

            private void StreetLight(PcbRouteSample sample, float lateral)
            {
                // The arm reaches over the carriageway from the sidewalk.
                UseChunkAt(sample.Position);
                Vector3 basePoint = sample.Offset(lateral, 0.2f);
                Vector3 overRoad = -sample.Inland * Mathf.Sign(lateral);
                Box(PcbRole.Metal, basePoint + Vector3.up * 4.2f, new Vector3(0.16f, 8.4f, 0.16f));
                Box(PcbRole.Metal, basePoint + Vector3.up * 8.4f + overRoad * 0.9f,
                    new Vector3(1.9f, 0.14f, 0.14f), Quaternion.LookRotation(
                        Vector3.Cross(Vector3.up, overRoad), Vector3.up));
                Box(PcbRole.PaintWhite, basePoint + Vector3.up * 8.28f + overRoad * 1.7f,
                    new Vector3(0.7f, 0.16f, 0.36f),
                    Quaternion.LookRotation(Vector3.Cross(Vector3.up, overRoad), Vector3.up));
            }

            // ------------------------------------------------------------- landmarks

            private void BuildLandmarks()
            {
                BuildStartArea();
                BuildSkyWheel();
                BuildCityPier();
                BuildBillboard(1250f, 46f, "FRONT BEACH ROAD");
                BuildBillboard(2900f, 44f, "PANAMA CITY BEACH");
            }

            private void BuildStartArea()
            {
                UseChunk(PcbRoute.Landmarks[0].Distance);
                PcbRouteSample sample = route.SampleAt(PcbRoute.Landmarks[0].Distance);
                Quaternion rotation = sample.Rotation;
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 post = sample.Offset(side * 9.4f, 0f);
                    Box(PcbRole.Metal, post + Vector3.up * 4.6f, new Vector3(0.4f, 9.2f, 0.4f), rotation);
                }
                Box(PcbRole.NeonTeal, sample.Offset(0f, 9.0f), new Vector3(20f, 2.0f, 0.5f), rotation);
                Box(PcbRole.Checker, sample.Offset(0f, 0.05f), new Vector3(15.2f, 0.04f, 1.6f), rotation);
                const string startText = "WEST END  ·  FRONT BEACH ROAD";
                Sign(startText, sample.Offset(0f, 9.0f) - sample.Forward * 0.4f,
                    Quaternion.LookRotation(sample.Forward, Vector3.up),
                    PcbFonts.FitCharacterSize(startText, 19f), new Color32(16, 24, 34, 255));

                // Welcome sign on the inland shoulder.
                PcbRouteSample welcome = route.SampleAt(150f);
                Vector3 signBase = welcome.Offset(22f, 0f);
                Box(PcbRole.StuccoCream, signBase + Vector3.up * 3.4f, new Vector3(1.2f, 6.8f, 1.2f), welcome.Rotation);
                Box(PcbRole.CarPaintB, signBase + Vector3.up * 7.6f, new Vector3(0.6f, 3.2f, 14f), welcome.Rotation);
                const string welcomeText = "PANAMA CITY BEACH";
                Sign(welcomeText, signBase + Vector3.up * 7.6f - welcome.Inland * 0.4f,
                    Quaternion.LookRotation(welcome.Inland, Vector3.up),
                    PcbFonts.FitCharacterSize(welcomeText, 12f), Color.white);
            }

            private void BuildSkyWheel()
            {
                UseChunk(1980f);
                PcbRouteSample sample = route.SampleAt(1980f);
                Vector3 basePoint = sample.Offset(74f, 0f);
                Quaternion rotation = sample.Rotation;
                float radius = 21f;
                float hubHeight = radius + 7f;
                Vector3 hub = basePoint + Vector3.up * hubHeight;

                // A-frame legs.
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 foot = basePoint + rotation * new Vector3(0f, 0f, side * 17f);
                    Vector3 top = hub + rotation * new Vector3(0f, 0f, side * 1.4f);
                    Vector3 mid = (foot + top) * 0.5f;
                    Vector3 direction = top - foot;
                    Quaternion legRotation = Quaternion.LookRotation(direction, rotation * Vector3.up);
                    Box(PcbRole.Metal, mid, new Vector3(0.7f, 0.7f, direction.magnitude), legRotation);
                }
                Box(PcbRole.DarkMetal, hub, new Vector3(3.2f, 3.2f, 3.2f), rotation);

                // Rim, spokes and gondolas, built under a transform that can spin.
                var wheel = new GameObject("PCB SkyWheel");
                wheel.transform.SetParent(parent, true);
                wheel.transform.SetPositionAndRotation(hub, rotation);
                result.Spinners.Add(wheel.transform);
                var wheelMesh = new PcbMeshBuilder();
                int segments = 32;
                for (int i = 0; i < segments; i++)
                {
                    float a0 = i * Mathf.PI * 2f / segments;
                    float a1 = (i + 1) * Mathf.PI * 2f / segments;
                    Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, Mathf.Sin(a0) * radius, 0f);
                    Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius, 0f);
                    Vector3 dir = (p1 - p0);
                    // LookRotation puts the box's local +Z along its direction, so the
                    // long axis of each rim segment and spoke is the Z size.
                    wheelMesh.AddBox((p0 + p1) * 0.5f, new Vector3(0.45f, 0.45f, dir.magnitude + 0.15f),
                        Quaternion.LookRotation(dir, Vector3.forward));
                    if (i % 2 != 0) continue;

                    Vector3 spokeEnd = new Vector3(Mathf.Cos(a0) * radius, Mathf.Sin(a0) * radius, 0f);
                    wheelMesh.AddBox(spokeEnd * 0.5f, new Vector3(0.18f, 0.18f, radius),
                        Quaternion.LookRotation(spokeEnd, Vector3.forward));

                    Vector3 gondola = spokeEnd * 1.03f;
                    wheelMesh.AddBox(gondola, new Vector3(1.9f, 1.9f, 1.9f), Quaternion.identity);
                }
                var wheelObject = new GameObject("SkyWheel Rim");
                wheelObject.transform.SetParent(wheel.transform, false);
                wheelObject.AddComponent<MeshFilter>().sharedMesh = wheelMesh.ToMesh("PCB SkyWheel Rim");
                var wheelRenderer = wheelObject.AddComponent<MeshRenderer>();
                wheelRenderer.sharedMaterial = palette.Get(PcbRole.CarPaintC);
                wheelObject.AddComponent<PcbSpinner>().Configure(8f);
                result.Renderers++;
                result.Vertices += wheelMesh.VertexCount;
            }

            private void BuildCityPier()
            {
                UseChunk(2480f);
                PcbRouteSample sample = route.SampleAt(2480f);
                Vector3 start = sample.Offset(-13f, 1.0f);
                Vector3 direction = -sample.Inland;
                float length = 190f;
                Vector3 end = start + direction * length;
                Quaternion deckRotation = Quaternion.LookRotation(direction, Vector3.up);
                Vector3 center = (start + end) * 0.5f;
                Box(PcbRole.Wood, center, new Vector3(6.5f, 0.3f, length), deckRotation);

                for (float along = 6f; along < length; along += 9f)
                {
                    Vector3 point = start + direction * along;
                    float water = -1.35f;
                    float deckY = point.y;
                    foreach (int side in new[] { -1, 1 })
                    {
                        Vector3 pile = point + (Vector3.Cross(direction, Vector3.up).normalized) * (side * 2.9f);
                        float pileHeight = deckY - water;
                        Box(PcbRole.PalmTrunk, new Vector3(pile.x, water + pileHeight * 0.5f, pile.z),
                            new Vector3(0.42f, pileHeight, 0.42f), deckRotation);
                    }
                    foreach (int side in new[] { -1, 1 })
                    {
                        Vector3 rail = point + (Vector3.Cross(direction, Vector3.up).normalized) * (side * 3.1f);
                        Box(PcbRole.Wood, rail + Vector3.up * 0.62f, new Vector3(0.16f, 0.16f, 9f), deckRotation);
                    }
                }

                Vector3 endBuilding = end + Vector3.up * 2.6f;
                Box(PcbRole.StuccoCream, endBuilding, new Vector3(9f, 5.2f, 12f), deckRotation);
                Box(PcbRole.Roof, endBuilding + Vector3.up * 2.9f, new Vector3(10f, 0.5f, 13f), deckRotation);
                Sign("CITY PIER", end + Vector3.up * 6.6f - direction * 0.4f,
                    Quaternion.LookRotation(direction, Vector3.up), 0.85f, new Color32(255, 236, 190, 255));
            }

            private void BuildBillboard(float station, float lateral, string label)
            {
                UseChunk(station);
                PcbRouteSample sample = route.SampleAt(station);
                Vector3 basePoint = sample.Offset(lateral, 0f);
                Box(PcbRole.Metal, basePoint + Vector3.up * 4.2f, new Vector3(0.35f, 8.4f, 0.35f));
                Box(PcbRole.StuccoCream, basePoint + Vector3.up * 8.6f, new Vector3(0.4f, 4.2f, 11f), sample.Rotation);
                Sign(label, basePoint + Vector3.up * 8.6f - sample.Inland * 0.45f,
                    Quaternion.LookRotation(sample.Inland, Vector3.up),
                    PcbFonts.FitCharacterSize(label, 10f), new Color32(24, 34, 48, 255));
            }

            // --------------------------------------------------------------- bridge

            private void BuildBridge()
            {
                if (bridgeStart >= route.Length) return;
                float end = route.Length - 2f;

                for (float s = bridgeStart; s < end; s += Step)
                {
                UseChunk(s);
                    PcbRouteSample a = route.SampleAt(s);
                    PcbRouteSample b = route.SampleAt(Mathf.Min(s + Step, end));

                    // Deck shoulders and girder sides.
                    Strip(PcbRole.Concrete, a, b, 7f, 9.1f, 0f, 0f, Face.Up);
                    Strip(PcbRole.Concrete, a, b, -9.1f, -7f, 0f, 0f, Face.Up);
                    Strip(PcbRole.Concrete, a, b, 9.1f, 9.1f, 0f, -1.7f, Face.Inland);
                    Strip(PcbRole.Concrete, a, b, -9.1f, -9.1f, -1.7f, 0f, Face.Gulf);
                    Strip(PcbRole.Concrete, a, b, -9.1f, 9.1f, -1.7f, -1.7f, Face.Down);

                    // Parapets keep the road visually enclosed at height.
                    foreach (int side in new[] { -1, 1 })
                    {
                        float inner = side * 8.55f;
                        float outer = side * 9.05f;
                        Strip(PcbRole.Kerb, a, b, inner, outer, 1.15f, 1.15f, Face.Up);
                        Strip(PcbRole.Kerb, a, b, inner, inner, 0f, 1.15f, side < 0 ? Face.Inland : Face.Gulf);
                        Strip(PcbRole.Kerb, a, b, outer, outer, 1.15f, 0f, side < 0 ? Face.Gulf : Face.Inland);
                    }
                }

                // Piers down to the bay.
                for (float s = bridgeStart + 40f; s < end; s += 72f)
                {
                UseChunk(s);
                    PcbRouteSample sample = route.SampleAt(s);
                    float deckY = sample.Position.y;
                    float water = -1.4f;
                    float columnHeight = Mathf.Max(2f, deckY - 2.4f - water);
                    Quaternion rotation = sample.Rotation;
                    foreach (int side in new[] { -1, 1 })
                    {
                        Vector3 top = sample.Offset(side * 5.2f, -2.4f);
                        Box(PcbRole.Concrete, new Vector3(top.x, water + columnHeight * 0.5f, top.z),
                            new Vector3(2.6f, columnHeight, 2.6f), rotation);
                    }
                    Box(PcbRole.Concrete, sample.Offset(0f, -2.1f), new Vector3(13f, 1.4f, 2.4f), rotation);
                }

                // Twin pylons and stay cables at the shipping channel.
                BuildPylon(5120f);
                BuildPylon(5600f);

                // Deck lighting.
                for (float s = bridgeStart + 20f; s < end; s += 46f)
                {
                UseChunk(s);
                    PcbRouteSample sample = route.SampleAt(s);
                    foreach (int side in new[] { -1, 1 })
                    {
                        Vector3 basePoint = sample.Offset(side * 9.4f, 1.1f);
                        Box(PcbRole.Metal, basePoint + Vector3.up * 4.6f, new Vector3(0.16f, 9.2f, 0.16f));
                        Box(PcbRole.PaintWhite, basePoint + Vector3.up * 9.1f, new Vector3(0.7f, 0.2f, 0.7f));
                    }
                }
            }

            private void BuildPylon(float station)
            {
                UseChunk(station);
                PcbRouteSample sample = route.SampleAt(station);
                Quaternion rotation = sample.Rotation;
                float deckY = sample.Position.y;
                float basewater = -1.4f;
                float towerTop = deckY + 31f;
                float height = towerTop - basewater;

                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 foot = sample.Offset(side * 10.5f, 0f);
                    var center = new Vector3(foot.x, basewater + height * 0.5f, foot.z);
                    Box(PcbRole.Concrete, center, new Vector3(3.2f, height, 3.2f), rotation);
                    Box(PcbRole.Concrete, new Vector3(foot.x, towerTop + 1.2f, foot.z),
                        new Vector3(4.2f, 2.4f, 4.2f), rotation);
                }

                // Cross beam above the deck and stay cables fanning to the span.
                Box(PcbRole.Concrete, sample.Offset(0f, 24f), new Vector3(23f, 2.6f, 3.4f), rotation);
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 top = sample.Offset(side * 10.5f, towerTop);
                    foreach (int direction in new[] { -1, 1 })
                    {
                        Vector3 anchor = sample.Offset(side * 8.4f, 1.2f) + sample.Forward * (direction * 62f);
                        Vector3 middle = (top + anchor) * 0.5f;
                        Vector3 span = top - anchor;
                        Box(PcbRole.Metal, middle, new Vector3(0.34f, 0.34f, span.magnitude),
                            Quaternion.LookRotation(span, Vector3.up));
                    }
                }
            }

            // ---------------------------------------------------------------- water

            private void BuildWater()
            {
                // One sea plane carries both the Gulf and St. Andrew Bay; the beach
                // and bridge geometry stands above it.
                const float half = 9000f;
                var center = new Vector3(2500f, -1.4f, 900f);
                var mesh = new PcbMeshBuilder();
                mesh.AddQuad(center + new Vector3(-half, 0f, -half), center + new Vector3(-half, 0f, half),
                    center + new Vector3(half, 0f, half), center + new Vector3(half, 0f, -half), Vector3.up);

                var go = new GameObject("PCB Gulf And Bay Water");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh.ToMesh("PCB Water");
                var renderer = go.AddComponent<MeshRenderer>();
                Material material = palette.Get(PcbRole.Water);
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.AddComponent<PcbWaterSurface>().Configure(material);
                result.Renderers++;
                result.Vertices += mesh.VertexCount;
            }

            // ------------------------------------------------------------- collision
            private void BuildCollision()
            {
                // Solid island under the boulevard: one box instead of thousands of colliders.
                var land = new GameObject("PCB Island Collider");
                land.transform.SetParent(parent, false);
                land.transform.position = new Vector3(2075f, -2.98f, -40f);
                var landBox = land.AddComponent<BoxCollider>();
                landBox.size = new Vector3(4700f, 6f, 720f);

                // Track walls follow the road so the car stays on the course.
                for (float s = 0f; s < route.Length - Step; s += Step)
                {
                UseChunk(s);
                    PcbRouteSample a = route.SampleAt(s);
                    PcbRouteSample b = route.SampleAt(s + Step);
                    foreach (int side in new[] { -1, 1 })
                    {
                        float inner = side * PcbRoute.BarrierLateral;
                        float outer = side * (PcbRoute.BarrierLateral + 1.5f);
                        Face innerFace = side < 0 ? Face.Inland : Face.Gulf;
                        Face outerFace = side < 0 ? Face.Gulf : Face.Inland;
                        Strip(wallCollider, a, b, inner, inner, 0f, 1.5f, innerFace);
                        Strip(wallCollider, a, b, inner, outer, 1.5f, 1.5f, Face.Up);
                        Strip(wallCollider, a, b, outer, outer, 1.5f, 0f, outerFace);
                    }
                }

                // One closed deck prism carries the car across the bay.
                if (bridgeStart < route.Length)
                {
                    for (float s = bridgeStart; s < route.Length - Step; s += Step)
                    {
                UseChunk(s);
                        PcbRouteSample a = route.SampleAt(s);
                        PcbRouteSample b = route.SampleAt(s + Step);
                        Strip(deckCollider, a, b, -9.1f, 9.1f, 0f, 0f, Face.Up);
                        Strip(deckCollider, a, b, -9.1f, 9.1f, -1.7f, -1.7f, Face.Down);
                        Strip(deckCollider, a, b, 9.1f, 9.1f, 0f, -1.7f, Face.Inland);
                        Strip(deckCollider, a, b, -9.1f, -9.1f, -1.7f, 0f, Face.Gulf);
                    }
                    AddMeshCollider("PCB Bridge Deck Collider", deckCollider, false);
                }
                AddMeshCollider("PCB Track Walls", wallCollider, false);
            }

            private void AddMeshCollider(string name, PcbMeshBuilder mesh, bool convex)
            {
                if (mesh.VertexCount == 0) return;
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                var collider = go.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh.ToMesh(name);
                collider.convex = convex;
                go.isStatic = true;
            }

            // ----------------------------------------------------------------- emit

            private void Emit()
            {
                foreach (KeyValuePair<long, PcbMeshBuilder> entry in builders)
                {
                    if (entry.Value.VertexCount == 0) continue;
                    int chunk = (int)(entry.Key / 100L);
                    var role = (PcbRole)(entry.Key % 100L);
                    string label = "PCB " + role + " " + chunk;
                    var go = new GameObject(label);
                    go.transform.SetParent(parent, false);
                    Mesh mesh = entry.Value.ToMesh(label);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = palette.Get(role);
                    go.isStatic = true;
                    result.Renderers++;
                    result.Vertices += entry.Value.VertexCount;
                    result.Triangles += entry.Value.TriangleCount;
                }
            }
        }
    }
}
