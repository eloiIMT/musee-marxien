using UnityEngine;

namespace VirtualMuseum.App
{
    /// <summary>
    /// Ground rolling under a walker (the octonaut's planet): the texture scrolls along u. On a sphere whose UV poles are
    /// on the rolling axis this looks exactly like a rotation, but the mesh stays still, and so do the footprint, the
    /// bounds and the colliders measured on it. Goes through the renderer's property block, which <see cref="Tint"/> keeps.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public sealed class RollingGround : MonoBehaviour
    {
        [Tooltip("Texture repeats per second; the sign gives the direction.")]
        [SerializeField] float repeatsPerSecond = 0.25f;

        static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");
        static MaterialPropertyBlock block;
        Renderer ground;

        void Awake() => ground = GetComponent<Renderer>();

        void Update()
        {
            if (!ground.isVisible) return;
            block ??= new MaterialPropertyBlock();
            ground.GetPropertyBlock(block);
            block.SetVector(BaseMapST, new Vector4(1f, 1f, Mathf.Repeat(Time.time * repeatsPerSecond, 1f), 0f));
            ground.SetPropertyBlock(block);
        }
    }
}
