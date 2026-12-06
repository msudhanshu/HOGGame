using System.Collections.Generic;
using NUnit.Framework;

namespace Game.Core.Tests
{
    public sealed class HuntEconomyRulesTests
    {
        readonly HuntEconomyTuning _t = new HuntEconomyTuning();

        [Test]
        public void Stars_FastAndNoHints_IsThree() => Assert.AreEqual(3, HuntEconomyRules.StarsFor(0.6f, 0, _t));

        [Test]
        public void Stars_FastButHinted_IsTwo() => Assert.AreEqual(2, HuntEconomyRules.StarsFor(0.6f, 1, _t));

        [Test]
        public void Stars_Slow_IsOne() => Assert.AreEqual(1, HuntEconomyRules.StarsFor(0.1f, 0, _t));

        [Test]
        public void Coins_FirstClearThreeStars()
        {
            // (8 + 4*3) * 2 = 40
            Assert.AreEqual(40, HuntEconomyRules.CoinsForWin(3, 3, true, 0, _t));
        }

        [Test]
        public void Coins_ReplayNoImprovementIsToken()
        {
            Assert.AreEqual(_t.ReplayCoins, HuntEconomyRules.CoinsForWin(1, 2, false, 2, _t));
        }

        [Test]
        public void Coins_ReplayImprovementPaysDifference()
        {
            // t1: base 12 -> 1 star 12, 3 stars 24 -> +12
            Assert.AreEqual(12, HuntEconomyRules.CoinsForWin(1, 3, false, 1, _t));
        }

        [Test]
        public void PhotoFee_ScalesWithToughness()
        {
            Assert.AreEqual(65, HuntEconomyRules.PhotoFee(1, _t));
            Assert.AreEqual(125, HuntEconomyRules.PhotoFee(5, _t));
        }

        [Test]
        public void ContinueCost_Ramps()
        {
            Assert.AreEqual(30, HuntEconomyRules.ContinueCost(0, _t));
            Assert.AreEqual(45, HuntEconomyRules.ContinueCost(1, _t));
            Assert.AreEqual(60, HuntEconomyRules.ContinueCost(2, _t));
        }
    }

    public sealed class HuntRoadmapTests
    {
        static HuntCatalog Catalog(int mosaics, params ImageHogDef[] hogs)
        {
            var defs = new List<HuntLevelDef>();
            for (var i = 0; i < mosaics; i++)
                defs.Add(new HuntLevelDef(i % 2 == 0 ? "a.json" : "b.json", "L" + i));
            return new HuntCatalog(defs, hogs);
        }

        [Test]
        public void ImageHogAfterEveryFiveMosaics()
        {
            var nodes = HuntRoadmap.Build(Catalog(12, new ImageHogDef("kitchen", "Kitchen", "KitchenScene")), 5);
            // 5 + hog + 5 + hog + 2 = 14
            Assert.AreEqual(14, nodes.Count);
            Assert.AreEqual(HuntNodeKind.ImageHog, nodes[5].Kind);
            Assert.AreEqual("h:kitchen", nodes[5].Id);
            Assert.IsFalse(nodes[5].IsPlaceholder);
            Assert.AreEqual(HuntNodeKind.ImageHog, nodes[11].Kind);
            Assert.IsTrue(nodes[11].IsPlaceholder);
            Assert.AreEqual("h:chapter2", nodes[11].Id);
            Assert.AreEqual(HuntNodeKind.Mosaic, nodes[13].Kind);
            Assert.AreEqual(2, nodes[13].Chapter);
        }

        [Test]
        public void MosaicIdsAreUniqueForRepeatedFiles()
        {
            var nodes = HuntRoadmap.Build(Catalog(4), 5);
            var ids = new HashSet<string>();
            foreach (var n in nodes)
                Assert.IsTrue(ids.Add(n.Id), n.Id);
        }

        [Test]
        public void NodeIndexForCatalogIndexSkipsHogs()
        {
            var nodes = HuntRoadmap.Build(Catalog(8), 5);
            Assert.AreEqual(6, HuntRoadmap.NodeIndexForCatalogIndex(nodes, 5));
        }
    }

    public sealed class HuntErasTests
    {
        static List<HuntNode> Nodes()
        {
            var defs = new List<HuntLevelDef>();
            for (var i = 0; i < 12; i++)
                defs.Add(new HuntLevelDef("a.json", "L" + i));
            return new List<HuntNode>(HuntRoadmap.Build(new HuntCatalog(defs, new ImageHogDef[0]), 5));
        }

        [Test]
        public void GroupsNodesByChapterAndCountsProgress()
        {
            var nodes = Nodes();
            var eras = HuntEras.Build(nodes, n => n.Index < 3, n => n.Index <= 6, 1);
            Assert.AreEqual(3, eras.Count);
            Assert.AreEqual(6, eras[0].Count);
            Assert.AreEqual(3, eras[0].Cleared);
            Assert.IsTrue(eras[0].Unlocked);
            Assert.IsTrue(eras[1].Unlocked);
            Assert.IsFalse(eras[2].Unlocked);
            Assert.IsTrue(eras[1].Current);
            Assert.IsFalse(eras[0].Current);
        }

        [Test]
        public void IndexOfChapterFallsBackToFirst()
        {
            var eras = HuntEras.Build(Nodes(), null, null, 0);
            Assert.AreEqual(2, HuntEras.IndexOfChapter(eras, 2));
            Assert.AreEqual(0, HuntEras.IndexOfChapter(eras, 99));
        }
    }

    public sealed class HuntHintsTests
    {
        [Test]
        public void EveryHintHasNameAndPositivePrice()
        {
            var t = new HuntEconomyTuning();
            Assert.AreEqual(4, HuntHints.All.Length);
            foreach (var kind in HuntHints.All)
            {
                Assert.IsFalse(string.IsNullOrEmpty(HuntHints.Name(kind, t)), kind.ToString());
                Assert.IsFalse(string.IsNullOrEmpty(HuntHints.Description(kind, t)), kind.ToString());
                for (var tough = 1; tough <= 5; tough++)
                    Assert.Greater(HuntHints.CoinPrice(kind, tough, t), 0, kind + " t" + tough);
            }
        }

        [TestCase(HuntHintKind.FreezeTime, 20, 30, 40)]
        [TestCase(HuntHintKind.WideLens, 25, 35, 45)]
        [TestCase(HuntHintKind.LockOn, 35, 55, 75)]
        [TestCase(HuntHintKind.Radar, 45, 65, 85)]
        public void PriceScalesWithToughness(HuntHintKind kind, int t1, int t3, int t5)
        {
            var t = new HuntEconomyTuning();
            Assert.AreEqual(t1, HuntHints.CoinPrice(kind, 1, t));
            Assert.AreEqual(t3, HuntHints.CoinPrice(kind, 3, t));
            Assert.AreEqual(t5, HuntHints.CoinPrice(kind, 5, t));
        }

        [Test]
        public void PriceClampsToughness()
        {
            var t = new HuntEconomyTuning();
            Assert.AreEqual(HuntHints.CoinPrice(HuntHintKind.Radar, 1, t), HuntHints.CoinPrice(HuntHintKind.Radar, 0, t));
            Assert.AreEqual(HuntHints.CoinPrice(HuntHintKind.Radar, 5, t), HuntHints.CoinPrice(HuntHintKind.Radar, 9, t));
        }

        [TestCase(HuntHintKind.FreezeTime, 75)]
        [TestCase(HuntHintKind.WideLens, 90)]
        [TestCase(HuntHintKind.LockOn, 140)]
        [TestCase(HuntHintKind.Radar, 165)]
        public void PackPriceIsDiscountedMidBand(HuntHintKind kind, int expected)
        {
            Assert.AreEqual(expected, HuntHints.PackPrice(kind, new HuntEconomyTuning()));
        }

        [Test]
        public void UnlocksFollowLevelProgress()
        {
            var t = new HuntEconomyTuning();
            Assert.IsTrue(HuntHints.IsUnlocked(HuntHintKind.FreezeTime, 1, t));
            Assert.IsFalse(HuntHints.IsUnlocked(HuntHintKind.LockOn, 2, t));
            Assert.IsTrue(HuntHints.IsUnlocked(HuntHintKind.LockOn, 3, t));
            Assert.IsFalse(HuntHints.IsUnlocked(HuntHintKind.WideLens, 5, t));
            Assert.IsTrue(HuntHints.IsUnlocked(HuntHintKind.WideLens, 6, t));
            Assert.IsFalse(HuntHints.IsUnlocked(HuntHintKind.Radar, 9, t));
            Assert.IsTrue(HuntHints.IsUnlocked(HuntHintKind.Radar, 10, t));
        }

        [Test]
        public void DockOrderIsUnlockOrder()
        {
            var t = new HuntEconomyTuning();
            for (var i = 1; i < HuntHints.All.Length; i++)
                Assert.LessOrEqual(HuntHints.UnlockLevel(HuntHints.All[i - 1], t), HuntHints.UnlockLevel(HuntHints.All[i], t));
        }

        [Test]
        public void RadarZoneAlwaysContainsTarget()
        {
            for (var seed = 0; seed < 500; seed++)
            {
                const float radius = 2f;
                HuntHints.RadarZoneCenter(3f, -1f, radius, seed, out var cx, out var cy);
                var d = System.Math.Sqrt((cx - 3f) * (cx - 3f) + (cy + 1f) * (cy + 1f));
                Assert.Less(d, radius * 0.61f, "seed " + seed);
                Assert.Greater(d, 0.001f, "seed " + seed);
            }
        }

        [Test]
        public void OnlyTimedHintsHaveDurations()
        {
            var t = new HuntEconomyTuning();
            Assert.IsFalse(HuntHints.IsTimed(HuntHintKind.LockOn));
            Assert.AreEqual(0f, HuntHints.Duration(HuntHintKind.LockOn, t));
            Assert.AreEqual(t.FreezeSeconds, HuntHints.Duration(HuntHintKind.FreezeTime, t));
        }

        [Test]
        public void NoDockHintsAllowsThreeStars()
        {
            var t = new HuntEconomyTuning();
            Assert.AreEqual(3, HuntEconomyRules.StarsFor(0.8f, 0, t));
            Assert.AreEqual(2, HuntEconomyRules.StarsFor(0.8f, 1, t));
        }
    }

    public sealed class HuntDailyTests
    {
        [Test]
        public void FirstEverClaimIsDayOne()
        {
            var s = new HuntDailyState();
            Assert.AreEqual(1, HuntDaily.TodayDay(s, "2026-11-06"));
            Assert.AreEqual(1, HuntDaily.Claim(s, "2026-11-06"));
            Assert.IsTrue(HuntDaily.AlreadyClaimed(s, "2026-11-06"));
            Assert.AreEqual(1, s.Streak);
        }

        [Test]
        public void ConsecutiveDaysAdvanceAndWrapAfterSeven()
        {
            var s = new HuntDailyState();
            var day = new System.DateTime(2026, 11, 1);
            for (var i = 1; i <= 7; i++)
                Assert.AreEqual(i, HuntDaily.Claim(s, HuntDaily.DayKey(day.AddDays(i - 1))));
            Assert.AreEqual(1, HuntDaily.TodayDay(s, HuntDaily.DayKey(day.AddDays(7))));
        }

        [Test]
        public void MissedDayRestartsStreak()
        {
            var s = new HuntDailyState();
            HuntDaily.Claim(s, "2026-11-01");
            HuntDaily.Claim(s, "2026-11-02");
            Assert.AreEqual(1, HuntDaily.TodayDay(s, "2026-11-05"));
            HuntDaily.Claim(s, "2026-11-05");
            Assert.AreEqual(1, s.Streak);
        }

        [Test]
        public void ClaimingTwiceInADayDoesNotAdvance()
        {
            var s = new HuntDailyState();
            HuntDaily.Claim(s, "2026-11-01");
            HuntDaily.Claim(s, "2026-11-02");
            HuntDaily.Claim(s, "2026-11-02");
            Assert.AreEqual(2, s.Streak);
        }

        [Test]
        public void StateRoundTrips()
        {
            var s = new HuntDailyState { LastClaimDay = "2026-11-02", Streak = 4, HuntDoneDay = "2026-11-02" };
            var r = HuntDailyState.Parse(s.Serialize());
            Assert.AreEqual("2026-11-02", r.LastClaimDay);
            Assert.AreEqual(4, r.Streak);
            Assert.AreEqual("2026-11-02", r.HuntDoneDay);
        }

        [Test]
        public void DaySevenIsAChest()
        {
            Assert.AreEqual(HuntDailyRewardKind.Chest, HuntDaily.RewardFor(7).Kind);
            Assert.AreEqual(HuntDailyRewardKind.Coins, HuntDaily.RewardFor(4).Kind);
            Assert.AreEqual(HuntHintKind.Radar, HuntDaily.RewardFor(5).Hint);
        }

        [Test]
        public void PickIsDeterministicAndInRange()
        {
            for (var i = 0; i < 30; i++)
            {
                var key = HuntDaily.DayKey(new System.DateTime(2026, 11, 1).AddDays(i));
                var a = HuntDaily.PickIndex(key, 5);
                Assert.AreEqual(a, HuntDaily.PickIndex(key, 5));
                Assert.That(a, Is.InRange(0, 4));
            }

            Assert.AreEqual(-1, HuntDaily.PickIndex("2026-11-01", 0));
        }
    }

    public sealed class HuntProgressStateTests
    {
        [Test]
        public void KeepsBestStarsAndFlagsFirstClear()
        {
            var s = new HuntProgressState();
            Assert.IsTrue(s.RecordWin(0, "m:a#0", 2));
            Assert.IsFalse(s.RecordWin(0, "m:a#0", 1));
            Assert.AreEqual(2, s.StarsFor("m:a#0"));
            s.RecordWin(0, "m:a#0", 3);
            Assert.AreEqual(3, s.StarsFor("m:a#0"));
            Assert.AreEqual(1, s.HighestUnlocked);
        }

        [Test]
        public void RoundTripsSerialization()
        {
            var s = new HuntProgressState();
            s.RecordWin(0, "m:a#0", 3);
            s.RecordWin(1, "h:kitchen", 0);
            var copy = HuntProgressState.Deserialize(s.Serialize());
            Assert.AreEqual(2, copy.HighestUnlocked);
            Assert.AreEqual(3, copy.StarsFor("m:a#0"));
            Assert.IsTrue(copy.IsCleared("h:kitchen"));
            Assert.AreEqual(3, copy.TotalStars);
        }
    }

    public sealed class HuntLevelClockTests
    {
        [Test]
        public void AddTimeRestartsExpiredClock()
        {
            var c = new HuntLevelClock();
            c.Reset(10f);
            c.Tick(12f);
            Assert.IsTrue(c.IsExpired);
            c.AddTime(30f);
            Assert.IsFalse(c.IsExpired);
            Assert.AreEqual(30f, c.Remaining, 0.001f);
            Assert.IsTrue(c.IsRunning);
        }

        [Test]
        public void RemainingFraction()
        {
            var c = new HuntLevelClock();
            c.Reset(100f);
            c.Tick(25f);
            Assert.AreEqual(0.75f, c.RemainingFraction, 0.001f);
        }
    }
}
