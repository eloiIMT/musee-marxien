using System.Collections.Generic;
using UnityEngine;

namespace VirtualMuseum.App
{
    /// <summary>Mesh being built: positions, normals and occlusion (0 open … 1 dark corner, read by Museum/Architecture).</summary>
    public class MeshData
    {
        public readonly List<Vector3> Vertices = new();
        public readonly List<Vector3> Normals = new();
        public readonly List<Vector2> Occlusion = new();
        public readonly List<int> Triangles = new();

        /// <summary>Quad a-b-c-d, clockwise seen from the side it faces.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd,
                         float oa, float ob, float oc, float od)
        {
            int k = Vertices.Count;
            Vertices.Add(a); Vertices.Add(b); Vertices.Add(c); Vertices.Add(d);
            Normals.Add(na); Normals.Add(nb); Normals.Add(nc); Normals.Add(nd);
            Occlusion.Add(new Vector2(oa, 0f)); Occlusion.Add(new Vector2(ob, 0f));
            Occlusion.Add(new Vector2(oc, 0f)); Occlusion.Add(new Vector2(od, 0f));
            Triangles.Add(k); Triangles.Add(k + 1); Triangles.Add(k + 2);
            Triangles.Add(k); Triangles.Add(k + 2); Triangles.Add(k + 3);
        }

        public void CopyTo(Mesh mesh)
        {
            mesh.Clear();
            if (Vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(Vertices);
            mesh.SetNormals(Normals);
            mesh.SetUVs(3, Occlusion);
            mesh.SetTriangles(Triangles, 0);
            mesh.RecalculateBounds();
        }
    }

    /// <summary>
    /// Shapes of the museum's joinery and plasterwork, as pure geometry: a moulding profile swept around a rectangle
    /// (cornice, coffer, wall panel, picture frame), a square bar (glazing bars, dentils) and a turned part (lectern foot).
    /// Profile points are (x = inset from the rectangle's edge, y = height, z = occlusion).
    /// </summary>
    public static class Mouldings
    {
        /// <summary>
        /// Sweep <paramref name="profile"/> around the rectangle of half-sizes <paramref name="a"/> (x) and
        /// <paramref name="b"/> (z), mitred at the corners. In <paramref name="frame"/>'s space the rectangle lies in the XZ
        /// plane, y = height. A profile going inwards faces down (-Y), one going up faces the centre: a room's walls and
        /// ceiling from inside, or a frame seen from its -Y side. Gentle bends are smoothed, steps stay sharp. An inset of
        /// min(a, b) closes the shape. <paramref name="cornerFade"/> &gt; 0 darkens the last metres of each side by
        /// <paramref name="cornerOcclusion"/> (vertical corners of a room).
        /// </summary>
        public static void Ring(MeshData mesh, Matrix4x4 frame, float a, float b, IReadOnlyList<Vector3> profile,
                                float cornerFade = 0f, float cornerOcclusion = 0f)
        {
            int n = profile.Count;
            var segNormal = new Vector2[n - 1];
            for (int i = 0; i < n - 1; i++)
            {
                var d = (Vector2)(profile[i + 1] - profile[i]);
                segNormal[i] = d.sqrMagnitude > 1e-12f ? new Vector2(d.y, -d.x).normalized : Vector2.zero;
            }
            Vector2 EndNormal(int seg, int point)
            {
                int other = point == seg ? seg - 1 : seg + 1;
                if (other < 0 || other >= n - 1) return segNormal[seg];
                return Vector2.Dot(segNormal[seg], segNormal[other]) > 0.85f
                    ? (segNormal[seg] + segNormal[other]).normalized : segNormal[seg];
            }

            // Sides: normal towards the centre, direction along the side (along x normal = up).
            var sides = new (Vector3 n, Vector3 t, bool alongX)[]
            {
                (Vector3.back, Vector3.right, true), (Vector3.forward, Vector3.left, true),
                (Vector3.left, Vector3.back, false), (Vector3.right, Vector3.forward, false),
            };
            foreach (var (nrm, t, alongX) in sides)
                for (int i = 0; i < n - 1; i++)
                {
                    if (segNormal[i] == Vector2.zero) continue;
                    Vector3 p0 = profile[i], p1 = profile[i + 1];
                    float half = alongX ? a : b, depth = alongX ? b : a;
                    float e0 = Mathf.Max(0f, half - p0.x), e1 = Mathf.Max(0f, half - p1.x);
                    if (e0 <= 0f && e1 <= 0f) continue;
                    var c0 = -nrm * (depth - p0.x) + Vector3.up * p0.y;
                    var c1 = -nrm * (depth - p1.x) + Vector3.up * p1.y;
                    Vector2 q0 = EndNormal(i, i), q1 = EndNormal(i, i + 1);
                    var n0 = frame.MultiplyVector(nrm * q0.x + Vector3.up * q0.y).normalized;
                    var n1 = frame.MultiplyVector(nrm * q1.x + Vector3.up * q1.y).normalized;
                    void Strip(float s0, float s1, float r0, float r1, float darkS, float darkR) => mesh.Quad(
                        frame.MultiplyPoint3x4(c0 + t * s0), frame.MultiplyPoint3x4(c1 + t * s1),
                        frame.MultiplyPoint3x4(c1 + t * r1), frame.MultiplyPoint3x4(c0 + t * r0), n0, n1, n1, n0,
                        p0.z + darkS, p1.z + darkS, p1.z + darkR, p0.z + darkR);
                    if (cornerFade <= 0f) { Strip(-e0, -e1, e0, e1, 0f, 0f); continue; }
                    float m0 = Mathf.Max(0f, e0 - cornerFade), m1 = Mathf.Max(0f, e1 - cornerFade);
                    Strip(-e0, -e1, -m0, -m1, cornerOcclusion, 0f);
                    if (m0 > 0f || m1 > 0f) Strip(-m0, -m1, m0, m1, 0f, 0f);
                    Strip(m0, m1, e0, e1, 0f, cornerOcclusion);
                }
        }

        /// <summary>
        /// Square bar from <paramref name="from"/> to <paramref name="to"/>: <paramref name="width"/> across, and
        /// <paramref name="depth"/> hanging from the line along -<paramref name="up"/>. Its top is left open (against a surface).
        /// </summary>
        public static void Bar(MeshData mesh, Vector3 from, Vector3 to, float width, float depth, Vector3 up,
                               bool caps = false, float topOcclusion = 0f)
        {
            var dir = (to - from).normalized;
            if (dir == Vector3.zero) return;
            var side = Vector3.Cross(up, dir).normalized;
            var down = -Vector3.Cross(dir, side).normalized;
            Vector3 w = side * (width / 2f), d = down * depth;
            float o = topOcclusion;
            void Face(Vector3 p, Vector3 q, Vector3 r, Vector3 s, Vector3 normal, float o1, float o2, float o3, float o4)
            {
                if (Vector3.Dot(Vector3.Cross(q - p, r - p), normal) >= 0f) mesh.Quad(p, q, r, s, normal, normal, normal, normal, o1, o2, o3, o4);
                else mesh.Quad(p, s, r, q, normal, normal, normal, normal, o1, o4, o3, o2);
            }
            Face(from + w + d, to + w + d, to - w + d, from - w + d, down, 0f, 0f, 0f, 0f);
            Face(from + w, to + w, to + w + d, from + w + d, side, o, o, 0f, 0f);
            Face(from - w, to - w, to - w + d, from - w + d, -side, o, o, 0f, 0f);
            if (!caps) return;
            Face(from - w, from + w, from + w + d, from - w + d, -dir, o, o, 0f, 0f);
            Face(to - w, to + w, to + w + d, to - w + d, dir, o, o, 0f, 0f);
        }

        /// <summary>
        /// Turned part around <paramref name="frame"/>'s Y axis; <paramref name="profile"/> = (radius, height, occlusion),
        /// listed from the bottom up along the outside.
        /// </summary>
        public static void Lathe(MeshData mesh, Matrix4x4 frame, IReadOnlyList<Vector3> profile, int segments = 20)
        {
            int n = profile.Count;
            var segNormal = new Vector2[n - 1];
            for (int i = 0; i < n - 1; i++)
            {
                var d = (Vector2)(profile[i + 1] - profile[i]);
                segNormal[i] = d.sqrMagnitude > 1e-12f ? new Vector2(d.y, -d.x).normalized : Vector2.zero;
            }
            Vector2 EndNormal(int seg, int other) => other < 0 || other >= n - 1 || Vector2.Dot(segNormal[seg], segNormal[other]) < 0.7f
                ? segNormal[seg] : (segNormal[seg] + segNormal[other]).normalized;
            for (int s = 0; s < segments; s++)
            {
                float t0 = 2f * Mathf.PI * s / segments, t1 = 2f * Mathf.PI * (s + 1) / segments;
                Vector3 r0 = new(Mathf.Cos(t0), 0f, Mathf.Sin(t0)), r1 = new(Mathf.Cos(t1), 0f, Mathf.Sin(t1));
                for (int i = 0; i < n - 1; i++)
                {
                    if (segNormal[i] == Vector2.zero) continue;
                    Vector2 q0 = EndNormal(i, i - 1), q1 = EndNormal(i, i + 1);
                    Vector3 P(Vector3 r, Vector2 p) => frame.MultiplyPoint3x4(r * p.x + Vector3.up * p.y);
                    Vector3 N(Vector3 r, Vector2 q) => frame.MultiplyVector(r * q.x + Vector3.up * q.y).normalized;
                    mesh.Quad(P(r0, profile[i]), P(r0, profile[i + 1]), P(r1, profile[i + 1]), P(r1, profile[i]),
                              N(r0, q0), N(r0, q1), N(r1, q1), N(r1, q0), profile[i].z, profile[i + 1].z, profile[i + 1].z, profile[i].z);
                }
            }
        }
    }
}
