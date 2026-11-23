using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Circuit;
using NUnit.Framework;

namespace Game.Core.UnitTests
{
    public sealed class ResistorCodeTests
    {
        [TestCase(4700L, new[] { BandColor.Yellow, BandColor.Violet, BandColor.Red, BandColor.Gold })]
        [TestCase(100L, new[] { BandColor.Brown, BandColor.Black, BandColor.Brown, BandColor.Gold })]
        [TestCase(10L, new[] { BandColor.Brown, BandColor.Black, BandColor.Black, BandColor.Gold })]
        [TestCase(1_000_000L, new[] { BandColor.Brown, BandColor.Black, BandColor.Green, BandColor.Gold })]
        public void EncodesFourBand(long ohms, BandColor[] expected)
        {
            Assert.That(ResistorCode.Encode(ohms), Is.EqualTo(expected));
        }

        [Test]
        public void FiveBandRoundTrips()
        {
            var bands = ResistorCode.Encode(4700, 5);
            Assert.That(bands, Is.EqualTo(new[] { BandColor.Yellow, BandColor.Violet, BandColor.Black, BandColor.Brown, BandColor.Brown }));
            Assert.That(ResistorCode.Decode(bands), Is.EqualTo(4700));
        }

        [Test]
        public void EveryE12ValueRoundTrips()
        {
            for (var exp = 0; exp <= 5; exp++)
                foreach (var m in ResistorCode.E12)
                {
                    var v = m * (long)Math.Pow(10, exp);
                    Assert.That(ResistorCode.Decode(ResistorCode.Encode(v)), Is.EqualTo(v), v.ToString());
                }
        }

        [Test]
        public void TooManyDigitsThrows()
        {
            Assert.Throws<ArgumentException>(() => ResistorCode.Encode(4712));
        }

        [TestCase(470L, "470")]
        [TestCase(4700L, "4.7k")]
        [TestCase(47000L, "47k")]
        [TestCase(2_200_000L, "2.2M")]
        public void FormatsLikeSilkscreen(long ohms, string text)
        {
            Assert.That(ResistorCode.Format(ohms), Is.EqualTo(text));
        }

        [Test]
        public void NearMissesAreDistinctEncodableAndNeverTheValue()
        {
            var rng = new Random(3);
            foreach (var v in new long[] { 100, 470, 1000, 4700, 82000, 100000 })
            {
                var misses = ResistorCode.NearMisses(v, 3, rng);
                Assert.That(misses, Has.Count.GreaterThanOrEqualTo(2));
                Assert.That(misses, Is.Unique);
                Assert.That(misses, Has.No.Member(v));
                foreach (var m in misses)
                    Assert.DoesNotThrow(() => ResistorCode.Encode(m), m.ToString());
            }
        }
    }

    public sealed class CircuitGeneratorTests
    {
        [Test]
        public void SameSeedSameBoard()
        {
            var p = CircuitLevelPresets.Get(3, 42);
            var a = CircuitGenerator.Generate(p);
            var b = CircuitGenerator.Generate(p.Clone());
            Assert.That(Fingerprint(a), Is.EqualTo(Fingerprint(b)));
        }

        [Test]
        public void DifferentSeedsDiffer()
        {
            var a = CircuitGenerator.Generate(CircuitLevelPresets.Get(2, 1));
            var b = CircuitGenerator.Generate(CircuitLevelPresets.Get(2, 2));
            Assert.That(Fingerprint(a), Is.Not.EqualTo(Fingerprint(b)));
        }

        [Test]
        public void EveryPresetIsValidAcrossManySeeds([Range(0, CircuitLevelPresets.Count - 1)] int level)
        {
            var seeds = level >= 4 ? 25 : 60;
            for (var seed = 1; seed <= seeds; seed++)
            {
                var p = CircuitLevelPresets.Get(level, seed);
                var board = CircuitGenerator.Generate(p);
                var errors = CircuitValidator.Validate(board, p);
                Assert.That(errors, Is.Empty, "level " + level + " seed " + seed + ": " + string.Join("; ", errors));
            }
        }

        [Test]
        public void DensityGrowsWithLevel()
        {
            var counts = Enumerable.Range(0, CircuitLevelPresets.Count)
                .Select(l => CircuitGenerator.Generate(CircuitLevelPresets.Get(l, 7)).Parts.Count).ToArray();
            TestContext.WriteLine(string.Join(", ", counts));
            Assert.That(counts.Last(), Is.GreaterThan(counts.First() * 4));
            Assert.That(counts.Last(), Is.GreaterThanOrEqualTo(100));
        }

        [Test]
        public void RequestedFaultKindsArePlanted()
        {
            var p = CircuitLevelPresets.Get(5, 11);
            var board = CircuitGenerator.Generate(p);
            Assert.That(board.Faults.Count(f => f.Kind == CircuitFaultKind.TraceGap), Is.EqualTo(p.TraceGaps));
            Assert.That(board.Faults.Count(f => f.Kind == CircuitFaultKind.WrongResistor), Is.EqualTo(p.WrongResistors));
            Assert.That(board.Faults.Count(f => f.Kind == CircuitFaultKind.ReversedPolarity), Is.EqualTo(p.ReversedParts));
            Assert.That(board.Faults.Count(f => f.Kind == CircuitFaultKind.BurntCap), Is.EqualTo(p.BurntCaps));
            Assert.That(board.Faults.Count(f => f.Kind == CircuitFaultKind.ColdJoint), Is.EqualTo(p.ColdJoints));
            foreach (var f in board.Faults.Where(f => f.Kind == CircuitFaultKind.WrongResistor))
            {
                var part = board.Parts[f.PartId];
                Assert.That(f.FittedOhms, Is.Not.EqualTo(part.Ohms));
                Assert.That(f.Choices[f.CorrectChoice], Is.EqualTo(part.Ohms));
            }
        }

        [Test]
        public void EveryPartHasRefDesExceptVias()
        {
            var board = CircuitGenerator.Generate(CircuitLevelPresets.Get(4, 5));
            foreach (var part in board.Parts)
            {
                if (part.Kind == CircuitPartKind.Via)
                    continue;
                Assert.That(part.RefDes, Is.Not.Empty, part.Kind.ToString());
            }

            var refs = board.Parts.Where(p => p.Kind != CircuitPartKind.Via).Select(p => p.RefDes).ToList();
            Assert.That(refs, Is.Unique);
        }

        static string Fingerprint(CircuitBoardDef b)
        {
            var parts = string.Join("|", b.Parts.Select(p => p.Kind + "@" + p.Origin + "r" + p.Rotation + p.RefDes + p.Value));
            var traces = string.Join("|", b.Traces.Select(t => t.Net + ":" + string.Join(",", t.Path)));
            var faults = string.Join("|", b.Faults.Select(f => f.Kind + "/" + f.PartId + "/" + f.TraceIndex + "/" + f.Step));
            return parts + "#" + traces + "#" + faults;
        }
    }

    public sealed class CircuitSessionTests
    {
        static CircuitBoardDef Board() => CircuitGenerator.Generate(CircuitLevelPresets.Get(3, 9));

        [Test]
        public void FixingEveryFaultLightsTheBoard()
        {
            var board = Board();
            var session = new CircuitRepairSession(board);
            Assert.That(session.PowerOn().AllLit, Is.False);
            foreach (var f in board.Faults)
            {
                var pick = f.Kind == CircuitFaultKind.TraceGap
                    ? new CircuitPick { Kind = CircuitPickKind.TraceGap, FaultId = f.Id, PartId = -1 }
                    : new CircuitPick { Kind = CircuitPickKind.Part, PartId = f.PartId, FaultId = -1 };
                var outcome = session.Pick(pick, out var found);
                Assert.That(found, Is.SameAs(f));
                if (outcome == CircuitPickOutcome.NeedsChoice)
                {
                    var wrong = (f.CorrectChoice + 1) % f.Choices.Count;
                    Assert.That(session.Choose(f.Id, wrong), Is.False);
                    Assert.That(session.Choose(f.Id, f.CorrectChoice), Is.True);
                }
                else
                {
                    Assert.That(outcome, Is.EqualTo(CircuitPickOutcome.Fixed));
                }
            }

            Assert.That(session.AllFixed, Is.True);
            Assert.That(session.PowerOn().AllLit, Is.True);
            Assert.That(session.Mistakes, Is.EqualTo(board.Faults.Count(f => f.NeedsChoice)));
        }

        [Test]
        public void HealthyPartIsAMistake()
        {
            var board = Board();
            var session = new CircuitRepairSession(board);
            var healthy = board.Parts.First(p => p.Kind != CircuitPartKind.Via && board.FaultOnPart(p.Id) == null);
            Assert.That(session.Pick(new CircuitPick { Kind = CircuitPickKind.Part, PartId = healthy.Id, FaultId = -1 }, out _),
                Is.EqualTo(CircuitPickOutcome.Mistake));
            Assert.That(session.Mistakes, Is.EqualTo(1));
        }

        [Test]
        public void PickerFindsGapAndParts()
        {
            var board = Board();
            var gap = board.Faults.First(f => f.Kind == CircuitFaultKind.TraceGap);
            CircuitPicker.GapCenter(board, gap, out var gx, out var gy);
            var pick = CircuitPicker.Pick(board, gx + 0.1f, gy, 0.6f);
            Assert.That(pick.Kind, Is.EqualTo(CircuitPickKind.TraceGap));
            Assert.That(pick.FaultId, Is.EqualTo(gap.Id));

            var bulb = board.Parts.First(p => p.Kind == CircuitPartKind.Bulb);
            var partPick = CircuitPicker.Pick(board, bulb.Body.CenterX, bulb.Body.CenterY, 0.3f);
            Assert.That(partPick.PartId, Is.EqualTo(bulb.Id));
        }

        [Test]
        public void BurntCapShortsTheRails()
        {
            var board = CircuitGenerator.Generate(CircuitLevelPresets.Get(3, 4));
            var burnt = board.Faults.First(f => f.Kind == CircuitFaultKind.BurntCap);
            var result = CircuitSolver.Solve(board, new HashSet<int> { burnt.Id });
            Assert.That(result.Shorted, Is.True);
            Assert.That(result.ShortingParts, Does.Contain(burnt.PartId));
        }

        [Test]
        public void WrongResistorDimsItsLoad()
        {
            var board = CircuitGenerator.Generate(CircuitLevelPresets.Get(2, 4));
            var wrong = board.Faults.First(f => f.Kind == CircuitFaultKind.WrongResistor);
            var result = CircuitSolver.Solve(board, new HashSet<int> { wrong.Id });
            Assert.That(result.Loads.Values, Has.Some.EqualTo(LoadState.Dim));
            Assert.That(result.Shorted, Is.False);
        }
    }

    public sealed class CircuitWaveTests
    {
        static void FixOne(CircuitRepairSession session, CircuitFaultDef f)
        {
            if (f.NeedsChoice)
            {
                Assert.That(session.Choose(f.Id, f.CorrectChoice), Is.True);
                return;
            }

            session.Pick(f.Kind == CircuitFaultKind.TraceGap
                ? new CircuitPick { Kind = CircuitPickKind.TraceGap, FaultId = f.Id, PartId = -1 }
                : new CircuitPick { Kind = CircuitPickKind.Part, PartId = f.PartId, FaultId = -1 }, out _);
        }

        [Test]
        public void PlanIsDeterministicAndPartitionsFaults()
        {
            var board = CircuitGenerator.Generate(CircuitLevelPresets.Get(4, 5));
            var a = CircuitWavePlan.Build(board, 2, 2, 5);
            var b = CircuitWavePlan.Build(board, 2, 2, 5);
            Assert.That(a.Waves.Count, Is.EqualTo(2));
            Assert.That(a.Waves.SelectMany(w => w), Is.EqualTo(b.Waves.SelectMany(w => w)));
            Assert.That(a.Extras.Count, Is.EqualTo(board.Faults.Count - 4));
            Assert.That(a.Waves.All(w => w.Count >= 1 && w.Count <= 2));
            var all = a.Waves.SelectMany(w => w).Concat(a.Extras).OrderBy(i => i).ToList();
            Assert.That(all, Is.EqualTo(board.Faults.Select(f => f.Id).OrderBy(i => i).ToList()));
        }

        [Test]
        public void ZeroWaveSizeIsOff()
        {
            var board = CircuitGenerator.Generate(CircuitLevelPresets.Get(0, 1));
            var session = new CircuitRepairSession(board, CircuitWavePlan.Build(board, 0, 0, 1));
            Assert.That(session.WavesEnabled, Is.False);
            Assert.That(board.Faults.All(f => session.CanFix(f.Id)));
        }

        [Test]
        public void OffWaveFaultIsBlockedWithoutPenalty()
        {
            var board = CircuitGenerator.Generate(CircuitLevelPresets.Get(4, 5));
            var plan = CircuitWavePlan.Build(board, 2, 2, 5);
            var session = new CircuitRepairSession(board, plan);
            var blocked = board.Faults.First(f => !plan.Waves[0].Contains(f.Id));
            var pick = blocked.Kind == CircuitFaultKind.TraceGap
                ? new CircuitPick { Kind = CircuitPickKind.TraceGap, FaultId = blocked.Id, PartId = -1 }
                : new CircuitPick { Kind = CircuitPickKind.Part, PartId = blocked.PartId, FaultId = -1 };
            Assert.That(session.Pick(pick, out _), Is.EqualTo(CircuitPickOutcome.NotYet));
            Assert.That(session.Mistakes, Is.EqualTo(0));
            Assert.That(session.IsActive(blocked.Id), Is.True);
            Assert.That(session.Classify(blocked.Id), Is.EqualTo(CircuitGlowClass.Other));
            Assert.That(session.Classify(plan.Waves[0][0]), Is.EqualTo(CircuitGlowClass.Target));
        }

        [TestCase(2, 1)]
        [TestCase(3, 2)]
        [TestCase(4, 2)]
        [TestCase(5, 2)]
        public void WavesAdvanceThenFinalSweepThenLit(int level, int seed)
        {
            var board = CircuitGenerator.Generate(CircuitLevelPresets.Get(level, seed));
            CircuitLevelPresets.Waves(level, out var size, out var count);
            var plan = CircuitWavePlan.Build(board, size, count, seed);
            Assert.That(plan.Extras.Count, Is.GreaterThanOrEqualTo(1));
            var session = new CircuitRepairSession(board, plan);
            Assert.That(session.WaveCount, Is.GreaterThanOrEqualTo(2));
            for (var w = 0; w < plan.Waves.Count; w++)
            {
                Assert.That(session.WaveIndex, Is.EqualTo(w));
                foreach (var id in plan.Waves[w].ToList())
                    FixOne(session, board.Faults[id]);
                var last = w == plan.Waves.Count - 1;
                Assert.That(session.LastEvent, Is.EqualTo(last ? CircuitWaveEvent.FinalSweep : CircuitWaveEvent.WaveAdvanced));
            }

            Assert.That(session.InFinalSweep, Is.True);
            Assert.That(session.AllFixed, Is.False);
            foreach (var id in plan.Extras)
                FixOne(session, board.Faults[id]);
            Assert.That(session.AllFixed, Is.True);
            Assert.That(session.PowerOn().AllLit, Is.True);
            Assert.That(session.Mistakes, Is.EqualTo(0));
        }

        [Test]
        public void LabelsAreNonEmptyForEveryFault()
        {
            for (var level = 0; level < CircuitLevelPresets.Count; level++)
            {
                var board = CircuitGenerator.Generate(CircuitLevelPresets.Get(level, 3));
                foreach (var f in board.Faults)
                    Assert.That(CircuitFaultLabel.Text(board, f), Is.Not.Empty);
            }
        }
    }
}
