using UnityEngine;

namespace VirtualMuseum.App
{
    /// <summary>
    /// One artwork of the life-size museum, with its museum label ("cartel"): a lectern standing on the floor beside
    /// the artwork, on the viewer's right, showing the title and description of THIS instance. The text is part of
    /// the world (diegetic), like in a real museum (bronze stand turned on a lathe, moulded frame, brass rule under the title): nothing floats in front of the user, nothing follows the head.
    /// The artwork itself is inert for the visitor: no collider, nothing happens when the ray passes over it.
    /// </summary>
    public class ArtworkTarget : MonoBehaviour
    {
        const float PostHeight = 0.95f, PlateW = 0.5f, PlateH = 0.38f, Tilt = 35f;
        const float TitleH = 0.034f, BodyH = 0.017f, Margin = 0.025f, BodyGap = 0.022f;
        const float WallClearance = 0.3f;
        static readonly Color PlateColor = new Color(0.12f, 0.13f, 0.15f);

        public string ArtworkId { get; private set; }
        /// <summary>Artwork bounds in its own local space.</summary>
        public Bounds LocalBounds { get; private set; }
        /// <summary>The floor-standing label (for tests / other tools).</summary>
        public Transform Label => label;

        VisitorGuide guide;
        Transform label, plate, strip;
        TextMesh title, body;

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

            UiKit.Shape(label, "Stand", new Vector3(0, 0, 0.03f), StandMesh());
            var head = new GameObject("Head").transform;
            head.SetParent(label, false);
            head.SetLocalPositionAndRotation(new Vector3(0, PostHeight + 0.08f, 0), Quaternion.Euler(Tilt, 0, 0));
            plate = UiKit.Plate(head, "Plate", new Vector3(0, 0, 0.012f), new Vector3(PlateW, PlateH, 0.02f), PlateColor);
            UiKit.Frame(head, "Frame", new Vector3(0, 0, 0.002f), new Vector2(PlateW, PlateH), 0.024f, 0.014f, 0.024f);
            strip = UiKit.Plate(head, "Strip", Vector3.zero, new Vector3(PlateW - 2 * Margin, 0.003f, 0.002f), UiKit.Brass);
            float left = -PlateW / 2f + Margin;
            title = UiKit.Text(head, "", new Vector3(left, PlateH / 2f - 0.03f, -0.002f), TitleH, Color.white);
            body = UiKit.Text(head, "", new Vector3(left, 0, -0.002f), BodyH, UiKit.TextColor);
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
            if (a != null)
            {
                var t = UiKit.Wrap(a.title, UiKit.CharsFor(PlateW - 2 * Margin, TitleH), 2);
                title.text = t;
                var desc = string.IsNullOrWhiteSpace(a.description) ? "" : a.description;
                float titleBottom = PlateH / 2f - 0.03f - UiKit.LineCount(t) * TitleH * 1.05f;
                strip.localPosition = new Vector3(0, titleBottom - 0.008f, 0.001f);
                int lines = Mathf.Max(1, Mathf.FloorToInt((titleBottom - BodyGap + PlateH / 2f - Margin) / (BodyH * 1.1f)));
                body.text = UiKit.Wrap(desc, UiKit.CharsFor(PlateW - 2 * Margin, BodyH), lines);
                body.transform.localPosition = new Vector3(body.transform.localPosition.x,
                    titleBottom - BodyGap, -0.002f);
            }
            PlaceLabel(a != null ? guide.GetRoom(a.roomId) : null);
            RefreshColours();
        }

        /// <summary>
        /// On the floor beside the artwork, on the right of a visitor coming from where they entered the room
        /// (<see cref="VisitorGuide.ArrivalLocal"/>: elevator platform or door), slightly towards them, kept inside the
        /// room. The plate turns to face that point, so it reads from where the visitor arrives, whichever way.
        /// </summary>
        void PlaceLabel(Room room)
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

        void RefreshColours()
        {
            // RoomView clears every child renderer's tint on refresh (artwork warnings): re-apply ours.
            Tint.Set(plate.GetComponent<Renderer>(), PlateColor);
            Tint.Set(strip.GetComponent<Renderer>(), UiKit.Brass);
        }
    }
}
