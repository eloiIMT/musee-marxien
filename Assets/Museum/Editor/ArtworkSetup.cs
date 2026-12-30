using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VirtualMuseum.App;
using Object = UnityEngine.Object;

namespace VirtualMuseum.AppEditor
{
    /// <summary>
    /// Makes the museum's own artworks and their catalog (the teacher's sample catalog is left as it is), then gives the
    /// catalog to the open scene's <see cref="MuseumBackend"/>; the gacha draws from it. To add a painting: put its image in
    /// Artworks/Images, add a line to <see cref="Paintings"/>, run the menu again, save the scene.
    ///  - each painting: its image in one of the two frames, fitted to its proportions (<see cref="FrameFit"/>), with an
    ///    easel for when it is not on a wall (<see cref="FramedArtwork"/>);
    ///  - the project's logo, cut out as a sculpture on a pedestal;
    ///  - the octonaut, an animated sculpture (<see cref="OctonautSetup"/>);
    ///  - the octonaut (<see cref="OctonautSetup"/>);
    ///  - the six sample primitives, reduced and put on a pedestal in prefabs of our own, last: saved museums may use them.
    /// Running it again updates everything in place. Never change an id: saved museums refer to it.
    /// </summary>
    public static class ArtworkSetup
    {
        const string Root = "Assets/Museum/Artworks";
        const string Images = Root + "/Images", Frames = Root + "/Frames", Materials = Root + "/Materials",
                     Meshes = Root + "/Meshes", Prefabs = Root + "/Prefabs";
        public const string CatalogPath = Root + "/MuseumCatalog.asset";
        const string SampleCatalogPath = "Assets/VirtualMuseum/Sample/ArtworkCatalog.asset";
        const string LogoId = "sculpture-logo";

        const float CanvasSide = 0.85f;                              // a square painting; the others have about the same area
        static readonly Vector2 MaxCanvas = new(1.1f, 0.95f);

        /// <summary>Frame models: numbers printed by Assets/3D/Source~/build_frames.py, then the scale of their bars.</summary>
        sealed class FrameModel
        {
            public string name;
            public Vector2 opening;
            public float canvasZ, scale;
            public bool hollow; // no back of its own
            public float metallic, smoothness;
        }

        static readonly FrameModel Beaded = new()
        {
            name = "PictureFrameBeaded", opening = new(0.419f, 0.2964f), canvasZ = 0.0165f, scale = 0.95f, metallic = 0.3f, smoothness = 0.5f,
        };
        static readonly FrameModel Gold = new()
        {
            name = "PictureFrameGold", opening = new(0.42f, 0.27f), canvasZ = 0f, scale = 1f, hollow = true, metallic = 0.4f, smoothness = 0.55f,
        };

        static readonly (string id, string image, FrameModel frame, string title, string artist, string year, string about)[] Paintings =
        {
            ("tableau-delacroix", "delacroix.png", Gold, "La Liberté guidant le peuple", "Eugène Delacroix", "1830",
             "La Liberté mène les insurgés parisiens de juillet 1830 par-dessus une barricade. L'original est au Louvre."),
            ("tableau-vangogh", "vangogh.png", Gold, "La Chambre à coucher", "Vincent van Gogh", "1888-1889",
             "La chambre du peintre dans la maison jaune, à Arles. Il en a peint trois versions."),
            ("tableau-goya", "goya.png", Gold, "Saturne dévorant un de ses fils (détail)", "Francisco de Goya", "1819-1823",
             "L'une des « peintures noires », que Goya a peintes sur les murs de sa maison. L'original est au Prado, à Madrid."),
            ("tableau-monet", "monet.png", Beaded, "Impression, soleil levant", "Claude Monet", "1872",
             "Le port du Havre à l'aube. Ce tableau a donné son nom à l'impressionnisme."),
            ("tableau-soviet", "soviet.jpg", Beaded, "Nouvelle planète", "Konstantin Iouon", "1921",
             "Une foule face à l'apparition d'un astre rouge : une image de la révolution russe comme événement cosmique."),
            ("tableau-bosch", "bosch.png", Beaded, "Le Jardin des délices (détail)", "Jérôme Bosch", "vers 1500",
             "Détail du panneau central du triptyque. L'original est au Prado, à Madrid."),
            ("tableau-brueghel", "brueghel.png", Beaded, "Les Moissonneurs", "Pieter Brueghel l'Ancien", "1565",
             "Des paysans au travail et au repos pendant la moisson, l'un des tableaux de la série des mois."),
            ("tableau-caravage", "caravage.png", Gold, "Judith décapitant Holopherne", "Caravage", "vers 1600",
             "Judith tue le général qui assiège sa ville. Le clair-obscur concentre la lumière sur le geste."),
            ("tableau-frida", "frida.jpg", Gold, "La Colonne brisée", "Frida Kahlo", "1944",
             "Autoportrait peint après une opération : une colonne antique fissurée remplace la colonne vertébrale."),
            ("tableau-frida-2", "frida_2.png", Gold, "Autoportrait à la frontière entre le Mexique et les États-Unis", "Frida Kahlo", "1932",
             "D'un côté le Mexique, ses temples et ses plantes ; de l'autre, les usines des États-Unis."),
            ("tableau-monet-2", "monet_2.png", Gold, "Le Bassin aux nymphéas", "Claude Monet", "vers 1900",
             "Le pont japonais et les nénuphars du jardin de Giverny."),
            ("tableau-minecraft", "minecraft.jpg", Beaded, "Paysage de Minecraft", "Mojang", "",
             "Une colline, une cascade et un océan de blocs."),
            ("tableau-acabtotopode", "acabtotopode.png", Beaded, "Acabtotopode", "Collection des étudiants", "",
             "Une voiture renversée au pied des immeubles, la nuit."),
            ("tableau-eloi", "eloi.png", Beaded, "Poulpe lunaire", "Eloi", "",
             "Un poulpe rouge aux commandes d'une machine à pattes, sur la Lune."),
        };

        /// <summary>The example museum (<see cref="MuseumExample"/>) shows the first six entries of the catalog.</summary>
        static readonly string[] First = { "tableau-delacroix", "tableau-vangogh", LogoId, "tableau-goya", "tableau-monet", "tableau-soviet" };

        [MenuItem("Tools/Virtual Museum/Build Artworks (paintings, frames, catalog)")]
        public static void Build()
        {
            foreach (var folder in new[] { Materials, Meshes, Prefabs }) Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();

            var wood = Lit("ChevaletBois", new Color(0.33f, 0.2f, 0.11f), 0.35f, 0f);
            var easel = SaveMesh("Chevalet", EaselMesh());
            var entries = new List<Entry>();
            foreach (var p in Paintings)
            {
                var prefab = BuildPainting(p.id, p.image, p.frame, wood, easel);
                if (prefab == null) continue;
                var by = p.year == "" ? p.artist : p.artist + ", " + p.year;
                entries.Add(new Entry { id = p.id, title = p.title, artist = p.artist, year = p.year, description = by + ". " + p.about, prefab = prefab });
            }
            entries.Add(new Entry
            {
                id = LogoId, title = "Buste marxien", artist = "Musée marxien", year = "", prefab = BuildLogo(),
                description = "L'emblème du musée, découpé et dressé sur un socle.",
            });
            entries.Sort((a, b) => Rank(a.id).CompareTo(Rank(b.id)));
            entries.Add(new Entry
            {
                id = OctonautSetup.Id, title = "Octonaute", artist = "Eloi", year = "2026", prefab = OctonautSetup.Build(),
                description = "Eloi, 2026. Un poulpe en scaphandre arpente sa planète et tire au laser. Pistolets : Gabriel Valdivia (CC-BY).",
            });
            foreach (var d in AssetDatabase.LoadAssetAtPath<ArtworkCatalog>(SampleCatalogPath).Definitions)
                entries.Add(new Entry { id = d.id, title = d.title, artist = d.artist, year = d.year, description = d.description, prefab = BuildSample(d.id, d.prefab) });

            var catalog = SaveCatalog(entries);
            AssetDatabase.SaveAssets();
            UseInOpenScene(catalog);
        }

        sealed class Entry
        {
            public string id, title, artist, year, description;
            public GameObject prefab;
        }

        static int Rank(string id)
        {
            int i = Array.IndexOf(First, id);
            if (i >= 0) return i;
            return First.Length + Array.FindIndex(Paintings, p => p.id == id); // the logo is in First
        }

        static ArtworkCatalog SaveCatalog(List<Entry> entries)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ArtworkCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<ArtworkCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            var so = new SerializedObject(catalog);
            var list = so.FindProperty("definitions");
            list.arraySize = entries.Count;
            for (int i = 0; i < entries.Count; i++)
            {
                var e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("id").stringValue = entries[i].id;
                e.FindPropertyRelative("title").stringValue = entries[i].title;
                e.FindPropertyRelative("description").stringValue = entries[i].description;
                e.FindPropertyRelative("artist").stringValue = entries[i].artist;
                e.FindPropertyRelative("year").stringValue = entries[i].year;
                e.FindPropertyRelative("prefab").objectReferenceValue = entries[i].prefab;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
            foreach (var error in catalog.Validate()) Debug.LogError("Museum catalog: " + error, catalog);
            return catalog;
        }

        static void UseInOpenScene(ArtworkCatalog catalog)
        {
            var backend = Object.FindAnyObjectByType<MuseumBackend>(FindObjectsInactive.Include);
            if (backend == null) { Debug.LogWarning("Artworks built. No MuseumBackend in the open scene: open the work scene and run this again."); return; }
            var so = new SerializedObject(backend);
            so.FindProperty("catalog").objectReferenceValue = catalog;
            if (so.ApplyModifiedProperties()) EditorSceneManager.MarkSceneDirty(backend.gameObject.scene);
            Debug.Log($"{catalog.Definitions.Count} artworks in the catalog of '{backend.name}'. Save the scene to keep it.", backend);
        }

        // ---------------------------------------------------------------- paintings

        static GameObject BuildPainting(string id, string image, FrameModel frame, Material wood, Mesh easelMesh)
        {
            var texture = ImportImage(Images + "/" + image);
            if (texture == null) { Debug.LogError("Artworks: missing image " + Images + "/" + image); return null; }
            ((TextureImporter)AssetImporter.GetAtPath(Images + "/" + image)).GetSourceTextureWidthAndHeight(out int w, out int h);
            var canvas = FrameFit.CanvasSize((float)w / h, CanvasSide, MaxCanvas);
            var mesh = SaveMesh("Cadre " + id, FittedFrame(frame, canvas));
            var outer = mesh.bounds.size;

            var root = new GameObject(id);
            try
            {
                var painting = new GameObject("Tableau").transform;
                painting.SetParent(root.transform, false);
                Part(painting, "Cadre", mesh, FrameMaterial(frame));

                // The built-in quad faces -Z: turned to face +Z like every artwork. It goes a little under the frame.
                var paint = Lit("Toile " + id, Color.white, 0.12f, 0f, texture);
                var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                var size = new Vector3(canvas.x + 0.01f, canvas.y + 0.01f, 1f);
                var front = Part(painting, "Toile", quad, paint);
                front.localPosition = new Vector3(0f, 0f, frame.canvasZ * frame.scale);
                front.localRotation = Quaternion.Euler(0f, 180f, 0f);
                front.localScale = size;
                if (frame.hollow) // seen from behind when it stands in the middle of a room
                {
                    var back = Part(painting, "Dos", quad, wood);
                    back.localPosition = new Vector3(0f, 0f, -outer.z / 2f + 0.002f);
                    back.localScale = new Vector3(outer.x - 0.01f, outer.y - 0.01f, 1f);
                }

                var ledge = Part(painting, "Tablette", Resources.GetBuiltinResource<Mesh>("Cube.fbx"), wood);
                ledge.localScale = new Vector3(0.62f, 0.03f, outer.z + 0.06f);
                ledge.localPosition = new Vector3(0f, -outer.y / 2f - 0.015f, 0f);
                ledge.gameObject.SetActive(false);
                var easel = Part(root.transform, "Chevalet", easelMesh, wood);
                easel.gameObject.SetActive(false);

                var so = new SerializedObject(root.AddComponent<FramedArtwork>());
                so.FindProperty("painting").objectReferenceValue = painting;
                so.FindProperty("easel").objectReferenceValue = easel;
                so.FindProperty("ledge").objectReferenceValue = ledge;
                so.FindProperty("size").vector3Value = outer;
                so.ApplyModifiedPropertiesWithoutUndo();
                return PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "/" + id + ".prefab");
            }
            finally { Object.DestroyImmediate(root); }
        }

        internal static Transform Part(Transform parent, string name, Mesh mesh, params Material[] materials)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;
            return go.transform;
        }

        static Texture2D ImportImage(string path, bool alpha = false)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer) return null;
            if (importer.maxTextureSize != 1024 || importer.anisoLevel != 4 || importer.alphaIsTransparency != alpha
                || importer.npotScale != TextureImporterNPOTScale.None || !importer.mipmapEnabled || importer.textureType != TextureImporterType.Default)
            {
                importer.textureType = TextureImporterType.Default;
                importer.maxTextureSize = 1024;
                importer.anisoLevel = 4;       // paintings are seen from the side when walking along a wall
                importer.mipmapEnabled = true; // no shimmer from afar
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.alphaIsTransparency = alpha;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------------------------------------------------------------- frames

        /// <summary>The frame model around a canvas of this size, turned on its side for an upright painting.</summary>
        static Mesh FittedFrame(FrameModel frame, Vector2 canvas)
        {
            var filter = ReadableModel(Frames + "/" + frame.name + ".fbx");
            var toRoot = filter.transform.localToWorldMatrix;
            bool upright = canvas.y > canvas.x;
            var turn = upright ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.identity;
            var half = (upright ? new Vector2(canvas.y, canvas.x) : canvas) / 2f;

            var mesh = Object.Instantiate(filter.sharedMesh);
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var tangents = mesh.tangents;
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] = turn * FrameFit.Point(toRoot.MultiplyPoint3x4(vertices[i]), frame.opening, half, frame.scale);
                normals[i] = turn * toRoot.MultiplyVector(normals[i]).normalized;
                Vector3 t = turn * toRoot.MultiplyVector(tangents[i]).normalized;
                tangents[i] = new Vector4(t.x, t.y, t.z, tangents[i].w);
            }
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.tangents = tangents;
            mesh.RecalculateBounds();
            return mesh;
        }

        static Material FrameMaterial(FrameModel frame)
        {
            var color = ImportImage(Frames + "/" + frame.name + "_Color.png");
            var m = Lit(frame.name, Color.white, frame.smoothness, frame.metallic, color);
            var normalPath = Frames + "/" + frame.name + "_Normal.png";
            if (AssetImporter.GetAtPath(normalPath) is TextureImporter importer)
            {
                if (importer.textureType != TextureImporterType.NormalMap)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    importer.SaveAndReimport();
                }
                m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
                Validate(m);
            }
            return m;
        }

        /// <summary>
        /// Three-legged easel, leaning back by <see cref="FramedArtwork.Lean"/>: its front face passes through the origin
        /// (on the floor), the painting rests against it.
        /// </summary>
        static Mesh EaselMesh()
        {
            const float top = 1.72f, foot = 0.34f, thick = 0.036f;
            float lean = Mathf.Tan(FramedArtwork.Lean * Mathf.Deg2Rad);
            var data = new MeshData();
            Vector3 P(float x, float h) => new(x, h, -h * lean - thick / 2f);
            void Beam(Vector3 from, Vector3 to, float width)
            {
                // Two half bars back to back: each is open on the side they share.
                Mouldings.Bar(data, from, to, width, thick / 2f, Vector3.forward, caps: true);
                Mouldings.Bar(data, from, to, width, thick / 2f, Vector3.back, caps: true);
            }
            Beam(P(-foot, 0f), P(-0.05f, top), 0.045f);
            Beam(P(foot, 0f), P(0.05f, top), 0.045f);
            Beam(P(-0.27f, 0.45f), P(0.27f, 0.45f), 0.04f);
            Beam(P(-0.09f, 1.6f), P(0.09f, 1.6f), 0.05f);
            Beam(new Vector3(0f, 0f, -0.68f), P(0f, 1.6f) + Vector3.back * thick, 0.04f);
            var mesh = new Mesh();
            data.CopyTo(mesh);
            return mesh;
        }

        // ---------------------------------------------------------------- logo

        /// <summary>The logo cut out of a thick slab, standing on a pedestal. Its origin is 1 m above the floor, where artworks are placed.</summary>
        static GameObject BuildLogo()
        {
            const string path = Images + "/marxianmuseum_headlogo.png";
            const float height = 0.75f, plinthTop = -0.1f;
            var texture = ImportImage(path, alpha: true);
            var mesh = SaveMesh("Logo", CutOut(path, height, 0.09f));

            var root = new GameObject(LogoId);
            try
            {
                Part(root.transform, "Logo", mesh, Lit("LogoFace", Color.white, 0.4f, 0f, texture),
                     Lit("LogoTranche", new Color(0.11f, 0.07f, 0.5f), 0.4f, 0f)).localPosition = new Vector3(0f, plinthTop - mesh.bounds.min.y - 0.01f, 0f);
                Pedestal(root.transform, PedestalWidth, 1f + plinthTop);
                Footprint(root, Mathf.Max(PedestalWidth, mesh.bounds.size.x));
                return PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "/" + LogoId + ".prefab");
            }
            finally { Object.DestroyImmediate(root); }
        }

        /// <summary>
        /// Slab with the outline of the image's opaque part, facing +Z; submesh 0 = both faces (the image), 1 = the edge.
        /// The outline is read along rays from the middle: enough for a rounded shape like the logo's head.
        /// </summary>
        static Mesh CutOut(string path, float height, float depth)
        {
            var image = new Texture2D(2, 2);
            image.LoadImage(File.ReadAllBytes(path));
            const int rays = 180;
            int w = image.width, h = image.height;
            var middle = new Vector2(w, h) / 2f;
            var outline = new Vector2[rays];
            float minY = h, maxY = 0f;
            for (int i = 0; i < rays; i++)
            {
                float angle = 2f * Mathf.PI * i / rays;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float r = middle.magnitude;
                while (r > 1f)
                {
                    var p = middle + direction * r;
                    if (p.x >= 0f && p.y >= 0f && p.x < w && p.y < h && image.GetPixel((int)p.x, (int)p.y).a > 0.9f) break;
                    r -= 0.5f;
                }
                outline[i] = middle + direction * (r - 1f);
                minY = Mathf.Min(minY, outline[i].y);
                maxY = Mathf.Max(maxY, outline[i].y);
            }
            Object.DestroyImmediate(image);

            float scale = height / (maxY - minY);
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var faces = new List<int>();
            var edge = new List<int>();
            void Add(Vector2 pixel, float z) // seen from +Z, the image's right is -X
            {
                vertices.Add(new Vector3((middle.x - pixel.x) * scale, (pixel.y - middle.y) * scale, z));
                uvs.Add(new Vector2(pixel.x / w, pixel.y / h));
            }
            foreach (float z in new[] { depth / 2f, -depth / 2f })
            {
                int centre = vertices.Count;
                Add(middle, z);
                foreach (var p in outline) Add(p, z);
                for (int i = 0; i < rays; i++)
                {
                    int a = centre + 1 + i, b = centre + 1 + (i + 1) % rays;
                    faces.AddRange(z > 0f ? new[] { centre, b, a } : new[] { centre, a, b });
                }
            }
            for (int i = 0; i < rays; i++) // own vertices per side: facets, like the drawing
            {
                Vector2 p = outline[i], q = outline[(i + 1) % rays];
                int k = vertices.Count;
                Add(p, depth / 2f); Add(q, depth / 2f); Add(q, -depth / 2f); Add(p, -depth / 2f);
                edge.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
            }
            var mesh = new Mesh { subMeshCount = 2 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(faces, 0);
            mesh.SetTriangles(edge, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---------------------------------------------------------------- pedestals

        const string PedestalFolder = Root + "/Pedestal";
        const float PedestalWidth = 0.6f, PedestalTop = 0.9f;                          // sculptures of ordinary size
        const float PedestalFoot = 0.26f, PedestalCap = 0.9f, PedestalModel = 1.2927f; // of the model, 1 wide (build_pedestal.py)
        /// <summary>Largest sample artwork on its pedestal: within the marble top, and no taller than a visitor.</summary>
        const float SampleWidth = 0.5f, SampleHeight = 0.85f;

        /// <summary>
        /// Wood and marble pedestal under the sculpture <paramref name="parent"/>, whose origin is 1 m above the floor: only
        /// its shaft is stretched (<see cref="FrameFit.PedestalHeight"/>). Pedestals of the same size share a mesh.
        /// </summary>
        internal static void Pedestal(Transform parent, float width, float height)
        {
            var filter = ReadableModel(PedestalFolder + "/MuseumPedestal.fbx");
            var toRoot = filter.transform.localToWorldMatrix;
            var mesh = Object.Instantiate(filter.sharedMesh);
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            for (int i = 0; i < vertices.Length; i++)
            {
                var p = toRoot.MultiplyPoint3x4(vertices[i]);
                vertices[i] = new Vector3(p.x * width, FrameFit.PedestalHeight(p.y, PedestalFoot, PedestalCap, PedestalModel, height, width), p.z * width);
                normals[i] = toRoot.MultiplyVector(normals[i]).normalized;
            }
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.tangents = null; // no normal map
            mesh.RecalculateBounds();
            var wood = Lit("MuseumPedestal", Color.white, 0.4f, 0f, ImportImage(PedestalFolder + "/MuseumPedestal_Color.png"));
            var saved = SaveMesh($"Socle {Mathf.RoundToInt(width * 100f)}x{Mathf.RoundToInt(height * 100f)}", mesh);
            Part(parent, "Socle", saved, wood).localPosition = Vector3.down;
        }

        /// <summary>Width kept clear around a sculpture by <see cref="ArtworkPlacement"/>.</summary>
        internal static void Footprint(GameObject root, float diameter)
        {
            var so = new SerializedObject(root.AddComponent<ArtworkFootprint>());
            so.FindProperty("diameter").floatValue = diameter;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>A sample primitive on a pedestal. The teacher's prefab is nested, not modified.</summary>
        static GameObject BuildSample(string id, GameObject sample)
        {
            var root = new GameObject(id);
            try
            {
                var piece = (GameObject)PrefabUtility.InstantiatePrefab(sample, root.transform);
                var bounds = new Bounds(piece.transform.position, Vector3.zero);
                foreach (var r in piece.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
                float scale = Mathf.Min(1f, SampleWidth / Mathf.Max(bounds.size.x, bounds.size.z), SampleHeight / bounds.size.y);
                piece.transform.localScale *= scale;
                // Sunk by 1 cm, so that a ball rests on more than a point.
                piece.transform.localPosition = new Vector3(0f, PedestalTop - 1f - 0.01f - bounds.min.y * scale, 0f);
                Pedestal(root.transform, PedestalWidth, PedestalTop);
                Footprint(root, PedestalWidth);
                return PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "/" + id + ".prefab");
            }
            finally { Object.DestroyImmediate(root); }
        }

        // ---------------------------------------------------------------- assets

        /// <summary>The mesh of a model whose vertices are read here; the prefabs only use the fitted copies.</summary>
        static MeshFilter ReadableModel(string path)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (!importer.isReadable || importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.isReadable = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.importAnimation = false;
                importer.importTangents = ModelImporterTangents.CalculateMikk;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<MeshFilter>();
        }

        /// <summary>Update the asset in place when it exists, so that references to it stay valid.</summary>
        internal static Mesh SaveMesh(string name, Mesh mesh)
        {
            var path = Meshes + "/" + name + ".asset";
            mesh.name = name;
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, saved);
            // The copy alone goes unnoticed by the graphics card, which would keep drawing the previous mesh.
            saved.vertices = saved.vertices;
            for (int i = 0; i < saved.subMeshCount; i++) saved.SetTriangles(saved.GetTriangles(i), i);
            saved.UploadMeshData(false);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(saved);
            return saved;
        }

        internal static Material Lit(string name, Color color, float smoothness, float metallic, Texture2D texture = null)
        {
            var path = Materials + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetTexture("_BaseMap", texture);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            Validate(m);
            return m;
        }

        /// <summary>Let the Lit shader GUI derive the keywords from the properties.</summary>
        internal static void Validate(Material m)
        {
            var editor = (MaterialEditor)UnityEditor.Editor.CreateEditor(m);
            try { editor.customShaderGUI?.ValidateMaterial(m); }
            finally { Object.DestroyImmediate(editor); }
            EditorUtility.SetDirty(m);
        }
    }
}
