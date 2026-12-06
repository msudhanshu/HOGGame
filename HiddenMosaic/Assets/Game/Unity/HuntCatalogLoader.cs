using System;
using System.Collections.Generic;
using System.IO;
using Game.Core;
using UnityEngine;

namespace Game.Unity
{
    public static class HuntCatalogLoader
    {
        public const string SilhouetteFolder = "SilhouetteJson";

        /// <summary>Legacy editor path; runtime loads from Resources/HiddenMosaic.</summary>
        public static string SilhouetteDirectoryEditor =>
            Path.Combine(Application.dataPath, "Game", "Resources", HuntContentResources.Root, SilhouetteFolder);

        [Serializable]
        public sealed class CatalogJson
        {
            public LevelJson[] levels;
            public ImageHogJson[] image_hogs;
            public ChapterJson[] chapters;
        }

        /// <summary>One chapter of the campaign: its photo-hunt image id and slot letters
        /// (M mosaic, I image visit, C circuit, D drift), e.g. "M M I M C M M I".</summary>
        [Serializable]
        public sealed class ChapterJson
        {
            public string name;
            public string image;
            public string slots;
        }

        /// <summary>One real-image HOG per chapter, in order (see HuntRoadmap).</summary>
        [Serializable]
        public sealed class ImageHogJson
        {
            public string id;
            public string title;
            public string scene;
            public float time_limit_seconds;
            public int toughness;
            public string reveal_set;
        }

        [Serializable]
        public sealed class LevelJson
        {
            public string file;
            public string title;
            public int wave_size;
            public int waves;
            public float memory_fade;
            public float glass_radius;
            public float zoom;
            public float hunt_size_scale;
            public bool glass_fog;
            public float base_saturation;
            public bool grey_until_lens;
            public float decoy_percent;
            public float decoy_tint_keep;
            public float max_overlap;
            public string extra_atlas;
            public float icon_scale;
            public float time_limit_seconds;
            public int toughness;
            public int sprinkle_seed;
            public string theme;
            public string mode;
            public string scanner;
            public string reveal_set;
            /// <summary>fit_height | fit_width | fit_all | fill (default) | fill_zoom. board_zoom is the extra zoom for fill_zoom.</summary>
            public string board_fit;
            public float board_zoom;
        }

        public static HuntCatalog Load(HuntCatalogAsset asset)
        {
            if (asset == null || asset.Count == 0)
                return LoadJsonFromResources();
            var catalog = asset.ToCatalog();
            if (catalog.ImageHogs.Count > 0 && !catalog.Plan.IsEmpty)
                return catalog;
            // Asset predates image HOGs / chapter plans: take the missing parts from catalog.json.
            if (!HuntContentResources.TryLoadText(SilhouetteFolder, "catalog.json", out var json))
                return catalog;
            var hogs = catalog.ImageHogs.Count > 0 ? new List<ImageHogDef>(catalog.ImageHogs) : ImageHogsFromJson(json);
            var plan = catalog.Plan.IsEmpty ? PlanFromJson(json) : catalog.Plan;
            return new HuntCatalog(catalog.Levels, hogs, plan);
        }

        public static HuntChapterPlan PlanFromJson(string json)
        {
            var data = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<CatalogJson>(json);
            return PlanFromRows(data?.chapters);
        }

        public static HuntChapterPlan PlanFromRows(ChapterJson[] rows)
        {
            var list = new List<HuntChapterDef>();
            if (rows == null)
                return new HuntChapterPlan(list);
            for (var i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                if (row == null)
                    continue;
                if (!HuntChapterDef.TryParseSlots(row.slots, out var slots, out var error))
                {
                    Debug.LogWarning("[HuntCatalog] chapter " + (i + 1) + ": " + error);
                    continue;
                }

                list.Add(new HuntChapterDef(row.image, slots, row.name));
            }

            return new HuntChapterPlan(list);
        }

        public static List<ImageHogDef> ImageHogsFromJson(string json)
        {
            var list = new List<ImageHogDef>();
            var data = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<CatalogJson>(json);
            if (data == null || data.image_hogs == null)
                return list;
            for (var i = 0; i < data.image_hogs.Length; i++)
            {
                var row = data.image_hogs[i];
                if (row == null || string.IsNullOrWhiteSpace(row.id))
                    continue;
                list.Add(new ImageHogDef(row.id, row.title, row.scene,
                    row.time_limit_seconds > 0f ? row.time_limit_seconds : 60f, row.toughness > 0 ? row.toughness : 1,
                    row.reveal_set));
            }

            return list;
        }

        public static HuntCatalog LoadJsonFromResources()
        {
            if (!HuntContentResources.TryLoadText(SilhouetteFolder, "catalog.json", out var json))
                return HuntCatalog.Fallback("horse.json");

            var data = JsonUtility.FromJson<CatalogJson>(json);
            if (data == null || data.levels == null || data.levels.Length == 0)
                return HuntCatalog.Fallback("horse.json");

            var defs = new List<HuntLevelDef>(data.levels.Length);
            for (var i = 0; i < data.levels.Length; i++)
            {
                var row = data.levels[i];
                if (row == null || string.IsNullOrWhiteSpace(row.file))
                    continue;
                defs.Add(HuntSilhouetteEntry.FromJson(row).ToDef());
            }

            if (defs.Count == 0)
                return HuntCatalog.Fallback("horse.json");
            return new HuntCatalog(defs, ImageHogsFromJson(json), PlanFromRows(data.chapters));
        }

        public static HuntSilhouetteEntry[] EntriesFromJson(string json)
        {
            var data = JsonUtility.FromJson<CatalogJson>(json);
            if (data == null || data.levels == null || data.levels.Length == 0)
                return Array.Empty<HuntSilhouetteEntry>();
            var list = new List<HuntSilhouetteEntry>(data.levels.Length);
            for (var i = 0; i < data.levels.Length; i++)
            {
                if (data.levels[i] == null || string.IsNullOrWhiteSpace(data.levels[i].file))
                    continue;
                list.Add(HuntSilhouetteEntry.FromJson(data.levels[i]));
            }

            return list.ToArray();
        }
    }
}
