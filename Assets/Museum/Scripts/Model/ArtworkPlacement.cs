using System;
using UnityEngine;

namespace VirtualMuseum.App
{
    /// <summary>
    /// Where an artwork lands in a room when released at a point of the plan, and whether it may: the same rules for a new
    /// artwork (<see cref="GachaArtworkPlacer"/>) and for one being moved (<see cref="ArtworkHandle"/>). Room-local metres.
    ///  - within 0.5 m of a wall (0.75 m for a painting: its easel needs the room) it goes against the wall, facing into
    ///    the room: a framed painting then hangs on it;
    ///  - anywhere else it stands on the floor: a framed painting then sits on its easel.
    /// Nothing is stored about the two: <see cref="IsHung"/> reads it back from the position, so the model stays the
    /// backend's (a painting left behind by a resized room gets its easel by itself).
    /// A framed painting is given by its outer size (width, height); a wide sculpture (<see cref="ArtworkFootprint"/>) by
    /// (diameter, 0), it then stops in front of the wall instead of entering it; zero for any other artwork.
    /// </summary>
    public static class ArtworkPlacement
    {
        /// <summary>Distance from the wall's axis at which artworks are placed (<see cref="MuseumGeometry.SnapToWall"/>).</summary>
        public const float WallInset = 0.15f;
        /// <summary>Height of the easel's ledge above the floor.</summary>
        public const float LedgeHeight = 0.8f;
        const float MinRadius = 0.4f;                         // two small artworks: 0.8 m between centres
        const float HangCentre = 1.55f, AboveRail = 0.98f;    // eye level; clear of the wainscot (RoomWalls)
        const float PaintingSnap = 0.75f;                     // no easel leg or frame corner through a wall
        const float UnderCeiling = 0.38f, SideGap = 0.1f, WallHalfThickness = 0.05f;

        public struct Spot
        {
            public Vector3 local;
            public float yaw;
            public bool onWall;
            /// <summary>In front of the wall plan or lever (the no-go area is then shown).</summary>
            public bool reserved;
            /// <summary>Why it may not go there; null = allowed.</summary>
            public string reason;
        }

        /// <param name="local">Point aimed at; its y is kept for an artwork without a frame.</param>
        /// <param name="freeYaw">Orientation when it is not against a wall.</param>
        /// <param name="frame">Outer size of the artwork placed, see the class summary.</param>
        /// <param name="frameOf">Same, for a definition id.</param>
        /// <param name="ignoreId">The artwork being moved.</param>
        public static Spot Find(Room room, Museum museum, Vector3 local, float freeYaw, Vector2 frame,
                                Func<string, Vector2> frameOf, string ignoreId = null)
        {
            var spot = new Spot { local = local, yaw = freeYaw };
            float inset = IsWideSculpture(frame) ? WallHalfThickness + SideGap + frame.x / 2f : WallInset;
            float snap = frame.y > 0f ? PaintingSnap : Mathf.Max(0.5f, inset);
            if (MuseumGeometry.SnapToWall(room.width, room.length, ref spot.local, out float wallYaw, snap, inset))
            {
                spot.onWall = true;
                spot.yaw = wallYaw;
                if (frame.x > 0f) KeepOffSideWalls(room, ref spot.local, wallYaw, frame.x / 2f);
            }
            if (frame.y > 0f) spot.local.y = Height(room.height, frame.y, spot.onWall);

            foreach (var other in museum.artworks)
            {
                if (other.id == ignoreId || other.roomId != room.id) continue;
                var d = other.localPosition - spot.local;
                d.y = 0f;
                float min = Radius(frame) + Radius(frameOf(other.definitionId));
                if (d.magnitude >= min) continue;
                spot.reason = $"Trop proche d'une autre œuvre ({Metres(min)} m min.)";
                break;
            }
            var half = Footprint(frame, spot.yaw);
            spot.reserved = MuseumStation.IsReserved(room, museum, spot.local, ignoreId, half);
            if (spot.reason == null && spot.reserved) spot.reason = MuseumStation.ReservedReason;
            if (spot.reason == null && MuseumStation.InFrontOfDoor(room, museum, spot.local, half)) spot.reason = MuseumStation.DoorReason;
            return spot;
        }

        static string Metres(float m) => m.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');

        /// <summary>Is an artwork at this pose hanging on a wall (as opposed to standing in the room)?</summary>
        public static bool IsHung(float width, float length, Vector3 local, float yaw)
        {
            if (!MuseumGeometry.IsInside(width, length, local)) return false;
            var snapped = local;
            if (!MuseumGeometry.SnapToWall(width, length, ref snapped, out float wallYaw, inset: WallInset)) return false;
            return (snapped - local).magnitude < 0.05f && Mathf.Abs(Mathf.DeltaAngle(yaw, wallYaw)) < 1f;
        }

        /// <summary>
        /// Height of the centre of a painting <paramref name="height"/> tall: hung at eye level, above the wainscot and
        /// below the ceiling; otherwise standing on the easel's ledge.
        /// </summary>
        public static float Height(float roomHeight, float height, bool hung) => hung
            ? Mathf.Min(Mathf.Max(HangCentre, AboveRail + height / 2f), roomHeight - UnderCeiling - height / 2f)
            : LedgeHeight + height / 2f;

        static bool IsWideSculpture(Vector2 frame) => frame.x > 0f && frame.y <= 0f;

        /// <summary>
        /// Is an artwork inside the walls (otherwise it shows in red on the plan)? Its centre counts, a painting being
        /// against the wall anyway; a wide sculpture must fit whole, up to the inner face of the walls.
        /// </summary>
        public static bool IsInsideWalls(float width, float length, Vector3 local, Vector2 frame) =>
            MuseumGeometry.IsInside(width, length, local, IsWideSculpture(frame) ? -(frame.x / 2f + WallHalfThickness) : 0f);

        /// <summary>Half extents along the room's x and z of a painting turned by <paramref name="yaw"/> (a sculpture is round).</summary>
        static Vector2 Footprint(Vector2 frame, float yaw) => IsWideSculpture(frame)
            ? Vector2.one * (frame.x / 2f)
            : new Vector2(Mathf.Abs(Mathf.Cos(yaw * Mathf.Deg2Rad)), Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad))) * (frame.x / 2f);

        /// <summary>First painting that is in front of a door of these two rooms (they were just linked), or null.</summary>
        public static ArtworkInstance PaintingInDoorway(MuseumApi api, string roomA, string roomB)
        {
            var museum = api.Data;
            foreach (var art in museum.artworks)
            {
                if (art.roomId != roomA && art.roomId != roomB) continue;
                var frame = FramedArtwork.SizeOf(api.Catalog, art.definitionId);
                var room = museum.rooms.Find(r => r.id == art.roomId);
                if (frame.x > 0f && MuseumStation.InFrontOfDoor(room, museum, art.localPosition,
                                                                Footprint(frame, MuseumGeometry.Yaw(art.localRotation)))) return art;
            }
            return null;
        }

        /// <summary>Room each artwork keeps around its centre: neighbours stay at the sum of their two radii.</summary>
        static float Radius(Vector2 frame) => Mathf.Max(MinRadius, frame.x > 0f ? frame.x / 2f + SideGap / 2f : 0f);

        /// <summary>Slide a painting along its wall so that its frame does not enter the next wall.</summary>
        static void KeepOffSideWalls(Room room, ref Vector3 local, float wallYaw, float half)
        {
            bool alongX = Mathf.Abs(Mathf.DeltaAngle(wallYaw, 0f)) < 1f || Mathf.Abs(Mathf.DeltaAngle(wallYaw, 180f)) < 1f;
            float max = Mathf.Max(0f, (alongX ? room.width : room.length) / 2f - WallHalfThickness - SideGap - half);
            if (alongX) local.x = Mathf.Clamp(local.x, -max, max);
            else local.z = Mathf.Clamp(local.z, -max, max);
        }

        /// <summary>
        /// Put the paintings already in the museum at their height (the example museum places every artwork at 1 m).
        /// </summary>
        public static void SettlePaintings(MuseumApi api)
        {
            var museum = api.Data;
            foreach (var art in museum.artworks)
            {
                var frame = FramedArtwork.SizeOf(api.Catalog, art.definitionId);
                var room = museum.rooms.Find(r => r.id == art.roomId);
                if (frame.y <= 0f || room == null) continue;
                var p = art.localPosition;
                p.y = Height(room.height, frame.y, IsHung(room.width, room.length, p, MuseumGeometry.Yaw(art.localRotation)));
                if (Mathf.Abs(p.y - art.localPosition.y) > 0.001f) api.SetArtworkTransform(art.id, p, art.localRotation, art.localScale);
            }
        }
    }
}
