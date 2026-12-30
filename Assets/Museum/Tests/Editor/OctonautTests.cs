using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace VirtualMuseum.App.Tests
{
    /// <summary>The octonaut as made by the menu Build Artworks: in our catalog, animated, light enough for the headset.</summary>
    public class OctonautTests
    {
        static GameObject Prefab()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ArtworkCatalog>("Assets/Museum/Artworks/MuseumCatalog.asset");
            Assert.IsEmpty(catalog.Validate());
            var definition = catalog.Find("sculpture-octonaut");
            Assert.IsNotNull(definition, "run Tools > Virtual Museum > Build Artworks");
            return definition.prefab;
        }

        [Test]
        public void Octopus_IsOneAnimatedMesh_WithAllItsMaterials()
        {
            var octopus = Prefab().GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
            Assert.AreEqual(4, octopus.sharedMesh.subMeshCount);
            Assert.AreEqual(4, octopus.sharedMaterials.Count(m => m != null));
            Assert.Less(Enumerable.Range(0, 4).Sum(i => (long)octopus.sharedMesh.GetIndexCount(i)) / 3, 20000);
            var clip = Prefab().GetComponentInChildren<Animator>(true).runtimeAnimatorController.animationClips.Single();
            Assert.IsTrue(clip.isLooping);
            Assert.AreEqual(2f, clip.length, 0.05f);
        }

        /// <summary>Artworks are placed 1 m above the floor; the footprint read by ArtworkPlacement is the planet's.</summary>
        [Test]
        public void Planet_FillsTheFootprint_AndTheStandIsOnTheFloor()
        {
            var parts = Prefab().GetComponentsInChildren<MeshRenderer>(true);
            Assert.AreEqual(-1f, parts.Min(r => r.bounds.min.y), 1e-3f);
            float width = parts.Max(r => r.bounds.size.x);
            Assert.AreEqual(width, Prefab().GetComponent<ArtworkFootprint>().Diameter, 0.01f);
            Assert.IsEmpty(Prefab().GetComponentsInChildren<Collider>(true), "the plan adds its own");
        }
    }
}
