using System;
using System.Collections.Generic;

namespace Game.Core.Circuit
{
    /// <summary>
    /// Grid occupancy + Manhattan A* router with a turn penalty (long straight runs, few bends, like a real
    /// board). Pads and traces own their node for one net; bodies block other nets but let their own pads'
    /// nets pass underneath at extra cost.
    /// </summary>
    public sealed class CircuitRouter
    {
        public const int NoConnect = int.MaxValue;
        const float TurnCost = 0.75f;
        const float BodyCost = 3f;
        const float HugCost = 0.25f;

        static readonly int[] Dx = { 1, 0, -1, 0 };
        static readonly int[] Dy = { 0, 1, 0, -1 };

        public readonly int Width;
        public readonly int Height;
        /// <summary>Part id + 1 whose body covers the node (0 = none).</summary>
        public readonly int[] Body;
        /// <summary>Net id + 1 owning the node (pads/traces), NoConnect for unused pins, 0 = free.</summary>
        public readonly int[] Net;

        /// <summary>Nets allowed under each part body (nets of that part's pads).</summary>
        readonly Dictionary<int, HashSet<int>> _bodyNets = new Dictionary<int, HashSet<int>>();

        float[] _g;
        int[] _from;
        bool[] _closed;
        readonly MinHeap _open = new MinHeap();

        public CircuitRouter(int width, int height)
        {
            Width = width;
            Height = height;
            Body = new int[width * height];
            Net = new int[width * height];
        }

        public int Id(int x, int y) => x + y * Width;
        public bool Inside(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

        public bool IsAreaFree(int minX, int minY, int maxX, int maxY, int margin, int edge)
        {
            if (minX - margin < edge || minY - margin < edge || maxX + margin > Width - 1 - edge || maxY + margin > Height - 1 - edge)
                return false;
            for (var y = minY - margin; y <= maxY + margin; y++)
                for (var x = minX - margin; x <= maxX + margin; x++)
                {
                    var i = Id(x, y);
                    if (Body[i] != 0 || Net[i] != 0)
                        return false;
                }

            return true;
        }

        public void MarkPart(CircuitPartDef part, CircuitFootprint fp)
        {
            fp.OccupiedRect(part.Origin, part.Rotation, out var minX, out var minY, out var maxX, out var maxY);
            for (var y = minY; y <= maxY; y++)
                for (var x = minX; x <= maxX; x++)
                    Body[Id(x, y)] = part.Id + 1;
            var nets = new HashSet<int>();
            foreach (var pad in part.Pads)
            {
                Net[Id(pad.At.X, pad.At.Y)] = pad.Net >= 0 ? pad.Net + 1 : NoConnect;
                if (pad.Net >= 0)
                    nets.Add(pad.Net);
            }

            _bodyNets[part.Id] = nets;
        }

        public void UnmarkPart(CircuitPartDef part, CircuitFootprint fp)
        {
            fp.OccupiedRect(part.Origin, part.Rotation, out var minX, out var minY, out var maxX, out var maxY);
            for (var y = minY; y <= maxY; y++)
                for (var x = minX; x <= maxX; x++)
                {
                    var i = Id(x, y);
                    if (Body[i] == part.Id + 1)
                        Body[i] = 0;
                }

            foreach (var pad in part.Pads)
                Net[Id(pad.At.X, pad.At.Y)] = 0;
            _bodyNets.Remove(part.Id);
        }

        /// <summary>Re-tag a pad after its net is assigned (pads are placed before nets exist).</summary>
        public void SetPadNet(CircuitPartDef part, int padIndex, int net)
        {
            var pad = part.Pads[padIndex];
            pad.Net = net;
            Net[Id(pad.At.X, pad.At.Y)] = net >= 0 ? net + 1 : NoConnect;
            if (!_bodyNets.TryGetValue(part.Id, out var set))
                _bodyNets[part.Id] = set = new HashSet<int>();
            if (net >= 0)
                set.Add(net);
        }

        /// <summary>
        /// Route from <paramref name="start"/> to any node in <paramref name="goals"/> for <paramref name="net"/>.
        /// Returns the node path (start first) or null. Does not mark anything.
        /// </summary>
        public List<GridPoint> Route(GridPoint start, HashSet<int> goals, int net, int maxExpand = 200000)
        {
            var n = Width * Height;
            var states = n * 5;
            if (_g == null || _g.Length != states)
            {
                _g = new float[states];
                _from = new int[states];
                _closed = new bool[states];
            }

            for (var i = 0; i < states; i++)
            {
                _g[i] = float.MaxValue;
                _closed[i] = false;
                _from[i] = -1;
            }

            // Heuristic target: nearest goal by Manhattan from start (admissible enough for a min over set).
            var goalList = new List<int>(goals);
            _open.Clear();
            var startId = Id(start.X, start.Y);
            var s0 = startId * 5 + 4;
            _g[s0] = 0f;
            _open.Push(s0, H(start.X, start.Y, goalList));
            var expanded = 0;
            while (_open.Count > 0)
            {
                var s = _open.Pop();
                if (_closed[s])
                    continue;
                _closed[s] = true;
                var node = s / 5;
                var dir = s % 5;
                if (node != startId && goals.Contains(node))
                    return Rebuild(s);
                if (++expanded > maxExpand)
                    return null;

                var x = node % Width;
                var y = node / Width;
                for (var d = 0; d < 4; d++)
                {
                    var nx = x + Dx[d];
                    var ny = y + Dy[d];
                    if (!Inside(nx, ny))
                        continue;
                    var ni = Id(nx, ny);
                    if (!Passable(ni, net, goals))
                        continue;
                    var cost = 1f;
                    if (dir != 4 && dir != d)
                        cost += TurnCost;
                    if (Body[ni] != 0)
                        cost += BodyCost;
                    else if (Hugs(nx, ny, net))
                        cost += HugCost;
                    var ns = ni * 5 + d;
                    var g = _g[s] + cost;
                    if (g >= _g[ns])
                        continue;
                    _g[ns] = g;
                    _from[ns] = s;
                    _open.Push(ns, g + H(nx, ny, goalList));
                }
            }

            return null;
        }

        public void MarkPath(List<GridPoint> path, int net)
        {
            foreach (var p in path)
            {
                var i = Id(p.X, p.Y);
                if (Net[i] == 0)
                    Net[i] = net + 1;
            }
        }

        bool Passable(int i, int net, HashSet<int> goals)
        {
            if (goals.Contains(i))
                return true;
            var owner = Net[i];
            if (owner != 0 && owner != net + 1)
                return false;
            var body = Body[i];
            if (body != 0)
                return _bodyNets.TryGetValue(body - 1, out var nets) && nets.Contains(net);
            return true;
        }

        bool Hugs(int x, int y, int net)
        {
            for (var d = 0; d < 4; d++)
            {
                var nx = x + Dx[d];
                var ny = y + Dy[d];
                if (!Inside(nx, ny))
                    return true;
                var owner = Net[Id(nx, ny)];
                if (owner != 0 && owner != net + 1)
                    return true;
            }

            return false;
        }

        float H(int x, int y, List<int> goals)
        {
            var best = float.MaxValue;
            // Cap the scan for big trees; a lower bound of 0 stays admissible.
            var count = Math.Min(goals.Count, 64);
            for (var i = 0; i < count; i++)
            {
                var g = goals[i];
                var d = Math.Abs(g % Width - x) + Math.Abs(g / Width - y);
                if (d < best)
                    best = d;
            }

            return goals.Count > 64 ? 0f : best;
        }

        List<GridPoint> Rebuild(int s)
        {
            var path = new List<GridPoint>();
            while (s >= 0)
            {
                var node = s / 5;
                path.Add(new GridPoint(node % Width, node / Width));
                s = _from[s];
            }

            path.Reverse();
            return path;
        }

        sealed class MinHeap
        {
            readonly List<int> _items = new List<int>(1024);
            readonly List<float> _keys = new List<float>(1024);

            public int Count => _items.Count;

            public void Clear()
            {
                _items.Clear();
                _keys.Clear();
            }

            public void Push(int item, float key)
            {
                _items.Add(item);
                _keys.Add(key);
                var i = _items.Count - 1;
                while (i > 0)
                {
                    var p = (i - 1) >> 1;
                    if (_keys[p] <= _keys[i])
                        break;
                    Swap(i, p);
                    i = p;
                }
            }

            public int Pop()
            {
                var top = _items[0];
                var last = _items.Count - 1;
                _items[0] = _items[last];
                _keys[0] = _keys[last];
                _items.RemoveAt(last);
                _keys.RemoveAt(last);
                var i = 0;
                while (true)
                {
                    var l = i * 2 + 1;
                    if (l >= _items.Count)
                        break;
                    var r = l + 1;
                    var m = r < _items.Count && _keys[r] < _keys[l] ? r : l;
                    if (_keys[i] <= _keys[m])
                        break;
                    Swap(i, m);
                    i = m;
                }

                return top;
            }

            void Swap(int a, int b)
            {
                (_items[a], _items[b]) = (_items[b], _items[a]);
                (_keys[a], _keys[b]) = (_keys[b], _keys[a]);
            }
        }
    }
}
