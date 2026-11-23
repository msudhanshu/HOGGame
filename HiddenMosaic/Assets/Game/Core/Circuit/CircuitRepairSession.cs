using System;
using System.Collections.Generic;

namespace Game.Core.Circuit
{
    public enum CircuitPickKind
    {
        Nothing,
        Part,
        TraceGap
    }

    public struct CircuitPick
    {
        public CircuitPickKind Kind;
        public int PartId;
        public int FaultId;

        public static CircuitPick None => new CircuitPick { Kind = CircuitPickKind.Nothing, PartId = -1, FaultId = -1 };
    }

    public enum CircuitPickOutcome
    {
        /// <summary>Empty board / copper: no effect.</summary>
        Nothing,
        /// <summary>Healthy part tapped: costs a mistake.</summary>
        Mistake,
        /// <summary>Fault found; the player must pick a replacement from the tray.</summary>
        NeedsChoice,
        /// <summary>Fault fixed directly (solder / flip).</summary>
        Fixed,
        /// <summary>Tapped something already repaired.</summary>
        AlreadyFixed,
        /// <summary>A real fault, but not in the current wave: ignored, no penalty.</summary>
        NotYet
    }

    public enum CircuitWaveEvent
    {
        None,
        WaveAdvanced,
        FinalSweep
    }

    public enum CircuitGlowClass
    {
        None,
        Target,
        Other
    }

    /// <summary>Lens-centre picking in board units. Trace gaps win over bodies so a cut next to a part is reachable.</summary>
    public static class CircuitPicker
    {
        public static CircuitPick Pick(CircuitBoardDef board, float x, float y, float radius)
        {
            var best = CircuitPick.None;
            var bestD = float.MaxValue;
            foreach (var f in board.Faults)
            {
                if (f.Kind != CircuitFaultKind.TraceGap)
                    continue;
                GapCenter(board, f, out var gx, out var gy);
                var d = (float)Math.Sqrt((gx - x) * (gx - x) + (gy - y) * (gy - y));
                if (d <= radius && d < bestD)
                {
                    bestD = d;
                    best = new CircuitPick { Kind = CircuitPickKind.TraceGap, PartId = -1, FaultId = f.Id };
                }
            }

            if (best.Kind != CircuitPickKind.Nothing)
                return best;

            var bestArea = float.MaxValue;
            foreach (var part in board.Parts)
            {
                if (part.Kind == CircuitPartKind.Via)
                    continue;
                var d = part.Body.DistanceTo(x, y);
                if (d > radius)
                    continue;
                // Prefer the part under the centre; among those, the smallest (an SMD chip on top of a big IC area).
                var area = part.Body.Width * part.Body.Height;
                if (d < bestD - 0.01f || (Math.Abs(d - bestD) <= 0.01f && area < bestArea))
                {
                    bestD = d;
                    bestArea = area;
                    best = new CircuitPick { Kind = CircuitPickKind.Part, PartId = part.Id, FaultId = -1 };
                }
            }

            return best;
        }

        public static void GapCenter(CircuitBoardDef board, CircuitFaultDef gap, out float x, out float y)
        {
            var path = board.Traces[gap.TraceIndex].Path;
            var a = path[gap.Step];
            var b = path[gap.Step + 1];
            x = (a.X + b.X) * 0.5f;
            y = (a.Y + b.Y) * 0.5f;
        }
    }

    /// <summary>Repair state for one board: which faults are still active, mistakes, power tests.</summary>
    public sealed class CircuitRepairSession
    {
        readonly HashSet<int> _active = new HashSet<int>();

        readonly CircuitWavePlan _plan;
        int _wave;
        bool _sweep;

        public CircuitRepairSession(CircuitBoardDef board, CircuitWavePlan plan = null)
        {
            Board = board ?? throw new ArgumentNullException(nameof(board));
            _plan = plan != null && plan.Enabled ? plan : null;
            foreach (var f in board.Faults)
                _active.Add(f.Id);
        }

        public bool WavesEnabled => _plan != null;
        public int WaveIndex => _wave;
        public int WaveCount => _plan != null ? _plan.Waves.Count : 0;
        public bool InFinalSweep => _plan != null && _sweep;
        /// <summary>Set by the last Pick / Choose that fixed something; cleared on the next call.</summary>
        public CircuitWaveEvent LastEvent { get; private set; }
        public IReadOnlyList<int> CurrentTargets => _plan != null && !_sweep ? _plan.Waves[_wave] : (IReadOnlyList<int>)Array.Empty<int>();
        public IReadOnlyList<int> Extras => _plan != null ? _plan.Extras : (IReadOnlyList<int>)Array.Empty<int>();

        public bool CanFix(int faultId)
        {
            if (_plan == null || _sweep)
                return true;
            return _plan.Waves[_wave].Contains(faultId);
        }

        /// <summary>Blue for a current-wave target, amber for any other still-broken fault, none otherwise.</summary>
        public CircuitGlowClass Classify(int faultId)
        {
            if (!_active.Contains(faultId))
                return CircuitGlowClass.None;
            if (_plan != null && !_sweep && _plan.Waves[_wave].Contains(faultId))
                return CircuitGlowClass.Target;
            return _plan == null ? CircuitGlowClass.Target : CircuitGlowClass.Other;
        }

        void AfterFix()
        {
            if (_plan == null || _sweep)
                return;
            foreach (var id in _plan.Waves[_wave])
                if (_active.Contains(id))
                    return;
            if (_wave + 1 < _plan.Waves.Count)
            {
                _wave++;
                LastEvent = CircuitWaveEvent.WaveAdvanced;
                return;
            }

            _sweep = true;
            if (_active.Count > 0)
                LastEvent = CircuitWaveEvent.FinalSweep;
        }

        public CircuitBoardDef Board { get; }
        public int Mistakes { get; private set; }
        public int PowerTests { get; private set; }
        public ICollection<int> ActiveFaults => _active;
        public int FixedCount => Board.Faults.Count - _active.Count;
        public int FaultCount => Board.Faults.Count;
        public bool AllFixed => _active.Count == 0;

        public bool IsActive(int faultId) => _active.Contains(faultId);

        /// <summary>Fault the pick refers to (gap, or the fault on the picked part), or null.</summary>
        public CircuitFaultDef FaultFor(CircuitPick pick)
        {
            switch (pick.Kind)
            {
                case CircuitPickKind.TraceGap: return Board.Faults[pick.FaultId];
                case CircuitPickKind.Part: return Board.FaultOnPart(pick.PartId);
                default: return null;
            }
        }

        public CircuitPickOutcome Pick(CircuitPick pick, out CircuitFaultDef fault)
        {
            LastEvent = CircuitWaveEvent.None;
            fault = FaultFor(pick);
            if (pick.Kind == CircuitPickKind.Nothing)
                return CircuitPickOutcome.Nothing;
            if (fault == null)
            {
                Mistakes++;
                return CircuitPickOutcome.Mistake;
            }

            if (!_active.Contains(fault.Id))
                return CircuitPickOutcome.AlreadyFixed;
            if (!CanFix(fault.Id))
                return CircuitPickOutcome.NotYet;
            if (fault.NeedsChoice)
                return CircuitPickOutcome.NeedsChoice;
            _active.Remove(fault.Id);
            AfterFix();
            return CircuitPickOutcome.Fixed;
        }

        /// <summary>Tray pick for a resistor / cap swap. Wrong pick = mistake, fault stays.</summary>
        public bool Choose(int faultId, int choiceIndex)
        {
            LastEvent = CircuitWaveEvent.None;
            if (!_active.Contains(faultId))
                return true;
            if (!CanFix(faultId))
                return false;
            var fault = Board.Faults[faultId];
            if (choiceIndex != fault.CorrectChoice)
            {
                Mistakes++;
                return false;
            }

            _active.Remove(faultId);
            AfterFix();
            return true;
        }

        public CircuitSolveResult PowerOn()
        {
            PowerTests++;
            return CircuitSolver.Solve(Board, _active);
        }
    }
}
