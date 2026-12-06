using System.Collections.Generic;
using System.Linq;
using Game.Core;
using NUnit.Framework;

namespace Game.Core.UnitTests
{
    public sealed class HuntChapterPlanTests
    {
        static HuntChapterDef Chapter(string image, string slots)
        {
            Assert.That(HuntChapterDef.TryParseSlots(slots, out var list, out var error), Is.True, error);
            return new HuntChapterDef(image, list);
        }

        static HuntCatalog Catalog(int mosaics, HuntChapterPlan plan, params string[] images)
        {
            var levels = new List<HuntLevelDef>();
            for (var i = 0; i < mosaics; i++)
                levels.Add(new HuntLevelDef("m" + i % 3 + ".json", "M" + i));
            var hogs = images.Select(id => new ImageHogDef(id, id, revealSet: id)).ToList();
            return new HuntCatalog(levels, hogs, plan);
        }

        static List<HuntModeLevelRef> Refs(string prefix, int n) =>
            Enumerable.Range(1, n).Select(i => new HuntModeLevelRef(prefix + i, prefix + " " + i, i)).ToList();

        [Test]
        public void ParsesSlotLetters()
        {
            Assert.That(HuntChapterDef.TryParseSlots("M m, I-C d", out var slots, out _), Is.True);
            Assert.That(slots, Is.EqualTo(new[]
                { HuntNodeKind.Mosaic, HuntNodeKind.Mosaic, HuntNodeKind.ImageHog, HuntNodeKind.Circuit, HuntNodeKind.Drift }));
            Assert.That(HuntChapterDef.TryParseSlots("M X", out _, out var error), Is.False);
            Assert.That(error, Does.Contain("X"));
            Assert.That(HuntChapterDef.TryParseSlots("  ", out _, out _), Is.False);
        }

        [Test]
        public void BuildsKindsIdsAndVisitsFromPlan()
        {
            var plan = new HuntChapterPlan(new[]
            {
                Chapter("garden", "M M I M C M M I"),
                Chapter("pandora", "M M I D C M I M I")
            });
            var nodes = HuntRoadmap.Build(Catalog(10, plan, "garden", "pandora"), Refs("circuit_", 2), Refs("drift_", 1));

            Assert.That(nodes.Count, Is.EqualTo(17));
            Assert.That(HuntRoadmap.ChapterCount(nodes), Is.EqualTo(2));
            Assert.That(nodes.Count(n => n.Chapter == 0), Is.EqualTo(8));
            Assert.That(nodes.Count(n => n.Chapter == 1), Is.EqualTo(9));

            Assert.That(nodes[2].Kind, Is.EqualTo(HuntNodeKind.ImageHog));
            Assert.That(nodes[2].Id, Is.EqualTo("h:garden#1"));
            Assert.That(nodes[2].Visit, Is.EqualTo(1));
            Assert.That(nodes[2].VisitCount, Is.EqualTo(2));
            Assert.That(nodes[7].Id, Is.EqualTo("h:garden#2"));
            Assert.That(nodes[16].Id, Is.EqualTo("h:pandora#3"));
            Assert.That(nodes[16].VisitCount, Is.EqualTo(3));

            Assert.That(nodes[4].Kind, Is.EqualTo(HuntNodeKind.Circuit));
            Assert.That(nodes[4].Id, Is.EqualTo("c:circuit_1"));
            Assert.That(nodes[4].ModeIndex, Is.EqualTo(0));
            Assert.That(nodes[12].Id, Is.EqualTo("c:circuit_2"));
            Assert.That(nodes[11].Kind, Is.EqualTo(HuntNodeKind.Drift));
            Assert.That(nodes[11].ModeLevel.Title, Is.EqualTo("drift_ 1"));
            Assert.That(nodes[11].IsMode, Is.True);

            // Mosaics consume catalog rows in order, across chapters.
            var mosaicRows = nodes.Where(n => n.Kind == HuntNodeKind.Mosaic).Select(n => n.CatalogIndex).ToList();
            Assert.That(mosaicRows, Is.EqualTo(Enumerable.Range(0, 9).ToList()));
            Assert.That(nodes.Select(n => n.Id).Distinct().Count(), Is.EqualTo(nodes.Count));
            for (var i = 0; i < nodes.Count; i++)
            {
                Assert.That(nodes[i].Index, Is.EqualTo(i));
                Assert.That(nodes[i].Number, Is.EqualTo(i + 1));
            }
        }

        [Test]
        public void SlotsPastTheEndOfAListAreSkipped()
        {
            var plan = new HuntChapterPlan(new[] { Chapter("garden", "M M M C D I") });
            var nodes = HuntRoadmap.Build(Catalog(2, plan, "garden"), Refs("c", 0), null);
            Assert.That(nodes.Select(n => n.Kind), Is.EqualTo(new[] { HuntNodeKind.Mosaic, HuntNodeKind.Mosaic, HuntNodeKind.ImageHog }));
        }

        [Test]
        public void EmptyPlanFallsBackToLegacyLayout()
        {
            var nodes = HuntRoadmap.Build(Catalog(10, null, "a", "b"), null, null);
            Assert.That(nodes.Count, Is.EqualTo(12));
            Assert.That(nodes[5].Id, Is.EqualTo("h:a"));
        }

        [Test]
        public void ValidatorReportsShortListsUnknownImageAndSmallSets()
        {
            var plan = new HuntChapterPlan(new[]
            {
                Chapter("garden", "M M I C I"),
                Chapter("nowhere", "M D I"),
                Chapter("tiny", "I I I")
            });
            var catalog = Catalog(2, plan, "garden", "tiny");
            var errors = plan.Validate(catalog, 0, 0, id => id == "tiny" ? 6 : 30);

            Assert.That(errors.Any(e => e.Contains("mosaic rows")), Is.True);
            Assert.That(errors.Any(e => e.Contains("circuit")), Is.True);
            Assert.That(errors.Any(e => e.Contains("drift")), Is.True);
            Assert.That(errors.Any(e => e.Contains("nowhere")), Is.True);
            Assert.That(errors.Any(e => e.Contains("tiny")), Is.True);
            Assert.That(errors.Any(e => e.Contains("garden")), Is.False);
        }
    }

    public sealed class RevealVisitBandTests
    {
        static RevealSetDef Set(int count)
        {
            var objects = new List<RevealObjectDef>();
            for (var i = 0; i < count; i++)
            {
                // Mixed sizes in authoring order; area grows with (i * 7) % count.
                var side = 10 + (i * 7) % count * 3;
                objects.Add(new RevealObjectDef("obj_" + i, (i % 5) * 120, (i / 5) * 120, side, side));
            }

            return new RevealSetDef("set", 1000, 1000, objects, "#000000");
        }

        static long Area(RevealSetDef set, string name)
        {
            var o = set.Objects.First(x => x.Name == name);
            return (long)o.Width * o.Height;
        }

        [Test]
        public void VisitsNeverShareObjectsAndGetSmaller()
        {
            var set = Set(15);
            var bands = Enumerable.Range(1, 3).Select(v => RevealTargetPicker.VisitBand(set.Objects, v, 3)).ToList();

            Assert.That(bands.Sum(b => b.Count), Is.EqualTo(15));
            Assert.That(bands.SelectMany(b => b).Select(o => o.Name).Distinct().Count(), Is.EqualTo(15));
            Assert.That(bands[0].Min(o => o.Width * o.Height), Is.GreaterThanOrEqualTo(bands[1].Max(o => o.Width * o.Height)));
            Assert.That(bands[1].Min(o => o.Width * o.Height), Is.GreaterThanOrEqualTo(bands[2].Max(o => o.Width * o.Height)));
        }

        [Test]
        public void PickForVisitStaysInsideItsBand()
        {
            var set = Set(13);
            for (var seed = 0; seed < 20; seed++)
            {
                var first = RevealTargetPicker.PickForVisit(set, 1, 2, 4, seed);
                var second = RevealTargetPicker.PickForVisit(set, 2, 2, 4, seed);
                Assert.That(first.Count, Is.EqualTo(6));
                Assert.That(first.Intersect(second), Is.Empty);
                Assert.That(first.Min(n => Area(set, n)), Is.GreaterThanOrEqualTo(second.Max(n => Area(set, n))));
            }
        }

        [Test]
        public void SingleVisitUsesWholeSet()
        {
            Assert.That(RevealTargetPicker.VisitBand(Set(9).Objects, 1, 1).Count, Is.EqualTo(9));
        }

        [Test]
        public void VisitTuningShrinksLensTimeAndCapsTargets()
        {
            var def = new HuntLevelDef("garden", "Garden", waveSize: 3, waveCount: 3, glassRadius: 0.12f,
                timeLimitSeconds: 90f, mode: HuntLevelMode.Reveal);
            var v1 = ImageVisitTuning.ForVisit(def, 1, 0);
            var v3 = ImageVisitTuning.ForVisit(def, 3, 7);

            Assert.That(v1.GlassRadius, Is.EqualTo(0.12f).Within(1e-5));
            Assert.That(v1.TargetCount, Is.EqualTo(9));
            Assert.That(v3.GlassRadius, Is.EqualTo(0.096f).Within(1e-4));
            Assert.That(v3.TimeLimitSeconds, Is.EqualTo(72f).Within(1e-3));
            Assert.That(v3.TargetCount, Is.LessThanOrEqualTo(7));
            Assert.That(v3.Mode, Is.EqualTo(HuntLevelMode.Reveal));
        }
    }
}
