using System;
using System.Collections.Generic;
using Game.Core;
using Game.Unity.Circuit;
using UnityEngine;

namespace Game.Unity
{
    [CreateAssetMenu(fileName = "HuntCatalog", menuName = "Nixin Studio/Hidden Mosaic/Hunt Catalog")]
    public sealed class HuntCatalogAsset : ScriptableObject
    {
        [SerializeField] HuntSilhouetteEntry[] entries = Array.Empty<HuntSilhouetteEntry>();
        [Tooltip("One real-image HOG per chapter (after every N mosaics). Empty = taken from catalog.json image_hogs.")]
        [SerializeField] HuntImageHogEntry[] imageHogs = Array.Empty<HuntImageHogEntry>();
        [Tooltip("Campaign layout. Each chapter: image id + slots (M mosaic, I image visit, C circuit, D drift). " +
                 "Mosaic/circuit/drift slots take the next row of their list. Empty = taken from catalog.json chapters.")]
        [SerializeField] HuntChapterEntry[] chapters = Array.Empty<HuntChapterEntry>();
        [Tooltip("Circuit levels used by C slots, in order.")]
        [SerializeField] CircuitLevelSet circuitLevels;
        [Tooltip("Drift levels used by D slots, in order.")]
        [SerializeField] DriftLevelSet driftLevels;

        public HuntSilhouetteEntry[] Entries => entries;
        public CircuitLevelSet CircuitLevels => circuitLevels;
        public DriftLevelSet DriftLevels => driftLevels;

        /// <summary>Roadmap view of the circuit levels (C slots).</summary>
        public List<HuntModeLevelRef> CircuitRefs()
        {
            var list = new List<HuntModeLevelRef>();
            if (circuitLevels == null)
                return list;
            for (var i = 0; i < circuitLevels.levels.Count; i++)
            {
                var l = circuitLevels.levels[i];
                list.Add(new HuntModeLevelRef(l.id, l.title, l.toughness));
            }

            return list;
        }

        /// <summary>Roadmap view of the drift levels (D slots).</summary>
        public List<HuntModeLevelRef> DriftRefs()
        {
            var list = new List<HuntModeLevelRef>();
            if (driftLevels == null || driftLevels.levels == null)
                return list;
            for (var i = 0; i < driftLevels.levels.Count; i++)
            {
                var l = driftLevels.levels[i];
                list.Add(new HuntModeLevelRef(string.IsNullOrWhiteSpace(l.id) ? "drift_" + (i + 1) : l.id, l.title, l.toughness));
            }

            return list;
        }
        public int Count => entries == null ? 0 : entries.Length;

        public HuntCatalog ToCatalog()
        {
            if (entries == null || entries.Length == 0)
                throw new InvalidOperationException("Hunt catalog has no silhouettes.");
            var defs = new HuntLevelDef[entries.Length];
            for (var i = 0; i < entries.Length; i++)
                defs[i] = entries[i].ToDef();
            var hogs = new ImageHogDef[imageHogs == null ? 0 : imageHogs.Length];
            for (var i = 0; i < hogs.Length; i++)
                hogs[i] = imageHogs[i] != null ? imageHogs[i].ToDef() : null;
            return new HuntCatalog(defs, hogs, HuntCatalogLoader.PlanFromRows(ChapterRows()));
        }

        HuntCatalogLoader.ChapterJson[] ChapterRows()
        {
            if (chapters == null)
                return Array.Empty<HuntCatalogLoader.ChapterJson>();
            var rows = new HuntCatalogLoader.ChapterJson[chapters.Length];
            for (var i = 0; i < chapters.Length; i++)
                rows[i] = chapters[i]?.ToJson();
            return rows;
        }

        public void SetModeLevels(CircuitLevelSet circuits, DriftLevelSet drifts)
        {
            circuitLevels = circuits;
            driftLevels = drifts;
        }

        public void ReplaceChapters(HuntChapterEntry[] next)
        {
            chapters = next ?? Array.Empty<HuntChapterEntry>();
        }

        public void ReplaceEntries(HuntSilhouetteEntry[] next)
        {
            entries = next ?? Array.Empty<HuntSilhouetteEntry>();
        }

        public void ReplaceImageHogs(HuntImageHogEntry[] next)
        {
            imageHogs = next ?? Array.Empty<HuntImageHogEntry>();
        }
    }

    [Serializable]
    public sealed class HuntChapterEntry
    {
        [Tooltip("Optional display name; empty = era name table.")]
        [SerializeField] string name = "";
        [Tooltip("image_hogs id played by every I slot (visit 1, 2, 3 use new, smaller objects).")]
        [SerializeField] string image = "";
        [Tooltip("M mosaic, I image visit, C circuit, D drift. E.g. \"M M I M C M M I\".")]
        [SerializeField] string slots = "M M M M M I";

        public HuntCatalogLoader.ChapterJson ToJson() => new HuntCatalogLoader.ChapterJson { name = name, image = image, slots = slots };

        public static HuntChapterEntry FromJson(HuntCatalogLoader.ChapterJson row) =>
            new HuntChapterEntry { name = row?.name ?? "", image = row?.image ?? "", slots = row?.slots ?? "" };
    }

    [Serializable]
    public sealed class HuntImageHogEntry
    {
        [SerializeField] string id = "chapter1";
        [SerializeField] string title = "Photo Hunt";
        [Tooltip("Scene name in Build Settings. Empty = 'Coming soon' placeholder.")]
        [SerializeField] string scene = "";
        [SerializeField] float timeLimitSeconds = 60f;
        [SerializeField] int toughness = 1;
        [Tooltip("Day/night reveal scene played in the Play scene. Blank title/time fall back to the set's own.")]
        [SerializeField] RevealSetAsset revealSet;

        public RevealSetAsset RevealSet => revealSet;

        public ImageHogDef ToDef()
        {
            if (revealSet == null)
                return new ImageHogDef(id, title, scene, timeLimitSeconds, toughness);
            return new ImageHogDef(
                string.IsNullOrWhiteSpace(id) ? revealSet.Id : id,
                string.IsNullOrWhiteSpace(title) ? revealSet.Title : title,
                scene,
                timeLimitSeconds > 0f ? timeLimitSeconds : revealSet.TimeLimitSeconds,
                toughness > 0 ? toughness : revealSet.Toughness,
                revealSet.Id);
        }

        public static HuntImageHogEntry FromDef(ImageHogDef def)
        {
            return new HuntImageHogEntry
            {
                id = def.Id,
                title = def.Title,
                scene = def.Scene,
                timeLimitSeconds = def.TimeLimitSeconds,
                toughness = def.Toughness,
                revealSet = RevealSetAsset.Load(def.RevealSet)
            };
        }
    }

    [Serializable]
    public sealed class HuntSilhouetteEntry
    {
        [Tooltip("Filename only, under Resources/HiddenMosaic/SilhouetteJson")]
        [SerializeField] string silhouetteFile = "horse.json";
        [SerializeField] string title = "Horse";
        [SerializeField] int waveSize = 3;
        [SerializeField] int waveCount = 2;
        [SerializeField] float memoryFade = 6f;
        [SerializeField] float glassRadius = 0.09f;
        [SerializeField] float zoom = 3.8f;
        [SerializeField] float huntSizeScale = 1f;
        [SerializeField] bool glassFog = true;
        [Tooltip("0 = grey board outside the lens; ~0.55 keeps muted colour.")]
        [SerializeField, Range(0f, 1f)] float baseSaturation;
        [Tooltip("Grey board everywhere except under the lens (ignores Base Saturation).")]
        [SerializeField] bool greyUntilLens;
        [Tooltip("0-100: share of filler tiles swapped for real-coloured atlas icons (never on the find list). 0 = off.")]
        [SerializeField, Range(0f, 100f)] float decoyPercent;
        [Tooltip("0 = decoys keep their own colours, 1 = tinted with the silhouette colour.")]
        [SerializeField, Range(0f, 1f)] float decoyTintKeep;
        [Tooltip("0 = layout untouched. Otherwise filler icons are removed until none covers more than this share of a neighbour (0.2 = 20%). Targets are never removed.")]
        [SerializeField, Range(0f, 1f)] float maxOverlap;
        [Tooltip("Extra atlas file(s), comma-separated, added to the level's own atlas list. E.g. ducks.atlas.json on hard levels.")]
        [SerializeField] string extraAtlas = "";
        [Tooltip("Multiplier on all board icon sizes.")]
        [SerializeField] float iconScale = 1f;
        [SerializeField] float timeLimitSeconds = 60f;
        [SerializeField] int toughness = 1;
        [SerializeField] int sprinkleSeed;
        [Tooltip("Optional alternate atlas name(s) for theme-pack owners, same syntax as the silhouette's own atlas field. Empty = no alternate theme for this level.")]
        [SerializeField] string theme = "";
        [Tooltip("Mosaic = stamp board; Reveal = night image over day image (Resources/HiddenMosaic/Reveal/<revealSet>).")]
        [SerializeField] HuntLevelMode mode = HuntLevelMode.Mosaic;
        [Tooltip("Scanner style id (Magnifier, Microscope, Target, SciFiScanner, RectLens, Flashlight). Empty = mode default.")]
        [SerializeField] string scanner = "";
        [Tooltip("Reveal levels only: folder under Resources/HiddenMosaic/Reveal. Empty = silhouetteFile.")]
        [SerializeField] string revealSet = "";
        [Tooltip("FitHeight: height touches the screen, width pans or leaves bars. FitWidth: the reverse. " +
                 "FitAll: whole board visible, bars on the short side. Fill (auto): the tighter side touches the screen, " +
                 "the other overflows and pans, never any empty space. FillZoom: Fill plus the extra Board Zoom.")]
        [SerializeField] HuntBoardFit boardFit = HuntBoardFit.Fill;
        [Tooltip("Extra zoom on top of Fill, scale (1 + value). Only used by FillZoom.")]
        [SerializeField, Range(0f, 3f)] float boardZoom;

        public string SilhouetteFile => silhouetteFile;
        public string Title => title;
        public int WaveSize => waveSize;
        public int WaveCount => waveCount;
        public int Toughness => toughness;

        public HuntLevelDef ToDef()
        {
            return new HuntLevelDef(
                silhouetteFile,
                title,
                waveSize,
                waveCount,
                memoryFade,
                glassRadius,
                zoom,
                huntSizeScale,
                glassFog,
                timeLimitSeconds,
                toughness,
                sprinkleSeed,
                theme,
                mode,
                scanner,
                revealSet,
                baseSaturation,
                iconScale,
                boardFit,
                boardZoom,
                greyUntilLens,
                decoyPercent,
                decoyTintKeep,
                maxOverlap,
                extraAtlas);
        }

        public static HuntSilhouetteEntry FromJson(HuntCatalogLoader.LevelJson row)
        {
            var entry = new HuntSilhouetteEntry();
            if (row == null)
                return entry;
            entry.silhouetteFile = row.file;
            entry.title = string.IsNullOrWhiteSpace(row.title) ? row.file : row.title;
            entry.waveSize = row.wave_size > 0 ? row.wave_size : 3;
            entry.waveCount = row.waves > 0 ? row.waves : 2;
            entry.memoryFade = row.memory_fade > 0f ? row.memory_fade : 6f;
            entry.glassRadius = row.glass_radius > 0f ? row.glass_radius : 0.09f;
            entry.zoom = row.zoom > 0f ? row.zoom : 3.8f;
            entry.huntSizeScale = row.hunt_size_scale > 0f ? row.hunt_size_scale : 1f;
            entry.glassFog = row.glass_fog;
            entry.baseSaturation = row.base_saturation;
            entry.iconScale = row.icon_scale > 0f ? row.icon_scale : 1f;
            entry.timeLimitSeconds = row.time_limit_seconds > 0f ? row.time_limit_seconds : 60f;
            entry.toughness = row.toughness > 0 ? row.toughness : 1;
            entry.sprinkleSeed = row.sprinkle_seed;
            entry.theme = row.theme ?? "";
            entry.mode = HuntLevelDef.ParseMode(row.mode);
            entry.scanner = row.scanner ?? "";
            entry.revealSet = row.reveal_set ?? "";
            entry.boardFit = HuntBoardView.Parse(row.board_fit);
            entry.boardZoom = HuntBoardView.Normalize(row.board_zoom);
            entry.greyUntilLens = row.grey_until_lens;
            entry.decoyPercent = row.decoy_percent;
            entry.decoyTintKeep = row.decoy_tint_keep;
            entry.maxOverlap = row.max_overlap;
            entry.extraAtlas = row.extra_atlas ?? "";
            return entry;
        }
    }
}
