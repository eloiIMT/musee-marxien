using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VirtualMuseum.App
{
    /// <summary>Look of the life-size museum's rooms (set on the immersive <see cref="MuseumView"/>).</summary>
    [Serializable]
    public class CeilingStyle
    {
        [Tooltip("Ceiling, cornice and skylight well (Museum/Architecture).")]
        public Material plaster;
        [Tooltip("Wainscot and baseboard along the bottom of the walls (plaster if empty).")]
        public Material trim;
        [Tooltip("Frosted glass of the skylight (luminous).")]
        public Material glass;
        [Tooltip("Glazing bars of the skylight.")]
        public Material frame;
        [Tooltip("Distance between the walls and the skylight opening, as a fraction of the room's smaller side.")]
        [Range(0.1f, 0.4f)] public float skylightMargin = 0.22f;
        [Tooltip("Depth of the light well between the ceiling and the bottom of the glass (m).")]
        public float wellDepth = 0.45f;
    }

    /// <summary>
    /// Ceiling of one room of the life-size museum, after a classic gallery: a cornice with dentils along the walls, a
    /// band of moulded coffers (a rosette in each corner) and, in the centre, a light well under a glass lantern (hipped
    /// glass roof on thin glazing bars) that spreads soft daylight into the room. A room too small for a skylight gets
    /// coffers all over. Procedural (<see cref="Mouldings"/>), rebuilt when the room is resized. Casts no shadow: the
    /// room's light comes from <see cref="SkylightLighting"/>, as if through the skylight, without any extra realtime
    /// light (cheap on Quest); the reliefs are shaded by the occlusion stored in the meshes.
    /// </summary>
    public class RoomCeiling : MonoBehaviour
    {
        /// <summary>Height of the cornice below the ceiling (m); doors stop under it (<see cref="DoorPortal.CeilingClearance"/>).</summary>
        public const float CorniceHeight = 0.36f;
        const float MinSkylight = 1.2f;   // smallest opening worth a skylight (m)
        const float FrameWidth = 0.2f;    // moulded frame around the skylight opening
        const float MinCoffer = 0.45f;    // narrower bands stay flat
        const float CofferDepth = 0.115f;
        const float DentilWidth = 0.06f, DentilSpacing = 0.115f;
        const float BaySize = 0.75f;      // distance between glazing bars

        static readonly Vector3[] Cornice = BuildCornice();
        static float CorniceInset => Cornice[^1].x;

        CeilingStyle style;
        Mesh plasterMesh, glassMesh, barsMesh;
        Vector3 builtSize = new(-1f, -1f, -1f);

        public void Init(CeilingStyle ceilingStyle)
        {
            style = ceilingStyle;
            plasterMesh = CreatePart(transform, "Plafond + corniche", style.plaster);
            glassMesh = CreatePart(transform, "Verrière (vitrage)", style.glass);
            barsMesh = CreatePart(transform, "Verrière (armature)", style.frame);
        }

        /// <summary>Child with an empty mesh, no shadow. The mesh is owned by the caller (destroy it).</summary>
        public static Mesh CreatePart(Transform parent, string partName, Material material)
        {
            var mesh = new Mesh { name = partName };
            var go = new GameObject(partName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return mesh;
        }

        void OnDestroy()
        {
            foreach (var m in new[] { plasterMesh, glassMesh, barsMesh }) if (m != null) Destroy(m);
        }

        /// <summary>Fit the ceiling to a room of inner size <paramref name="width"/> × <paramref name="length"/> (between
        /// the walls' inner faces) and <paramref name="height"/>.</summary>
        public void Build(float width, float length, float height)
        {
            var size = new Vector3(width, height, length);
            if (size == builtSize) return;
            builtSize = size;

            float a = width / 2f, b = length / 2f, small = Mathf.Min(width, length);
            float margin = Mathf.Max(style.skylightMargin * small, CorniceInset + 0.4f);
            bool skylight = small - 2f * margin >= MinSkylight;
            var ceilingPlane = Matrix4x4.Translate(Vector3.up * height);

            var plaster = new MeshData();
            var glass = new MeshData();
            var bars = new MeshData();
            Mouldings.Ring(plaster, ceilingPlane, a, b, Cornice, 0.4f, 0.2f);
            AddDentils(plaster, a, b, height);
            if (skylight)
            {
                AddCofferBand(plaster, a, b, height, CorniceInset, margin - FrameWidth);
                Mouldings.Ring(plaster, ceilingPlane, a, b, SkylightFrame(margin, style.wellDepth), 0.3f, 0.12f);
                AddLantern(glass, bars, a - margin, b - margin, height + style.wellDepth);
            }
            else AddCofferGrid(plaster, a - CorniceInset, b - CorniceInset, height);
            plaster.CopyTo(plasterMesh);
            glass.CopyTo(glassMesh);
            bars.CopyTo(barsMesh);
        }

        // ---------------------------------------------------------------- cornice

        /// <summary>Crown moulding: a bead on the wall, a flat band behind the dentils, a large cove, steps into the ceiling.</summary>
        static Vector3[] BuildCornice()
        {
            const float bottom = -CorniceHeight;
            var p = new List<Vector3> { new(0f, bottom, 0.3f), new(0.012f, bottom, 0.1f), new(0.012f, bottom + 0.015f, 0.1f), new(0.022f, bottom + 0.015f, 0.2f) };
            for (int i = 0; i <= 4; i++) // small convex bead
            {
                float t = Mathf.PI * i / 4f;
                p.Add(new Vector3(0.022f + 0.012f * Mathf.Sin(t), bottom + 0.027f - 0.012f * Mathf.Cos(t), 0f));
            }
            p.Add(new Vector3(0.03f, bottom + 0.042f, 0.25f));
            p.Add(new Vector3(0.03f, -0.24f, 0.75f));  // band behind the dentils
            p.Add(new Vector3(0.09f, -0.24f, 0.3f));   // shelf above them
            p.Add(new Vector3(0.09f, -0.22f, 0f));
            p.Add(new Vector3(0.1f, -0.22f, 0.3f));
            const float x0 = 0.1f, y0 = -0.21f, x1 = 0.25f, y1 = -0.06f;
            for (int i = 0; i <= 8; i++) // concave cove
            {
                float t = Mathf.PI / 2f * i / 8f;
                p.Add(new Vector3(x1 - (x1 - x0) * Mathf.Cos(t), y0 + (y1 - y0) * Mathf.Sin(t), Mathf.Lerp(0.05f, 0.35f, i / 8f)));
            }
            p.Add(new Vector3(0.25f, -0.04f, 0f));
            p.Add(new Vector3(0.28f, -0.04f, 0.05f));
            p.Add(new Vector3(0.28f, -0.015f, 0.2f));
            p.Add(new Vector3(0.31f, -0.015f, 0.05f));
            p.Add(new Vector3(0.31f, 0f, 0.4f));
            return p.ToArray();
        }

        static void AddDentils(MeshData mesh, float a, float b, float height)
        {
            const float wallInset = 0.03f, depth = 0.042f;
            float y0 = height - CorniceHeight + 0.055f, y1 = height - 0.24f;
            foreach (var (n, half, dist) in new[] { (Vector3.back, a, b), (Vector3.forward, a, b), (Vector3.left, b, a), (Vector3.right, b, a) })
            {
                var t = Vector3.Cross(Vector3.up, n);
                float free = 2f * (half - wallInset - depth) - DentilWidth;
                int count = Mathf.Max(1, Mathf.RoundToInt(free / DentilSpacing));
                for (int i = 0; i <= count; i++)
                {
                    var foot = -n * (dist - wallInset) + t * (free * ((float)i / count - 0.5f));
                    Mouldings.Bar(mesh, foot + Vector3.up * y0, foot + Vector3.up * y1, DentilWidth, depth, -n, caps: true, topOcclusion: 0.5f);
                }
            }
        }

        // ---------------------------------------------------------------- coffers

        static readonly Vector3[] CofferEdge =
        {
            new(0f, 0f, 0.05f), new(0.07f, 0f, 0f), new(0.07f, 0.014f, 0.1f), new(0.09f, 0.014f, 0.05f), new(0.09f, 0.035f, 0.25f),
            // cove up to the panel
            new(0.0938f, 0.0541f, 0.25f), new(0.1046f, 0.0704f, 0.28f), new(0.1209f, 0.0812f, 0.32f), new(0.14f, 0.085f, 0.38f),
            new(0.15f, 0.085f, 0.2f), new(0.15f, CofferDepth, 0.7f), new(0.2f, CofferDepth, 0.25f), new(0.28f, CofferDepth, 0.08f),
        };

        /// <summary>One coffer of half-sizes a, b centred on (x, z): flat rib, moulded edge, recessed panel.</summary>
        static void AddCoffer(MeshData mesh, float x, float z, float a, float b, float height, bool rosette)
        {
            var frame = Matrix4x4.Translate(new Vector3(x, height, z));
            float half = Mathf.Min(a, b);
            var profile = new List<Vector3>();
            foreach (var p in CofferEdge) if (p.x < half) profile.Add(p);
            profile.Add(new Vector3(half, half > 0.15f ? CofferDepth : profile[^1].y, 0.04f));
            Mouldings.Ring(mesh, frame, a, b, profile);
            if (!rosette || half < 0.3f) return;
            float r = Mathf.Min(0.16f, half - 0.18f);
            // hanging from the panel: the turned part's axis points down
            var down = Matrix4x4.TRS(new Vector3(x, height + CofferDepth, z), Quaternion.Euler(180f, 0f, 0f), Vector3.one);
            Mouldings.Lathe(mesh, down, new Vector3[]
            {
                new(r, 0f, 0.8f), new(r, 0.012f, 0.1f), new(r * 0.92f, 0.022f, 0f), new(r * 0.78f, 0.022f, 0f), new(r * 0.7f, 0.01f, 0.8f),
                new(r * 0.55f, 0.012f, 0.6f), new(r * 0.4f, 0.034f, 0.1f), new(r * 0.22f, 0.05f, 0f), new(0f, 0.055f, 0f),
            }, 24);
        }

        /// <summary>Coffers around the skylight, between the insets d0 (cornice) and d1 (skylight frame).</summary>
        static void AddCofferBand(MeshData mesh, float a, float b, float height, float d0, float d1)
        {
            float band = d1 - d0;
            if (band < MinCoffer)
            {
                Mouldings.Ring(mesh, Matrix4x4.Translate(Vector3.up * height), a, b, new Vector3[] { new(d0, 0f, 0.25f), new(d1, 0f, 0.1f) });
                return;
            }
            // Closed from above, so that nothing shows through the hairline joints between coffers.
            Mouldings.Ring(mesh, Matrix4x4.Translate(Vector3.up * (height + CofferDepth + 0.05f)), a, b, new Vector3[] { new(d0 - 0.1f, 0f, 1f), new(d1 + 0.1f, 0f, 1f) });
            float h = band / 2f, cx = a - d0 - h, cz = b - d0 - h;
            foreach (int sx in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 }) AddCoffer(mesh, sx * cx, sz * cz, h, h, height, rosette: true);
            float lx = 2f * (cx - h), lz = 2f * (cz - h);
            int nx = Mathf.Max(1, Mathf.RoundToInt(lx / (band * 1.5f))), nz = Mathf.Max(1, Mathf.RoundToInt(lz / (band * 1.5f)));
            foreach (int s in new[] { -1, 1 })
            {
                for (int i = 0; i < nx; i++) AddCoffer(mesh, lx * ((i + 0.5f) / nx - 0.5f), s * cz, lx / nx / 2f, h, height, false);
                for (int i = 0; i < nz; i++) AddCoffer(mesh, s * cx, lz * ((i + 0.5f) / nz - 0.5f), h, lz / nz / 2f, height, false);
            }
        }

        static void AddCofferGrid(MeshData mesh, float a, float b, float height)
        {
            if (a <= 0f || b <= 0f) return;
            Mouldings.Ring(mesh, Matrix4x4.Translate(Vector3.up * (height + CofferDepth + 0.05f)), a, b, new Vector3[] { new(-0.1f, 0f, 1f), new(Mathf.Min(a, b), 0f, 1f) });
            int nx = Mathf.Max(1, Mathf.RoundToInt(2f * a / 1.1f)), nz = Mathf.Max(1, Mathf.RoundToInt(2f * b / 1.1f));
            for (int ix = 0; ix < nx; ix++)
                for (int iz = 0; iz < nz; iz++)
                    AddCoffer(mesh, 2f * a * ((ix + 0.5f) / nx - 0.5f), 2f * b * ((iz + 0.5f) / nz - 0.5f), a / nx, b / nz, height, rosette: true);
        }

        // ---------------------------------------------------------------- skylight

        /// <summary>
        /// Around an opening <paramref name="m"/> from the walls: a stepped frame with a rounded bead hanging under the
        /// ceiling, then the light well up to the curb that carries the glass.
        /// </summary>
        static List<Vector3> SkylightFrame(float m, float depth)
        {
            var p = new List<Vector3>
            {
                new(m - FrameWidth, 0f, 0.35f), new(m - FrameWidth, -0.025f, 0.05f), new(m - 0.15f, -0.025f, 0.15f), new(m - 0.15f, -0.045f, 0f),
                new(m - 0.1f, -0.045f, 0.25f),
            };
            for (int i = 0; i <= 6; i++) // half-round bead
            {
                float t = Mathf.PI * i / 6f;
                p.Add(new Vector3(m - 0.065f - 0.035f * Mathf.Cos(t), -0.045f - 0.035f * Mathf.Sin(t), 0f));
            }
            p.Add(new Vector3(m - 0.03f, -0.055f, 0.2f));
            p.Add(new Vector3(m, -0.055f, 0f));
            p.Add(new Vector3(m, depth * 0.35f, 0.12f));
            p.Add(new Vector3(m, depth - 0.07f, 0f));
            p.Add(new Vector3(m - 0.04f, depth - 0.07f, 0.35f)); // recess under the curb
            p.Add(new Vector3(m - 0.04f, depth + 0.02f, 0.1f));
            return p;
        }

        /// <summary>
        /// Glass lantern over an opening of half-sizes a, b: four slopes and a flat top. The glass is a little bluer at the
        /// foot of the slopes (its occlusion colour), glazing bars run up the slopes and across the top.
        /// </summary>
        static void AddLantern(MeshData glass, MeshData bars, float a, float b, float y)
        {
            float slope = Mathf.Min(0.32f * 2f * Mathf.Min(a, b), 0.95f), rise = slope * 0.6f, close = Mathf.Min(a, b);
            const float overlap = 0.05f; // the glass passes over the curb
            Mouldings.Ring(glass, Matrix4x4.Translate(Vector3.up * y), a + overlap, b + overlap, new Vector3[]
            {
                new(0f, -overlap * 0.6f, 0.9f), new(overlap + slope * 0.5f, rise * 0.5f, 0.5f), new(overlap + slope, rise, 0.15f), new(overlap + close, rise, 0f),
            });

            float topA = a - slope, topB = b - slope;
            Vector3 P(Vector3 n, Vector3 t, float dist, float along, float k) => // k: 0 foot of the slope, 1 its top
                -n * (dist - slope * k) + t * along + Vector3.up * (y + rise * k);
            foreach (var (n, half, dist) in new[] { (Vector3.back, a, b), (Vector3.forward, a, b), (Vector3.left, b, a), (Vector3.right, b, a) })
            {
                var t = Vector3.Cross(Vector3.up, n);
                var up = new Vector3(0f, slope, 0f) - n * rise; // out of the glass
                Mouldings.Bar(bars, P(n, t, dist, -half, 0f), P(n, t, dist, half, 0f), 0.05f, 0.05f, up);
                Mouldings.Bar(bars, P(n, t, dist, -(half - slope * 0.5f), 0.5f), P(n, t, dist, half - slope * 0.5f, 0.5f), 0.022f, 0.03f, up);
                Mouldings.Bar(bars, P(n, t, dist, -(half - slope), 1f), P(n, t, dist, half - slope, 1f), 0.045f, 0.06f, Vector3.up);
                Mouldings.Bar(bars, P(n, t, dist, half, 0f), P(n, t, dist, half - slope, 1f), 0.045f, 0.06f, Vector3.up); // hip
                foreach (float s in Bays(half)) // rafters, stopped by the hips
                    Mouldings.Bar(bars, P(n, t, dist, s, 0f), P(n, t, dist, s, Mathf.Min(1f, (half - Mathf.Abs(s)) / slope)), 0.028f, 0.045f, up);
            }
            float top = y + rise;
            foreach (float s in Bays(a)) if (Mathf.Abs(s) < topA - 0.05f) Mouldings.Bar(bars, new Vector3(s, top, -topB), new Vector3(s, top, topB), 0.028f, 0.045f, Vector3.up);
            foreach (float s in Bays(b)) if (Mathf.Abs(s) < topB - 0.05f) Mouldings.Bar(bars, new Vector3(-topA, top, s), new Vector3(topA, top, s), 0.028f, 0.04f, Vector3.up);
        }

        /// <summary>Positions of the glazing bars along a side of half-length <paramref name="half"/> (its ends left out).</summary>
        static IEnumerable<float> Bays(float half)
        {
            int count = Mathf.Max(2, Mathf.RoundToInt(2f * half / BaySize));
            for (int i = 1; i < count; i++) yield return 2f * half * ((float)i / count - 0.5f);
        }
    }
}
