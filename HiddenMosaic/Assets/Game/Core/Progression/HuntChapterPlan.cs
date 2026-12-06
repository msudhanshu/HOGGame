using System;
using System.Collections.Generic;

namespace Game.Core
{
    /// <summary>A non-mosaic campaign level (Circuit board, Drift silhouette) as the roadmap sees it.</summary>
    public sealed class HuntModeLevelRef
    {
        public HuntModeLevelRef(string id, string title, int toughness)
        {
            Id = string.IsNullOrWhiteSpace(id) ? "level" : id;
            Title = string.IsNullOrWhiteSpace(title) ? Id : title;
            Toughness = toughness < 1 ? 1 : (toughness > 5 ? 5 : toughness);
        }

        public string Id { get; }
        public string Title { get; }
        public int Toughness { get; }
    }

    /// <summary>One chapter: its photo-hunt image and the ordered level slots.</summary>
    public sealed class HuntChapterDef
    {
        public HuntChapterDef(string imageId, IReadOnlyList<HuntNodeKind> slots, string name = null)
        {
            ImageId = imageId ?? string.Empty;
            Slots = slots ?? Array.Empty<HuntNodeKind>();
            Name = name ?? string.Empty;
        }

        /// <summary>image_hogs id played by every <see cref="HuntNodeKind.ImageHog"/> slot of this chapter.</summary>
        public string ImageId { get; }
        public IReadOnlyList<HuntNodeKind> Slots { get; }
        /// <summary>Optional display name; empty = era name table.</summary>
        public string Name { get; }

        public int Count(HuntNodeKind kind)
        {
            var n = 0;
            for (var i = 0; i < Slots.Count; i++)
                if (Slots[i] == kind)
                    n++;
            return n;
        }

        /// <summary>"M M I M C D" (spaces/commas optional). M mosaic, I image visit, C circuit, D drift.</summary>
        public static bool TryParseSlots(string text, out List<HuntNodeKind> slots, out string error)
        {
            slots = new List<HuntNodeKind>();
            error = null;
            if (string.IsNullOrWhiteSpace(text))
            {
                error = "empty slot list";
                return false;
            }

            foreach (var raw in text)
            {
                var c = char.ToUpperInvariant(raw);
                switch (c)
                {
                    case ' ':
                    case ',':
                    case '-':
                    case '\t':
                        continue;
                    case 'M':
                        slots.Add(HuntNodeKind.Mosaic);
                        break;
                    case 'I':
                    case 'H':
                        slots.Add(HuntNodeKind.ImageHog);
                        break;
                    case 'C':
                        slots.Add(HuntNodeKind.Circuit);
                        break;
                    case 'D':
                        slots.Add(HuntNodeKind.Drift);
                        break;
                    default:
                        error = "unknown slot '" + raw + "'";
                        return false;
                }
            }

            if (slots.Count == 0)
                error = "empty slot list";
            return error == null;
        }

        public static string FormatSlots(IReadOnlyList<HuntNodeKind> slots)
        {
            var chars = new List<string>();
            for (var i = 0; i < slots.Count; i++)
                chars.Add(Letter(slots[i]).ToString());
            return string.Join(" ", chars);
        }

        public static char Letter(HuntNodeKind kind)
        {
            switch (kind)
            {
                case HuntNodeKind.ImageHog: return 'I';
                case HuntNodeKind.Circuit: return 'C';
                case HuntNodeKind.Drift: return 'D';
                default: return 'M';
            }
        }
    }

    /// <summary>Authored campaign layout: chapters in order. Mosaic / circuit / drift slots consume
    /// their level lists in order across the whole campaign.</summary>
    public sealed class HuntChapterPlan
    {
        readonly List<HuntChapterDef> _chapters = new List<HuntChapterDef>();

        public HuntChapterPlan(IReadOnlyList<HuntChapterDef> chapters)
        {
            if (chapters == null)
                return;
            for (var i = 0; i < chapters.Count; i++)
                if (chapters[i] != null && chapters[i].Slots.Count > 0)
                    _chapters.Add(chapters[i]);
        }

        public IReadOnlyList<HuntChapterDef> Chapters => _chapters;
        public bool IsEmpty => _chapters.Count == 0;

        public int Total(HuntNodeKind kind)
        {
            var n = 0;
            for (var i = 0; i < _chapters.Count; i++)
                n += _chapters[i].Count(kind);
            return n;
        }

        /// <summary>Problems that make the plan unplayable or off-spec. Empty = fine.
        /// <paramref name="imageObjectCount"/> returns the object count of an image id (-1 = unknown);
        /// each visit needs at least <paramref name="minTargetsPerVisit"/> objects.</summary>
        public List<string> Validate(HuntCatalog catalog, int circuitCount, int driftCount,
            Func<string, int> imageObjectCount = null, int minTargetsPerVisit = 4)
        {
            var errors = new List<string>();
            if (IsEmpty)
            {
                errors.Add("No chapters authored.");
                return errors;
            }

            var mosaics = Total(HuntNodeKind.Mosaic);
            var levelCount = catalog == null ? 0 : catalog.Count;
            if (mosaics > levelCount)
                errors.Add("Plan needs " + mosaics + " mosaic rows, catalog has " + levelCount + ".");
            if (Total(HuntNodeKind.Circuit) > circuitCount)
                errors.Add("Plan needs " + Total(HuntNodeKind.Circuit) + " circuit levels, have " + circuitCount + ".");
            if (Total(HuntNodeKind.Drift) > driftCount)
                errors.Add("Plan needs " + Total(HuntNodeKind.Drift) + " drift levels, have " + driftCount + ".");

            for (var c = 0; c < _chapters.Count; c++)
            {
                var ch = _chapters[c];
                var visits = ch.Count(HuntNodeKind.ImageHog);
                if (visits == 0)
                    continue;
                var hog = FindImageHog(catalog, ch.ImageId);
                if (hog == null)
                {
                    errors.Add("Chapter " + (c + 1) + ": image '" + ch.ImageId + "' is not in image_hogs.");
                    continue;
                }

                if (imageObjectCount == null || !hog.HasRevealSet)
                    continue;
                var objects = imageObjectCount(hog.RevealSet);
                if (objects >= 0 && objects < visits * minTargetsPerVisit)
                    errors.Add("Chapter " + (c + 1) + ": image '" + ch.ImageId + "' has " + objects + " objects, "
                               + visits + " visits need " + visits * minTargetsPerVisit + ".");
            }

            return errors;
        }

        public static ImageHogDef FindImageHog(HuntCatalog catalog, string id)
        {
            if (catalog == null || string.IsNullOrEmpty(id))
                return null;
            var hogs = catalog.ImageHogs;
            for (var i = 0; i < hogs.Count; i++)
                if (string.Equals(hogs[i].Id, id, StringComparison.OrdinalIgnoreCase))
                    return hogs[i];
            return null;
        }
    }
}
