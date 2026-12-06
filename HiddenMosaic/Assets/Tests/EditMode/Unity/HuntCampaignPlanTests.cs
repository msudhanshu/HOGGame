using System.Linq;
using Game.Core;
using NUnit.Framework;
using UnityEditor;

namespace Game.Unity.EditTests
{
    /// <summary>The shipped campaign (HuntCatalog.asset + chapters + circuit/drift sets) matches the design:
    /// chapters of 8-10, one image per chapter played 2-3 times, one circuit per chapter, drift from chapter 3.</summary>
    public sealed class HuntCampaignPlanTests
    {
        const string AssetPath = "Assets/Game/Unity/Data/HuntCatalog.asset";

        [Test]
        public void ShippedCampaignFollowsChapterRules()
        {
            var asset = AssetDatabase.LoadAssetAtPath<HuntCatalogAsset>(AssetPath);
            Assert.IsNotNull(asset);
            var catalog = HuntCatalogLoader.Load(asset);
            Assert.IsFalse(catalog.Plan.IsEmpty, "chapters[] missing from the asset");
            var circuits = asset.CircuitRefs();
            var drifts = asset.DriftRefs();
            Assert.IsEmpty(catalog.Plan.Validate(catalog, circuits.Count, drifts.Count,
                id => RevealSetAsset.Load(id) != null ? RevealSetAsset.Load(id).ToSetDef().Objects.Count : -1));

            var nodes = HuntRoadmap.Build(catalog, circuits, drifts);
            var chapters = HuntRoadmap.ChapterCount(nodes);
            Assert.GreaterOrEqual(chapters, 5);
            for (var c = 0; c < chapters; c++)
            {
                var inChapter = nodes.Where(n => n.Chapter == c).ToList();
                Assert.That(inChapter.Count, Is.InRange(8, 10), "chapter " + (c + 1));
                var images = inChapter.Where(n => n.Kind == HuntNodeKind.ImageHog).ToList();
                Assert.That(images.Count, Is.InRange(2, 3), "chapter " + (c + 1));
                Assert.AreEqual(1, images.Select(n => n.ImageHog.Id).Distinct().Count(), "one image per chapter");
                Assert.IsTrue(images.All(n => !n.IsPlaceholder));
                Assert.AreEqual(1, inChapter.Count(n => n.Kind == HuntNodeKind.Circuit), "chapter " + (c + 1));
                if (c < 2)
                    Assert.AreEqual(0, inChapter.Count(n => n.Kind == HuntNodeKind.Drift), "no drift before chapter 3");
            }

            // Drift count never drops as chapters progress.
            var drift = Enumerable.Range(0, chapters).Select(c => nodes.Count(n => n.Chapter == c && n.Kind == HuntNodeKind.Drift)).ToList();
            for (var c = 1; c < drift.Count; c++)
                Assert.GreaterOrEqual(drift[c], drift[c - 1]);

            // Mosaic difficulty never eases off across the whole campaign.
            var mosaics = nodes.Where(n => n.Kind == HuntNodeKind.Mosaic).Select(n => catalog[n.CatalogIndex]).ToList();
            for (var i = 1; i < mosaics.Count; i++)
            {
                Assert.GreaterOrEqual(mosaics[i].Toughness, mosaics[i - 1].Toughness, mosaics[i].Title);
                Assert.GreaterOrEqual(mosaics[i].DecoyPercent, mosaics[i - 1].DecoyPercent, mosaics[i].Title);
            }

            Assert.AreEqual(0f, mosaics[0].DecoyPercent, "the campaign opens on plain geometry tiles");
            Assert.AreEqual(nodes.Count, nodes.Select(n => n.Id).Distinct().Count(), "save ids are unique");
        }
    }
}
