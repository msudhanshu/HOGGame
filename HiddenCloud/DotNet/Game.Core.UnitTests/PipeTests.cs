using System.Collections.Generic;
using Game.Core.Pipe;
using NUnit.Framework;

namespace Game.Core.Tests
{
    public sealed class PipeTests
    {
        static PipeSession New(int seed = 3, int lives = 3)
        {
            var s = new PipeSettings { Lives = lives };
            return new PipeSession(s, 6, seed);
        }

        static void Run(PipeSession s, float seconds)
        {
            for (var t = 0f; t < seconds && !s.IsOver; t += 0.05f) s.Tick(0.05f);
        }

        [Test]
        public void SpeedRampsAndCaps()
        {
            var s = New();
            var start = s.Speed;
            Run(s, 30f);
            Assert.Greater(s.Speed, start);
            Run(s, 600f);
            Assert.AreEqual(s.Settings.MaxSpeed, s.Speed, 1e-4f);
        }

        [Test]
        public void SameSeedSameSpawns()
        {
            var a = New(11);
            var b = New(11);
            var la = new List<(int, int)>();
            var lb = new List<(int, int)>();
            a.Spawned += sp => la.Add((sp.Species, (int)(sp.Arc * 100)));
            b.Spawned += sp => lb.Add((sp.Species, (int)(sp.Arc * 100)));
            Run(a, 20f);
            Run(b, 20f);
            Assert.AreEqual(la, lb);
            Assert.Greater(la.Count, 5);
        }

        [Test]
        public void TargetAppearsRegularly()
        {
            var s = New(5);
            var sinceTarget = 0;
            var worst = 0;
            s.Spawned += sp =>
            {
                if (sp.Species == s.TargetSpecies) sinceTarget = 0;
                else if (++sinceTarget > worst) worst = sinceTarget;
            };
            Run(s, 25f); // target rotates by time, so only check the cap loosely
            Assert.LessOrEqual(worst, s.Settings.MaxSpawnsWithoutTarget + 1);
        }

        [Test]
        public void HitScoresAndStreakGrows()
        {
            var s = New(7);
            var scores = new List<int>();
            for (var i = 0; i < 3; i++)
            {
                PipeSpawn t = null;
                while (t == null)
                {
                    s.Tick(0.05f);
                    foreach (var a in s.Active) if (!a.Resolved && a.Species == s.TargetSpecies) { t = a; break; }
                }
                var r = s.Tap(t.Id);
                Assert.AreEqual(PipeTapKind.Hit, r.Kind);
                scores.Add(r.Delta);
            }
            Assert.Greater(scores[2], scores[0]);
            Assert.AreEqual(3, s.Streak);
            Assert.AreEqual(3, s.Hits);
        }

        [Test]
        public void DecoyCostsLifeAndEndsRun()
        {
            var s = New(9, lives: 2);
            int over = 0;
            s.Over += () => over++;
            while (!s.IsOver)
            {
                s.Tick(0.05f);
                foreach (var a in s.Active)
                    if (!a.Resolved && a.Species != s.TargetSpecies) { s.Tap(a.Id); break; }
            }
            Assert.AreEqual(0, s.Lives);
            Assert.AreEqual(1, over);
            Assert.AreEqual(PipeTapKind.Empty, s.Tap(1).Kind);
        }

        [Test]
        public void EmptyTapIsFree()
        {
            var s = New();
            Run(s, 2f);
            var r = s.Tap(99999);
            Assert.AreEqual(PipeTapKind.Empty, r.Kind);
            Assert.AreEqual(3, s.Lives);
        }

        [Test]
        public void MissedTargetResetsStreakWithoutLosingLife()
        {
            var s = New(2);
            var missed = 0;
            s.Missed += _ => missed++;
            // one hit to build a streak
            PipeSpawn t = null;
            while (t == null)
            {
                s.Tick(0.05f);
                foreach (var a in s.Active) if (a.Species == s.TargetSpecies) { t = a; break; }
            }
            s.Tap(t.Id);
            Assert.AreEqual(1, s.Streak);
            Run(s, 20f); // ignore everything; spawns appear 70m ahead, ~14s to pass
            Assert.Greater(missed, 0);
            Assert.AreEqual(0, s.Streak);
            Assert.AreEqual(3, s.Lives);
        }

        [Test]
        public void TargetRotatesAfterEnoughHits()
        {
            var s = New(4);
            var first = s.TargetSpecies;
            var hits = 0;
            while (hits < s.Settings.HitsPerTarget)
            {
                s.Tick(0.05f);
                foreach (var a in s.Active)
                    if (!a.Resolved && a.Species == s.TargetSpecies) { if (s.Tap(a.Id).Kind == PipeTapKind.Hit) hits++; break; }
            }
            Assert.AreNotEqual(first, s.TargetSpecies);
        }
    }
}
