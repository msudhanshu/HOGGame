using System.Collections.Generic;
using System.Linq;
using Game.Core.Sky;
using Nixin.Game.Core;
using NUnit.Framework;

namespace Game.Core.Tests
{
    public class SkyTests
    {
        static SkyLevelDef Def(int seed = 7) => new SkyLevelDef
        {
            Id = "t",
            Seed = seed,
            FlightSpeed = 10f,
            FarDepth = 100f,
            NearDepth = 0f,
            PlainInterval = 0.5f,
            PatternInterval = 2f,
            PatternClearance = 0.4f,
            Targets = new List<SkyTarget> { new SkyTarget("horse", 1), new SkyTarget("fish", 1) },
        };

        static CloudInstance FirstPattern(SkySession s)
        {
            for (var i = 0; i < 200; i++)
            {
                var p = s.Field.Clouds.FirstOrDefault(c => c.Kind == CloudKind.Pattern && c.State == CloudState.Approaching);
                if (p != null) return p;
                s.Tick(0.1f);
            }
            Assert.Fail("no pattern spawned");
            return null;
        }

        [Test]
        public void Validator_AcceptsDefault_RejectsBroken()
        {
            Assert.IsEmpty(SkyLevelValidator.Validate(Def()));
            var bad = Def();
            bad.Targets.Clear();
            bad.FarDepth = -1f;
            bad.DecoyChance = 0.5f;
            Assert.GreaterOrEqual(SkyLevelValidator.Validate(bad).Count, 3);
        }

        [Test]
        public void Validator_RejectsDecoyThatIsAlsoTarget()
        {
            var d = Def();
            d.DecoyChance = 0.3f;
            d.DecoyShapes.Add("horse");
            Assert.That(SkyLevelValidator.Validate(d), Has.Some.Contains("also a target"));
        }

        [Test]
        public void Clouds_MoveTowardCamera_AndAreRemovedPastNearPlane()
        {
            var field = new CloudField(Def(), new XorShiftRandom(1));
            field.Tick(0.5f);
            var first = field.Clouds[0];
            var d0 = first.Depth;
            field.Tick(1f);
            Assert.AreEqual(d0 - 10f, first.Depth, 1e-3);

            var removed = 0;
            field.Removed += _ => removed++;
            field.Tick(11f);
            Assert.Greater(removed, 0);
            Assert.IsFalse(field.Clouds.Contains(first));
        }

        [Test]
        public void Coherence_RisesTowardCamera()
        {
            var field = new CloudField(Def(), new XorShiftRandom(1));
            var prev = -1f;
            for (var depth = 100f; depth >= 0f; depth -= 10f)
            {
                var c = field.Coherence(depth);
                Assert.GreaterOrEqual(c, prev);
                prev = c;
            }
            Assert.AreEqual(Def().CoherenceAtFar, field.Coherence(100f), 1e-4);
            Assert.AreEqual(Def().CoherenceAtNear, field.Coherence(0f), 1e-4);
        }

        [Test]
        public void EarlyFind_PaysMoreThanLateFind()
        {
            var s = new SkySession(Def());
            Assert.Greater(s.RewardAt(90f), s.RewardAt(10f));
        }

        [Test]
        public void TapPattern_Rewards_AndTicksTarget()
        {
            var s = new SkySession(Def());
            var p = FirstPattern(s);
            var r = s.Tap(p.Id);
            Assert.AreEqual(TapKind.Found, r.Kind);
            Assert.Greater(r.Delta, 0);
            Assert.AreEqual(r.Delta, s.Score);
            Assert.AreEqual(0, s.Remaining(p.ShapeId));
            Assert.AreEqual(TapKind.AlreadyFound, s.Tap(p.Id).Kind);
        }

        [Test]
        public void TapPlain_Penalises_ButScoreNeverNegative()
        {
            var s = new SkySession(Def());
            s.Start();
            var plain = s.Field.Clouds.First(c => c.Kind == CloudKind.Plain);
            var r = s.Tap(plain.Id);
            Assert.AreEqual(TapKind.Plain, r.Kind);
            Assert.AreEqual(0, s.Score);

            var p = FirstPattern(s);
            s.Tap(p.Id);
            var before = s.Score;
            plain = s.Field.Clouds.First(c => c.Kind == CloudKind.Plain);
            r = s.Tap(plain.Id);
            Assert.AreEqual(-Def().PlainPenalty, r.Delta);
            Assert.AreEqual(before - Def().PlainPenalty, s.Score);
            Assert.AreEqual(0, s.Streak);
        }

        [Test]
        public void TapDecoy_IsWrongShape()
        {
            var d = Def();
            d.DecoyChance = 0.99f;
            d.DecoyShapes.Add("cat");
            var s = new SkySession(d);
            CloudInstance decoy = null;
            for (var i = 0; i < 200 && decoy == null; i++)
            {
                s.Tick(0.1f);
                decoy = s.Field.Clouds.FirstOrDefault(c => c.Kind == CloudKind.Decoy);
            }
            Assert.NotNull(decoy);
            Assert.AreEqual(TapKind.WrongShape, s.Tap(decoy.Id).Kind);
        }

        [Test]
        public void MissedPattern_IsRequeued()
        {
            var s = new SkySession(Def());
            var p = FirstPattern(s);
            var missed = 0;
            s.Field.PatternMissed += _ => missed++;
            for (var i = 0; i < 200 && missed == 0; i++) s.Tick(0.1f);
            Assert.AreEqual(1, missed);
            Assert.AreEqual(CloudState.Passed, p.State);
            Assert.Contains(p.ShapeId, s.Field.PendingShapes.ToList()
                .Concat(s.Field.Clouds.Where(c => c.Kind == CloudKind.Pattern).Select(c => c.ShapeId)).ToList());
            Assert.AreEqual(1, s.Remaining(p.ShapeId));
        }

        [Test]
        public void FindingAllTargets_Completes()
        {
            var s = new SkySession(Def());
            var done = false;
            s.Completed += () => done = true;
            for (var i = 0; i < 2; i++) s.Tap(FirstPattern(s).Id);
            Assert.IsTrue(done);
            Assert.IsTrue(s.IsComplete);
            Assert.AreEqual(TapKind.Ignored, s.Tap(1).Kind);
        }

        [Test]
        public void PlainClouds_KeepClearOfPatterns()
        {
            var d = Def();
            d.PatternClearance = 0.5f;
            var field = new CloudField(d, new XorShiftRandom(3));
            var patterns = new List<CloudInstance>();
            var plains = new List<CloudInstance>();
            field.Spawned += c => (c.Kind == CloudKind.Pattern ? patterns : plains).Add(c);
            for (var i = 0; i < 100; i++) field.Tick(0.05f);
            Assert.IsNotEmpty(patterns);
            Assert.IsNotEmpty(plains);
            // Depth gap that clearance seconds of flight covers; every plain cloud must be at least that far from every pattern.
            var gap = d.PatternClearance * d.FlightSpeed * 0.95f;
            foreach (var p in patterns)
            foreach (var q in plains)
                Assert.GreaterOrEqual(System.Math.Abs(p.Depth - q.Depth), gap, $"plain {q.Id} too close to pattern {p.Id}");
        }

        [Test]
        public void SameSeed_SameSpawns()
        {
            string Run()
            {
                var s = new SkySession(Def(42));
                s.Start();
                for (var i = 0; i < 50; i++) s.Tick(0.1f);
                return string.Join("|", s.Field.Clouds.Select(c => $"{c.Kind}{c.ShapeId}{c.X:F3}{c.Y:F3}{c.Depth:F3}"));
            }
            Assert.AreEqual(Run(), Run());
        }
    }
}
