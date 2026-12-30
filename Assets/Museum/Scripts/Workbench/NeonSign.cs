using UnityEngine;

namespace VirtualMuseum.App
{
    /// <summary>
    /// One line of text in bent neon tubing (<see cref="NeonLetters"/>), same materials and pulse as the arrows of
    /// <see cref="GachaCrankHint"/>. Built at runtime, centred on this object, in metres whatever the parent's scale;
    /// its forward axis points toward the reader. Always lit.
    /// </summary>
    public sealed class NeonSign : MonoBehaviour
    {
        [Tooltip("Capitals A to Z and spaces.")]
        [SerializeField] string text;
        [Tooltip("Museum/NeonTube material: the bright tube.")]
        [SerializeField] Material tubeMaterial;
        [Tooltip("Museum/NeonGlow material: the additive halo around it.")]
        [SerializeField] Material glowMaterial;

        [Header("Layout (metres)")]
        [SerializeField] float letterHeight = 0.029f;
        [SerializeField] float tubeRadius = 0.0019f;
        [SerializeField] float glowRadius = 0.0045f;
        [SerializeField] float cornerRadius = 0.003f;

        [SerializeField] float pulseSpeed = 3f;

        static readonly int IntensityId = Shader.PropertyToID("_Intensity");

        Renderer tube, glow;
        MaterialPropertyBlock block;

        /// <summary>Tube and halo intensities shared by every neon, so they all pulse together.</summary>
        public static (float tube, float glow) Pulse(float time, float speed)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(time * speed);
            return (Mathf.Lerp(0.9f, 1.1f, pulse), Mathf.Lerp(0.7f, 1.3f, pulse));
        }

        void Awake()
        {
            if (tubeMaterial == null || glowMaterial == null)
            {
                Debug.LogError("Neon sign needs its neon tube and glow materials.", this);
                enabled = false;
                return;
            }
            block = new MaterialPropertyBlock();
            var parentScale = transform.parent != null ? transform.parent.lossyScale.x : 1f;
            transform.localScale = Vector3.one / Mathf.Max(parentScale, 1e-5f);

            // Letters are drawn as the reader sees them; the reader faces this object, so their right is local -X.
            var strokes = NeonLetters.Layout(text, letterHeight);
            foreach (var stroke in strokes)
                for (int i = 0; i < stroke.Count; i++) stroke[i] = new Vector2(-stroke[i].x, stroke[i].y);

            tube = AddPart(NeonOutlineMesh.BuildStrokes(strokes, tubeRadius, cornerRadius, "Neon Tube"), tubeMaterial);
            glow = AddPart(NeonOutlineMesh.BuildStrokes(strokes, glowRadius, cornerRadius, "Neon Glow"), glowMaterial);
        }

        Renderer AddPart(Mesh mesh, Material material)
        {
            var part = new GameObject(mesh.name);
            part.transform.SetParent(transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = part.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        void Update()
        {
            var (tubeLevel, glowLevel) = Pulse(Time.time, pulseSpeed);
            block.SetFloat(IntensityId, tubeLevel);
            tube.SetPropertyBlock(block);
            block.SetFloat(IntensityId, glowLevel);
            glow.SetPropertyBlock(block);
        }

        void OnDestroy()
        {
            if (tube != null) Destroy(tube.GetComponent<MeshFilter>().sharedMesh);
            if (glow != null) Destroy(glow.GetComponent<MeshFilter>().sharedMesh);
        }
    }
}
