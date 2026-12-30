using UnityEngine;

namespace VirtualMuseum.App
{
    /// <summary>
    /// On the prefab of a framed painting (made by the Editor menu Build Artworks): the same painting hangs flat against a
    /// wall, or leans on an easel standing on the floor. The prefab itself is the bare framed painting, centred on its
    /// origin and facing +Z: that is what the gacha capsule and the hand show. <see cref="Mount"/> is called by whoever
    /// places it in a room (<see cref="RoomView"/>, <see cref="ArtworkHandle"/> while dragging).
    /// </summary>
    public sealed class FramedArtwork : MonoBehaviour
    {
        /// <summary>How far the painting leans back on the easel (degrees).</summary>
        public const float Lean = 6f;

        [Tooltip("Frame and canvas.")]
        [SerializeField] Transform painting;
        [Tooltip("Easel legs, origin on the floor below the painting. Inactive on the prefab.")]
        [SerializeField] Transform easel;
        [Tooltip("The easel's ledge, under the frame (child of the painting). Inactive on the prefab.")]
        [SerializeField] Transform ledge;
        [Tooltip("Outer size of the frame: width, height, depth.")]
        [SerializeField] Vector3 size;

        /// <summary>Outer size of the frame in metres: width, height, depth.</summary>
        public Vector3 Size => size;

        /// <summary>
        /// Outer width and height of the painting <paramref name="definitionId"/>. A sculpture has no height here: only its
        /// diameter when it is a wide one (<see cref="ArtworkFootprint"/>), otherwise zero.
        /// </summary>
        public static Vector2 SizeOf(ArtworkCatalog catalog, string definitionId) => SizeOf(catalog.Find(definitionId)?.prefab);

        /// <summary>Same, for an artwork's prefab or one of its instances.</summary>
        public static Vector2 SizeOf(GameObject artwork)
        {
            if (artwork == null) return Vector2.zero;
            if (artwork.TryGetComponent<FramedArtwork>(out var framed)) return framed.size;
            return artwork.TryGetComponent<ArtworkFootprint>(out var wide) ? new Vector2(wide.Diameter, 0f) : Vector2.zero;
        }

        /// <param name="hung">On the wall behind it, or on its easel.</param>
        /// <param name="height">Height of this object above the floor (metres, before the artwork's own scale).</param>
        /// <param name="wallThickness">Of the room's walls: the frame touches the wall's inner face.</param>
        public void Mount(bool hung, float height, float wallThickness)
        {
            easel.gameObject.SetActive(!hung);
            ledge.gameObject.SetActive(!hung);
            if (hung)
            {
                float toWall = ArtworkPlacement.WallInset - wallThickness / 2f;
                painting.SetLocalPositionAndRotation(new Vector3(0f, 0f, size.z / 2f + 0.004f - toWall), Quaternion.identity);
                return;
            }
            painting.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(-Lean, 0f, 0f));
            // The easel leans like the painting, right behind it: its foot is further forward the higher the painting is.
            float floor = height / Mathf.Max(transform.localScale.y, 1e-4f);
            float back = size.z / 2f / Mathf.Cos(Lean * Mathf.Deg2Rad);
            easel.localPosition = new Vector3(0f, -floor, floor * Mathf.Tan(Lean * Mathf.Deg2Rad) - back);
        }
    }
}
