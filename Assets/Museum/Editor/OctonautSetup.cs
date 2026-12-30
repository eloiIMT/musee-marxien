using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VirtualMuseum.App;

namespace VirtualMuseum.AppEditor
{
    /// <summary>
    /// The octonaut sculpture: an octopus in a diving suit walking and shooting on its planet (Eloi's three.js scene),
    /// animated, held by a stone ring on a low pedestal (the octopus stays at eye level). Called by <see cref="ArtworkSetup"/>, which puts it in the catalog.
    /// The model comes from Assets/3D/Source~/build_octonaut.py: a single skinned mesh for the octopus (rigid pieces, one
    /// bone each) and a sphere whose UV poles are on the rolling axis (<see cref="RollingGround"/>). The laser shots are
    /// part of the clip: their bones are scaled to nothing between two shots.
    /// </summary>
    static class OctonautSetup
    {
        public const string Id = "sculpture-octonaut";
        const string Root = "Assets/Museum/Artworks/Octonaut";
        const string Model = Root + "/Octonaut.fbx";

        const float PlanetRadius = 25f * 0.0207f;           // build_octonaut.py
        const float StandWidth = 0.72f, StandHeight = 0.45f; // low pedestal (ArtworkSetup.Pedestal)
        const float RimHeight = 0.075f, RimRadius = 0.26f;   // the planet sits in the rim of the ring on it
        /// <summary>The website's planet turns at 0.15 rad/s with a radius of 67.46: same speed under the feet here.</summary>
        const float RollingSpeed = 0.15f * 67.46f / 25f;
        const float RepeatsAround = 4f;

        public static GameObject Build()
        {
            var clip = ImportModel();
            var stone = ArtworkSetup.Lit("SoclePierre", new Color(0.86f, 0.84f, 0.8f), 0.3f, 0f);
            var cradle = ArtworkSetup.SaveMesh("Berceau octonaute", CradleMesh());

            var root = new GameObject(Id);
            try
            {
                // Origin 1 m above the floor, where artworks are placed.
                ArtworkSetup.Part(root.transform, "Berceau", cradle, stone).localPosition = Vector3.up * (StandHeight - 1f);
                ArtworkSetup.Pedestal(root.transform, StandWidth, StandHeight);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Model), root.transform);
                model.name = "Octonaute";
                float sunk = PlanetRadius - Mathf.Sqrt(PlanetRadius * PlanetRadius - RimRadius * RimRadius);
                model.transform.localPosition = new Vector3(0f, -1f + StandHeight + RimHeight - sunk + PlanetRadius - 0.002f, 0f);

                var planet = model.GetComponentsInChildren<MeshRenderer>().Single();
                planet.sharedMaterial = PlanetMaterial();
                var so = new SerializedObject(planet.gameObject.AddComponent<RollingGround>());
                so.FindProperty("repeatsPerSecond").floatValue = RollingSpeed / (2f * Mathf.PI) * RepeatsAround;
                so.ApplyModifiedPropertiesWithoutUndo();

                ArtworkSetup.Footprint(root, 2f * PlanetRadius);

                var octopus = model.GetComponentInChildren<SkinnedMeshRenderer>();
                octopus.sharedMaterials = OctopusMaterials();
                octopus.quality = SkinQuality.Bone1;
                octopus.updateWhenOffscreen = false;
                var bounds = octopus.localBounds; // measured at rest: leave room for the strides
                bounds.Expand(0.12f);
                octopus.localBounds = bounds;
                var animator = model.GetComponent<Animator>();
                animator.runtimeAnimatorController = Controller(clip);
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullCompletely;
                return PrefabUtility.SaveAsPrefabAsset(root, "Assets/Museum/Artworks/Prefabs/" + Id + ".prefab");
            }
            finally { Object.DestroyImmediate(root); }
        }

        static AnimationClip ImportModel()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importCameras = importer.importLights = importer.importBlendShapes = false;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.skinWeights = ModelImporterSkinWeights.Custom;
            importer.maxBonesPerVertex = 1;
            importer.optimizeGameObjects = true; // no Transform per bone
            var clips = importer.defaultClipAnimations;
            clips[0].name = "shoot";
            clips[0].loopTime = true;
            importer.clipAnimations = new[] { clips[0] };
            importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().First(c => !c.name.StartsWith("__"));
        }

        static AnimatorController Controller(AnimationClip clip)
        {
            const string path = Root + "/Octonaut.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) return AnimatorController.CreateAnimatorControllerAtPathWithClip(path, clip);
            controller.layers[0].stateMachine.states[0].state.motion = clip;
            EditorUtility.SetDirty(controller);
            return controller;
        }

        /// <summary>In the order of the mesh's submeshes: body, water, helmet, shots.</summary>
        static Material[] OctopusMaterials()
        {
            var body = ArtworkSetup.Lit("OctonautCorps", Color.white, 0.5f, 0f, Texture("OctonautAtlas.png"));
            var water = ArtworkSetup.Lit("OctonautEau", new Color(0.53f, 0.81f, 0.91f, 0.35f), 0.9f, 0f);
            water.SetFloat("_Surface", 1f); // transparent; the shader GUI sets the blending and the queue from it
            ArtworkSetup.Validate(water);
            var glass = Simple("OctonautVerre", "Museum/GlassRim", new Color(1f, 1f, 1f, 0.9f));
            var laser = Simple("OctonautLaser", "Universal Render Pipeline/Unlit", new Color(0.5f, 0.97f, 1f));
            return new[] { body, water, glass, laser };
        }

        static Material PlanetMaterial()
        {
            var m = ArtworkSetup.Lit("OctonautPlanete", Color.white, 0.08f, 0f, Texture("Planete_Color.jpg"));
            m.SetTexture("_BumpMap", Texture("Planete_Normal.png", normal: true));
            ArtworkSetup.Validate(m);
            return m;
        }

        static Material Simple(string name, string shader, Color color)
        {
            var path = "Assets/Museum/Artworks/Materials/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D Texture(string file, bool normal = false)
        {
            var path = Root + "/" + file;
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != type || importer.maxTextureSize != 1024 || importer.wrapMode != TextureWrapMode.Repeat)
            {
                importer.textureType = type;
                importer.maxTextureSize = 1024;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Round stone ring, its base at 0, with a rim the planet rests on.</summary>
        static Mesh CradleMesh()
        {
            var data = new MeshData();
            Mouldings.Lathe(data, Matrix4x4.identity, new Vector3[]
            {
                new(0.305f, 0f), new(0.305f, 0.02f), new(0.295f, 0.03f), new(0.28f, 0.036f), new(0.28f, 0.05f), new(0.29f, 0.058f),
                new(0.29f, 0.068f), new(0.282f, RimHeight), new(RimRadius, RimHeight), new(0.2f, 0.03f),
            });
            var mesh = new Mesh();
            data.CopyTo(mesh);
            return mesh;
        }
    }
}
