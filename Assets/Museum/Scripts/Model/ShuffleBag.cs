using System;
using System.Collections.Generic;

namespace VirtualMuseum.App
{
    /// <summary>
    /// Random draw without repeats: every index comes out once, in a random order, before any comes back. With a plain
    /// random draw, some of the gacha's artworks could stay unseen for a very long time.
    /// </summary>
    public sealed class ShuffleBag
    {
        readonly List<int> left = new();
        int size, last = -1;

        /// <param name="count">Number of items; a change starts a new bag.</param>
        /// <param name="random">Random integer in [0, n[.</param>
        public int Next(int count, Func<int, int> random)
        {
            if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (left.Count == 0 || size != count)
            {
                left.Clear();
                for (int i = 0; i < count; i++) left.Add(i);
                size = count;
            }
            int k = random(left.Count);
            // A new bag does not start with the item that ended the previous one.
            if (left.Count == count && count > 1 && left[k] == last) k = (k + 1) % count;
            last = left[k];
            left.RemoveAt(k);
            return last;
        }
    }
}
