using UnityEngine;

namespace VirtualMuseum.App
{
    /// <summary>
    /// On the prefab of a sculpture wider than the usual small ones: the room it needs around its centre, so that
    /// <see cref="ArtworkPlacement"/> keeps it out of the walls and away from its neighbours.
    /// </summary>
    public sealed class ArtworkFootprint : MonoBehaviour
    {
        [Tooltip("Diameter on the floor plan (metres).")]
        [SerializeField, Min(0f)] float diameter = 1f;

        public float Diameter => diameter;
    }
}
