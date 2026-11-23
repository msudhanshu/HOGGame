using System.Collections.Generic;

namespace Game.Core.Circuit
{
    /// <summary>Structural + gameplay checks for a generated board. Empty list = valid.</summary>
    public static class CircuitValidator
    {
        public static List<string> Validate(CircuitBoardDef board, CircuitGenParams expected = null)
        {
            var errors = new List<string>();
            var w = board.Width;
            var h = board.Height;
            var body = new int[w * h];
            var net = new int[w * h];

            foreach (var part in board.Parts)
            {
                var fp = CircuitFootprint.For(part.Kind, part.PinsPerSide, part.Quad);
                fp.OccupiedRect(part.Origin, part.Rotation, out var minX, out var minY, out var maxX, out var maxY);
                if (minX < 0 || minY < 0 || maxX >= w || maxY >= h)
                {
                    errors.Add(part.RefDes + " outside board");
                    continue;
                }

                for (var y = minY; y <= maxY; y++)
                    for (var x = minX; x <= maxX; x++)
                    {
                        var i = x + y * w;
                        if (body[i] != 0)
                            errors.Add("Overlap " + part.RefDes + " / part " + (body[i] - 1) + " at " + x + "," + y);
                        body[i] = part.Id + 1;
                    }

                foreach (var pad in part.Pads)
                {
                    var i = board.NodeId(pad.At);
                    var tag = pad.Net + 2; // -1 (NC) -> 1
                    if (net[i] != 0 && net[i] != tag)
                        errors.Add("Pad clash at " + pad.At);
                    net[i] = tag;
                }
            }

            for (var ti = 0; ti < board.Traces.Count; ti++)
            {
                var t = board.Traces[ti];
                for (var s = 0; s < t.Path.Count; s++)
                {
                    var p = t.Path[s];
                    if (!board.Inside(p))
                    {
                        errors.Add("Trace " + ti + " leaves board");
                        break;
                    }

                    if (s > 0)
                    {
                        var q = t.Path[s - 1];
                        if (System.Math.Abs(p.X - q.X) + System.Math.Abs(p.Y - q.Y) != 1)
                            errors.Add("Trace " + ti + " not unit steps at " + s);
                    }

                    var i = board.NodeId(p);
                    var tag = t.Net + 2;
                    if (net[i] != 0 && net[i] != tag)
                        errors.Add("Net short: trace " + ti + " (net " + t.Net + ") crosses another net at " + p);
                    net[i] = tag;
                }
            }

            var clean = CircuitSolver.Solve(board, null);
            if (!clean.AllLit)
                errors.Add("Repaired board does not light every load");

            var all = new HashSet<int>();
            foreach (var f in board.Faults)
                all.Add(f.Id);
            if (all.Count > 0 && CircuitSolver.Solve(board, all).AllLit)
                errors.Add("Broken board already lights every load");

            foreach (var f in board.Faults)
            {
                if (CircuitSolver.Solve(board, new HashSet<int> { f.Id }).AllLit)
                    errors.Add("Fault " + f.Id + " (" + f.Kind + ") does not matter on its own");
                if (f.NeedsChoice && (f.CorrectChoice < 0 || f.CorrectChoice >= f.Choices.Count))
                    errors.Add("Fault " + f.Id + " has no correct tray choice");
            }

            if (expected != null && board.Faults.Count != expected.FaultCount)
                errors.Add("Expected " + expected.FaultCount + " faults, got " + board.Faults.Count);

            return errors;
        }
    }
}
