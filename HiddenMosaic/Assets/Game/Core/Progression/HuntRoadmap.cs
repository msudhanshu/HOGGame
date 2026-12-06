using System.Collections.Generic;

namespace Game.Core
{
    public enum HuntNodeKind
    {
        Mosaic,
        ImageHog,
        /// <summary>Circuit-repair board (Circuit scene).</summary>
        Circuit,
        /// <summary>Moving-target mosaic (Drift scene).</summary>
        Drift
    }

    /// <summary>One stop on the level map.</summary>
    public sealed class HuntNode
    {
        public HuntNode(HuntNodeKind kind, int index, int chapter, int number, string id, int catalogIndex, ImageHogDef imageHog,
            int modeIndex = -1, HuntModeLevelRef modeLevel = null, int visit = 1, int visitCount = 1)
        {
            ModeIndex = modeIndex;
            ModeLevel = modeLevel;
            Visit = visit < 1 ? 1 : visit;
            VisitCount = visitCount < Visit ? Visit : visitCount;
            Kind = kind;
            Index = index;
            Chapter = chapter;
            Number = number;
            Id = id;
            CatalogIndex = catalogIndex;
            ImageHog = imageHog;
        }

        public HuntNodeKind Kind { get; }
        /// <summary>Position in the roadmap (0-based); unlock progress is stored against this.</summary>
        public int Index { get; }
        /// <summary>0-based chapter.</summary>
        public int Chapter { get; }
        /// <summary>1-based label shown to players ("Level 7"). Image HOGs share the running count.</summary>
        public int Number { get; }
        /// <summary>Stable save id; survives catalog re-sorting.</summary>
        public string Id { get; }
        /// <summary>Index into HuntCatalog.Levels for mosaic nodes, -1 otherwise.</summary>
        public int CatalogIndex { get; }
        /// <summary>Image-HOG definition; a placeholder def when none is authored yet.</summary>
        public ImageHogDef ImageHog { get; }
        /// <summary>Circuit / Drift level index into its level set, -1 otherwise.</summary>
        public int ModeIndex { get; }
        /// <summary>Circuit / Drift level summary (title, toughness), null otherwise.</summary>
        public HuntModeLevelRef ModeLevel { get; }
        /// <summary>Image HOG: 1-based visit of this chapter's image (later visits = new, tougher targets).</summary>
        public int Visit { get; }
        /// <summary>Image HOG: how many times this chapter plays its image.</summary>
        public int VisitCount { get; }
        public bool IsMode => Kind == HuntNodeKind.Circuit || Kind == HuntNodeKind.Drift;
        public bool IsPlaceholder => Kind == HuntNodeKind.ImageHog && string.IsNullOrEmpty(ImageHog.Scene) && !ImageHog.HasRevealSet;
    }

    public static class HuntRoadmap
    {
        public const int DefaultMosaicsPerChapter = 5;

        /// <summary>Uses the catalog's chapter plan when authored, else the legacy layout.</summary>
        public static IReadOnlyList<HuntNode> Build(HuntCatalog catalog, IReadOnlyList<HuntModeLevelRef> circuits,
            IReadOnlyList<HuntModeLevelRef> drifts, int legacyMosaicsPerChapter = DefaultMosaicsPerChapter)
        {
            if (catalog == null || catalog.Plan == null || catalog.Plan.IsEmpty)
                return Build(catalog, legacyMosaicsPerChapter);
            return BuildFromPlan(catalog, catalog.Plan, circuits, drifts);
        }

        /// <summary>Walks the plan chapter by chapter. Mosaic / circuit / drift slots take the next row of
        /// their list; slots past the end of a list are skipped. Image slots are visits 1..n of the
        /// chapter image (placeholder def when the id is unknown).</summary>
        public static IReadOnlyList<HuntNode> BuildFromPlan(HuntCatalog catalog, HuntChapterPlan plan,
            IReadOnlyList<HuntModeLevelRef> circuits, IReadOnlyList<HuntModeLevelRef> drifts)
        {
            var nodes = new List<HuntNode>();
            if (catalog == null || plan == null)
                return nodes;
            var seen = new Dictionary<string, int>();
            var mosaic = 0;
            var circuit = 0;
            var drift = 0;
            for (var c = 0; c < plan.Chapters.Count; c++)
            {
                var ch = plan.Chapters[c];
                var visits = ch.Count(HuntNodeKind.ImageHog);
                var visit = 0;
                var hog = HuntChapterPlan.FindImageHog(catalog, ch.ImageId)
                          ?? new ImageHogDef(string.IsNullOrEmpty(ch.ImageId) ? "chapter" + (c + 1) : ch.ImageId, "Photo Hunt");
                for (var s = 0; s < ch.Slots.Count; s++)
                {
                    switch (ch.Slots[s])
                    {
                        case HuntNodeKind.Mosaic:
                            if (mosaic >= catalog.Count)
                                break;
                            var file = catalog[mosaic].FileName;
                            seen.TryGetValue(file, out var occurrence);
                            seen[file] = occurrence + 1;
                            nodes.Add(new HuntNode(HuntNodeKind.Mosaic, nodes.Count, c, nodes.Count + 1,
                                "m:" + file + "#" + occurrence, mosaic, null));
                            mosaic++;
                            break;
                        case HuntNodeKind.ImageHog:
                            visit++;
                            nodes.Add(new HuntNode(HuntNodeKind.ImageHog, nodes.Count, c, nodes.Count + 1,
                                "h:" + hog.Id + "#" + visit, -1, hog, visit: visit, visitCount: visits));
                            break;
                        case HuntNodeKind.Circuit:
                            if (circuits == null || circuit >= circuits.Count)
                                break;
                            nodes.Add(new HuntNode(HuntNodeKind.Circuit, nodes.Count, c, nodes.Count + 1,
                                "c:" + circuits[circuit].Id, -1, null, circuit, circuits[circuit]));
                            circuit++;
                            break;
                        case HuntNodeKind.Drift:
                            if (drifts == null || drift >= drifts.Count)
                                break;
                            nodes.Add(new HuntNode(HuntNodeKind.Drift, nodes.Count, c, nodes.Count + 1,
                                "d:" + drifts[drift].Id, -1, null, drift, drifts[drift]));
                            drift++;
                            break;
                    }
                }
            }

            return nodes;
        }

        /// <summary>Legacy layout: every full chapter = perChapter mosaics then one image HOG. A trailing partial
        /// chapter has no image HOG. Missing image-HOG rows become placeholders.</summary>
        public static IReadOnlyList<HuntNode> Build(HuntCatalog catalog, int mosaicsPerChapter = DefaultMosaicsPerChapter)
        {
            var nodes = new List<HuntNode>();
            if (catalog == null)
                return nodes;
            if (mosaicsPerChapter < 1)
                mosaicsPerChapter = DefaultMosaicsPerChapter;

            var hogs = catalog.ImageHogs;
            var seen = new Dictionary<string, int>();
            var chapter = 0;
            var inChapter = 0;
            for (var i = 0; i < catalog.Count; i++)
            {
                var file = catalog[i].FileName;
                seen.TryGetValue(file, out var occurrence);
                seen[file] = occurrence + 1;
                nodes.Add(new HuntNode(HuntNodeKind.Mosaic, nodes.Count, chapter, nodes.Count + 1,
                    "m:" + file + "#" + occurrence, i, null));

                inChapter++;
                if (inChapter < mosaicsPerChapter)
                    continue;

                var def = hogs != null && chapter < hogs.Count && hogs[chapter] != null
                    ? hogs[chapter]
                    : new ImageHogDef("chapter" + (chapter + 1), "Photo Hunt");
                nodes.Add(new HuntNode(HuntNodeKind.ImageHog, nodes.Count, chapter, nodes.Count + 1,
                    "h:" + def.Id, -1, def));
                chapter++;
                inChapter = 0;
            }

            return nodes;
        }

        /// <summary>Roadmap index of the n-th mosaic level (legacy save migration).</summary>
        public static int NodeIndexForCatalogIndex(IReadOnlyList<HuntNode> nodes, int catalogIndex)
        {
            if (nodes == null)
                return 0;
            for (var i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].Kind == HuntNodeKind.Mosaic && nodes[i].CatalogIndex == catalogIndex)
                    return i;
            }

            return nodes.Count > 0 ? nodes.Count - 1 : 0;
        }

        public static int ChapterCount(IReadOnlyList<HuntNode> nodes)
        {
            if (nodes == null || nodes.Count == 0)
                return 0;
            return nodes[nodes.Count - 1].Chapter + 1;
        }
    }
}
