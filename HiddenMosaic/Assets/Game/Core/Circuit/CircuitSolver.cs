using System.Collections.Generic;

namespace Game.Core.Circuit
{
    public enum LoadState
    {
        Off,
        /// <summary>Current flows but through a wrong resistor: flickers, does not count.</summary>
        Dim,
        Lit
    }

    public sealed class CircuitSolveResult
    {
        public bool Shorted;
        public readonly Dictionary<int, LoadState> Loads = new Dictionary<int, LoadState>();
        /// <summary>BFS depth from + for every node with voltage on it (-1 = dead). Drives the glow animation.</summary>
        public int[] Depth;
        /// <summary>Burnt caps currently shorting the rails (for sparks).</summary>
        public readonly List<int> ShortingParts = new List<int>();

        public bool AllLit
        {
            get
            {
                if (Shorted || Loads.Count == 0)
                    return false;
                foreach (var kv in Loads)
                    if (kv.Value != LoadState.Lit)
                        return false;
                return true;
            }
        }

        public int LitCount
        {
            get
            {
                var n = 0;
                foreach (var kv in Loads)
                    if (kv.Value == LoadState.Lit)
                        n++;
                return n;
            }
        }
    }

    /// <summary>
    /// DC reachability model of the board (no Ohm's law): resistors, inductors and bulbs conduct both ways,
    /// diodes/LEDs anode to cathode, healthy caps block, burnt caps short. A load lights when + reaches its
    /// input and its output reaches -, without the search passing through the opposite rail.
    /// </summary>
    public static class CircuitSolver
    {
        struct Edge
        {
            public int To;
            public int Part; // -1 = copper
        }

        public static CircuitSolveResult Solve(CircuitBoardDef board, ICollection<int> activeFaults)
        {
            var result = new CircuitSolveResult();
            var nodeCount = board.Width * board.Height;
            var power = board.Parts[board.PowerPartId];
            var plus = board.NodeId(power.Pads[0].At);
            var minus = board.NodeId(power.Pads[1].At);

            var gapped = new HashSet<long>();
            var coldParts = new HashSet<int>();
            var reversed = new HashSet<int>();
            var burnt = new HashSet<int>();
            var wrong = new HashSet<int>();
            if (activeFaults != null)
            {
                foreach (var f in board.Faults)
                {
                    if (!activeFaults.Contains(f.Id))
                        continue;
                    switch (f.Kind)
                    {
                        case CircuitFaultKind.TraceGap: gapped.Add(((long)f.TraceIndex << 32) | (uint)f.Step); break;
                        case CircuitFaultKind.ColdJoint: coldParts.Add(f.PartId); break;
                        case CircuitFaultKind.ReversedPolarity: reversed.Add(f.PartId); break;
                        case CircuitFaultKind.BurntCap: burnt.Add(f.PartId); break;
                        case CircuitFaultKind.WrongResistor: wrong.Add(f.PartId); break;
                    }
                }
            }

            // Net of each node so searches can stop at the opposite rail.
            var netOf = new int[nodeCount];
            for (var i = 0; i < nodeCount; i++)
                netOf[i] = -1;
            foreach (var part in board.Parts)
                foreach (var pad in part.Pads)
                    if (pad.Net >= 0)
                        netOf[board.NodeId(pad.At)] = pad.Net;
            foreach (var t in board.Traces)
                foreach (var p in t.Path)
                    netOf[board.NodeId(p)] = t.Net;

            // Short check: copper + burnt caps only.
            var uf = new int[nodeCount];
            for (var i = 0; i < nodeCount; i++)
                uf[i] = i;
            for (var ti = 0; ti < board.Traces.Count; ti++)
            {
                var path = board.Traces[ti].Path;
                for (var s = 0; s + 1 < path.Count; s++)
                    if (!gapped.Contains(((long)ti << 32) | (uint)s))
                        Union(uf, board.NodeId(path[s]), board.NodeId(path[s + 1]));
            }

            foreach (var id in burnt)
            {
                var part = board.Parts[id];
                if (coldParts.Contains(id))
                    continue;
                Union(uf, board.NodeId(part.Pads[0].At), board.NodeId(part.Pads[1].At));
                result.ShortingParts.Add(id);
            }

            if (Find(uf, plus) == Find(uf, minus))
            {
                result.Shorted = true;
                result.Depth = new int[nodeCount];
                for (var i = 0; i < nodeCount; i++)
                    result.Depth[i] = -1;
                foreach (var load in board.Loads)
                    result.Loads[load.Id] = LoadState.Off;
                return result;
            }

            result.ShortingParts.Clear();

            // Pass A: wrong resistors conduct (current flows, wrong amount). Pass B: they don't.
            var fwdA = Build(board, gapped, coldParts, reversed, wrong, true, nodeCount, out var revA);
            var fwdB = Build(board, gapped, coldParts, reversed, wrong, false, nodeCount, out var revB);

            var vcc = board.VccNet;
            var gnd = board.GndNet;
            var reachA = Bfs(fwdA, plus, netOf, gnd, nodeCount);
            var backA = Bfs(revA, minus, netOf, vcc, nodeCount);
            var reachB = Bfs(fwdB, plus, netOf, gnd, nodeCount);
            var backB = Bfs(revB, minus, netOf, vcc, nodeCount);
            result.Depth = reachA;

            foreach (var load in board.Loads)
            {
                var lit = LoadConducts(board, load, reachB, backB, coldParts, reversed);
                var dim = !lit && LoadConducts(board, load, reachA, backA, coldParts, reversed);
                result.Loads[load.Id] = lit ? LoadState.Lit : dim ? LoadState.Dim : LoadState.Off;
            }

            return result;
        }

        static bool LoadConducts(CircuitBoardDef board, CircuitPartDef load, int[] reach, int[] back,
            HashSet<int> cold, HashSet<int> reversed)
        {
            if (cold.Contains(load.Id))
                return false;
            var a = board.NodeId(load.Pads[0].At);
            var b = board.NodeId(load.Pads[1].At);
            if (load.Kind == CircuitPartKind.Led)
            {
                if (reversed.Contains(load.Id))
                    (a, b) = (b, a);
                return reach[a] >= 0 && back[b] >= 0;
            }

            return (reach[a] >= 0 && back[b] >= 0) || (reach[b] >= 0 && back[a] >= 0);
        }

        static List<Edge>[] Build(CircuitBoardDef board, HashSet<long> gapped, HashSet<int> cold, HashSet<int> reversed,
            HashSet<int> wrong, bool wrongConducts, int nodeCount, out List<Edge>[] rev)
        {
            var fwd = new List<Edge>[nodeCount];
            rev = new List<Edge>[nodeCount];
            for (var ti = 0; ti < board.Traces.Count; ti++)
            {
                var path = board.Traces[ti].Path;
                for (var s = 0; s + 1 < path.Count; s++)
                {
                    if (gapped.Contains(((long)ti << 32) | (uint)s))
                        continue;
                    var a = board.NodeId(path[s]);
                    var b = board.NodeId(path[s + 1]);
                    Add(fwd, rev, a, b, -1);
                    Add(fwd, rev, b, a, -1);
                }
            }

            foreach (var part in board.Parts)
            {
                if (part.Pads.Count < 2 || cold.Contains(part.Id))
                    continue;
                var a = board.NodeId(part.Pads[0].At);
                var b = board.NodeId(part.Pads[1].At);
                switch (part.Kind)
                {
                    case CircuitPartKind.Resistor:
                    case CircuitPartKind.SmdResistor:
                        if (!wrongConducts && wrong.Contains(part.Id))
                            break;
                        Add(fwd, rev, a, b, part.Id);
                        Add(fwd, rev, b, a, part.Id);
                        break;
                    case CircuitPartKind.Inductor:
                    case CircuitPartKind.Bulb:
                        Add(fwd, rev, a, b, part.Id);
                        Add(fwd, rev, b, a, part.Id);
                        break;
                    case CircuitPartKind.Diode:
                    case CircuitPartKind.Led:
                        if (reversed.Contains(part.Id))
                            Add(fwd, rev, b, a, part.Id);
                        else
                            Add(fwd, rev, a, b, part.Id);
                        break;
                }
            }

            return fwd;
        }

        static void Add(List<Edge>[] fwd, List<Edge>[] rev, int a, int b, int part)
        {
            (fwd[a] ??= new List<Edge>(4)).Add(new Edge { To = b, Part = part });
            (rev[b] ??= new List<Edge>(4)).Add(new Edge { To = a, Part = part });
        }

        /// <summary>BFS depth from start; nodes on <paramref name="stopNet"/> are reached but not expanded.</summary>
        static int[] Bfs(List<Edge>[] graph, int start, int[] netOf, int stopNet, int nodeCount)
        {
            var depth = new int[nodeCount];
            for (var i = 0; i < nodeCount; i++)
                depth[i] = -1;
            var queue = new Queue<int>();
            depth[start] = 0;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var n = queue.Dequeue();
                if (n != start && stopNet >= 0 && netOf[n] == stopNet)
                    continue;
                var edges = graph[n];
                if (edges == null)
                    continue;
                foreach (var e in edges)
                {
                    if (depth[e.To] >= 0)
                        continue;
                    depth[e.To] = depth[n] + 1;
                    queue.Enqueue(e.To);
                }
            }

            return depth;
        }

        static int Find(int[] uf, int x)
        {
            while (uf[x] != x)
            {
                uf[x] = uf[uf[x]];
                x = uf[x];
            }

            return x;
        }

        static void Union(int[] uf, int a, int b)
        {
            a = Find(uf, a);
            b = Find(uf, b);
            if (a != b)
                uf[a] = b;
        }
    }
}
