using System;
using System.Collections.Generic;
using UnityEngine;

namespace VirtualMuseum.App
{
    /// <summary>
    /// Where the labels of the paintings hung on one wall go: beside the frame, on the viewer's right, or on the left when
    /// the right is taken (door, wall plan, corner, neighbour or its label). Positions are metres along the wall, growing
    /// towards the viewer's right.
    /// </summary>
    public static class WallLabels
    {
        /// <summary>Between the frame and its label.</summary>
        public const float Gap = 0.08f;
        const float Clearance = 0.03f; // to a neighbour or its label

        public struct Item
        {
            public float centre, half;
            /// <summary>False: only in the way (a sculpture against the wall), gets no label here.</summary>
            public bool labelled;
        }

        /// <param name="labelHalf">Half width of a label, its frame included.</param>
        /// <param name="free">May a label be centred there, as far as the wall itself goes?</param>
        /// <returns>Centre of each item's label; null when it fits on neither side (or needs none).</returns>
        public static float?[] Place(IReadOnlyList<Item> items, float labelHalf, Func<float, bool> free)
        {
            var result = new float?[items.Count];
            for (int i = 0; i < items.Count; i++)
            {
                if (!items[i].labelled) continue;
                float offset = items[i].half + Gap + labelHalf;
                foreach (float at in new[] { items[i].centre + offset, items[i].centre - offset })
                {
                    if (Taken(items, result, i, at, labelHalf) || !free(at)) continue;
                    result[i] = at;
                    break;
                }
            }
            return result;
        }

        static bool Taken(IReadOnlyList<Item> items, float?[] labels, int self, float at, float labelHalf)
        {
            for (int j = 0; j < items.Count; j++)
            {
                if (j == self) continue;
                if (Mathf.Abs(items[j].centre - at) < items[j].half + labelHalf + Clearance) return true;
                if (labels[j] is float other && Mathf.Abs(other - at) < 2f * labelHalf + Clearance) return true;
            }
            return false;
        }
    }
}
