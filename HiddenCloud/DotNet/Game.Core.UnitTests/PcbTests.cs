using System.Collections.Generic;
using Game.Core.Pcb;
using NUnit.Framework;

namespace Game.Core.Tests
{
    public sealed class PcbTests
    {
        static PcbSession New(int seed = 3, int lives = 3) =>
            new PcbSession(new PcbSettings { Lives = lives }, 6, seed);

        static void Run(PcbSession s, float seconds)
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
            var la = new List<(int, int, int)>();
            var lb = new List<(int, int, int)>();
            a.Spawned += sp => la.Add((sp.Species, (int)(sp.Z * 100), (int)sp.Surface));
            b.Spawned += sp => lb.Add((sp.Species, (int)(sp.Z * 100), (int)sp.Surface));
            Run(a, 20f);
            Run(b, 20f);
            Assert.Greater(la.Count, 5);
            CollectionAssert.AreEqual(la, lb);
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
                else worst = System.Math.Max(worst, ++sinceTarget);
            };
            Run(s, 60f);
            Assert.LessOrEqual(worst, s.Settings.MaxSpawnsWithoutTarget + 1);
        }

        [Test]
        public void HitScoresAndStreakGrows()
        {
            var s = New(7);
            PcbSpawn target = null;
            s.Spawned += sp => { if (target == null && sp.Species == s.TargetSpecies) target = sp; };
            Run(s, 10f);
            Assert.NotNull(target);
            var r = s.Tap(target.Id);
            Assert.AreEqual(PcbTapKind.Hit, r.Kind);
            Assert.AreEqual(s.Settings.HitScore, r.Delta);
            Assert.AreEqual(1, s.Streak);
        }

        [Test]
        public void DecoysCostLivesUntilOver()
        {
            var s = New(9, lives: 2);
            var over = false;
            s.Over += () => over = true;
            var taps = 0;
            for (var t = 0f; t < 120f && !s.IsOver; t += 0.05f)
            {
                s.Tick(0.05f);
                foreach (var sp in new List<PcbSpawn>(s.Active))
                    if (!sp.Resolved && sp.Species != s.TargetSpecies && !s.IsOver) { s.Tap(sp.Id); taps++; }
            }
            Assert.IsTrue(s.IsOver);
            Assert.IsTrue(over);
            Assert.AreEqual(2, taps);
            Assert.AreEqual(0, s.Lives);
        }

        [Test]
        public void ChunkLayoutIsDeterministicAndVaries()
        {
            var a = new List<PcbDecor>();
            var b = new List<PcbDecor>();
            var c = new List<PcbDecor>();
            PcbChunkLayout.Generate(4, 10, 32f, 1.2f, a);
            PcbChunkLayout.Generate(4, 10, 32f, 1.2f, b);
            PcbChunkLayout.Generate(4, 11, 32f, 1.2f, c);
            Assert.Greater(a.Count, 0);
            Assert.AreEqual(a.Count, b.Count);
            for (var i = 0; i < a.Count; i++) { Assert.AreEqual(a[i].Z, b[i].Z); Assert.AreEqual(a[i].Kind, b[i].Kind); }
            var differs = a.Count != c.Count;
            for (var i = 0; !differs && i < a.Count; i++) differs = a[i].Z != c[i].Z || a[i].Kind != c[i].Kind;
            Assert.IsTrue(differs);
            foreach (var d in a) Assert.That(d.Z, Is.InRange(0f, 32f));
        }
    }
}
