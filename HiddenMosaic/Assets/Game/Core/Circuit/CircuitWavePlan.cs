using System;
using System.Collections.Generic;

namespace Game.Core.Circuit
{
    /// <summary>
    /// Splits a board's faults into listed target waves plus a few unlisted extras that only become
    /// fixable in the final sweep. Pure data, seeded, so the same board always gives the same plan.
    /// </summary>
    public sealed class CircuitWavePlan
    {
        public readonly List<List<int>> Waves = new List<List<int>>();
        public readonly List<int> Extras = new List<int>();

        public bool Enabled => Waves.Count > 0;

        public static CircuitWavePlan Off => new CircuitWavePlan();

        /// <summary>
        /// Targets = waveSize * waveCount (capped so at least one fault stays unlisted when possible);
        /// every other fault on the board becomes an unlisted extra. waveSize or waveCount &lt;= 0 returns a
        /// disabled plan (free-for-all).
        /// </summary>
        public static CircuitWavePlan Build(CircuitBoardDef board, int waveSize, int waveCount, int seed)
        {
            var plan = new CircuitWavePlan();
            if (board == null || waveSize <= 0 || waveCount <= 0 || board.Faults.Count < 2)
                return plan;

            var ids = new List<int>();
            foreach (var f in board.Faults)
                ids.Add(f.Id);
            var rng = new Random(seed * 7919 + 13);
            for (var i = ids.Count - 1; i > 0; i--)
            {
                var j = rng.Next(i + 1);
                (ids[i], ids[j]) = (ids[j], ids[i]);
            }

            var targets = Math.Min(waveSize * waveCount, ids.Count);
            var extraCount = ids.Count - targets;
            for (var i = 0; i < extraCount; i++)
                plan.Extras.Add(ids[i]);
            for (var i = extraCount; i < ids.Count; i += waveSize)
            {
                var wave = new List<int>();
                for (var k = i; k < Math.Min(i + waveSize, ids.Count); k++)
                    wave.Add(ids[k]);
                plan.Waves.Add(wave);
            }

            return plan;
        }
    }

    /// <summary>Short chip text naming a fault without giving away where it is.</summary>
    public static class CircuitFaultLabel
    {
        public static string Text(CircuitBoardDef board, CircuitFaultDef fault)
        {
            if (fault.Kind == CircuitFaultKind.TraceGap)
            {
                CircuitPicker.GapCenter(board, fault, out var x, out var y);
                var near = "board";
                var best = float.MaxValue;
                foreach (var p in board.Parts)
                {
                    if (p.Kind == CircuitPartKind.Via || string.IsNullOrEmpty(p.RefDes))
                        continue;
                    var d = p.Body.DistanceTo(x, y);
                    if (d < best)
                    {
                        best = d;
                        near = p.RefDes;
                    }
                }

                return "Broken trace near " + near;
            }

            var part = board.Parts[fault.PartId];
            switch (fault.Kind)
            {
                case CircuitFaultKind.WrongResistor: return part.RefDes + " wrong value";
                case CircuitFaultKind.ReversedPolarity: return part.RefDes + " fitted backwards";
                case CircuitFaultKind.BurntCap: return part.RefDes + " burnt";
                default: return part.RefDes + " cold joint";
            }
        }
    }
}
