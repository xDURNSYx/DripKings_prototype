using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DripKings.MVP.PanamaCity
{
    /// <summary>
    /// Accumulates world-space triangles for a single material so an entire city
    /// district is one draw call instead of thousands of cubes. Every quad carries
    /// an outward normal hint, so a reversed winding is corrected instead of
    /// rendering a black face on a lit surface.
    /// </summary>
    public sealed class PcbMeshBuilder
    {
        private readonly List<Vector3> vertices = new List<Vector3>(8192);
        private readonly List<Vector3> normals = new List<Vector3>(8192);
        private readonly List<Vector2> uvs = new List<Vector2>(8192);
        private readonly List<Vector4> tangents = new List<Vector4>(8192);
        private readonly List<int> triangles = new List<int>(16384);

        public int VertexCount => vertices.Count;

        public int TriangleCount => triangles.Count / 3;

        public void AddTriangle(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc,
            Vector3 outward)
        {
            Vector3 cross = Vector3.Cross(b - a, c - a);
            if (cross.sqrMagnitude < 1e-9f) return;

            if (outward != Vector3.zero && Vector3.Dot(cross, outward) < 0f)
            {
                Vector3 swapPoint = b;
                b = c;
                c = swapPoint;
                Vector2 swapUv = ub;
                ub = uc;
                uc = swapUv;
                cross = -cross;
            }

            Vector3 normal = cross.normalized;
            Vector4 tangent = TangentOf(a, b, c, ua, ub, uc, normal);
            int start = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            normals.Add(normal);
            normals.Add(normal);
            normals.Add(normal);
            uvs.Add(ua);
            uvs.Add(ub);
            uvs.Add(uc);
            tangents.Add(tangent);
            tangents.Add(tangent);
            tangents.Add(tangent);
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
        }

        /// <summary>
        /// Per-face tangent from the UV gradient, so the normal maps generated in the
        /// palette have a frame to work in. The w component carries handedness.
        /// </summary>
        private static Vector4 TangentOf(Vector3 a, Vector3 b, Vector3 c,
            Vector2 ua, Vector2 ub, Vector2 uc, Vector3 normal)
        {
            Vector2 du1 = ub - ua;
            Vector2 du2 = uc - ua;
            float determinant = du1.x * du2.y - du2.x * du1.y;
            if (Mathf.Abs(determinant) < 1e-9f) return FallbackTangent(normal);

            Vector3 dp1 = b - a;
            Vector3 dp2 = c - a;
            Vector3 tangent = (dp1 * du2.y - dp2 * du1.y) / determinant;
            Vector3 bitangent = (dp2 * du1.x - dp1 * du2.x) / determinant;

            tangent -= normal * Vector3.Dot(normal, tangent);
            if (tangent.sqrMagnitude < 1e-8f) return FallbackTangent(normal);
            tangent.Normalize();
            float handedness = Vector3.Dot(Vector3.Cross(normal, tangent), bitangent) < 0f ? -1f : 1f;
            return new Vector4(tangent.x, tangent.y, tangent.z, handedness);
        }

        private static Vector4 FallbackTangent(Vector3 normal)
        {
            Vector3 tangent = Vector3.Cross(normal, Vector3.up);
            if (tangent.sqrMagnitude < 1e-6f) tangent = Vector3.Cross(normal, Vector3.right);
            tangent.Normalize();
            return new Vector4(tangent.x, tangent.y, tangent.z, 1f);
        }

        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d,
            Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 outward)
        {
            AddTriangle(a, b, c, ua, ub, uc, outward);
            AddTriangle(a, c, d, ua, uc, ud, outward);
        }

        /// <summary>Quad with planar world UVs, for large ground sheets.</summary>
        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, float uvScale = 1f)
        {
            AddQuad(a, b, c, d,
                new Vector2(a.x, a.z) * uvScale, new Vector2(b.x, b.z) * uvScale,
                new Vector2(c.x, c.z) * uvScale, new Vector2(d.x, d.z) * uvScale, outward);
        }

        public void AddBox(Vector3 center, Vector3 size, float uvScale = 1f)
            => AddBox(center, size, Quaternion.identity, uvScale);

        public void AddBox(Vector3 center, Vector3 size, Quaternion rotation, float uvScale = 1f)
        {
            Vector3 half = size * 0.5f;
            var corner = new Vector3[8];
            int index = 0;
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
                corner[index++] = center + rotation * new Vector3(x * half.x, y * half.y, z * half.z);

            // Winding is arbitrary: AddQuad corrects it against the requested outward direction.
            Face(corner, 4, 5, 7, 6, rotation * Vector3.right, rotation * Vector3.forward, rotation * Vector3.up, uvScale);
            Face(corner, 0, 2, 3, 1, rotation * Vector3.left, rotation * Vector3.forward, rotation * Vector3.up, uvScale);
            Face(corner, 2, 6, 7, 3, rotation * Vector3.up, rotation * Vector3.right, rotation * Vector3.forward, uvScale);
            Face(corner, 0, 1, 5, 4, rotation * Vector3.down, rotation * Vector3.right, rotation * Vector3.forward, uvScale);
            Face(corner, 1, 3, 7, 5, rotation * Vector3.forward, rotation * Vector3.right, rotation * Vector3.up, uvScale);
            Face(corner, 0, 4, 6, 2, rotation * Vector3.back, rotation * Vector3.right, rotation * Vector3.up, uvScale);
        }

        private void Face(Vector3[] corner, int i0, int i1, int i2, int i3,
            Vector3 outward, Vector3 uAxis, Vector3 vAxis, float uvScale)
        {
            Vector3 a = corner[i0];
            Vector3 b = corner[i1];
            Vector3 c = corner[i2];
            Vector3 d = corner[i3];
            AddQuad(a, b, c, d, PlanarUv(a, uAxis, vAxis, uvScale), PlanarUv(b, uAxis, vAxis, uvScale),
                PlanarUv(c, uAxis, vAxis, uvScale), PlanarUv(d, uAxis, vAxis, uvScale), outward);
        }

        private static Vector2 PlanarUv(Vector3 point, Vector3 uAxis, Vector3 vAxis, float uvScale)
            => new Vector2(Vector3.Dot(point, uAxis), Vector3.Dot(point, vAxis)) * uvScale;

        public void AddCylinder(Vector3 baseCenter, float radiusBottom, float radiusTop, float height,
            int sides, float uvScale = 1f)
        {
            sides = Mathf.Max(3, sides);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides;
                float a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 b0 = baseCenter + new Vector3(Mathf.Cos(a0) * radiusBottom, 0f, Mathf.Sin(a0) * radiusBottom);
                Vector3 b1 = baseCenter + new Vector3(Mathf.Cos(a1) * radiusBottom, 0f, Mathf.Sin(a1) * radiusBottom);
                Vector3 t0 = baseCenter + new Vector3(Mathf.Cos(a0) * radiusTop, height, Mathf.Sin(a0) * radiusTop);
                Vector3 t1 = baseCenter + new Vector3(Mathf.Cos(a1) * radiusTop, height, Mathf.Sin(a1) * radiusTop);
                float mid = (a0 + a1) * 0.5f;
                var outward = new Vector3(Mathf.Cos(mid), 0f, Mathf.Sin(mid));
                AddQuad(b0, b1, t1, t0,
                    new Vector2(a0 * radiusBottom, 0f) * uvScale, new Vector2(a1 * radiusBottom, 0f) * uvScale,
                    new Vector2(a1 * radiusTop, height) * uvScale, new Vector2(a0 * radiusTop, height) * uvScale,
                    outward);

                Vector3 topCenter = baseCenter + Vector3.up * height;
                AddTriangle(topCenter, t0, t1,
                    new Vector2(0.5f, 0.5f) * uvScale,
                    new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * uvScale,
                    new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * uvScale,
                    Vector3.up);
            }
        }

        /// <summary>Sloped quad strip helper: a ramp between two segments.</summary>
        public void AddRamp(Vector3 aLeft, Vector3 aRight, Vector3 bLeft, Vector3 bRight, Vector3 outward,
            float uvScale = 1f)
            => AddQuad(aLeft, aRight, bRight, bLeft, outward, uvScale);

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTangents(tangents);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
