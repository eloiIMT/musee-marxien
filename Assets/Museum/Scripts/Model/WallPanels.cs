using System.Collections.Generic;
using UnityEngine;

namespace VirtualMuseum.App
{
    /// <summary>
    /// Layout of the wainscot panels along one wall: evenly sized between the corners and the doors, so that no panel is
    /// ever cut by a door. Positions are measured along the wall from its middle.
    /// </summary>
    public static class WallPanels
    {
        /// <param name="length">Length of the wall between its corners.</param>
        /// <param name="doors">Parts of the wall taken by doors (centre, width), in any order.</param>
        /// <param name="target">Preferred width of a panel, spacing included.</param>
        /// <param name="gap">Space between two panels, and between a panel and a corner or a door.</param>
        public static List<(float centre, float width)> Split(float length, IEnumerable<(float centre, float width)> doors,
                                                              float target = 1.1f, float gap = 0.12f, float minWidth = 0.2f)
        {
            var sorted = new List<(float centre, float width)>(doors);
            sorted.Sort((x, y) => (x.centre - x.width / 2f).CompareTo(y.centre - y.width / 2f));
            var panels = new List<(float, float)>();
            float start = -length / 2f;
            foreach (var (centre, width) in sorted)
            {
                Fill(start, Mathf.Min(centre - width / 2f, length / 2f));
                start = Mathf.Max(start, centre + width / 2f);
            }
            Fill(start, length / 2f);
            return panels;

            void Fill(float from, float to)
            {
                float free = to - from - gap;
                if (free < minWidth + gap) return;
                int count = Mathf.Max(1, Mathf.RoundToInt(free / target));
                float step = free / count;
                for (int i = 0; i < count; i++) panels.Add((from + gap / 2f + step * (i + 0.5f), step - gap));
            }
        }
    }
}
