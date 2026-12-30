using NUnit.Framework;
using UnityEngine;

namespace VirtualMuseum.App.Tests
{
    public class WallLabelsTests
    {
        const float Half = 0.18f;
        const float Offset = 0.5f + WallLabels.Gap + Half; // beside a painting 1 m wide

        static WallLabels.Item Painting(float centre) => new() { centre = centre, half = 0.5f, labelled = true };

        [Test]
        public void Alone_GoesOnTheRight()
        {
            var at = WallLabels.Place(new[] { Painting(0f) }, Half, _ => true);
            Assert.AreEqual(Offset, at[0].Value, 1e-4f);
        }

        [Test]
        public void RightTakenByADoor_GoesOnTheLeft()
        {
            var at = WallLabels.Place(new[] { Painting(0f) }, Half, x => x < 0f);
            Assert.AreEqual(-Offset, at[0].Value, 1e-4f);
        }

        [Test]
        public void Neighbours_EachOnTheirOuterSide_WhateverTheirOrder()
        {
            var at = WallLabels.Place(new[] { Painting(0f), Painting(1.1f) }, Half, _ => true);
            Assert.AreEqual(-Offset, at[0].Value, 1e-4f);
            Assert.AreEqual(1.1f + Offset, at[1].Value, 1e-4f);
            at = WallLabels.Place(new[] { Painting(1.1f), Painting(0f) }, Half, _ => true);
            Assert.AreEqual(1.1f + Offset, at[0].Value, 1e-4f);
            Assert.AreEqual(-Offset, at[1].Value, 1e-4f);
        }

        [Test]
        public void TwoLabels_NeverShareTheSamePlace()
        {
            // Room for one label between the two: the second painting may not go right (corner), nor use the taken gap.
            var at = WallLabels.Place(new[] { Painting(0f), Painting(1.6f) }, Half, x => x < 1.6f);
            Assert.AreEqual(Offset, at[0].Value, 1e-4f);
            Assert.IsNull(at[1]);
        }

        [Test]
        public void Sculpture_IsInTheWay_ButGetsNoLabel()
        {
            var sculpture = new WallLabels.Item { centre = 0.9f, half = 0.4f };
            var at = WallLabels.Place(new[] { Painting(0f), sculpture }, Half, _ => true);
            Assert.AreEqual(-Offset, at[0].Value, 1e-4f);
            Assert.IsNull(at[1]);
        }
    }
}
