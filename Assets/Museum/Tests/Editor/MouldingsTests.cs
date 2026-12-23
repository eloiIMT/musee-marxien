using NUnit.Framework;
using UnityEngine;

namespace VirtualMuseum.App.Tests
{
    public class MouldingsTests
    {
        /// <summary>Every triangle must face the way its normals point (else it is culled and leaves a hole).</summary>
        static void AssertConsistent(MeshData mesh)
        {
            Assert.Greater(mesh.Triangles.Count, 0);
            Assert.AreEqual(mesh.Vertices.Count, mesh.Normals.Count);
            Assert.AreEqual(mesh.Vertices.Count, mesh.Occlusion.Count);
            for (int i = 0; i < mesh.Triangles.Count; i += 3)
            {
                int a = mesh.Triangles[i], b = mesh.Triangles[i + 1], c = mesh.Triangles[i + 2];
                var face = Vector3.Cross(mesh.Vertices[b] - mesh.Vertices[a], mesh.Vertices[c] - mesh.Vertices[a]);
                if (face.magnitude < 1e-7f) continue; // side closed to a point
                Assert.Greater(Vector3.Dot(face.normalized, mesh.Normals[a]), 0.3f, $"triangle {i / 3}");
                Assert.AreEqual(1f, mesh.Normals[a].magnitude, 1e-3f);
            }
        }

        [Test]
        public void Ring_WallsFaceTheRoom_CeilingFacesDown()
        {
            var walls = new MeshData();
            Mouldings.Ring(walls, Matrix4x4.identity, 4f, 3f, new[] { new Vector3(0, 0, 0), new Vector3(0, 2.5f, 0) }, 0.5f, 0.2f);
            AssertConsistent(walls);
            for (int i = 0; i < walls.Vertices.Count; i++)
                Assert.Less(Vector3.Dot(walls.Normals[i], walls.Vertices[i]), 0f); // towards the middle of the room

            var ceiling = new MeshData();
            Mouldings.Ring(ceiling, Matrix4x4.identity, 4f, 3f, new[] { new Vector3(0, 0, 0), new Vector3(3f, 0, 0) });
            AssertConsistent(ceiling);
            foreach (var n in ceiling.Normals) Assert.AreEqual(-1f, n.y, 1e-4f);
        }

        [Test]
        public void Ring_ClosedAtTheSmallerHalfSize_CoversTheWholeRectangle()
        {
            var mesh = new MeshData();
            Mouldings.Ring(mesh, Matrix4x4.identity, 4f, 3f, new[] { new Vector3(0, 0, 0), new Vector3(3f, 0, 0) });
            float area = 0f;
            for (int i = 0; i < mesh.Triangles.Count; i += 3)
                area += Vector3.Cross(mesh.Vertices[mesh.Triangles[i + 1]] - mesh.Vertices[mesh.Triangles[i]],
                                      mesh.Vertices[mesh.Triangles[i + 2]] - mesh.Vertices[mesh.Triangles[i]]).magnitude / 2f;
            Assert.AreEqual(8f * 6f, area, 1e-3f);
        }

        [Test]
        public void BarAndLathe_FaceOutwards()
        {
            var bar = new MeshData();
            Mouldings.Bar(bar, new Vector3(-1, 2, 0), new Vector3(1, 2.5f, 1), 0.05f, 0.1f, Vector3.up, caps: true);
            AssertConsistent(bar);
            var turned = new MeshData();
            Mouldings.Lathe(turned, Matrix4x4.identity, new[] { new Vector3(0.1f, 0, 0), new Vector3(0.1f, 0.02f, 0), new Vector3(0.02f, 0.05f, 0), new Vector3(0.02f, 1f, 0) });
            AssertConsistent(turned);
        }
    }

    public class WallPanelsTests
    {
        static readonly (float, float)[] NoDoor = { };

        [Test]
        public void NoDoor_PanelsFillTheWallEvenly()
        {
            var panels = WallPanels.Split(8f, NoDoor, target: 1.1f, gap: 0.12f);
            Assert.AreEqual(7, panels.Count);
            foreach (var p in panels) Assert.AreEqual(panels[0].width, p.width, 1e-4f);
            Assert.AreEqual(-4f + 0.12f, panels[0].centre - panels[0].width / 2f, 1e-4f);
            Assert.AreEqual(4f - 0.12f, panels[^1].centre + panels[^1].width / 2f, 1e-4f);
        }

        [Test]
        public void Doors_AreLeftFree_WhateverTheirOrder()
        {
            var doors = new[] { (2.5f, 2f), (-1f, 2.6f) };
            var panels = WallPanels.Split(8f, doors);
            Assert.IsNotEmpty(panels);
            foreach (var (centre, width) in panels)
            {
                Assert.LessOrEqual(Mathf.Abs(centre) + width / 2f, 4f);
                foreach (var (door, doorWidth) in doors)
                    Assert.GreaterOrEqual(Mathf.Abs(centre - door), (width + doorWidth) / 2f);
            }
        }

        [Test]
        public void NoRoom_NoPanel()
        {
            Assert.IsEmpty(WallPanels.Split(2f, new[] { (0f, 1.9f) }));
            Assert.IsEmpty(WallPanels.Split(0.2f, NoDoor));
        }
    }
}
