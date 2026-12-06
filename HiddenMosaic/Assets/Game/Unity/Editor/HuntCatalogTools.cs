using System.Collections.Generic;
using System.IO;
using System.Text;
using Game.Core;
using UnityEditor;
using UnityEngine;

namespace Game.Unity.Editor
{
    /// <summary>Content pipeline check for catalog.json + the chapter plan: re-imports the JSON into
    /// HuntCatalog.asset, then validates files, ramp and plan and prints the full roadmap.
    /// The campaign order comes from chapters[] (no toughness sort any more).</summary>
    public static class HuntCatalogTools
    {
        static string JsonPath => Path.Combine(HuntCatalogLoader.SilhouetteDirectoryEditor, "catalog.json");

        [MenuItem("Nixin Studio/Hidden Mosaic/Validate Catalog")]
        public static void ImportAndValidate()
        {
            HuntCatalogMenu.ImportCatalogJsonIntoAsset();
            Validate();
        }

        /// <summary>Returns the error count (warnings are logged only).</summary>
        public static int Validate()
        {
            if (!File.Exists(JsonPath))
            {
                Debug.LogError("[HuntCatalogTools] catalog.json not found at " + JsonPath);
                return 1;
            }

            var json = File.ReadAllText(JsonPath);
            var data = JsonUtility.FromJson<HuntCatalogLoader.CatalogJson>(json);
            var errors = 0;
            var warnings = 0;
            var dir = HuntCatalogLoader.SilhouetteDirectoryEditor;
            var defs = new List<HuntLevelDef>();
            var lastToughness = 0;
            var lastDecoy = -1f;
            for (var i = 0; data?.levels != null && i < data.levels.Length; i++)
            {
                var row = data.levels[i];
                if (row == null || string.IsNullOrWhiteSpace(row.file))
                {
                    Debug.LogError("[HuntCatalogTools] levels[" + i + "] has no file.");
                    errors++;
                    continue;
                }

                if (!File.Exists(Path.Combine(dir, row.file)))
                {
                    Debug.LogError("[HuntCatalogTools] levels[" + i + "] missing " + row.file);
                    errors++;
                }

                var png = Path.GetFileNameWithoutExtension(row.file) + ".png";
                if (!File.Exists(Path.Combine(dir, png)) && !File.Exists(Path.Combine(dir, BaseName(row.file) + ".png")))
                {
                    Debug.LogWarning("[HuntCatalogTools] levels[" + i + "] has no preview " + png);
                    warnings++;
                }

                if (row.toughness < 1 || row.toughness > 5)
                {
                    Debug.LogWarning("[HuntCatalogTools] levels[" + i + "] toughness " + row.toughness + " outside 1..5");
                    warnings++;
                }

                if (row.toughness < lastToughness)
                {
                    Debug.LogWarning("[HuntCatalogTools] levels[" + i + "] (" + row.file + ") toughness drops versus the level before it.");
                    warnings++;
                }

                if (row.decoy_percent + 0.01f < lastDecoy)
                {
                    Debug.LogWarning("[HuntCatalogTools] levels[" + i + "] (" + row.file + ") has fewer decoys than the level before it.");
                    warnings++;
                }

                lastToughness = row.toughness;
                lastDecoy = row.decoy_percent;
                defs.Add(HuntSilhouetteEntry.FromJson(row).ToDef());
            }

            var hogs = HuntCatalogLoader.ImageHogsFromJson(json);
            var ids = new HashSet<string>();
            foreach (var hog in hogs)
            {
                if (!ids.Add(hog.Id))
                {
                    Debug.LogError("[HuntCatalogTools] duplicate image_hogs id " + hog.Id);
                    errors++;
                }
            }

            if (defs.Count == 0)
            {
                Debug.LogError("[HuntCatalogTools] no valid levels.");
                return errors + 1;
            }

            var asset = AssetDatabase.LoadAssetAtPath<HuntCatalogAsset>(HuntCatalogMenu.AssetPath);
            var circuits = asset != null ? asset.CircuitRefs() : new List<HuntModeLevelRef>();
            var drifts = asset != null ? asset.DriftRefs() : new List<HuntModeLevelRef>();
            var plan = HuntCatalogLoader.PlanFromRows(data.chapters);
            var catalog = new HuntCatalog(defs, hogs, plan);
            if (plan.IsEmpty)
            {
                Debug.LogWarning("[HuntCatalogTools] no chapters[] authored: legacy 5-mosaics-then-photo layout.");
                warnings++;
            }
            else
            {
                foreach (var problem in plan.Validate(catalog, circuits.Count, drifts.Count, ObjectCount))
                {
                    Debug.LogError("[HuntCatalogTools] " + problem);
                    errors++;
                }

                if (plan.Total(HuntNodeKind.Mosaic) < defs.Count)
                {
                    Debug.LogWarning("[HuntCatalogTools] " + (defs.Count - plan.Total(HuntNodeKind.Mosaic))
                                     + " mosaic row(s) are not used by any chapter.");
                    warnings++;
                }
            }

            var nodes = HuntRoadmap.Build(catalog, circuits, drifts);
            var sb = new StringBuilder("[HuntCatalogTools] Roadmap (" + nodes.Count + " nodes):\n");
            var chapter = -1;
            foreach (var n in nodes)
            {
                if (n.Chapter != chapter)
                {
                    chapter = n.Chapter;
                    var ch = chapter < plan.Chapters.Count ? plan.Chapters[chapter] : null;
                    sb.Append("— Chapter ").Append(chapter + 1);
                    if (ch != null)
                        sb.Append("  image=").Append(ch.ImageId).Append("  [").Append(HuntChapterDef.FormatSlots(ch.Slots)).Append("]  ")
                            .Append(ch.Slots.Count).Append(" levels");
                    sb.Append('\n');
                }

                sb.Append("  #").Append(n.Number).Append("  ");
                switch (n.Kind)
                {
                    case HuntNodeKind.Mosaic:
                        var d = defs[n.CatalogIndex];
                        sb.Append(d.Title).Append("  (").Append(d.FileName).Append(", t").Append(d.Toughness)
                            .Append(", decoy ").Append(Mathf.RoundToInt(d.DecoyPercent)).Append("%)");
                        break;
                    case HuntNodeKind.ImageHog:
                        sb.Append("PHOTO HUNT ").Append(n.ImageHog.Id).Append(" visit ").Append(n.Visit).Append('/').Append(n.VisitCount)
                            .Append(n.IsPlaceholder ? "  [placeholder]" : "");
                        break;
                    default:
                        sb.Append(n.Kind.ToString().ToUpperInvariant()).Append(' ').Append(n.ModeLevel.Title)
                            .Append("  (t").Append(n.ModeLevel.Toughness).Append(')');
                        break;
                }

                sb.Append('\n');
            }

            Debug.Log(sb.ToString());
            Debug.Log("[HuntCatalogTools] Validate: " + errors + " error(s), " + warnings + " warning(s).");
            return errors;
        }

        /// <summary>horse_d2.json → horse (density variants share the base preview).</summary>
        static string BaseName(string file)
        {
            var name = Path.GetFileNameWithoutExtension(file);
            var cut = name.LastIndexOf("_d", System.StringComparison.Ordinal);
            return cut > 0 ? name.Substring(0, cut) : name;
        }

        static int ObjectCount(string revealSet)
        {
            var set = RevealSetAsset.Load(revealSet);
            return set == null ? -1 : set.ToSetDef().Objects.Count;
        }
    }
}
