using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>
    /// Thins a crowded board: keeps every protected item (hunt targets) and then keeps another item only
    /// while it overlaps nothing already kept by more than maxOverlap of the smaller radius.
    /// Engine-free so static mosaic levels and drift share it.
    /// </summary>
    public static class OverlapCull
    {
        /// <param name="maxOverlap">0 = icons may only touch, 0.25 = a quarter of the smaller radius may be covered.</param>
        /// <returns>Per item: true = keep.</returns>
        public static bool[] Keep(IReadOnlyList<float> x, IReadOnlyList<float> y, IReadOnlyList<float> r,
            IReadOnlyList<bool> protect, float maxOverlap)
        {
            var n = x.Count;
            if (y.Count != n || r.Count != n || (protect != null && protect.Count != n))
                throw new ArgumentException("Item arrays must be the same length.");
            var keep = new bool[n];
            var kept = new List<int>(n);
            var allow = Math.Max(0f, maxOverlap);
            for (var i = 0; i < n; i++)
            {
                if (protect == null || !protect[i])
                    continue;
                keep[i] = true;
                kept.Add(i);
            }

            for (var i = 0; i < n; i++)
            {
                if (keep[i])
                    continue;
                var ok = true;
                for (var k = 0; k < kept.Count && ok; k++)
                {
                    var j = kept[k];
                    var dx = x[i] - x[j];
                    var dy = y[i] - y[j];
                    var need = r[i] + r[j] - allow * Math.Min(r[i], r[j]);
                    if (dx * dx + dy * dy < need * need)
                        ok = false;
                }

                if (!ok)
                    continue;
                keep[i] = true;
                kept.Add(i);
            }

            return keep;
        }
    }
}
