using UnityEngine;

namespace VirtualMuseum.App
{
    /// <summary>
    /// Fits a picture frame model to a canvas of any proportions, like a nine-slice sprite: the bars keep their width and
    /// only their length changes, so the moulding is never squashed. The model lies in the XY plane, centred on its opening.
    /// </summary>
    public static class FrameFit
    {
        /// <param name="opening">Half-size of the model's opening.</param>
        /// <param name="canvas">Half-size of the opening wanted.</param>
        /// <param name="scale">Uniform scale of the bars (width and depth).</param>
        public static Vector3 Point(Vector3 p, Vector2 opening, Vector2 canvas, float scale) =>
            new(Axis(p.x, opening.x, canvas.x, scale), Axis(p.y, opening.y, canvas.y, scale), p.z * scale);

        static float Axis(float x, float opening, float canvas, float scale)
        {
            float a = Mathf.Abs(x);
            return a <= opening ? x / opening * canvas : Mathf.Sign(x) * (canvas + (a - opening) * scale);
        }

        /// <summary>
        /// Same idea for the height of a pedestal model standing on y = 0: its foot (below <paramref name="foot"/>) and its
        /// cap (above <paramref name="cap"/>) keep their mouldings, the shaft between them takes the rest. When the height
        /// wanted is too small for both, they are flattened together and a tenth is left to the shaft.
        /// </summary>
        /// <param name="total">Height of the model.</param>
        /// <param name="height">Height wanted.</param>
        /// <param name="scale">Scale of the width, applied to the foot and the cap as well.</param>
        public static float PedestalHeight(float y, float foot, float cap, float total, float height, float scale)
        {
            float k = Mathf.Min(scale, 0.9f * height / (foot + total - cap));
            if (y <= foot) return y * k;
            if (y >= cap) return height - (total - y) * k;
            return Mathf.Lerp(foot * k, height - (total - cap) * k, (y - foot) / (cap - foot));
        }

        /// <summary>
        /// Size of a canvas of the given proportions (width / height): about the same area for every painting, within
        /// <paramref name="max"/>.
        /// </summary>
        public static Vector2 CanvasSize(float aspect, float side, Vector2 max)
        {
            var size = new Vector2(side * Mathf.Sqrt(aspect), side / Mathf.Sqrt(aspect));
            return size * Mathf.Min(1f, Mathf.Min(max.x / size.x, max.y / size.y));
        }
    }
}
