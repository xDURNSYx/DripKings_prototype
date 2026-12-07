using UnityEngine;

namespace DripKings.MVP.PanamaCity
{
    /// <summary>
    /// Checkpoint arches along the coast run. Each gate is a visually readable landmark
    /// arch with a trigger box across the carriageway; the last gate is the finish on
    /// the Hathaway Bridge span.
    /// </summary>
    public static class PcbRaceCourse
    {
        public readonly struct Gate
        {
            public readonly int Index;
            public readonly string Name;
            public readonly float Station;
            public readonly Vector3 Position;
            public readonly bool IsFinish;

            public Gate(int index, string name, float station, Vector3 position, bool isFinish)
            {
                Index = index;
                Name = name;
                Station = station;
                Position = position;
                IsFinish = isFinish;
            }
        }

        private static readonly Color GateText = new Color32(255, 236, 186, 255);

        public static Gate[] Build(PcbRoute route, PcbPalette palette, Transform parent, CheckpointRace race)
        {
            int count = PcbRoute.GateCount;
            var gates = new Gate[count];
            var structure = new PcbMeshBuilder();
            var banner = new PcbMeshBuilder();
            var trimmed = new PcbMeshBuilder();

            for (int i = 0; i < count; i++)
            {
                PcbLandmark landmark = PcbRoute.Gate(i);
                PcbRouteSample sample = route.SampleAt(landmark.Distance);
                bool finish = i == count - 1;
                gates[i] = new Gate(i, landmark.Name, landmark.Distance, sample.Position, finish);

                Quaternion rotation = sample.Rotation;

                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 post = sample.Offset(side * 9.8f, 0f);
                    structure.AddBox(post + Vector3.up * 4.0f, new Vector3(0.55f, 8.0f, 0.55f), rotation);
                    structure.AddBox(post + Vector3.up * 0.35f, new Vector3(1.6f, 0.7f, 1.6f), rotation);
                }

                // Top beam and hanging banner.
                structure.AddBox(sample.Offset(0f, 8.3f), new Vector3(20.4f, 1.0f, 0.7f), rotation);
                trimmed.AddBox(sample.Offset(0f, 7.75f), new Vector3(20.6f, 0.16f, 0.9f), rotation);
                banner.AddBox(sample.Offset(0f, 6.75f), new Vector3(16.5f, 2.2f, 0.22f), rotation);
                trimmed.AddBox(sample.Offset(0f, 5.58f), new Vector3(16.8f, 0.18f, 0.34f), rotation);

                if (finish)
                {
                    // Checkered band on the finish banner, facing the approaching car.
                    var checkers = new PcbMeshBuilder();
                    float cell = 1.1f;
                    for (int c = 0; c < 14; c++)
                    {
                        float x = -7.15f + c * cell;
                        for (int r = 0; r < 2; r++)
                        {
                            if ((c + r) % 2 != 0) continue;
                            Vector3 centre = sample.Offset(x, 7.52f + r * 0.24f) - sample.Forward * 0.14f;
                            checkers.AddBox(centre, new Vector3(cell, 0.22f, 0.06f), rotation);
                        }
                    }
                    Emit(checkers, palette.Get(PcbRole.Checker), parent, "PCB Finish Checkers");
                }

                Vector3 signPoint = sample.Offset(0f, 6.75f) + sample.Forward * -0.16f;
                string gateLabel = "GATE " + (i + 1) + " · " + landmark.Name;
                // TextMesh reads from the side opposite its forward axis: face the gate away
                // from the approaching driver so the banner is legible.
                SignMesh(parent, gateLabel, signPoint,
                    Quaternion.LookRotation(sample.Forward, Vector3.up),
                    PcbFonts.FitCharacterSize(gateLabel, 15f),
                    finish ? new Color32(255, 240, 200, 255) : GateText);

                BuildTrigger(sample, race, i, parent);
            }

            Emit(structure, palette.Get(PcbRole.Metal), parent, "PCB Gate Frames");
            Emit(banner, palette.Get(PcbRole.DarkMetal), parent, "PCB Gate Banners");
            Emit(trimmed, palette.Get(PcbRole.NeonTeal), parent, "PCB Gate Trim");
            return gates;
        }

        private static void BuildTrigger(PcbRouteSample sample, CheckpointRace race, int index, Transform parent)
        {
            var trigger = new GameObject("PCB Gate " + index + " Trigger");
            trigger.transform.SetParent(parent, false);
            trigger.transform.SetPositionAndRotation(sample.Position + Vector3.up * 3f, sample.Rotation);
            var box = trigger.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(15f, 6f, 4f);
            var checkpoint = trigger.AddComponent<RaceCheckpoint>();
            checkpoint.Configure(race, index);
            // Also spot the gate from the editor when the race is pressed into service late.
            trigger.layer = 0;
        }

        private static void Emit(PcbMeshBuilder mesh, Material material, Transform parent, string name)
        {
            if (mesh.VertexCount == 0) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh.ToMesh(name);
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            go.isStatic = true;
        }

        private static void SignMesh(Transform parent, string text, Vector3 position, Quaternion rotation,
            float characterSize, Color color)
        {
            var go = new GameObject("Sign " + text);
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(position, rotation);
            var mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.characterSize = characterSize;
            mesh.fontSize = 64;
            mesh.fontStyle = FontStyle.Bold;
            mesh.color = color;
            Font font = PcbFonts.Builtin();
            if (font == null) return;
            mesh.font = font;
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null) renderer.sharedMaterial = font.material;
        }
    }
}
