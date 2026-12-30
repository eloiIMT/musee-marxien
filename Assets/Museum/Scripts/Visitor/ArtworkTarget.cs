using System.Collections.Generic;
using UnityEngine;

namespace VirtualMuseum.App
{
    /// <summary>
    /// One artwork of the life-size museum, with its museum label ("cartel") showing the title and description of THIS
    /// instance:
    ///  - painting hung on a wall: a small plaque on the wall beside its frame (<see cref="WallLabels"/>), no stand;
    ///  - any other artwork: a lectern standing on the floor beside it, on the viewer's right.
    /// The text is part of the world (diegetic), like in a real museum (bronze stand turned on a lathe, moulded frame,
    /// brass rule under the title): nothing floats in front of the user, nothing follows the head.
    /// The artwork itself is inert for the visitor: no collider, nothing happens when the ray passes over it.
    /// </summary>
    public class ArtworkTarget : MonoBehaviour
    {
        const float PostHeight = 0.95f, Tilt = 35f;
        const float WallClearance = 0.3f;
        // Wall plaque: size, width of its frame, height of its centre (just under the paintings' own, at eye level).
        const float PlaqueW = 0.34f, PlaqueH = 0.25f, PlaqueFrame = 0.014f, PlaqueHeight = 1.4f;
        const float PlaqueDepth = 0.014f;                       // of its front, from the wall
        const float WallBand = 0.5f, SculptureHalf = 0.4f;      // what stands this close to the wall is in the way
        const float PanelRelief = 0.022f;                       // of the wainscot's panels (RoomWalls)
        static readonly Color PlateColor = new Color(0.12f, 0.13f, 0.15f);

        public string ArtworkId { get; private set; }
        /// <summary>Artwork bounds in its own local space.</summary>
        public Bounds LocalBounds { get; private set; }
        /// <summary>The label, on the floor or on the wall (for tests / other tools).</summary>
        public Transform Label => label;

        VisitorGuide guide;
        Transform label;
        Sign lectern, plaque; // only one is shown; the plaque is made when first needed

        public void Init(VisitorGuide owner, string artworkId)
        {
            guide = owner;
            ArtworkId = artworkId;
            LocalBounds = ComputeLocalBounds();
            BuildLabel();
            Refresh();
        }

        /// <summary>Lectern: a turned stand on the floor and a tilted, framed plate at reading height (~1 m), facing the viewer.</summary>
        void BuildLabel()
        {
            label = new GameObject("Label (cartel)").transform;
            label.SetParent(transform, false);
            var s = transform.lossyScale; // keep real size whatever the artwork scale
            label.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);

            lectern = new Sign(label, "Lectern", new Vector2(0.5f, 0.38f), 0.034f, 0.017f, 0.025f, 0.024f, 0.024f);
            UiKit.Shape(lectern.Root, "Stand", new Vector3(0, 0, 0.03f), StandMesh());
            lectern.Head.SetLocalPositionAndRotation(new Vector3(0, PostHeight + 0.08f, 0), Quaternion.Euler(Tilt, 0, 0));
        }

        /// <summary>A framed plate with a title, a brass rule and a description. Its head faces -Z.</summary>
        sealed class Sign
        {
            const float BodyGap = 0.022f;
            public readonly Transform Root, Head;
            readonly Transform plate, strip;
            readonly TextMesh title, body;
            readonly Vector2 size;
            readonly float titleHeight, bodyHeight, margin;

            public Sign(Transform parent, string name, Vector2 size, float titleHeight, float bodyHeight, float margin, float frame, float back)
            {
                (this.size, this.titleHeight, this.bodyHeight, this.margin) = (size, titleHeight, bodyHeight, margin);
                Root = new GameObject(name).transform;
                Root.SetParent(parent, false);
                Head = new GameObject("Head").transform;
                Head.SetParent(Root, false);
                plate = UiKit.Plate(Head, "Plate", new Vector3(0, 0, back / 2f), new Vector3(size.x, size.y, back - 0.004f), PlateColor);
                UiKit.Frame(Head, "Frame", new Vector3(0, 0, 0.002f), size, frame, 0.6f * frame, back);
                strip = UiKit.Plate(Head, "Strip", Vector3.zero, new Vector3(size.x - 2 * margin, 0.003f, 0.002f), UiKit.Brass);
                float left = -size.x / 2f + margin;
                title = UiKit.Text(Head, "", new Vector3(left, size.y / 2f - 1.2f * margin, -0.002f), titleHeight, Color.white);
                body = UiKit.Text(Head, "", new Vector3(left, 0, -0.002f), bodyHeight, UiKit.TextColor);
            }

            public void Write(string titleText, string description)
            {
                float width = size.x - 2 * margin;
                title.text = UiKit.Wrap(titleText, UiKit.CharsFor(width, titleHeight), 3);
                float titleBottom = size.y / 2f - 1.2f * margin - UiKit.LineCount(title.text) * titleHeight * 1.05f;
                strip.localPosition = new Vector3(0, titleBottom - 0.008f, 0.001f);
                int lines = Mathf.Max(1, Mathf.FloorToInt((titleBottom - BodyGap + size.y / 2f - margin) / (bodyHeight * 1.1f)));
                body.text = UiKit.Wrap(string.IsNullOrWhiteSpace(description) ? "" : description, UiKit.CharsFor(width, bodyHeight), lines);
                body.transform.localPosition = new Vector3(body.transform.localPosition.x, titleBottom - BodyGap, -0.002f);
            }

            public void RefreshColours()
            {
                Tint.Set(plate.GetComponent<Renderer>(), PlateColor);
                Tint.Set(strip.GetComponent<Renderer>(), UiKit.Brass);
            }
        }

        static Mesh standMesh;

        /// <summary>Round moulded foot, slender post with a collar, up to the back of the plate. Shared by every label.</summary>
        static Mesh StandMesh()
        {
            if (standMesh != null) return standMesh;
            var data = new MeshData();
            Mouldings.Lathe(data, Matrix4x4.identity, new Vector3[]
            {
                new(0.135f, 0f), new(0.135f, 0.012f), new(0.128f, 0.02f), new(0.11f, 0.024f), new(0.06f, 0.032f), new(0.035f, 0.046f),
                new(0.022f, 0.07f), new(0.019f, 0.1f), new(0.015f, PostHeight - 0.06f), new(0.024f, PostHeight - 0.052f),
                new(0.024f, PostHeight - 0.036f), new(0.015f, PostHeight - 0.028f), new(0.015f, PostHeight + 0.07f),
            });
            standMesh = new Mesh { name = "Label Stand" };
            data.CopyTo(standMesh);
            return standMesh;
        }

        Bounds ComputeLocalBounds()
        {
            bool any = false;
            var result = new Bounds();
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (r is LineRenderer || r.GetComponent<TextMesh>() != null) continue;
                var lb = r.localBounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3(i % 2 == 0 ? lb.min.x : lb.max.x, (i / 2) % 2 == 0 ? lb.min.y : lb.max.y, i / 4 == 0 ? lb.min.z : lb.max.z);
                    var p = transform.InverseTransformPoint(r.transform.TransformPoint(corner));
                    if (!any) { result = new Bounds(p, Vector3.zero); any = true; }
                    else result.Encapsulate(p);
                }
            }
            return any ? result : new Bounds(Vector3.up * 0.5f, Vector3.one * 0.5f);
        }

        /// <summary>Re-read the texts and re-place the label (after any museum refresh).</summary>
        public void Refresh()
        {
            if (label == null) return;
            var a = guide.GetArtwork(ArtworkId);
            var room = a != null ? guide.GetRoom(a.roomId) : null;
            bool onWall = room != null && IsHungPainting(room, a, SizeOf(a));
            if (onWall && plaque == null)
                plaque = new Sign(label, "Wall plaque", new Vector2(PlaqueW, PlaqueH), 0.026f, 0.017f, 0.022f, PlaqueFrame, 0.012f);
            var sign = onWall ? plaque : lectern;
            lectern.Root.gameObject.SetActive(!onWall);
            plaque?.Root.gameObject.SetActive(onWall);
            if (a != null) sign.Write(a.title, a.description);
            if (onWall) PlacePlaque(room, a);
            else PlaceLectern(room);
            sign.RefreshColours(); // RoomView clears every child renderer's tint on refresh (artwork warnings)
        }

        /// <summary>See <see cref="FramedArtwork.SizeOf"/>: only a painting has a height.</summary>
        Vector2 SizeOf(ArtworkInstance a) => FramedArtwork.SizeOf(guide.Mode.Api.Catalog, a.definitionId) * a.localScale.x;

        static bool IsHungPainting(Room room, ArtworkInstance a, Vector2 size) => size.y > 0f
            && ArtworkPlacement.IsHung(room.width, room.length, a.localPosition, MuseumGeometry.Yaw(a.localRotation));

        /// <summary>
        /// On the wall beside the frame (<see cref="WallLabels"/>); on the wainscot under the painting when both sides are taken.
        /// </summary>
        void PlacePlaque(Room room, ArtworkInstance a)
        {
            var museum = guide.Data;
            var facing = Quaternion.Euler(0f, MuseumGeometry.Yaw(a.localRotation), 0f);
            Vector3 right = facing * Vector3.left, intoRoom = facing * Vector3.forward; // right of a viewer facing the wall
            var items = new List<WallLabels.Item>();
            int self = -1;
            foreach (var other in museum.artworks)
            {
                if (other.roomId != room.id) continue;
                var size = SizeOf(other);
                bool painting = IsHungPainting(room, other, size);
                float half = painting ? size.x / 2f : Mathf.Max(SculptureHalf, size.x / 2f);
                if (Vector3.Dot(other.localPosition - a.localPosition, intoRoom) > WallBand + (painting ? 0f : size.x / 2f)) continue;
                if (other.id == a.id) self = items.Count;
                items.Add(new WallLabels.Item { centre = Vector3.Dot(other.localPosition, right), half = half, labelled = painting });
            }
            float labelHalf = PlaqueW / 2f + PlaqueFrame;
            float wallHalf = (Mathf.Abs(right.x) > 0.5f ? room.width : room.length) / 2f - 0.1f;
            var onAxis = a.localPosition - right * Vector3.Dot(a.localPosition, right);
            var extents = new Vector2(Mathf.Abs(right.x), Mathf.Abs(right.z)) * labelHalf;
            var at = self < 0 ? null : WallLabels.Place(items, labelHalf, t =>
            {
                var p = onAxis + right * t;
                return Mathf.Abs(t) + labelHalf <= wallHalf && !MuseumStation.InFrontOfDoor(room, museum, p, extents)
                       && !MuseumStation.IsReserved(room, museum, p, null, extents);
            })[self];

            var view = GetComponentInParent<RoomView>();
            float toWall = ArtworkPlacement.WallInset - (view != null ? view.WallThickness : 0.1f) / 2f;
            var local = onAxis + right * (at ?? Vector3.Dot(a.localPosition, right))
                        - intoRoom * (toWall - PlaqueDepth - (at.HasValue ? 0f : PanelRelief));
            local.y = at.HasValue ? PlaqueHeight : RoomWalls.RailTop(room.height) - 0.06f - PlaqueFrame - PlaqueH / 2f;
            label.SetPositionAndRotation(transform.parent.TransformPoint(local), transform.parent.rotation * facing * Quaternion.Euler(0f, 180f, 0f));
        }

        /// <summary>
        /// On the floor beside the artwork, on the right of a visitor coming from where they entered the room
        /// (<see cref="VisitorGuide.ArrivalLocal"/>: elevator platform or door), slightly towards them, kept inside the
        /// room. The plate turns to face that point, so it reads from where the visitor arrives, whichever way.
        /// </summary>
        void PlaceLectern(Room room)
        {
            var roomSpace = transform.parent; // RoomView's artworks root: same frame as the room
            if (roomSpace == null) return;
            var art = transform.localPosition;
            float yaw = transform.localRotation.eulerAngles.y; // facing the artwork's front (+Z) by default
            if (room != null)
            {
                var toVisitor = guide.ArrivalLocal(room) - art;
                toVisitor.y = 0f;
                if (toVisitor.sqrMagnitude > 0.01f) yaw = Mathf.Atan2(toVisitor.x, toVisitor.z) * Mathf.Rad2Deg;
            }
            var s = transform.localScale;
            float half = Mathf.Max(Mathf.Max(LocalBounds.extents.x * s.x, LocalBounds.extents.z * s.z), 0.15f);
            // A painting is as wide on its easel as on the wall, whichever it was when the bounds were measured.
            if (TryGetComponent<FramedArtwork>(out var framed)) half = framed.Size.x / 2f * s.x;
            // Visitor looks along -yaw: their right is -X in that frame.
            var local = art + Quaternion.Euler(0, yaw, 0) * new Vector3(-(half + 0.45f), 0, 0.35f);
            local.y = 0;
            if (room != null)
            {
                float hw = Mathf.Max(room.width / 2f - WallClearance, 0f), hl = Mathf.Max(room.length / 2f - WallClearance, 0f);
                local.x = Mathf.Clamp(local.x, -hw, hw);
                local.z = Mathf.Clamp(local.z, -hl, hl);
            }
            if (room != null) // the plate itself faces the visitor's arrival point
            {
                var toVisitor = guide.ArrivalLocal(room) - local;
                toVisitor.y = 0f;
                if (toVisitor.sqrMagnitude > 0.01f) yaw = Mathf.Atan2(toVisitor.x, toVisitor.z) * Mathf.Rad2Deg;
            }
            label.SetPositionAndRotation(roomSpace.TransformPoint(local), roomSpace.rotation * Quaternion.Euler(0, yaw + 180f, 0));
        }
    }
}
