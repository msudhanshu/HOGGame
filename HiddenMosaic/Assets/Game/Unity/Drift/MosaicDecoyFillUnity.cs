using System.Collections.Generic;
using Game.Core;
using Nixin.Mosaic;
using Nixin.Mosaic.Core;
using UnityEngine;

namespace Game.Unity
{
    /// <summary>Turns a share of a level's filler tiles into decoy atlas icons, sized to the slot they replace.</summary>
    public static class MosaicDecoyFillUnity
    {
        public static MosaicLevel Apply(MosaicLevel level, IMosaicStampCatalog catalog, float percent, float tintKeep,
            float sizeScale, int seed)
        {
            if (level == null || catalog == null || percent <= 0f)
                return level;

            var exclude = new HashSet<string>();
            var fillerSlots = new List<int>();
            for (var i = 0; i < level.Items.Count; i++)
            {
                if (level.Items[i].Hunt)
                    exclude.Add(level.Items[i].Name);
                else
                    fillerSlots.Add(i);
            }

            var pool = new List<string>();
            var names = catalog.Names;
            for (var i = 0; i < names.Count; i++)
            {
                if (!MosaicStampNames.IsKnown(names[i]) && catalog.GetStamp(names[i]) != null)
                    pool.Add(names[i]);
            }

            var picks = DecoyFill.Assign(fillerSlots.Count, pool, exclude, percent, seed);
            var items = new MosaicItem[level.Items.Count];
            for (var i = 0; i < items.Length; i++)
                items[i] = level.Items[i];

            for (var s = 0; s < fillerSlots.Count; s++)
            {
                var name = picks[s];
                if (name == null)
                    continue;
                var slot = fillerSlots[s];
                var old = items[slot];
                var scale = old.Scale * WorldRadius(catalog, old.Name) / WorldRadius(catalog, name) * sizeScale;
                var tint = Lerp(MosaicTint.White, old.Tint, tintKeep);
                items[slot] = new MosaicItem(name, old.X, old.Y, scale, old.Rotation, old.ZLayer, tint, old.Region, false);
            }

            return level.WithItems(items);
        }

        /// <summary>
        /// Drops filler tiles that cover a neighbour by more than maxOverlap (share of the smaller radius) so
        /// targets stay readable. Hunt items are never dropped. iconScale = later uniform scale of every icon.
        /// </summary>
        public static MosaicLevel Thin(MosaicLevel level, IMosaicStampCatalog catalog, float maxOverlap, float iconScale = 1f)
        {
            if (level == null || catalog == null || maxOverlap <= 0f)
                return level;
            var n = level.Items.Count;
            var xs = new float[n];
            var ys = new float[n];
            var rs = new float[n];
            var protect = new bool[n];
            for (var i = 0; i < n; i++)
            {
                var item = level.Items[i];
                xs[i] = item.X;
                ys[i] = item.Y;
                var sprite = MosaicStampNames.IsKnown(item.Name) ? null : catalog.GetStamp(item.Name);
                var unit = sprite != null
                    ? Mathf.Max(sprite.rect.width, sprite.rect.height) * 0.5f
                    : MosaicHuntSprinkler.PrimitiveBaseRadius;
                rs[i] = unit * item.Scale * iconScale;
                protect[i] = item.Hunt;
            }

            var keep = OverlapCull.Keep(xs, ys, rs, protect, maxOverlap);
            var kept = new List<MosaicItem>(n);
            for (var i = 0; i < n; i++)
            {
                if (keep[i])
                    kept.Add(level.Items[i]);
            }

            return level.WithItems(kept);
        }

        /// <summary>True for a filler that was swapped to an atlas icon.</summary>
        public static bool IsDecoy(MosaicItemView view) => view != null && !view.Hunt && !MosaicStampNames.IsKnown(view.ItemName);

        static float WorldRadius(IMosaicStampCatalog catalog, string name)
        {
            var sprite = catalog.GetStamp(name);
            if (sprite == null)
                return MosaicHuntSprinkler.PrimitiveBaseRadius / MosaicCoords.DefaultPixelsPerUnit;
            var e = sprite.bounds.extents;
            return Mathf.Max(0.0001f, Mathf.Max(e.x, e.y));
        }

        static MosaicTint Lerp(MosaicTint a, MosaicTint b, float t)
        {
            return new MosaicTint(
                Mathf.Lerp(a.R, b.R, t),
                Mathf.Lerp(a.G, b.G, t),
                Mathf.Lerp(a.B, b.B, t),
                Mathf.Lerp(a.A, b.A, t));
        }
    }
}
