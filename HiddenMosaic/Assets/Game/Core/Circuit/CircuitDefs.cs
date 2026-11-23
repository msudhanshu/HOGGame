using System;
using System.Collections.Generic;

namespace Game.Core.Circuit
{
    public enum CircuitPartKind
    {
        Resistor,       // axial through-hole, colour bands
        SmdResistor,    // 0603 black chip with 3-digit code
        CapCeramic,     // tan SMD chip
        CapElectrolytic,// can, top view, polarised (pad 0 = +)
        Inductor,       // shielded SMD power inductor
        Diode,          // axial, pad 0 = anode, band at cathode
        Led,            // 5 mm dome, pad 0 = anode, flat at cathode
        Transistor,     // SOT-23
        Ic,             // SOIC (two rows) or QFP (four sides)
        Crystal,        // HC-49 can
        Bulb,           // miniature bulb in socket
        PowerJack,      // 2-pin terminal block, pad 0 = +, pad 1 = -
        Via,
        TestPoint
    }

    public enum LedColor
    {
        Red,
        Green,
        Yellow,
        Blue,
        White
    }

    public enum CircuitFaultKind
    {
        TraceGap,         // copper trace cut: solder a bridge
        ColdJoint,        // one pad never soldered: re-solder
        WrongResistor,    // bands don't match the silkscreen value: swap from tray
        ReversedPolarity, // diode / LED installed backwards: flip
        BurntCap          // blown electrolytic shorting the rails: replace from tray
    }

    [Serializable]
    public struct GridPoint : IEquatable<GridPoint>
    {
        public int X;
        public int Y;

        public GridPoint(int x, int y)
        {
            X = x;
            Y = y;
        }

        public bool Equals(GridPoint other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is GridPoint g && Equals(g);
        public override int GetHashCode() => X * 73856093 ^ Y * 19349663;
        public override string ToString() => "(" + X + "," + Y + ")";
        public static GridPoint operator +(GridPoint a, GridPoint b) => new GridPoint(a.X + b.X, a.Y + b.Y);
    }

    /// <summary>Axis-aligned rectangle in board units (1 unit = 1 grid pitch).</summary>
    public struct BoardRect
    {
        public float MinX, MinY, MaxX, MaxY;

        public BoardRect(float minX, float minY, float maxX, float maxY)
        {
            MinX = minX;
            MinY = minY;
            MaxX = maxX;
            MaxY = maxY;
        }

        public float CenterX => (MinX + MaxX) * 0.5f;
        public float CenterY => (MinY + MaxY) * 0.5f;
        public float Width => MaxX - MinX;
        public float Height => MaxY - MinY;

        public float DistanceTo(float x, float y)
        {
            var dx = Math.Max(Math.Max(MinX - x, 0f), x - MaxX);
            var dy = Math.Max(Math.Max(MinY - y, 0f), y - MaxY);
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }
    }

    public sealed class CircuitPadDef
    {
        public GridPoint At;
        /// <summary>Net id, or -1 when the pin is not connected.</summary>
        public int Net = -1;
    }

    public sealed class CircuitPartDef
    {
        public int Id;
        public CircuitPartKind Kind;
        public string RefDes;
        /// <summary>Silkscreen value printed next to the part (4.7k, 470uF, NX555...).</summary>
        public string Value = "";
        public GridPoint Origin;
        /// <summary>Quarter turns counter-clockwise (0..3).</summary>
        public int Rotation;
        /// <summary>IC: pins per side. Unused otherwise.</summary>
        public int PinsPerSide;
        /// <summary>IC: four-sided QFP instead of two-row SOIC.</summary>
        public bool Quad;
        /// <summary>Resistor value as printed on the board (what it should be).</summary>
        public long Ohms;
        /// <summary>Capacitor value in microfarads (electrolytic) as printed on the board.</summary>
        public long Microfarads;
        public LedColor Led;
        /// <summary>Part of the powered circuit (faults only live here).</summary>
        public bool Functional;
        public readonly List<CircuitPadDef> Pads = new List<CircuitPadDef>();
        public BoardRect Body;

        public bool IsLoad => Functional && (Kind == CircuitPartKind.Bulb || Kind == CircuitPartKind.Led);
        public bool IsPolarised => Kind == CircuitPartKind.Diode || Kind == CircuitPartKind.Led || Kind == CircuitPartKind.CapElectrolytic;
    }

    public sealed class CircuitTraceDef
    {
        public int Net;
        /// <summary>Every grid node along the trace, unit steps (4-neighbour).</summary>
        public readonly List<GridPoint> Path = new List<GridPoint>();
        /// <summary>Trace width in board units.</summary>
        public float Width = 0.3f;
    }

    public sealed class CircuitNetDef
    {
        public int Id;
        public string Name;
        public bool Functional;
    }

    public sealed class CircuitFaultDef
    {
        public int Id;
        public CircuitFaultKind Kind;
        /// <summary>Part with the fault (-1 for trace gaps).</summary>
        public int PartId = -1;
        /// <summary>Cold joint: the unsoldered pad.</summary>
        public int PadIndex = -1;
        /// <summary>Trace gap: trace index and the cut step (between Path[Step] and Path[Step+1]).</summary>
        public int TraceIndex = -1;
        public int Step = -1;
        /// <summary>Wrong resistor: ohms actually fitted (bands drawn from this).</summary>
        public long FittedOhms;
        /// <summary>Tray choices (ohms for resistors, microfarads for caps).</summary>
        public readonly List<long> Choices = new List<long>();
        public int CorrectChoice = -1;

        public bool NeedsChoice => Kind == CircuitFaultKind.WrongResistor || Kind == CircuitFaultKind.BurntCap;
    }

    public sealed class CircuitBoardDef
    {
        public int Seed;
        public int Width;
        public int Height;
        public string Title = "";
        public readonly List<CircuitPartDef> Parts = new List<CircuitPartDef>();
        public readonly List<CircuitTraceDef> Traces = new List<CircuitTraceDef>();
        public readonly List<CircuitNetDef> Nets = new List<CircuitNetDef>();
        public readonly List<CircuitFaultDef> Faults = new List<CircuitFaultDef>();
        public int PowerPartId = -1;
        public int VccNet = -1;
        public int GndNet = -1;

        public IEnumerable<CircuitPartDef> Loads
        {
            get
            {
                foreach (var p in Parts)
                    if (p.IsLoad)
                        yield return p;
            }
        }

        public CircuitFaultDef FaultOnPart(int partId)
        {
            foreach (var f in Faults)
                if (f.PartId == partId)
                    return f;
            return null;
        }

        public int NodeId(GridPoint p) => p.X + p.Y * Width;
        public bool Inside(GridPoint p) => p.X >= 0 && p.Y >= 0 && p.X < Width && p.Y < Height;
    }

    /// <summary>Pad layout and body shape of a part kind in its local frame (pad 0 at the origin).</summary>
    public sealed class CircuitFootprint
    {
        public GridPoint[] Pads;
        public BoardRect Body;
        /// <summary>Grid nodes the part blocks for routing (local, inclusive).</summary>
        public int OccMinX, OccMinY, OccMaxX, OccMaxY;

        public static CircuitFootprint For(CircuitPartKind kind, int pinsPerSide = 0, bool quad = false)
        {
            switch (kind)
            {
                case CircuitPartKind.Resistor:
                    return Two(4, new BoardRect(0.85f, -0.42f, 3.15f, 0.42f), 0, 0, 4, 0);
                case CircuitPartKind.Diode:
                    return Two(4, new BoardRect(1.0f, -0.38f, 3.0f, 0.38f), 0, 0, 4, 0);
                case CircuitPartKind.SmdResistor:
                case CircuitPartKind.CapCeramic:
                    return Two(2, new BoardRect(-0.35f, -0.42f, 2.35f, 0.42f), 0, 0, 2, 0);
                case CircuitPartKind.CapElectrolytic:
                    return Two(2, new BoardRect(-0.6f, -1.6f, 2.6f, 1.6f), -1, -1, 3, 1);
                case CircuitPartKind.Inductor:
                    return Two(2, new BoardRect(-0.45f, -1.45f, 2.45f, 1.45f), 0, -1, 2, 1);
                case CircuitPartKind.Led:
                    return Two(2, new BoardRect(-0.3f, -1.3f, 2.3f, 1.3f), 0, -1, 2, 1);
                case CircuitPartKind.Crystal:
                    return Two(3, new BoardRect(-0.85f, -0.72f, 3.85f, 0.72f), -1, 0, 4, 0);
                case CircuitPartKind.Bulb:
                    return Two(2, new BoardRect(-1.4f, -2.4f, 3.4f, 2.4f), -1, -2, 3, 2);
                case CircuitPartKind.PowerJack:
                    return Two(3, new BoardRect(-1.2f, -1.5f, 4.2f, 1.6f), -1, -1, 4, 1);
                case CircuitPartKind.Via:
                    return new CircuitFootprint { Pads = new[] { new GridPoint(0, 0) }, Body = new BoardRect(-0.32f, -0.32f, 0.32f, 0.32f) };
                case CircuitPartKind.TestPoint:
                    return new CircuitFootprint { Pads = new[] { new GridPoint(0, 0) }, Body = new BoardRect(-0.5f, -0.5f, 0.5f, 0.5f) };
                case CircuitPartKind.Transistor:
                    return new CircuitFootprint
                    {
                        Pads = new[] { new GridPoint(0, 0), new GridPoint(2, 0), new GridPoint(1, 2) },
                        Body = new BoardRect(-0.2f, 0.45f, 2.2f, 1.55f),
                        OccMinX = 0, OccMinY = 0, OccMaxX = 2, OccMaxY = 2
                    };
                case CircuitPartKind.Ic:
                    return quad ? Qfp(Math.Max(3, pinsPerSide)) : Soic(Math.Max(2, pinsPerSide));
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        static CircuitFootprint Two(int span, BoardRect body, int minX, int minY, int maxX, int maxY)
        {
            return new CircuitFootprint
            {
                Pads = new[] { new GridPoint(0, 0), new GridPoint(span, 0) },
                Body = body,
                OccMinX = minX,
                OccMinY = minY,
                OccMaxX = maxX,
                OccMaxY = maxY
            };
        }

        /// <summary>Pins 1..n along the bottom (left to right), n+1..2n along the top (right to left).</summary>
        static CircuitFootprint Soic(int n)
        {
            var pads = new GridPoint[n * 2];
            for (var i = 0; i < n; i++)
            {
                pads[i] = new GridPoint(i, 0);
                pads[n + i] = new GridPoint(n - 1 - i, 4);
            }

            return new CircuitFootprint
            {
                Pads = pads,
                Body = new BoardRect(-0.55f, 0.95f, n - 0.45f, 3.05f),
                OccMinX = 0, OccMinY = 0, OccMaxX = n - 1, OccMaxY = 4
            };
        }

        /// <summary>Counter-clockwise from bottom-left: bottom, right, top, left.</summary>
        static CircuitFootprint Qfp(int n)
        {
            var s = n + 1;
            var pads = new GridPoint[n * 4];
            for (var i = 0; i < n; i++)
            {
                pads[i] = new GridPoint(i + 1, 0);
                pads[n + i] = new GridPoint(s, i + 1);
                pads[2 * n + i] = new GridPoint(s - 1 - i, s);
                pads[3 * n + i] = new GridPoint(0, s - 1 - i);
            }

            return new CircuitFootprint
            {
                Pads = pads,
                Body = new BoardRect(0.85f, 0.85f, s - 0.85f, s - 0.85f),
                OccMinX = 0, OccMinY = 0, OccMaxX = s, OccMaxY = s
            };
        }

        public static GridPoint Rotate(GridPoint p, int rotation)
        {
            switch (((rotation % 4) + 4) % 4)
            {
                case 1: return new GridPoint(-p.Y, p.X);
                case 2: return new GridPoint(-p.X, -p.Y);
                case 3: return new GridPoint(p.Y, -p.X);
                default: return p;
            }
        }

        public static void Rotate(float x, float y, int rotation, out float rx, out float ry)
        {
            switch (((rotation % 4) + 4) % 4)
            {
                case 1: rx = -y; ry = x; break;
                case 2: rx = -x; ry = -y; break;
                case 3: rx = y; ry = -x; break;
                default: rx = x; ry = y; break;
            }
        }

        public static BoardRect RotateRect(BoardRect r, int rotation, GridPoint origin)
        {
            Rotate(r.MinX, r.MinY, rotation, out var ax, out var ay);
            Rotate(r.MaxX, r.MaxY, rotation, out var bx, out var by);
            return new BoardRect(Math.Min(ax, bx) + origin.X, Math.Min(ay, by) + origin.Y,
                Math.Max(ax, bx) + origin.X, Math.Max(ay, by) + origin.Y);
        }

        /// <summary>Occupied node rectangle on the board for a part at origin/rotation (inclusive).</summary>
        public void OccupiedRect(GridPoint origin, int rotation, out int minX, out int minY, out int maxX, out int maxY)
        {
            var a = Rotate(new GridPoint(OccMinX, OccMinY), rotation);
            var b = Rotate(new GridPoint(OccMaxX, OccMaxY), rotation);
            minX = Math.Min(a.X, b.X) + origin.X;
            minY = Math.Min(a.Y, b.Y) + origin.Y;
            maxX = Math.Max(a.X, b.X) + origin.X;
            maxY = Math.Max(a.Y, b.Y) + origin.Y;
        }
    }
}
