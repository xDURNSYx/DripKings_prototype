using System.Collections.Generic;
using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// The coupe shell, lofted from a stack of cross-sections along the car's length.
    /// The painted body and the glazing come back as two submeshes of one mesh so they
    /// share vertices — that keeps the shading smooth across the roof and shoulder
    /// instead of faceting at every panel joint.
    /// Heights are car-local: the physics body is a unit cube, so the ground is y = -0.5.
    /// </summary>
    public static class CarBodyMesh
    {
        public const int PaintSubmesh = 0;
        public const int GlassSubmesh = 1;

        private struct Station
        {
            public readonly float Z;
            public readonly float BottomHalfWidth;
            public readonly float TopHalfWidth;
            public readonly float Bottom;
            public readonly float Top;

            public Station(float z, float bottomHalfWidth, float topHalfWidth, float bottom, float top)
            {
                Z = z;
                BottomHalfWidth = bottomHalfWidth;
                TopHalfWidth = topHalfWidth;
                Bottom = bottom;
                Top = top;
            }
        }

        // Rear bumper to nose. The roof line runs from the tail, over the cabin, and
        // drops through the windscreen to the bonnet. Both ends stay blunt: tapering the
        // ends to a point gives the car a beak.
        private static readonly Station[] Sections =
        {
            new Station(-2.05f, 0.72f, 0.66f, -0.20f, 0.12f),
            new Station(-1.85f, 0.84f, 0.78f, -0.24f, 0.26f),
            new Station(-1.50f, 0.90f, 0.82f, -0.26f, 0.40f),
            new Station(-1.20f, 0.92f, 0.60f, -0.26f, 0.66f),
            new Station(-0.60f, 0.92f, 0.58f, -0.26f, 0.72f),
            new Station(0.00f, 0.92f, 0.58f, -0.26f, 0.72f),
            new Station(0.42f, 0.91f, 0.64f, -0.26f, 0.60f),
            new Station(0.82f, 0.90f, 0.82f, -0.26f, 0.34f),
            new Station(1.35f, 0.88f, 0.82f, -0.25f, 0.18f),
            new Station(1.85f, 0.82f, 0.76f, -0.22f, 0.12f),
            new Station(2.05f, 0.70f, 0.64f, -0.18f, 0.08f)
        };

        public static Mesh Build()
        {
            int rings = Sections.Length;
            var vertices = new List<Vector3>(rings * 8 + 2);
            var uvs = new List<Vector2>(rings * 8 + 2);
            var paints = new List<int>((rings - 1) * 24 + 12);
            var glass = new List<int>(48);

            for (int i = 0; i < rings; i++)
            {
                AppendRing(Sections[i], vertices, uvs);
            }

            int rearCentre = vertices.Count;
            vertices.Add(new Vector3(0f, (Sections[0].Bottom + Sections[0].Top) * 0.5f, Sections[0].Z));
            uvs.Add(new Vector2(0f, 0.5f));
            int frontCentre = vertices.Count;
            Station last = Sections[rings - 1];
            vertices.Add(new Vector3(0f, (last.Bottom + last.Top) * 0.5f, last.Z));
            uvs.Add(new Vector2(1f, 0.5f));

            for (int i = 0; i < rings - 1; i++)
            {
                float centreZ = (Sections[i].Z + Sections[i + 1].Z) * 0.5f;
                for (int edge = 0; edge < 8; edge++)
                {
                    int next = (edge + 1) % 8;
                    int a = i * 8 + edge;
                    int b = i * 8 + next;
                    int c = (i + 1) * 8 + next;
                    int d = (i + 1) * 8 + edge;
                    List<int> target = IsGlass(centreZ, edge) ? glass : paints;
                    AddQuad(vertices, target, a, b, c, d, OutwardHint(vertices, a, b, c, d));
                }
            }

            // Close the nose and the tail.
            int rearBase = 0;
            int frontBase = (rings - 1) * 8;
            for (int edge = 0; edge < 8; edge++)
            {
                int next = (edge + 1) % 8;
                AddTriangle(vertices, paints, rearCentre, rearBase + next, rearBase + edge, Vector3.back);
                AddTriangle(vertices, paints, frontCentre, frontBase + edge, frontBase + next, Vector3.forward);
            }

            var mesh = new Mesh { name = "DRIP KINGS Coupe Shell", subMeshCount = 2 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(paints, PaintSubmesh);
            mesh.SetTriangles(glass, GlassSubmesh);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AppendRing(Station section, List<Vector3> vertices, List<Vector2> uvs)
        {
            float height = Mathf.Max(0.001f, section.Top - section.Bottom);
            float widest = Mathf.Max(section.BottomHalfWidth, section.TopHalfWidth) * 1.04f;
            // The widest point sits high: a low shoulder turns the glazing into a black band
            // that runs the length of the car.
            float shoulder = section.Bottom + height * 0.68f;
            float lower = section.Bottom + height * 0.34f;
            float z = section.Z;

            vertices.Add(new Vector3(-section.BottomHalfWidth * 0.92f, section.Bottom, z));
            vertices.Add(new Vector3(-section.BottomHalfWidth, lower, z));
            vertices.Add(new Vector3(-widest, shoulder, z));
            vertices.Add(new Vector3(-section.TopHalfWidth, section.Top, z));
            vertices.Add(new Vector3(section.TopHalfWidth, section.Top, z));
            vertices.Add(new Vector3(widest, shoulder, z));
            vertices.Add(new Vector3(section.BottomHalfWidth, lower, z));
            vertices.Add(new Vector3(section.BottomHalfWidth * 0.92f, section.Bottom, z));

            // Rough perimeter UVs: paint carries no texture, but the glazing may.
            float[] t = { 0f, 0.18f, 0.36f, 0.5f, 0.5f, 0.64f, 0.82f, 1f };
            float v = (z + 2f) / 4f;
            for (int i = 0; i < 8; i++) uvs.Add(new Vector2(t[i], v));
        }

        /// <summary>Side windows on the cabin pairs, glass across the screen and backlight bands.</summary>
        private static bool IsGlass(float centreZ, int edge)
        {
            bool side = edge == 2 || edge == 4;
            bool top = edge == 3;
            if (side && centreZ > -1.20f && centreZ < 0.40f) return true;
            if (top && ((centreZ > 0.45f && centreZ < 0.75f) || (centreZ > -1.40f && centreZ < -1.20f)))
                return true;
            return false;
        }

        private static Vector3 OutwardHint(List<Vector3> vertices, int a, int b, int c, int d)
        {
            Vector3 centre = (vertices[a] + vertices[b] + vertices[c] + vertices[d]) * 0.25f;
            Vector3 radial = new Vector3(centre.x, centre.y + 0.1f, 0f);
            return radial.sqrMagnitude < 1e-6f ? Vector3.up : radial;
        }

        private static void AddQuad(List<Vector3> vertices, List<int> indices,
            int a, int b, int c, int d, Vector3 outward)
        {
            Vector3 normal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            if (Vector3.Dot(normal, outward) < 0f)
            {
                indices.Add(a); indices.Add(c); indices.Add(b);
                indices.Add(a); indices.Add(d); indices.Add(c);
                return;
            }
            indices.Add(a); indices.Add(b); indices.Add(c);
            indices.Add(a); indices.Add(c); indices.Add(d);
        }

        private static void AddTriangle(List<Vector3> vertices, List<int> indices, int a, int b, int c,
            Vector3 outward)
        {
            Vector3 normal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            if (Vector3.Dot(normal, outward) < 0f)
            {
                indices.Add(a); indices.Add(c); indices.Add(b);
                return;
            }
            indices.Add(a); indices.Add(b); indices.Add(c);
        }
    }
}
