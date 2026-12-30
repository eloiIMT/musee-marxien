using NUnit.Framework;
using UnityEngine;

namespace VirtualMuseum.App.Tests
{
    public class ArtworkPlacementTests
    {
        static readonly Vector2 Wide = new(1.2f, 0.8f); // outer size of a painting
        static readonly Vector2 None = Vector2.zero;    // any artwork without a frame

        // 6 x 8 m room: walls at x = +-3 and z = +-4, wall plan in the middle of the west wall (-X).
        static Room Room() => new Room { id = "r", position = Vector3.zero, width = 6, length = 8, height = 3 };

        static Museum With(Room room, params ArtworkInstance[] artworks)
        {
            var m = new Museum();
            m.rooms.Add(room);
            m.artworks.AddRange(artworks);
            return m;
        }

        static ArtworkInstance Art(string definitionId, float x, float z) =>
            new ArtworkInstance { id = "a0", definitionId = definitionId, roomId = "r", localPosition = new Vector3(x, 1f, z) };

        static Vector2 FrameOf(string definitionId) => definitionId == "wide" ? Wide : None;

        /// <summary>Release an artwork at (x, z), 1 m high, turned by 45 degrees.</summary>
        static ArtworkPlacement.Spot Release(Museum museum, float x, float z, Vector2 frame, string ignoreId = null) =>
            ArtworkPlacement.Find(museum.rooms[0], museum, new Vector3(x, 1f, z), 45f, frame, FrameOf, ignoreId);

        static bool IsHung(Room room, ArtworkPlacement.Spot spot) =>
            ArtworkPlacement.IsHung(room.width, room.length, spot.local, spot.yaw);

        // ---------------------------------------------------------------- wall or floor

        [TestCase(0f, 3.6f, 0f, 3.85f)]
        [TestCase(0f, -3.6f, 0f, -3.85f)]
        [TestCase(2.6f, 0f, 2.85f, 0f)]
        [TestCase(-2.6f, 0f, -2.85f, 0f)]
        public void PaintingNearAWall_HangsOnIt_FacingTheRoom(float x, float z, float wallX, float wallZ)
        {
            var spot = Release(With(Room()), x, z, Wide);
            Assert.IsTrue(spot.onWall);
            Assert.AreEqual(wallX, spot.local.x, 1e-4f);
            Assert.AreEqual(wallZ, spot.local.z, 1e-4f);
            Assert.AreEqual(ArtworkPlacement.Height(3f, Wide.y, true), spot.local.y, 1e-4f);
            var front = Quaternion.Euler(0f, spot.yaw, 0f) * Vector3.forward;
            var toCentre = new Vector3(-wallX, 0f, -wallZ).normalized;
            Assert.AreEqual(1f, Vector3.Dot(front, toCentre), 1e-4f);
        }

        [TestCase(0f, 0f)]
        [TestCase(0f, 3.2f)] // 0.8 m from the wall: just too far
        public void PaintingAwayFromWalls_StandsOnItsEasel_AsTurned(float x, float z)
        {
            var spot = Release(With(Room()), x, z, Wide);
            Assert.IsFalse(spot.onWall);
            Assert.IsNull(spot.reason);
            Assert.AreEqual(45f, spot.yaw, 1e-4f);
            Assert.AreEqual(x, spot.local.x, 1e-4f);
            Assert.AreEqual(z, spot.local.z, 1e-4f);
            Assert.AreEqual(ArtworkPlacement.LedgeHeight + Wide.y / 2f, spot.local.y, 1e-4f);
        }

        [Test]
        public void ArtworkWithoutFrame_KeepsItsHeight()
        {
            var museum = With(Room());
            foreach (float z in new[] { 0f, 3.6f })
            {
                var spot = ArtworkPlacement.Find(museum.rooms[0], museum, new Vector3(0f, 1.3f, z), 0f, None, FrameOf);
                Assert.AreEqual(z > 0f, spot.onWall);
                Assert.AreEqual(1.3f, spot.local.y, 1e-4f);
            }
        }

        [TestCase(2.7f, 3.8f, 2.25f, 3.85f)]    // north wall: 3 - half a wall - gap - half a frame
        [TestCase(-2.7f, -3.8f, -2.25f, -3.85f)]
        [TestCase(2.8f, 3.7f, 2.85f, 3.25f)]    // same corner, east wall
        public void WidePaintingNearACorner_SlidesAlongItsWall(float x, float z, float wallX, float wallZ)
        {
            var room = Room();
            var spot = Release(With(room), x, z, Wide);
            Assert.AreEqual(wallX, spot.local.x, 1e-4f);
            Assert.AreEqual(wallZ, spot.local.z, 1e-4f);
            Assert.IsTrue(IsHung(room, spot));
        }

        static readonly Vector2 Planet = new(1f, 0f); // a wide sculpture, 1 m across

        [TestCase(0f, 3.8f, 0f, 3.35f)]        // 4 - half a wall - gap - radius
        [TestCase(0f, 3.4f, 0f, 3.35f)]        // further than small artworks snap, but it would touch the wall
        [TestCase(2.8f, 3.9f, 2.35f, 3.35f)]   // corner
        public void WideSculpture_StopsInFrontOfTheWalls(float x, float z, float expectedX, float expectedZ)
        {
            var spot = Release(With(Room()), x, z, Planet);
            Assert.AreEqual(expectedX, spot.local.x, 1e-4f);
            Assert.AreEqual(expectedZ, spot.local.z, 1e-4f);
            Assert.AreEqual(1f, spot.local.y, 1e-4f); // stands on the floor: keeps its height
        }

        [Test]
        public void WideSculpture_KeepsItsNeighboursOutside()
        {
            var museum = With(Room(), Art("small", 0f, 0f));
            Assert.IsNotNull(Release(museum, 0.9f, 0f, Planet).reason); // less than 0.55 + 0.4
            Assert.IsNull(Release(museum, 1f, 0f, Planet).reason);
        }

        [TestCase(2.4f, true)]   // edge at 2.9, inner face of the wall at 2.95
        [TestCase(2.5f, false)]  // edge in the wall, centre well inside
        [TestCase(-2.5f, false)]
        [TestCase(3.2f, false)]
        public void WideSculpture_IsOutsideTheWalls_AsSoonAsItsEdgeTouches(float x, bool inside)
        {
            Assert.AreEqual(inside, ArtworkPlacement.IsInsideWalls(6f, 8f, new Vector3(x, 1f, 0f), Planet));
            Assert.AreEqual(inside, ArtworkPlacement.IsInsideWalls(8f, 6f, new Vector3(0f, 1f, x), Planet));
        }

        [Test]
        public void ReleasedArtworks_AreInsideTheWalls()
        {
            var museum = With(Room());
            foreach (var frame in new[] { Planet, Wide, None })
                foreach (var p in new[] { new Vector2(0f, 3.8f), new Vector2(2.8f, 3.9f), new Vector2(-2.9f, -3.9f) })
                    Assert.IsTrue(ArtworkPlacement.IsInsideWalls(6f, 8f, Release(museum, p.x, p.y, frame).local, frame), $"{frame} at {p}");
        }

        // ---------------------------------------------------------------- distances

        [Test]
        public void WidePaintings_NeedMoreRoomThanSmallArtworks()
        {
            var paintings = With(Room(), Art("wide", 0f, 3.85f));
            StringAssert.Contains("1,3 m", Release(paintings, 1f, 3.7f, Wide).reason); // 2 x (0.6 + 0.05)
            Assert.IsNull(Release(paintings, 1.4f, 3.7f, Wide).reason);

            var small = With(Room(), Art("small", 0f, 3.85f));
            StringAssert.Contains("0,8 m", Release(small, 0.7f, 3.7f, None).reason);
            Assert.IsNull(Release(small, 1f, 3.7f, None).reason); // where a painting was refused
        }

        [Test]
        public void MovedArtwork_AndOtherRooms_AreNotNeighbours()
        {
            var museum = With(Room(), Art("wide", 0f, 3.85f));
            Assert.IsNotNull(Release(museum, 0.2f, 3.7f, Wide).reason);
            Assert.IsNull(Release(museum, 0.2f, 3.7f, Wide, ignoreId: "a0").reason);
            museum.artworks[0].roomId = "elsewhere";
            Assert.IsNull(Release(museum, 0.2f, 3.7f, Wide).reason);
        }

        [Test]
        public void WidePainting_IsRefusedBesideADoor_WhereASmallArtworkFits()
        {
            var room = Room();
            var museum = With(room);
            var other = new Room { id = "o", position = new Vector3(10, 0, 0), width = 6, length = 8 };
            room.connections.Add(other.id);
            other.connections.Add(room.id);
            museum.rooms.Add(other); // door in the middle of the east wall, 1.4 m on each side
            foreach (float z in new[] { 1.9f, -1.9f })
            {
                Assert.IsNull(Release(museum, 2.7f, z, None).reason);
                Assert.AreEqual(MuseumStation.DoorReason, Release(museum, 2.7f, z, Wide).reason);
            }
            Assert.IsNull(Release(museum, 2.7f, 2.3f, Wide).reason);
        }

        [TestCase(-1f)]  // beside the plan
        [TestCase(1.8f)] // beside the lever and its platform
        public void WidePainting_IsRefusedBesideTheWallPlan_WhereASmallArtworkFits(float z)
        {
            var museum = With(Room());
            var small = Release(museum, -2.7f, z, None);
            Assert.IsFalse(small.reserved);
            Assert.IsNull(small.reason);
            var wide = Release(museum, -2.7f, z, Wide);
            Assert.IsTrue(wide.reserved);
            Assert.AreEqual(MuseumStation.ReservedReason, wide.reason);
        }

        // ---------------------------------------------------------------- hung or not, read back from the pose

        [Test]
        public void IsHung_FollowsWhereThePaintingWasReleased()
        {
            var room = Room();
            var museum = With(room);
            foreach (var p in new[] { new Vector2(0.5f, 3.7f), new Vector2(0.5f, -3.7f), new Vector2(2.7f, 0.5f), new Vector2(-2.7f, 0.5f) })
                Assert.IsTrue(IsHung(room, Release(museum, p.x, p.y, Wide)), $"released at {p}");
            Assert.IsFalse(IsHung(room, Release(museum, 0f, 0f, Wide)));
        }

        [Test]
        public void IsHung_IsFalse_WhenTurnedAwayFromTheWall()
        {
            var spot = Release(With(Room()), 0.5f, 3.7f, Wide);
            Assert.IsFalse(ArtworkPlacement.IsHung(6f, 8f, spot.local, spot.yaw + 15f));
        }

        [Test]
        public void IsHung_IsFalse_OnceTheWallHasMoved()
        {
            var spot = Release(With(Room()), 0.5f, 3.7f, Wide); // north wall
            Assert.IsTrue(ArtworkPlacement.IsHung(6f, 8f, spot.local, spot.yaw));
            Assert.IsFalse(ArtworkPlacement.IsHung(6f, 8.5f, spot.local, spot.yaw)); // still near the wall, not against it
            Assert.IsFalse(ArtworkPlacement.IsHung(6f, 10f, spot.local, spot.yaw));
            Assert.IsFalse(ArtworkPlacement.IsHung(6f, 7f, spot.local, spot.yaw));   // now outside the room
        }

        // ---------------------------------------------------------------- height

        [Test]
        public void HungPainting_IsAtEyeLevel_HigherWhenTall()
        {
            Assert.AreEqual(1.55f, ArtworkPlacement.Height(3f, 0.8f, true), 1e-4f);
            Assert.AreEqual(1.68f, ArtworkPlacement.Height(3f, 1.4f, true), 1e-4f); // its bottom stays above the wainscot
        }

        [TestCase(0.75f)]
        [TestCase(1.1f)]
        public void HungPainting_StaysBetweenFloorAndCeiling_InALowRoom(float height)
        {
            float centre = ArtworkPlacement.Height(2f, height, true);
            Assert.Less(centre + height / 2f, 2f);
            Assert.Greater(centre - height / 2f, 0f);
        }
    }
}
