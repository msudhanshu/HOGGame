using System;
using System.Collections.Generic;

namespace Game.Core.Circuit
{
    /// <summary>
    /// Seeded board generator. Builds the powered circuit first (jack, branches of series parts ending in
    /// a bulb or LED, rail caps), routes it, then fills free space with decorative ICs / passives / buses,
    /// and finally plants faults on the powered paths only - each one alone must keep the board dark.
    /// Same params + seed = same board.
    /// </summary>
    public static class CircuitGenerator
    {
        public const int MaxAttempts = 40;

        public static CircuitBoardDef Generate(CircuitGenParams p)
        {
            if (p == null)
                throw new ArgumentNullException(nameof(p));
            for (var attempt = 0; attempt < MaxAttempts; attempt++)
            {
                var board = new Builder(p, attempt).Build();
                if (board != null)
                    return board;
            }

            throw new InvalidOperationException("Could not generate a valid circuit for seed " + p.Seed +
                                                " (board too small for the requested parts/faults?).");
        }

        sealed class Builder
        {
            static readonly long[] CapValues = { 10, 22, 47, 100, 220, 470, 1000 };
            static readonly string[] CeramicValues = { "100n", "10n", "1u", "22p", "4.7n", "470n" };
            static readonly string[] SmdCodes = { "103", "472", "101", "222", "473", "100", "331", "104" };
            static readonly string[] InductorValues = { "10uH", "4R7", "22uH", "100", "2R2" };
            static readonly string[] SoicNames = { "NX555", "NX7414", "NX358", "NX2003", "NX324", "NX4017", "NX595" };
            static readonly string[] QfpNames = { "NX32F1", "NX328P", "NX8266", "NX2040", "NX4810" };
            static readonly string[] CrystalValues = { "16.000", "8.000", "12.000", "32.768", "25.000" };
            static readonly string[] TransistorValues = { "NX3904", "NX3906", "NX8050" };

            readonly CircuitGenParams _p;
            readonly Random _rng;
            readonly CircuitBoardDef _board;
            readonly CircuitRouter _router;
            readonly int _w;
            readonly int _h;
            readonly List<CircuitPartDef> _ics = new List<CircuitPartDef>();
            readonly List<CircuitPartDef> _railCaps = new List<CircuitPartDef>();

            public Builder(CircuitGenParams p, int attempt)
            {
                _p = p;
                _w = Math.Max(16, p.Width);
                _h = Math.Max(20, p.Height);
                _rng = new Random(unchecked(p.Seed * 7919 + attempt * 104729 + 17));
                _board = new CircuitBoardDef { Seed = p.Seed, Width = _w, Height = _h };
                _router = new CircuitRouter(_w, _h);
            }

            public CircuitBoardDef Build()
            {
                BlockCorners();
                var vcc = NewNet("VCC", true);
                var gnd = NewNet("GND", true);
                _board.VccNet = vcc;
                _board.GndNet = gnd;

                var jack = TryPlace(CircuitPartKind.PowerJack, 3, 5, _w - 8, Math.Max(6, Math.Min(9, _h / 5)), new[] { 0 }, 1, 80);
                if (jack == null)
                    return null;
                jack.Functional = true;
                jack.Value = "5V";
                _router.SetPadNet(jack, 0, vcc);
                _router.SetPadNet(jack, 1, gnd);
                _board.PowerPartId = jack.Id;

                if (!BuildBranches(vcc, gnd))
                    return null;
                if (!PlaceRailCaps(vcc, gnd, jack))
                    return null;
                if (!RouteFunctional())
                    return null;

                AddDecor();
                AddTestPoints(vcc, gnd);
                AssignRefDes();
                _board.Title = "NX-" + _rng.Next(100, 999) + " REV " + (char)('A' + _rng.Next(0, 6));

                if (!PlantFaults())
                    return null;

                var clean = CircuitSolver.Solve(_board, null);
                if (!clean.AllLit)
                    return null;
                var broken = CircuitSolver.Solve(_board, AllFaultIds());
                if (broken.AllLit)
                    return null;
                return _board;
            }

            // ---------------- functional circuit ----------------

            readonly List<List<CircuitPartDef>> _chains = new List<List<CircuitPartDef>>();

            bool BuildBranches(int vcc, int gnd)
            {
                var branches = Math.Max(1, _p.Branches);
                var extras = new List<CircuitPartKind>[branches];
                for (var b = 0; b < branches; b++)
                {
                    extras[b] = new List<CircuitPartKind>();
                    var n = _rng.Next(Math.Max(0, _p.ExtraSeriesMin), Math.Max(_p.ExtraSeriesMin, _p.ExtraSeriesMax) + 1);
                    for (var i = 0; i < n; i++)
                    {
                        var r = _rng.Next(3);
                        extras[b].Add(r == 0 ? CircuitPartKind.Resistor : r == 1 ? CircuitPartKind.Diode : CircuitPartKind.Inductor);
                    }
                }

                // Guarantee enough candidates for the requested part faults.
                var resistors = branches;
                var polar = branches - 1;
                foreach (var list in extras)
                    foreach (var k in list)
                    {
                        if (k == CircuitPartKind.Resistor) resistors++;
                        if (k == CircuitPartKind.Diode) polar++;
                    }

                for (var i = 0; resistors < _p.WrongResistors; i++, resistors++)
                    extras[i % branches].Add(CircuitPartKind.Resistor);
                for (var i = 0; polar < _p.ReversedParts; i++, polar++)
                    extras[i % branches].Add(CircuitPartKind.Diode);

                var bottom = Math.Min(_h / 5, 9) + 3;
                var top = _h - 3;
                var bandH = Math.Max(4, (top - bottom) / branches);
                for (var b = 0; b < branches; b++)
                {
                    var chainKinds = new List<CircuitPartKind> { CircuitPartKind.Resistor };
                    foreach (var k in extras[b])
                        chainKinds.Insert(_rng.Next(chainKinds.Count + 1), k);
                    chainKinds.Add(b == 0 ? CircuitPartKind.Bulb : CircuitPartKind.Led);

                    var y0 = bottom + b * bandH;
                    var y1 = Math.Min(top, y0 + bandH - 1);
                    var chain = new List<CircuitPartDef>();
                    var slotW = Math.Max(3, (_w - 6) / chainKinds.Count);
                    for (var i = 0; i < chainKinds.Count; i++)
                    {
                        var kind = chainKinds[i];
                        var x0 = 3 + i * slotW;
                        var part = TryPlace(kind, x0, y0, x0 + slotW - 1, y1, AllRotations, 1, 60)
                                   ?? TryPlace(kind, 3, y0, _w - 4, y1, AllRotations, 1, 120)
                                   ?? TryPlace(kind, 3, bottom, _w - 4, top, AllRotations, 1, 200);
                        if (part == null)
                            return false;
                        part.Functional = true;
                        DescribeFunctional(part);
                        chain.Add(part);
                    }

                    _router.SetPadNet(chain[0], 0, vcc);
                    for (var i = 0; i + 1 < chain.Count; i++)
                    {
                        var net = NewNet("N" + _board.Nets.Count, true);
                        _router.SetPadNet(chain[i], 1, net);
                        _router.SetPadNet(chain[i + 1], 0, net);
                    }

                    _router.SetPadNet(chain[chain.Count - 1], 1, gnd);
                    _chains.Add(chain);
                }

                return true;
            }

            bool PlaceRailCaps(int vcc, int gnd, CircuitPartDef jack)
            {
                var count = Math.Max(_p.DecouplingCaps, _p.BurntCaps);
                for (var i = 0; i < count; i++)
                {
                    var cx = jack.Origin.X;
                    var cy = jack.Origin.Y;
                    var cap = (i == 0 ? TryPlace(CircuitPartKind.CapElectrolytic, cx - 8, cy, cx + 10, cy + 10, AllRotations, 1, 80) : null)
                              ?? TryPlace(CircuitPartKind.CapElectrolytic, 3, 3, _w - 4, _h - 4, AllRotations, 1, 200);
                    if (cap == null)
                        return false;
                    cap.Functional = true;
                    cap.Microfarads = CapValues[_rng.Next(CapValues.Length)];
                    cap.Value = cap.Microfarads + "uF";
                    _router.SetPadNet(cap, 0, vcc);
                    _router.SetPadNet(cap, 1, gnd);
                    _railCaps.Add(cap);
                }

                return true;
            }

            void DescribeFunctional(CircuitPartDef part)
            {
                switch (part.Kind)
                {
                    case CircuitPartKind.Resistor:
                        part.Ohms = ResistorCode.RandomE12(_rng, 100, 100_000);
                        part.Value = ResistorCode.Format(part.Ohms);
                        break;
                    case CircuitPartKind.Diode:
                        part.Value = _rng.Next(2) == 0 ? "1N4148" : "1N4007";
                        break;
                    case CircuitPartKind.Inductor:
                        part.Value = InductorValues[_rng.Next(InductorValues.Length)];
                        break;
                    case CircuitPartKind.Led:
                        part.Led = (LedColor)_rng.Next(5);
                        break;
                    case CircuitPartKind.Bulb:
                        part.Value = "5V";
                        break;
                }
            }

            bool RouteFunctional()
            {
                // Two-pin inner nets first (short, local), then the rails as trees.
                for (var net = 2; net < _board.Nets.Count; net++)
                    if (!RouteNet(net, 0.32f))
                        return false;
                return RouteNet(_board.VccNet, 0.44f) && RouteNet(_board.GndNet, 0.44f);
            }

            /// <summary>Connects every pad of the net into one tree. False if any pad cannot be reached.</summary>
            bool RouteNet(int net, float width)
            {
                var pads = new List<GridPoint>();
                foreach (var part in _board.Parts)
                    foreach (var pad in part.Pads)
                        if (pad.Net == net)
                            pads.Add(pad.At);
                if (pads.Count < 2)
                    return true;

                var tree = new HashSet<int> { _router.Id(pads[0].X, pads[0].Y) };
                pads.RemoveAt(0);
                while (pads.Count > 0)
                {
                    var best = 0;
                    var bestD = int.MaxValue;
                    for (var i = 0; i < pads.Count; i++)
                    {
                        var d = NearestDistance(pads[i], tree);
                        if (d < bestD)
                        {
                            bestD = d;
                            best = i;
                        }
                    }

                    var start = pads[best];
                    pads.RemoveAt(best);
                    var startId = _router.Id(start.X, start.Y);
                    if (tree.Contains(startId))
                        continue;
                    var path = _router.Route(start, tree, net);
                    if (path == null)
                        return false;
                    AddTrace(net, path, width);
                    foreach (var p in path)
                        tree.Add(_router.Id(p.X, p.Y));
                }

                return true;
            }

            int NearestDistance(GridPoint p, HashSet<int> nodes)
            {
                var best = int.MaxValue;
                foreach (var n in nodes)
                {
                    var d = Math.Abs(n % _w - p.X) + Math.Abs(n / _w - p.Y);
                    if (d < best)
                        best = d;
                }

                return best;
            }

            void AddTrace(int net, List<GridPoint> path, float width)
            {
                var t = new CircuitTraceDef { Net = net, Width = width };
                t.Path.AddRange(path);
                _board.Traces.Add(t);
                _router.MarkPath(path, net);
            }

            // ---------------- decor ----------------

            void AddDecor()
            {
                for (var i = 0; i < _p.Ics; i++)
                {
                    var quad = _w >= 26 && _rng.NextDouble() < 0.4;
                    var pins = quad ? 5 + _rng.Next(4) : (_rng.Next(3) == 0 ? 4 : 7 + _rng.Next(2));
                    var ic = TryPlace(CircuitPartKind.Ic, 3, 3, _w - 4, _h - 4, quad ? new[] { 0 } : AllRotations, 2, 120, pins, quad);
                    if (ic == null)
                        continue;
                    ic.Value = quad ? QfpNames[_rng.Next(QfpNames.Length)] : SoicNames[_rng.Next(SoicNames.Length)];
                    _ics.Add(ic);
                }

                foreach (var ic in _ics)
                    for (var k = 0; k < _p.PassivesPerIc; k++)
                        AddIcPassive(ic);

                for (var i = 0; i + 1 < _ics.Count; i++)
                    for (var k = 0; k < _p.BusLinesPerIc; k++)
                        ConnectPins(_ics[i], _ics[i + 1]);

                for (var i = 0; i < _p.Crystals && _ics.Count > 0; i++)
                    AddCrystal(_ics[_rng.Next(_ics.Count)]);

                for (var i = 0; i < _p.Transistors; i++)
                    AddTransistor();

                for (var i = 0; i < _p.SmdFill; i++)
                    AddLoosePassive();

                for (var i = 0; i < _p.StitchVias; i++)
                    TryPlace(CircuitPartKind.Via, 2, 2, _w - 3, _h - 3, new[] { 0 }, 1, 30);
            }

            void AddIcPassive(CircuitPartDef ic)
            {
                var pin = FreePin(ic);
                if (pin < 0)
                    return;
                var at = ic.Pads[pin].At;
                var kind = _rng.Next(2) == 0 ? CircuitPartKind.SmdResistor : CircuitPartKind.CapCeramic;
                var part = TryPlace(kind, at.X - 6, at.Y - 6, at.X + 6, at.Y + 6, AllRotations, 1, 40);
                if (part == null)
                    return;
                part.Value = kind == CircuitPartKind.SmdResistor ? SmdCodes[_rng.Next(SmdCodes.Length)] : CeramicValues[_rng.Next(CeramicValues.Length)];
                if (!Link(ic, pin, part, 0))
                {
                    RemoveLast(part);
                    return;
                }

                AddViaTail(part, 1);
            }

            void AddLoosePassive()
            {
                var kind = _rng.Next(2) == 0 ? CircuitPartKind.SmdResistor : CircuitPartKind.CapCeramic;
                var part = TryPlace(kind, 3, 3, _w - 4, _h - 4, AllRotations, 1, 40);
                if (part == null)
                    return;
                part.Value = kind == CircuitPartKind.SmdResistor ? SmdCodes[_rng.Next(SmdCodes.Length)] : CeramicValues[_rng.Next(CeramicValues.Length)];
                AddViaTail(part, 0);
                AddViaTail(part, 1);
            }

            void AddCrystal(CircuitPartDef ic)
            {
                var a = FreePin(ic);
                if (a < 0)
                    return;
                var at = ic.Pads[a].At;
                var y = TryPlace(CircuitPartKind.Crystal, at.X - 8, at.Y - 8, at.X + 8, at.Y + 8, AllRotations, 1, 60);
                if (y == null)
                    return;
                y.Value = CrystalValues[_rng.Next(CrystalValues.Length)];
                if (!Link(ic, a, y, 0))
                {
                    RemoveLast(y);
                    return;
                }

                var b = FreePin(ic);
                if (b >= 0 && !Link(ic, b, y, 1))
                    _router.SetPadNet(ic, b, -1);
            }

            void AddTransistor()
            {
                var q = TryPlace(CircuitPartKind.Transistor, 3, 3, _w - 4, _h - 4, AllRotations, 1, 40);
                if (q == null)
                    return;
                q.Value = TransistorValues[_rng.Next(TransistorValues.Length)];
                for (var i = 0; i < q.Pads.Count; i++)
                {
                    if (_ics.Count > 0 && _rng.Next(3) == 0)
                    {
                        var ic = _ics[_rng.Next(_ics.Count)];
                        var pin = FreePin(ic);
                        if (pin >= 0 && Link(q, i, ic, pin))
                            continue;
                        if (pin >= 0)
                            _router.SetPadNet(ic, pin, -1);
                    }

                    AddViaTail(q, i);
                }
            }

            void ConnectPins(CircuitPartDef a, CircuitPartDef b)
            {
                var pa = FreePin(a);
                var pb = FreePin(b);
                if (pa < 0 || pb < 0)
                    return;
                if (!Link(a, pa, b, pb))
                {
                    _router.SetPadNet(a, pa, -1);
                    _router.SetPadNet(b, pb, -1);
                }
            }

            /// <summary>New decor net between two pads; routes it. On failure the pads are left as no-connect.</summary>
            bool Link(CircuitPartDef a, int padA, CircuitPartDef b, int padB)
            {
                var net = NewNet("N" + _board.Nets.Count, false);
                _router.SetPadNet(a, padA, net);
                _router.SetPadNet(b, padB, net);
                var start = a.Pads[padA].At;
                var goal = b.Pads[padB].At;
                var path = _router.Route(start, new HashSet<int> { _router.Id(goal.X, goal.Y) }, net, 40000);
                if (path == null)
                {
                    _router.SetPadNet(a, padA, -1);
                    _router.SetPadNet(b, padB, -1);
                    return false;
                }

                AddTrace(net, path, 0.22f);
                return true;
            }

            void AddViaTail(CircuitPartDef part, int pad)
            {
                var at = part.Pads[pad].At;
                var via = TryPlace(CircuitPartKind.Via, at.X - 4, at.Y - 4, at.X + 4, at.Y + 4, new[] { 0 }, 1, 25);
                if (via == null)
                    return;
                if (!Link(part, pad, via, 0))
                    RemoveLast(via);
            }

            int FreePin(CircuitPartDef part)
            {
                var start = _rng.Next(part.Pads.Count);
                for (var i = 0; i < part.Pads.Count; i++)
                {
                    var idx = (start + i) % part.Pads.Count;
                    if (part.Pads[idx].Net < 0)
                        return idx;
                }

                return -1;
            }

            void AddTestPoints(int vcc, int gnd)
            {
                for (var i = 0; i < _p.TestPoints; i++)
                {
                    var tp = TryPlace(CircuitPartKind.TestPoint, 3, 3, _w - 4, _h - 4, new[] { 0 }, 1, 40);
                    if (tp == null)
                        continue;
                    var net = _rng.Next(2) == 0 ? vcc : gnd;
                    tp.Value = net == vcc ? "+5V" : "GND";
                    _router.SetPadNet(tp, 0, net);
                    var goals = new HashSet<int>();
                    for (var n = 0; n < _router.Net.Length; n++)
                        if (_router.Net[n] == net + 1 && n != _router.Id(tp.Pads[0].At.X, tp.Pads[0].At.Y))
                            goals.Add(n);
                    var path = _router.Route(tp.Pads[0].At, goals, net, 40000);
                    if (path == null)
                    {
                        RemoveLast(tp);
                        continue;
                    }

                    AddTrace(net, path, 0.3f);
                }
            }

            // ---------------- faults ----------------

            bool PlantFaults()
            {
                var plan = new List<CircuitFaultKind>();
                for (var i = 0; i < _p.BurntCaps; i++) plan.Add(CircuitFaultKind.BurntCap);
                for (var i = 0; i < _p.WrongResistors; i++) plan.Add(CircuitFaultKind.WrongResistor);
                for (var i = 0; i < _p.ReversedParts; i++) plan.Add(CircuitFaultKind.ReversedPolarity);
                for (var i = 0; i < _p.ColdJoints; i++) plan.Add(CircuitFaultKind.ColdJoint);
                for (var i = 0; i < _p.TraceGaps; i++) plan.Add(CircuitFaultKind.TraceGap);

                var usedParts = new HashSet<int>();
                var usedTraces = new HashSet<int>();
                foreach (var kind in plan)
                {
                    var fault = PickFault(kind, usedParts, usedTraces);
                    if (fault == null)
                        return false;
                    fault.Id = _board.Faults.Count;
                    _board.Faults.Add(fault);
                    if (fault.PartId >= 0)
                        usedParts.Add(fault.PartId);
                    if (fault.TraceIndex >= 0)
                        usedTraces.Add(fault.TraceIndex);
                }

                return true;
            }

            CircuitFaultDef PickFault(CircuitFaultKind kind, HashSet<int> usedParts, HashSet<int> usedTraces)
            {
                var candidates = new List<CircuitFaultDef>();
                if (kind == CircuitFaultKind.TraceGap)
                {
                    var padNodes = new HashSet<int>();
                    foreach (var part in _board.Parts)
                        foreach (var pad in part.Pads)
                            padNodes.Add(_router.Id(pad.At.X, pad.At.Y));
                    for (var ti = 0; ti < _board.Traces.Count; ti++)
                    {
                        var t = _board.Traces[ti];
                        if (!_board.Nets[t.Net].Functional || usedTraces.Contains(ti) || t.Path.Count < 4)
                            continue;
                        for (var s = 1; s + 2 < t.Path.Count; s++)
                        {
                            var a = _router.Id(t.Path[s].X, t.Path[s].Y);
                            var b = _router.Id(t.Path[s + 1].X, t.Path[s + 1].Y);
                            if (_router.Body[a] != 0 || _router.Body[b] != 0 || padNodes.Contains(a) || padNodes.Contains(b))
                                continue;
                            candidates.Add(new CircuitFaultDef { Kind = kind, TraceIndex = ti, Step = s });
                        }
                    }
                }
                else
                {
                    foreach (var part in _board.Parts)
                    {
                        if (!part.Functional || usedParts.Contains(part.Id) || part.Id == _board.PowerPartId)
                            continue;
                        switch (kind)
                        {
                            case CircuitFaultKind.WrongResistor when part.Kind == CircuitPartKind.Resistor:
                            {
                                var f = new CircuitFaultDef { Kind = kind, PartId = part.Id };
                                var misses = ResistorCode.NearMisses(part.Ohms, 3, _rng);
                                if (misses.Count < 2)
                                    break;
                                f.FittedOhms = misses[0];
                                f.Choices.Add(part.Ohms);
                                f.Choices.AddRange(misses);
                                ResistorCode.Shuffle(f.Choices, _rng);
                                f.CorrectChoice = f.Choices.IndexOf(part.Ohms);
                                candidates.Add(f);
                                break;
                            }
                            case CircuitFaultKind.ReversedPolarity when part.Kind == CircuitPartKind.Diode || part.Kind == CircuitPartKind.Led:
                                candidates.Add(new CircuitFaultDef { Kind = kind, PartId = part.Id });
                                break;
                            case CircuitFaultKind.BurntCap when part.Kind == CircuitPartKind.CapElectrolytic:
                            {
                                var f = new CircuitFaultDef { Kind = kind, PartId = part.Id };
                                f.Choices.Add(part.Microfarads);
                                var pool = new List<long>(CapValues);
                                pool.Remove(part.Microfarads);
                                ResistorCode.Shuffle(pool, _rng);
                                f.Choices.Add(pool[0]);
                                f.Choices.Add(pool[1]);
                                ResistorCode.Shuffle(f.Choices, _rng);
                                f.CorrectChoice = f.Choices.IndexOf(part.Microfarads);
                                candidates.Add(f);
                                break;
                            }
                            // Only parts whose solder joints are visible from above (axial leads).
                            case CircuitFaultKind.ColdJoint when part.Kind == CircuitPartKind.Resistor || part.Kind == CircuitPartKind.Diode:
                                candidates.Add(new CircuitFaultDef { Kind = kind, PartId = part.Id, PadIndex = _rng.Next(part.Pads.Count) });
                                break;
                        }
                    }
                }

                ResistorCode.Shuffle(candidates, _rng);
                var tried = 0;
                foreach (var c in candidates)
                {
                    if (++tried > 60)
                        break;
                    // Each fault on its own must break the board, so fixing everything else never wins early.
                    c.Id = _board.Faults.Count;
                    _board.Faults.Add(c);
                    var alone = CircuitSolver.Solve(_board, new HashSet<int> { c.Id });
                    _board.Faults.RemoveAt(_board.Faults.Count - 1);
                    if (!alone.AllLit)
                        return c;
                }

                return null;
            }

            HashSet<int> AllFaultIds()
            {
                var set = new HashSet<int>();
                foreach (var f in _board.Faults)
                    set.Add(f.Id);
                return set;
            }

            // ---------------- helpers ----------------

            static readonly int[] AllRotations = { 0, 1, 2, 3 };

            int NewNet(string name, bool functional)
            {
                var id = _board.Nets.Count;
                _board.Nets.Add(new CircuitNetDef { Id = id, Name = name, Functional = functional });
                return id;
            }

            void BlockCorners()
            {
                // Bottom strip carries the board title.
                for (var y = 0; y < 2; y++)
                    for (var x = 0; x < _w; x++)
                        _router.Net[_router.Id(x, y)] = CircuitRouter.NoConnect;
                // Mounting holes live in the corners.
                for (var y = 0; y < 5; y++)
                    for (var x = 0; x < 5; x++)
                    {
                        _router.Net[_router.Id(x, y)] = CircuitRouter.NoConnect;
                        _router.Net[_router.Id(_w - 1 - x, y)] = CircuitRouter.NoConnect;
                        _router.Net[_router.Id(x, _h - 1 - y)] = CircuitRouter.NoConnect;
                        _router.Net[_router.Id(_w - 1 - x, _h - 1 - y)] = CircuitRouter.NoConnect;
                    }
            }

            CircuitPartDef TryPlace(CircuitPartKind kind, int xMin, int yMin, int xMax, int yMax, int[] rotations, int margin,
                int tries = 40, int pins = 0, bool quad = false)
            {
                var fp = CircuitFootprint.For(kind, pins, quad);
                xMin = Math.Max(1, xMin);
                yMin = Math.Max(1, yMin);
                xMax = Math.Min(_w - 2, Math.Max(xMin, xMax));
                yMax = Math.Min(_h - 2, Math.Max(yMin, yMax));
                for (var t = 0; t < tries; t++)
                {
                    var origin = new GridPoint(_rng.Next(xMin, xMax + 1), _rng.Next(yMin, yMax + 1));
                    var rot = rotations[_rng.Next(rotations.Length)];
                    fp.OccupiedRect(origin, rot, out var minX, out var minY, out var maxX, out var maxY);
                    if (!_router.IsAreaFree(minX, minY, maxX, maxY, margin, 1))
                        continue;

                    var part = new CircuitPartDef
                    {
                        Id = _board.Parts.Count,
                        Kind = kind,
                        Origin = origin,
                        Rotation = rot,
                        PinsPerSide = pins,
                        Quad = quad,
                        Body = CircuitFootprint.RotateRect(fp.Body, rot, origin)
                    };
                    foreach (var pad in fp.Pads)
                        part.Pads.Add(new CircuitPadDef { At = origin + CircuitFootprint.Rotate(pad, rot) });
                    _board.Parts.Add(part);
                    _router.MarkPart(part, fp);
                    return part;
                }

                return null;
            }

            /// <summary>Undo the most recent placement (only valid for the last part, before any of its traces).</summary>
            void RemoveLast(CircuitPartDef part)
            {
                if (_board.Parts.Count == 0 || _board.Parts[_board.Parts.Count - 1] != part)
                    throw new InvalidOperationException("RemoveLast called out of order.");
                _router.UnmarkPart(part, CircuitFootprint.For(part.Kind, part.PinsPerSide, part.Quad));
                _board.Parts.RemoveAt(_board.Parts.Count - 1);
            }

            void AssignRefDes()
            {
                // Real boards number parts roughly in reading order (top-left first).
                var order = new List<CircuitPartDef>(_board.Parts);
                order.Sort((a, b) =>
                {
                    var ya = -(a.Origin.Y / 6);
                    var yb = -(b.Origin.Y / 6);
                    return ya != yb ? ya.CompareTo(yb) : a.Origin.X.CompareTo(b.Origin.X);
                });
                var counters = new Dictionary<string, int>();
                foreach (var part in order)
                {
                    var prefix = Prefix(part.Kind);
                    if (prefix == null)
                    {
                        part.RefDes = "";
                        continue;
                    }

                    counters.TryGetValue(prefix, out var n);
                    counters[prefix] = ++n;
                    part.RefDes = prefix + n;
                }
            }

            static string Prefix(CircuitPartKind kind)
            {
                switch (kind)
                {
                    case CircuitPartKind.Resistor:
                    case CircuitPartKind.SmdResistor: return "R";
                    case CircuitPartKind.CapCeramic:
                    case CircuitPartKind.CapElectrolytic: return "C";
                    case CircuitPartKind.Inductor: return "L";
                    case CircuitPartKind.Diode: return "D";
                    case CircuitPartKind.Led: return "LED";
                    case CircuitPartKind.Transistor: return "Q";
                    case CircuitPartKind.Ic: return "U";
                    case CircuitPartKind.Crystal: return "Y";
                    case CircuitPartKind.Bulb: return "LP";
                    case CircuitPartKind.PowerJack: return "J";
                    case CircuitPartKind.TestPoint: return "TP";
                    default: return null;
                }
            }
        }
    }
}
