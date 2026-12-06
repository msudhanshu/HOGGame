using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>
    /// Picks a playable subset of reveal objects that are spread across the image (maximin /
    /// farthest-point), so the find-list is not a cluster of neighbours. Leftover objects in
    /// <c>objects.json</c> stay available for other levels or later attempts that share the same art.
    /// </summary>
    public static class RevealTargetPicker
    {
        /// <summary>Extra names beyond <see cref="HuntLevelDef.TargetCount"/> so a run can show 1–2 spares.</summary>
        public const int DefaultBuffer = 2;

        /// <summary>How many names to pick for one play: TargetCount + buffer, capped by the set size.</summary>
        public static int PickCount(int objectCount, int targetCount, int buffer = DefaultBuffer)
        {
            if (objectCount < 1)
                return 0;
            if (targetCount < 1)
                targetCount = 1;
            if (buffer < 0)
                buffer = 0;
            var want = targetCount + buffer;
            return want < objectCount ? want : objectCount;
        }

        /// <summary>
        /// Returns up to <paramref name="count"/> object names, preferring centres far from each other.
        /// Deterministic for a given <paramref name="seed"/>.
        /// </summary>
        public static List<string> PickSpread(IReadOnlyList<RevealObjectDef> objects, int count, int seed)
        {
            var result = new List<string>();
            if (objects == null || objects.Count == 0 || count < 1)
                return result;

            var candidates = new List<int>(objects.Count);
            for (var i = 0; i < objects.Count; i++)
            {
                var o = objects[i];
                if (o == null || string.IsNullOrWhiteSpace(o.Name) || o.Width <= 0 || o.Height <= 0)
                    continue;
                candidates.Add(i);
            }

            if (candidates.Count == 0)
                return result;
            if (count >= candidates.Count)
            {
                for (var i = 0; i < candidates.Count; i++)
                    result.Add(objects[candidates[i]].Name);
                return result;
            }

            // Seeded start: first pick is random among candidates so replays differ.
            var rng = new Random(seed);
            var first = rng.Next(candidates.Count);
            var picked = new List<int>(count) { candidates[first] };
            candidates.RemoveAt(first);

            while (picked.Count < count && candidates.Count > 0)
            {
                var bestIdx = 0;
                var bestScore = float.NegativeInfinity;
                // Tie-break with rng so equal distances don't always prefer the first in list.
                var tieSalt = (float)rng.NextDouble() * 0.01f;
                for (var c = 0; c < candidates.Count; c++)
                {
                    var minDist = float.PositiveInfinity;
                    var cx = CentreX(objects[candidates[c]]);
                    var cy = CentreY(objects[candidates[c]]);
                    for (var p = 0; p < picked.Count; p++)
                    {
                        var dx = cx - CentreX(objects[picked[p]]);
                        var dy = cy - CentreY(objects[picked[p]]);
                        var d = dx * dx + dy * dy;
                        if (d < minDist)
                            minDist = d;
                    }

                    var score = minDist + (c == 0 ? tieSalt : 0f);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestIdx = c;
                    }
                }

                picked.Add(candidates[bestIdx]);
                candidates.RemoveAt(bestIdx);
            }

            for (var i = 0; i < picked.Count; i++)
                result.Add(objects[picked[i]].Name);
            return result;
        }

        /// <summary>Pick TargetCount + buffer from a set, spread out, seeded for attempt variety.</summary>
        public static List<string> PickForLevel(RevealSetDef set, int targetCount, int seed, int buffer = DefaultBuffer)
        {
            if (set == null)
                return new List<string>();
            var count = PickCount(set.Objects.Count, targetCount, buffer);
            return PickSpread(set.Objects, count, seed);
        }

        /// <summary>
        /// Object indices of visit <paramref name="visit"/> (1-based) of <paramref name="visitCount"/>: objects are
        /// ranked easiest → hardest (largest → smallest box) and cut into equal bands, so every visit of the same
        /// image finds new targets and later visits find smaller ones.
        /// </summary>
        public static List<RevealObjectDef> VisitBand(IReadOnlyList<RevealObjectDef> objects, int visit, int visitCount)
        {
            var ranked = new List<RevealObjectDef>();
            if (objects == null)
                return ranked;
            for (var i = 0; i < objects.Count; i++)
            {
                var o = objects[i];
                if (o != null && !string.IsNullOrWhiteSpace(o.Name) && o.Width > 0 && o.Height > 0)
                    ranked.Add(o);
            }

            if (visitCount <= 1 || ranked.Count == 0)
                return ranked;
            if (visit < 1)
                visit = 1;
            if (visit > visitCount)
                visit = visitCount;
            // Stable: larger area first, ties keep authoring order.
            var order = new List<int>(ranked.Count);
            for (var i = 0; i < ranked.Count; i++)
                order.Add(i);
            order.Sort((a, b) =>
            {
                var aa = (long)ranked[a].Width * ranked[a].Height;
                var bb = (long)ranked[b].Width * ranked[b].Height;
                return aa != bb ? bb.CompareTo(aa) : a.CompareTo(b);
            });
            var from = ranked.Count * (visit - 1) / visitCount;
            var to = ranked.Count * visit / visitCount;
            var band = new List<RevealObjectDef>(to - from);
            for (var i = from; i < to; i++)
                band.Add(ranked[order[i]]);
            return band;
        }

        /// <summary>Pick TargetCount + buffer spread-out names from one visit band (see <see cref="VisitBand"/>).</summary>
        public static List<string> PickForVisit(RevealSetDef set, int visit, int visitCount, int targetCount, int seed,
            int buffer = DefaultBuffer)
        {
            if (set == null)
                return new List<string>();
            var band = VisitBand(set.Objects, visit, visitCount);
            return PickSpread(band, PickCount(band.Count, targetCount, buffer), seed);
        }

        static float CentreX(RevealObjectDef o) => o.X + o.Width * 0.5f;
        static float CentreY(RevealObjectDef o) => o.Y + o.Height * 0.5f;
    }
}

namespace Game.Core
{
    /// <summary>Per-visit tuning of a chapter image: each later visit has a smaller lens and less time,
    /// and the find list never asks for more objects than the visit's band holds.</summary>
    public static class ImageVisitTuning
    {
        public const float LensStep = 0.1f;
        public const float TimeStep = 0.1f;

        public static HuntLevelDef ForVisit(HuntLevelDef def, int visit, int bandSize)
        {
            if (def == null)
                return null;
            var step = visit < 1 ? 0 : visit - 1;
            var waveSize = def.WaveSize;
            var waves = def.WaveCount;
            if (bandSize > 0)
            {
                while (waveSize * waves > bandSize && waves > 1)
                    waves--;
                while (waveSize * waves > bandSize && waveSize > 1)
                    waveSize--;
            }

            return new HuntLevelDef(
                def.FileName, def.Title, waveSize, waves, def.MemoryFade,
                def.GlassRadius * (1f - LensStep * step), def.Zoom, def.HuntSizeScale, def.GlassFog,
                def.TimeLimitSeconds * (1f - TimeStep * step),
                def.Toughness, def.SprinkleSeed, def.Theme, def.Mode, def.Scanner, def.RevealSet,
                def.BaseSaturation, def.IconScale, def.BoardFit, def.BoardZoom, def.GreyUntilLens,
                def.DecoyPercent, def.DecoyTintKeep, def.MaxOverlap, def.ExtraAtlas);
        }

        /// <summary>Deterministic string hash (string.GetHashCode differs between runtimes).</summary>
        public static int StableHash(string text)
        {
            unchecked
            {
                var h = 23;
                if (text != null)
                    foreach (var c in text)
                        h = h * 31 + c;
                return h & 0x7fffffff;
            }
        }
    }
}
