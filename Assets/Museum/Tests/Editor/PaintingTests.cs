using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace VirtualMuseum.App.Tests
{
    /// <summary>Frames, gacha draw, and the assets made by the menu Build Artworks.</summary>
    public class PaintingTests
    {
        // ---------------------------------------------------------------- frame fitted to the canvas

        static readonly Vector2 Opening = new(0.4f, 0.3f), Canvas = new(0.55f, 0.45f); // half-sizes

        static void AssertPoint(Vector3 expected, Vector3 p, float scale)
        {
            var actual = FrameFit.Point(p, Opening, Canvas, scale);
            Assert.AreEqual(0f, Vector3.Distance(expected, actual), 1e-4f, $"{p} -> {actual}, expected {expected}");
        }

        [Test]
        public void Opening_TakesTheSizeOfTheCanvas()
        {
            AssertPoint(new Vector3(0.55f, 0.45f, 0f), new Vector3(0.4f, 0.3f, 0f), 1f);
            AssertPoint(new Vector3(-0.55f, -0.45f, 0f), new Vector3(-0.4f, -0.3f, 0f), 1.25f); // whatever the bars' scale
            AssertPoint(new Vector3(0.275f, 0f, 0f), new Vector3(0.2f, 0f, 0f), 1f);
        }

        [Test]
        public void Bars_KeepTheirWidth_OnBothSides()
        {
            // 0.1 wide on the sides, 0.05 at the top and bottom, 0.02 deep
            AssertPoint(new Vector3(0.65f, 0.5f, 0.02f), new Vector3(0.5f, 0.35f, 0.02f), 1f);
            AssertPoint(new Vector3(-0.65f, -0.5f, -0.02f), new Vector3(-0.5f, -0.35f, -0.02f), 1f);
        }

        [Test]
        public void Bars_ScaleInWidthAndDepth()
        {
            AssertPoint(new Vector3(0.75f, 0.55f, 0.04f), new Vector3(0.5f, 0.35f, 0.02f), 2f);
        }

        [TestCase(1f)]
        [TestCase(2f)]
        [TestCase(0.5f)]
        public void Canvas_KeepsItsProportions_AndTheSameArea(float aspect)
        {
            var size = FrameFit.CanvasSize(aspect, 0.8f, new Vector2(10f, 10f));
            Assert.AreEqual(aspect, size.x / size.y, 1e-4f);
            Assert.AreEqual(0.64f, size.x * size.y, 1e-4f);
        }

        [TestCase(4f, 1.1f, 0.275f)]     // limited by its width
        [TestCase(0.25f, 0.2375f, 0.95f)] // limited by its height
        public void LongCanvas_IsReducedToTheMaximum(float aspect, float width, float height)
        {
            var size = FrameFit.CanvasSize(aspect, 0.85f, new Vector2(1.1f, 0.95f));
            Assert.AreEqual(width, size.x, 1e-4f);
            Assert.AreEqual(height, size.y, 1e-4f);
        }

        // ---------------------------------------------------------------- gacha draw

        static int First(int n) => 0;
        static int Last(int n) => n - 1;

        static void AssertFullBag(ShuffleBag bag, int count, Func<int, int> random)
        {
            var drawn = Enumerable.Range(0, count).Select(_ => bag.Next(count, random)).ToArray();
            CollectionAssert.AreEquivalent(Enumerable.Range(0, count), drawn);
        }

        [Test]
        public void EveryArtwork_ComesOutOnce_BeforeAnyComesBack()
        {
            var bag = new ShuffleBag();
            var random = new System.Random(1);
            for (int i = 0; i < 5; i++) AssertFullBag(bag, 7, random.Next);
        }

        [Test]
        public void NewBag_DoesNotStartWithTheLastDraw()
        {
            var bag = new ShuffleBag();
            for (int i = 0; i < 3; i++) Assert.AreEqual(i, bag.Next(3, First));
            Assert.AreNotEqual(2, bag.Next(3, Last)); // the random number points at 2 again

            var random = new System.Random(1);
            bag = new ShuffleBag();
            int previous = -1;
            for (int i = 0; i < 100; i++)
            {
                int drawn = bag.Next(2, random.Next);
                Assert.AreNotEqual(previous, drawn);
                previous = drawn;
            }
        }

        [Test]
        public void ChangingTheNumberOfArtworks_StartsANewBag()
        {
            var bag = new ShuffleBag();
            bag.Next(5, Last);
            AssertFullBag(bag, 3, Last); // fewer
            bag.Next(3, First);
            AssertFullBag(bag, 6, First); // more
        }

        [Test]
        public void SingleArtwork_AlwaysComesOut_AndNoneThrows()
        {
            var bag = new ShuffleBag();
            Assert.AreEqual(0, bag.Next(1, First));
            Assert.AreEqual(0, bag.Next(1, First));
            Assert.Throws<ArgumentOutOfRangeException>(() => bag.Next(0, First));
        }

        // ---------------------------------------------------------------- catalog and prefabs

        static ArtworkCatalog Load(string path)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ArtworkCatalog>(path);
            Assert.IsTrue(catalog != null, path);
            return catalog;
        }

        static ArtworkCatalog MuseumCatalog() => Load("Assets/Museum/Artworks/MuseumCatalog.asset");

        static List<ArtworkDefinition> Paintings()
        {
            var paintings = MuseumCatalog().Definitions.Where(d => d.id.StartsWith("tableau-")).ToList();
            Assert.IsNotEmpty(paintings);
            return paintings;
        }

        [Test]
        public void Catalog_IsValid_AndKeepsTheSampleArtworks()
        {
            var catalog = MuseumCatalog();
            CollectionAssert.IsEmpty(catalog.Validate());
            Assert.GreaterOrEqual(catalog.Definitions.Count, 15);
            var sample = Load("Assets/VirtualMuseum/Sample/ArtworkCatalog.asset");
            CollectionAssert.IsSubsetOf(sample.Definitions.Select(d => d.id), catalog.Definitions.Select(d => d.id));
        }

        [TestCase(0.6f, 0.9f)]  // taller than the model: the shaft is stretched
        [TestCase(0.72f, 0.45f)] // too low for its mouldings: they are flattened
        public void Pedestal_TakesTheHeightWanted_AndKeepsItsOrder(float width, float height)
        {
            float At(float y) => FrameFit.PedestalHeight(y, 0.26f, 0.9f, 1.3f, height, width);
            Assert.AreEqual(0f, At(0f), 1e-5f);
            Assert.AreEqual(height, At(1.3f), 1e-5f);
            for (float y = 0.05f; y <= 1.3f; y += 0.05f) Assert.Greater(At(y), At(y - 0.05f));
            if (height > width) Assert.AreEqual(0.26f * width, At(0.26f), 1e-5f, "the foot keeps its proportions");
        }

        [Test]
        public void EverySculpture_StandsOnTheFloor_OnAPedestal_WithinItsFootprint()
        {
            foreach (var d in MuseumCatalog().Definitions.Where(d => !d.id.StartsWith("tableau-")))
            {
                var renderers = d.prefab.GetComponentsInChildren<MeshRenderer>(true);
                var pedestal = renderers.SingleOrDefault(r => r.name == "Socle");
                Assert.IsTrue(pedestal != null, $"{d.id}: no pedestal");
                Assert.AreEqual(-1f, renderers.Min(r => r.bounds.min.y), 1e-3f, d.id);
                Assert.Greater(renderers.Max(r => r.bounds.max.y), pedestal.bounds.max.y + 0.2f, d.id);
                Assert.IsTrue(d.prefab.TryGetComponent<ArtworkFootprint>(out var footprint), $"{d.id}: no footprint");
                Assert.LessOrEqual(renderers.Max(r => r.bounds.size.x), footprint.Diameter + 0.01f, d.id);
            }
        }

        [Test]
        public void PaintingPrefabs_HaveASize_AndAHiddenEasel()
        {
            foreach (var d in Paintings())
            {
                Assert.IsTrue(d.prefab.TryGetComponent<FramedArtwork>(out var framed), d.id);
                Assert.Greater(framed.Size.x, 0f, d.id);
                Assert.Greater(framed.Size.y, 0f, d.id);
                Assert.Greater(framed.Size.z, 0f, d.id);
                var so = new SerializedObject(framed);
                Assert.IsTrue(so.FindProperty("painting").objectReferenceValue != null, $"{d.id}: no painting");
                foreach (var part in new[] { "easel", "ledge" })
                {
                    var t = so.FindProperty(part).objectReferenceValue as Transform;
                    Assert.IsTrue(t != null, $"{d.id}: no {part}");
                    Assert.IsFalse(t.gameObject.activeSelf, $"{d.id}: {part} shown");
                }
            }
        }

        [Test]
        public void PaintingPrefabs_HaveAllTheirMeshesAndMaterials()
        {
            foreach (var d in Paintings())
            {
                var renderers = d.prefab.GetComponentsInChildren<Renderer>(true);
                Assert.IsNotEmpty(renderers, d.id);
                foreach (var r in renderers)
                {
                    string part = d.id + "/" + r.name;
                    Assert.IsTrue(r.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null, part + ": no mesh");
                    Assert.IsNotEmpty(r.sharedMaterials, part);
                    Assert.IsTrue(r.sharedMaterials.All(m => m != null), part + ": missing material");
                }
            }
        }
    }
}
