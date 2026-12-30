using System.Collections.Generic;
using UnityEngine;

namespace VirtualMuseum.App
{
    /// <summary>
    /// Inner faces of the walls of one room of the life-size museum: a baseboard, a wainscot with moulded panels under a
    /// rail, then the plain wall up to the cornice, softly darker towards the corners. Everything stays within 4 cm of the
    /// wall and above the rail the wall is flat: nothing gets in the way of the artworks against the walls, the wall plan
    /// or the doors (which stand in front of it). Procedural (<see cref="Mouldings"/>); display only, the colliders are the
    /// walls of <see cref="RoomView"/>.
    /// </summary>
    public class RoomWalls : MonoBehaviour
    {
        const float RailHeight = 0.92f, MaxRailRatio = 0.32f; // low rooms get a lower wainscot
        /// <summary>Top of the wainscot in a room of this height.</summary>
        public static float RailTop(float roomHeight) => Mathf.Min(RailHeight, MaxRailRatio * roomHeight);
        const float BoardInset = 0.008f;                      // face of the wainscot, from the wall
        const float BaseHeight = 0.15f;

        static readonly Vector3[] PanelMoulding = // frame standing on the wainscot (height < 0 = into the room)
        {
            new(0f, 0f, 0.45f), new(0f, -0.009f, 0f), new(0.006f, -0.014f, 0f), new(0.016f, -0.014f, 0f), new(0.022f, -0.009f, 0.05f),
            new(0.032f, -0.006f, 0.1f), new(0.04f, 0f, 0.5f),
        };

        Mesh wallMesh, trimMesh;
        Vector3 builtSize = new(-1f, -1f, -1f);
        List<(Vector3 normal, float centre, float width)> doors = new();

        public void Init(Material wall, Material trim)
        {
            wallMesh = RoomCeiling.CreatePart(transform, "Murs (parement)", wall);
            trimMesh = RoomCeiling.CreatePart(transform, "Soubassement + plinthe", trim);
        }

        void OnDestroy()
        {
            if (wallMesh != null) Destroy(wallMesh);
            if (trimMesh != null) Destroy(trimMesh);
        }

        /// <summary>
        /// Parts of the walls taken by doors, which the panels leave free: the wall's outward normal, the door's middle
        /// (room-local) and its width.
        /// </summary>
        public void SetDoors(IEnumerable<(Vector3 normal, Vector3 middle, float width)> roomDoors)
        {
            var next = new List<(Vector3, float, float)>();
            foreach (var (normal, middle, width) in roomDoors) next.Add((normal, Vector3.Dot(middle, Along(normal)), width));
            bool same = next.Count == doors.Count;
            for (int i = 0; same && i < next.Count; i++) same = next[i] == doors[i];
            if (same) return;
            doors = next;
            if (builtSize.x <= 0f) return;
            var size = builtSize;
            builtSize = -Vector3.one;
            Build(size.x, size.z, size.y);
        }

        /// <summary>Direction the panels are laid along on the wall of outward normal <paramref name="normal"/>.</summary>
        static Vector3 Along(Vector3 normal) => Vector3.Cross(normal, Vector3.up);

        /// <summary>Same measurements as <see cref="RoomCeiling.Build"/>.</summary>
        public void Build(float width, float length, float height)
        {
            var size = new Vector3(width, height, length);
            if (size == builtSize) return;
            builtSize = size;
            float a = width / 2f, b = length / 2f;
            float rail = RailTop(height), top = height - RoomCeiling.CorniceHeight;

            var wall = new MeshData();
            Mouldings.Ring(wall, Matrix4x4.identity, a, b, new Vector3[]
            {
                new(0f, rail, 0.3f), new(0f, rail + 0.05f, 0.08f), new(0f, Mathf.Lerp(rail, top, 0.3f), 0f), new(0f, Mathf.Lerp(rail, top, 0.7f), 0f),
                new(0f, top - 0.08f, 0.12f), new(0f, top, 0.35f),
            }, 0.6f, 0.22f);
            wall.CopyTo(wallMesh);

            var trim = new MeshData();
            Mouldings.Ring(trim, Matrix4x4.identity, a, b, new Vector3[]
            {
                // baseboard
                new(0.026f, 0f, 0.55f), new(0.026f, 0.05f, 0.05f), new(0.026f, 0.11f, 0f), new(0.0235f, 0.12f, 0f), new(0.018f, 0.126f, 0f),
                new(0.018f, 0.138f, 0f), new(0.014f, BaseHeight, 0f), new(BoardInset, BaseHeight, 0.35f),
                // wainscot
                new(BoardInset, BaseHeight + 0.05f, 0.05f), new(BoardInset, rail - 0.11f, 0.05f), new(BoardInset, rail - 0.05f, 0.45f),
                // rail
                new(0.014f, rail - 0.05f, 0.1f), new(0.017f, rail - 0.042f, 0.05f), new(0.024f, rail - 0.034f, 0.05f), new(0.034f, rail - 0.028f, 0.05f),
                new(0.038f, rail - 0.022f, 0f), new(0.038f, rail - 0.006f, 0f), new(0.032f, rail, 0f), new(0f, rail, 0.35f),
            }, 0.4f, 0.2f);

            float y0 = BaseHeight + 0.06f, y1 = rail - 0.11f;
            if (y1 - y0 > 0.12f)
                foreach (var (normal, half, dist) in new[] { (Vector3.forward, a, b), (Vector3.back, a, b), (Vector3.right, b, a), (Vector3.left, b, a) })
                {
                    var along = Along(normal);
                    var wallDoors = new List<(float, float)>();
                    foreach (var d in doors) if (Vector3.Dot(d.normal, normal) > 0.9f) wallDoors.Add((d.centre, d.width));
                    foreach (var (centre, w) in WallPanels.Split(2f * half, wallDoors))
                    {
                        // panel frame: x along the wall, y through the wall, z up
                        var frame = new Matrix4x4(along, normal, Vector3.up, new Vector4(0f, 0f, 0f, 1f));
                        frame.SetColumn(3, (Vector4)(normal * (dist - BoardInset) + along * centre + Vector3.up * ((y0 + y1) / 2f)) + new Vector4(0f, 0f, 0f, 1f));
                        Mouldings.Ring(trim, frame, w / 2f, (y1 - y0) / 2f, PanelMoulding);
                    }
                }
            trim.CopyTo(trimMesh);
        }
    }
}
