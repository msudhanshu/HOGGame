using System.Collections.Generic;
using Game.Core.Circuit;
using UnityEngine;

namespace Game.Unity.Circuit
{
    /// <summary>
    /// Turns a <see cref="CircuitBoardDef"/> into one vertex-coloured mesh (board, copper, pads, silkscreen,
    /// parts) in board units under a scaled root. Redraw after every repair; the board is small enough
    /// (tens of thousands of verts at most) that a full rebuild is cheaper than bookkeeping.
    /// </summary>
    public sealed class CircuitBoardRenderer : MonoBehaviour
    {
        /// <summary>World units per grid node.</summary>
        public const float Cell = 0.1f;

        CircuitBoardDef _board;
        CircuitPalette _pal;
        MeshFilter _filter;
        MeshRenderer _renderer;
        Mesh _mesh;
        readonly CircuitMesh _m = new CircuitMesh();
        HashSet<int> _active = new HashSet<int>();
        readonly HashSet<int> _gapTraces = new HashSet<int>();

        public CircuitBoardDef Board => _board;
        public CircuitPalette Palette => _pal;

        public static CircuitBoardRenderer Create(Transform parent, CircuitBoardDef board, CircuitPalette palette, Material material)
        {
            var go = new GameObject("CircuitBoard");
            go.transform.SetParent(parent, false);
            var r = go.AddComponent<CircuitBoardRenderer>();
            r.Init(board, palette, material);
            return r;
        }

        void Init(CircuitBoardDef board, CircuitPalette palette, Material material)
        {
            _board = board;
            _pal = palette ?? new CircuitPalette();
            transform.localScale = new Vector3(Cell, Cell, 1f);
            transform.localPosition = new Vector3(-(board.Width - 1) * 0.5f * Cell, -(board.Height - 1) * 0.5f * Cell, 0f);
            _filter = gameObject.AddComponent<MeshFilter>();
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = material;
            _renderer.sortingOrder = 0;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _mesh = new Mesh { name = "CircuitBoard" };
            _mesh.MarkDynamic();
            _filter.sharedMesh = _mesh;
        }

        void OnDestroy()
        {
            CircuitMesh.Release(_mesh);
        }

        public Vector3 BoardToWorld(float x, float y) => transform.TransformPoint(new Vector3(x, y, 0f));

        public Vector2 WorldToBoard(Vector3 world)
        {
            var local = transform.InverseTransformPoint(world);
            return new Vector2(local.x, local.y);
        }

        public float WorldToBoardLength(float worldLength) => worldLength / Cell;

        /// <summary>World-space rectangle covering the board including its edge.</summary>
        public Rect WorldRect
        {
            get
            {
                var a = BoardToWorld(-1.4f, -1.4f);
                var b = BoardToWorld(_board.Width + 0.4f, _board.Height + 0.4f);
                return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
            }
        }

        public void Redraw(ICollection<int> activeFaults)
        {
            _active = activeFaults != null ? new HashSet<int>(activeFaults) : new HashSet<int>();
            _gapTraces.Clear();
            foreach (var f in _board.Faults)
                if (f.Kind == CircuitFaultKind.TraceGap)
                    _gapTraces.Add(f.TraceIndex);

            _m.Clear();
            DrawBoard();
            DrawScorch();
            DrawTraces();
            DrawSilkscreen();
            foreach (var part in _board.Parts)
                DrawPart(part);
            DrawSolderBridges();
            _m.ToMesh(_mesh);
        }

        bool Active(CircuitFaultDef f) => f != null && _active.Contains(f.Id);

        // ------------------------------------------------------------------ board

        void DrawBoard()
        {
            var w = _board.Width;
            var h = _board.Height;
            _m.RoundRect(-1.4f, -1.4f, w + 0.4f, h + 0.4f, 1.8f, _pal.boardEdge, 6);
            _m.RoundRect(-1.15f, -1.15f, w + 0.15f, h + 0.15f, 1.6f, _pal.maskShade, 6);
            // Soft vertical sheen over the mask.
            var top = (Color32)_pal.mask;
            var bottom = (Color32)Color.Lerp(_pal.mask, _pal.maskShade, 0.55f);
            _m.RectGradient(-0.85f, -0.85f, w - 0.15f, h - 0.15f, bottom, top);

            foreach (var c in new[] { new Vector2(1.5f, 1.5f), new Vector2(w - 2.5f, 1.5f), new Vector2(1.5f, h - 2.5f), new Vector2(w - 2.5f, h - 2.5f) })
            {
                _m.Disc(c.x, c.y, 1.45f, _pal.silk);
                _m.Disc(c.x, c.y, 1.3f, _pal.tin);
                _m.Disc(c.x, c.y, 0.95f, _pal.tinHi, _pal.tin);
                _m.Disc(c.x, c.y, 0.75f, _pal.hole);
            }
        }

        void DrawScorch()
        {
            foreach (var f in _board.Faults)
            {
                if (f.Kind != CircuitFaultKind.BurntCap || !Active(f))
                    continue;
                var p = _board.Parts[f.PartId];
                var clear = new Color(_pal.scorch.r, _pal.scorch.g, _pal.scorch.b, 0f);
                _m.Ellipse(p.Body.CenterX + 0.3f, p.Body.CenterY - 0.2f, 2.9f, 2.5f, _pal.scorch, clear);
            }
        }

        // ------------------------------------------------------------------ copper

        void DrawTraces()
        {
            var pts = new List<Vector2>(64);
            for (var ti = 0; ti < _board.Traces.Count; ti++)
            {
                var t = _board.Traces[ti];
                CircuitFaultDef gap = null;
                if (_gapTraces.Contains(ti))
                    foreach (var f in _board.Faults)
                        if (f.Kind == CircuitFaultKind.TraceGap && f.TraceIndex == ti && Active(f))
                            gap = f;

                if (gap == null)
                {
                    TracePoints(t.Path, 0, t.Path.Count - 1, pts);
                    StrokeTrace(pts, t.Width);
                    continue;
                }

                // Cut: two runs with short stubs into the gap and bright copper at the torn ends.
                var a = t.Path[gap.Step];
                var b = t.Path[gap.Step + 1];
                var dir = new Vector2(b.X - a.X, b.Y - a.Y);
                TracePoints(t.Path, 0, gap.Step, pts);
                var endA = new Vector2(a.X, a.Y) + dir * 0.12f;
                pts.Add(endA);
                StrokeTrace(pts, t.Width);
                TracePoints(t.Path, gap.Step + 1, t.Path.Count - 1, pts);
                var endB = new Vector2(b.X, b.Y) - dir * 0.12f;
                pts.Insert(0, endB);
                StrokeTrace(pts, t.Width);
                var n = new Vector2(-dir.y, dir.x) * (t.Width * 0.5f);
                _m.Quad(endA - n, endA + n, endA + n + dir * 0.06f, endA - n + dir * 0.06f, _pal.copperBare);
                _m.Quad(endB - n - dir * 0.06f, endB + n - dir * 0.06f, endB + n, endB - n, _pal.copperBare);
            }

            // Vias are plated through the board; drawn with the copper so parts cover them.
            foreach (var part in _board.Parts)
            {
                if (part.Kind != CircuitPartKind.Via)
                    continue;
                var at = part.Pads[0].At;
                _m.Disc(at.X, at.Y, 0.34f, _pal.via);
                _m.Disc(at.X, at.Y, 0.14f, _pal.hole);
            }
        }

        void StrokeTrace(List<Vector2> pts, float width)
        {
            if (pts.Count < 2)
                return;
            _m.Polyline(pts, width, _pal.trace);
            _m.Polyline(pts, width * 0.45f, _pal.traceHi);
        }

        /// <summary>Corner points of path[from..to] with 45° chamfers, like a real router's output.</summary>
        static void TracePoints(List<GridPoint> path, int from, int to, List<Vector2> pts)
        {
            pts.Clear();
            if (to < from)
                return;
            pts.Add(new Vector2(path[from].X, path[from].Y));
            for (var i = from + 1; i < to; i++)
            {
                var prev = path[i - 1];
                var cur = path[i];
                var next = path[i + 1];
                var d0 = new Vector2(cur.X - prev.X, cur.Y - prev.Y);
                var d1 = new Vector2(next.X - cur.X, next.Y - cur.Y);
                if (d0 == d1)
                    continue;
                var c = new Vector2(cur.X, cur.Y);
                const float chamfer = 0.42f;
                pts.Add(c - d0 * chamfer);
                pts.Add(c + d1 * chamfer);
            }

            pts.Add(new Vector2(path[to].X, path[to].Y));
        }

        void DrawSolderBridges()
        {
            foreach (var f in _board.Faults)
            {
                if (f.Kind != CircuitFaultKind.TraceGap || Active(f))
                    continue;
                CircuitPicker.GapCenter(_board, f, out var x, out var y);
                var path = _board.Traces[f.TraceIndex].Path;
                var horizontal = path[f.Step].Y == path[f.Step + 1].Y;
                var w = _board.Traces[f.TraceIndex].Width;
                var rx = horizontal ? 0.62f : w * 0.95f;
                var ry = horizontal ? w * 0.95f : 0.62f;
                _m.Ellipse(x, y, rx, ry, _pal.tin, _pal.tin);
                _m.Ellipse(x - rx * 0.2f, y + ry * 0.25f, rx * 0.55f, ry * 0.45f, _pal.tinHi, _pal.tin);
            }
        }

        // ------------------------------------------------------------------ silkscreen

        void DrawSilkscreen()
        {
            Color32 silk = _pal.silk;
            const float line = 0.07f;
            foreach (var part in _board.Parts)
            {
                if (part.Kind == CircuitPartKind.Via)
                    continue;
                _m.SetFrame(part.Origin.X, part.Origin.Y, part.Rotation);
                var fp = CircuitFootprint.For(part.Kind, part.PinsPerSide, part.Quad);
                var b = fp.Body;
                switch (part.Kind)
                {
                    case CircuitPartKind.CapElectrolytic:
                        _m.Ring(1f, 0f, 1.78f, 1.78f + line, silk);
                        Plus(-0.75f, 1.55f, 0.32f, silk);
                        break;
                    case CircuitPartKind.Led:
                        _m.Ring(1f, 0f, 1.45f, 1.45f + line, silk, 29f, 331f);
                        _m.Line(2.3f, -0.74f, 2.3f, 0.74f, line, silk); // flat = cathode side
                        Plus(-0.85f, 1.25f, 0.3f, silk);
                        break;
                    case CircuitPartKind.Bulb:
                        _m.Ring(1f, 0f, 2.55f, 2.55f + line, silk);
                        break;
                    case CircuitPartKind.TestPoint:
                        _m.Ring(0f, 0f, 0.68f, 0.68f + line, silk);
                        break;
                    case CircuitPartKind.Diode:
                        Outline(b.MinX - 0.2f, b.MinY - 0.22f, b.MaxX + 0.2f, b.MaxY + 0.22f, line, silk);
                        _m.Rect(b.MaxX - 0.05f, b.MinY - 0.22f, b.MaxX + 0.2f, b.MaxY + 0.22f, silk); // cathode bar
                        break;
                    case CircuitPartKind.Ic:
                        Outline(b.MinX - 0.15f, b.MinY - 0.12f, b.MaxX + 0.15f, b.MaxY + 0.12f, line, silk);
                        if (part.Quad)
                            _m.Disc(b.MinX - 0.45f, b.MinY - 0.45f, 0.18f, silk);
                        else
                            _m.Ring(b.MinX - 0.15f, (b.MinY + b.MaxY) * 0.5f, 0.3f, 0.3f + line, silk, -90f, 90f);
                        break;
                    case CircuitPartKind.Resistor:
                    case CircuitPartKind.Crystal:
                    case CircuitPartKind.Inductor:
                    case CircuitPartKind.PowerJack:
                        Outline(b.MinX - 0.18f, b.MinY - 0.18f, b.MaxX + 0.18f, b.MaxY + 0.18f, line, silk);
                        break;
                }

                _m.ResetFrame();
                DrawLabels(part, silk);
            }

            _m.ResetFrame();
            CircuitStrokeFont.Draw(_m, _board.Title, 5.5f, -0.35f, 0.8f, silk);
        }

        void DrawLabels(CircuitPartDef part, Color32 silk)
        {
            // Clear the whole footprint (pads stick out past the body on axial parts).
            var ext = part.Body;
            foreach (var pad in part.Pads)
            {
                ext.MinX = Mathf.Min(ext.MinX, pad.At.X - 0.5f);
                ext.MaxX = Mathf.Max(ext.MaxX, pad.At.X + 0.5f);
                ext.MinY = Mathf.Min(ext.MinY, pad.At.Y - 0.5f);
                ext.MaxY = Mathf.Max(ext.MaxY, pad.At.Y + 0.5f);
            }

            var h = LabelHeight(part);
            var refDes = part.RefDes;
            var value = ValueLabel(part);
            var tall = ext.Height > ext.Width * 1.6f;
            if (tall)
            {
                // Vertical part: name on the left, value on the right, centred.
                var cy = ext.CenterY - h * 0.5f;
                if (!string.IsNullOrEmpty(refDes))
                    CircuitStrokeFont.Draw(_m, refDes, ext.MinX - 0.25f - CircuitStrokeFont.Width(refDes, h), cy, h, silk);
                if (!string.IsNullOrEmpty(value))
                    CircuitStrokeFont.Draw(_m, value, ext.MaxX + 0.25f, cy, h, silk);
            }
            else
            {
                var above = ext.MaxY + 0.25f;
                var below = ext.MinY - 0.25f - h;
                if (above + h > _board.Height - 0.4f)
                    above = below;
                if (below < 1.6f)
                    below = above + h + 0.2f;
                if (!string.IsNullOrEmpty(refDes))
                    CircuitStrokeFont.Draw(_m, refDes, ext.CenterX - CircuitStrokeFont.Width(refDes, h) * 0.5f, above, h, silk);
                if (!string.IsNullOrEmpty(value))
                    CircuitStrokeFont.Draw(_m, value, ext.CenterX - CircuitStrokeFont.Width(value, h) * 0.5f, below, h, silk);
            }

            if (part.Kind == CircuitPartKind.PowerJack)
            {
                var a = part.Pads[0].At;
                var b = part.Pads[1].At;
                PlusUpright(a.X, a.Y + 1.95f, 0.35f, silk);
                _m.Line(b.X - 0.35f, b.Y + 1.95f, b.X + 0.35f, b.Y + 1.95f, 0.1f, silk);
            }
        }

        static float LabelHeight(CircuitPartDef part)
        {
            switch (part.Kind)
            {
                case CircuitPartKind.Bulb:
                case CircuitPartKind.PowerJack:
                case CircuitPartKind.Ic:
                    return 0.7f;
                case CircuitPartKind.SmdResistor:
                case CircuitPartKind.CapCeramic:
                case CircuitPartKind.Transistor:
                case CircuitPartKind.TestPoint:
                    return 0.42f;
                default:
                    return 0.5f;
            }
        }

        /// <summary>Printed value: what the part SHOULD be. Comparing it with the fitted part is the puzzle.</summary>
        static string ValueLabel(CircuitPartDef part)
        {
            switch (part.Kind)
            {
                case CircuitPartKind.Resistor:
                case CircuitPartKind.CapElectrolytic:
                case CircuitPartKind.Diode:
                case CircuitPartKind.Inductor:
                case CircuitPartKind.Bulb:
                case CircuitPartKind.PowerJack:
                case CircuitPartKind.TestPoint:
                case CircuitPartKind.CapCeramic:
                    return part.Value;
                default:
                    return null;
            }
        }

        void Outline(float x0, float y0, float x1, float y1, float w, Color32 c)
        {
            _m.Rect(x0, y0, x1, y0 + w, c);
            _m.Rect(x0, y1 - w, x1, y1, c);
            _m.Rect(x0, y0, x0 + w, y1, c);
            _m.Rect(x1 - w, y0, x1, y1, c);
        }

        void Plus(float x, float y, float s, Color32 c)
        {
            _m.Line(x - s, y, x + s, y, 0.09f, c);
            _m.Line(x, y - s, x, y + s, 0.09f, c);
        }

        void PlusUpright(float x, float y, float s, Color32 c)
        {
            _m.ResetFrame();
            Plus(x, y, s, c);
        }

        // ------------------------------------------------------------------ parts

        void DrawPart(CircuitPartDef part)
        {
            var fault = _board.FaultOnPart(part.Id);
            var active = Active(fault);
            var flipped = active && fault.Kind == CircuitFaultKind.ReversedPolarity;
            var coldPad = active && fault.Kind == CircuitFaultKind.ColdJoint ? fault.PadIndex : -1;
            var burnt = active && fault.Kind == CircuitFaultKind.BurntCap;
            var ohms = active && fault.Kind == CircuitFaultKind.WrongResistor ? fault.FittedOhms : part.Ohms;

            // Pads stay where the board has them; the body may be fitted backwards.
            _m.SetFrame(part.Origin.X, part.Origin.Y, part.Rotation);
            DrawPads(part, coldPad);

            if (flipped && part.Pads.Count == 2)
            {
                var p1 = part.Pads[1].At;
                _m.SetFrame(p1.X, p1.Y, part.Rotation + 2);
            }

            switch (part.Kind)
            {
                case CircuitPartKind.Resistor: Resistor(ohms, coldPad); break;
                case CircuitPartKind.Diode: Diode(coldPad, flipped); break;
                case CircuitPartKind.SmdResistor: Chip(_pal.smdBody, part.Value, coldPad); break;
                case CircuitPartKind.CapCeramic: Chip(_pal.ceramicBody, null, coldPad); break;
                case CircuitPartKind.CapElectrolytic: Electrolytic(burnt); break;
                case CircuitPartKind.Inductor: Inductor(part.Value); break;
                case CircuitPartKind.Led: Led(_pal.Led(part.Led)); break;
                case CircuitPartKind.Transistor: Transistor(); break;
                case CircuitPartKind.Ic: Ic(part); break;
                case CircuitPartKind.Crystal: Crystal(part.Value); break;
                case CircuitPartKind.Bulb: Bulb(); break;
                case CircuitPartKind.PowerJack: Jack(); break;
            }

            _m.ResetFrame();
        }

        static bool IsSmd(CircuitPartKind k) => k == CircuitPartKind.SmdResistor || k == CircuitPartKind.CapCeramic ||
                                                k == CircuitPartKind.Inductor || k == CircuitPartKind.Transistor || k == CircuitPartKind.Ic;

        void DrawPads(CircuitPartDef part, int coldPad)
        {
            if (part.Kind == CircuitPartKind.Via)
                return;
            var fp = CircuitFootprint.For(part.Kind, part.PinsPerSide, part.Quad);
            for (var i = 0; i < fp.Pads.Length; i++)
            {
                var p = fp.Pads[i];
                var cold = i == coldPad;
                if (IsSmd(part.Kind))
                {
                    PadRect(part, fp, i, out var hx, out var hy);
                    var col = cold ? _pal.coldPad : _pal.tin;
                    _m.RoundRect(p.X - hx, p.Y - hy, p.X + hx, p.Y + hy, 0.08f, col, 2);
                    if (!cold)
                        _m.Rect(p.X - hx * 0.5f, p.Y - hy * 0.55f, p.X + hx * 0.15f, p.Y + hy * 0.55f, Color32.Lerp(_pal.tin, _pal.tinHi, 0.5f));
                    continue;
                }

                var r = part.Kind == CircuitPartKind.PowerJack || part.Kind == CircuitPartKind.Bulb ? 0.55f : 0.46f;
                if (cold)
                {
                    // Dry joint: bare copper ring, empty dark hole, no fillet.
                    _m.Disc(p.X, p.Y, r, _pal.copperBare);
                    _m.Ring(p.X, p.Y, r * 0.62f, r * 0.72f, _pal.coldPad);
                    _m.Disc(p.X, p.Y, r * 0.45f, _pal.hole);
                }
                else
                {
                    _m.Disc(p.X, p.Y, r, _pal.tin);
                    _m.Disc(p.X - r * 0.15f, p.Y + r * 0.18f, r * 0.62f, _pal.tinHi, _pal.tin);
                }
            }
        }

        static void PadRect(CircuitPartDef part, CircuitFootprint fp, int i, out float hx, out float hy)
        {
            if (part.Kind != CircuitPartKind.Ic)
            {
                hx = part.Kind == CircuitPartKind.Inductor ? 0.42f : 0.3f;
                hy = part.Kind == CircuitPartKind.Inductor ? 0.7f : 0.38f;
                if (part.Kind == CircuitPartKind.Transistor)
                {
                    hx = 0.28f;
                    hy = 0.36f;
                }

                return;
            }

            var p = fp.Pads[i];
            var horizontalSide = part.Quad && (p.X == 0 || p.X == part.PinsPerSide + 1);
            hx = horizontalSide ? 0.45f : 0.2f;
            hy = horizontalSide ? 0.2f : 0.45f;
        }

        void Leads(float x0, float x1, float bodyX0, float bodyX1, int coldPad)
        {
            var lead = (Color32)_pal.lead;
            // A cold joint's lead sits slightly out of its hole.
            var lift0 = coldPad == 0 ? 0.18f : 0f;
            var lift1 = coldPad == 1 ? 0.18f : 0f;
            _m.Line(x0 + lift0, lift0 * 0.6f, bodyX0, 0f, 0.13f, lead);
            _m.Line(bodyX1, 0f, x1 - lift1, lift1 * 0.6f, 0.13f, lead);
            _m.Disc(x0 + lift0, lift0 * 0.6f, 0.12f, lead);
            _m.Disc(x1 - lift1, lift1 * 0.6f, 0.12f, lead);
        }

        void Resistor(long ohms, int coldPad)
        {
            Leads(0f, 4f, 0.9f, 3.1f, coldPad);
            Color32 body = _pal.resistorBody;
            Color32 hi = _pal.resistorBodyHi;
            // Dog-bone body: two end caps and a waist.
            _m.Ellipse(1.18f, 0f, 0.36f, 0.42f, body, body);
            _m.Ellipse(2.82f, 0f, 0.36f, 0.42f, body, body);
            _m.Rect(1.18f, -0.34f, 2.82f, 0.34f, body);
            _m.Rect(1.05f, 0.14f, 2.95f, 0.24f, hi);

            BandColor[] bands;
            try
            {
                bands = ResistorCode.Encode(ohms);
            }
            catch (System.ArgumentException)
            {
                bands = new[] { BandColor.Black, BandColor.Black, BandColor.Black, BandColor.Gold };
            }

            float[] xs = { 1.22f, 1.62f, 1.98f, 2.7f };
            for (var i = 0; i < bands.Length && i < xs.Length; i++)
            {
                var tall = i == 0 || i == bands.Length - 1 ? 0.4f : 0.34f;
                _m.Rect(xs[i] - 0.1f, -tall, xs[i] + 0.1f, tall, PaletteBand(bands[i]));
            }
        }

        static Color32 PaletteBand(BandColor b) => CircuitPalette.Band(b);

        void Diode(int coldPad, bool flipped)
        {
            Leads(0f, 4f, 1.0f, 3.0f, coldPad);
            _m.RoundRect(1.0f, -0.38f, 3.0f, 0.38f, 0.16f, _pal.diodeBody, 3);
            _m.Rect(1.1f, 0.12f, 2.9f, 0.2f, Color32.Lerp(_pal.diodeBody, _pal.diodeBand, 0.25f));
            // Band marks the cathode (pad 1 side of the body as fitted).
            _m.Rect(2.5f, -0.38f, 2.72f, 0.38f, _pal.diodeBand);
        }

        void Chip(Color body, string code, int coldPad)
        {
            var tin = (Color32)_pal.tin;
            var lift0 = coldPad == 0 ? 0.08f : 0f;
            var lift1 = coldPad == 1 ? 0.08f : 0f;
            _m.Rect(-0.22f + lift0, -0.36f, 0.32f, 0.36f, tin);
            _m.Rect(1.68f, -0.36f, 2.22f - lift1, 0.36f, tin);
            _m.Rect(0.3f, -0.36f, 1.7f, 0.36f, body);
            if (!string.IsNullOrEmpty(code))
                CircuitStrokeFont.DrawCentered(_m, code, 1f, 0f, 0.36f, _pal.smdText, 0.055f);
        }

        void Electrolytic(bool burnt)
        {
            if (burnt)
            {
                _m.Disc(1f, 0f, 1.6f, _pal.burnt);
                _m.Disc(1f, 0f, 1.3f, Color32.Lerp(_pal.burnt, _pal.capTop, 0.25f), _pal.burnt);
                // Bulged, split vent with a hot glow in the cracks.
                _m.Disc(1.05f, 0.1f, 0.85f, Color32.Lerp(_pal.burnt, _pal.burntHot, 0.35f), Color32.Lerp(_pal.burnt, _pal.capTop, 0.2f));
                _m.Line(0.3f, -0.55f, 1.7f, 0.65f, 0.12f, _pal.burntHot);
                _m.Line(0.35f, 0.6f, 1.65f, -0.6f, 0.1f, _pal.burntHot);
                _m.Disc(1.4f, -0.5f, 0.22f, _pal.hole);
                return;
            }

            _m.Disc(1f, 0f, 1.6f, _pal.capCan);
            _m.Ring(1f, 0f, 1.2f, 1.6f, _pal.capStripe, -55f, 55f); // minus stripe on the pad 1 side
            for (var i = -1; i <= 1; i++)
            {
                var a = i * 28f * Mathf.Deg2Rad;
                var cx = 1f + Mathf.Cos(a) * 1.4f;
                var cy = Mathf.Sin(a) * 1.4f;
                _m.Line(cx, cy - 0.1f, cx, cy + 0.1f, 0.07f, _pal.capCan);
            }

            _m.Disc(1f, 0f, 1.18f, _pal.capTopHi, _pal.capTop);
            Color32 vent = Color32.Lerp(_pal.capTop, _pal.hole, 0.35f);
            _m.Line(0.4f, -0.6f, 1.6f, 0.6f, 0.06f, vent);
            _m.Line(0.4f, 0.6f, 1.6f, -0.6f, 0.06f, vent);
        }

        void Inductor(string value)
        {
            _m.RoundRect(-0.4f, -1.4f, 2.4f, 1.4f, 0.35f, _pal.inductorBody, 3);
            _m.Ring(1f, 0f, 0.78f, 1.05f, _pal.inductorRing);
            _m.Disc(1f, 0f, 0.78f, Color32.Lerp(_pal.inductorBody, _pal.tinHi, 0.12f), _pal.inductorBody);
            CircuitStrokeFont.DrawCentered(_m, value, 1f, 0f, 0.36f, _pal.smdText, 0.055f);
        }

        void Led(Color color)
        {
            var dark = Color.Lerp(color, Color.black, 0.35f);
            _m.DiscFlat(1f, 0f, 1.25f, 1.02f, dark, dark);
            _m.DiscFlat(1f, 0f, 1.05f, 0.9f, Color.Lerp(color, Color.white, 0.15f), color);
            // Internal anvil (cathode, large) and post (anode, small) seen through the dome.
            var inner = (Color32)Color.Lerp(color, Color.black, 0.5f);
            _m.Rect(1.1f, -0.35f, 1.55f, 0.35f, inner);
            _m.Rect(0.55f, -0.12f, 0.8f, 0.12f, inner);
            _m.Ellipse(0.7f, 0.45f, 0.28f, 0.16f, new Color(1f, 1f, 1f, 0.75f), new Color(1f, 1f, 1f, 0f));
        }

        void Transistor()
        {
            var tin = (Color32)_pal.tin;
            _m.Rect(-0.12f, 0f, 0.12f, 0.6f, tin);
            _m.Rect(1.88f, 0f, 2.12f, 0.6f, tin);
            _m.Rect(0.88f, 1.4f, 1.12f, 2f, tin);
            _m.Rect(-0.2f, 0.45f, 2.2f, 1.55f, _pal.smdBody);
            _m.Rect(-0.1f, 1.2f, 2.1f, 1.3f, Color32.Lerp(_pal.smdBody, _pal.tinHi, 0.12f));
        }

        void Ic(CircuitPartDef part)
        {
            var fp = CircuitFootprint.For(part.Kind, part.PinsPerSide, part.Quad);
            var b = fp.Body;
            var tin = (Color32)_pal.tin;
            // Gull-wing legs from the body edge onto each pad.
            foreach (var p in fp.Pads)
            {
                if (part.Quad)
                {
                    if (p.Y == 0) _m.Rect(p.X - 0.12f, 0.15f, p.X + 0.12f, b.MinY + 0.05f, tin);
                    else if (p.Y == part.PinsPerSide + 1 && p.X > 0 && p.X < part.PinsPerSide + 1) _m.Rect(p.X - 0.12f, b.MaxY - 0.05f, p.X + 0.12f, p.Y - 0.15f, tin);
                    else if (p.X == 0) _m.Rect(0.15f, p.Y - 0.12f, b.MinX + 0.05f, p.Y + 0.12f, tin);
                    else _m.Rect(b.MaxX - 0.05f, p.Y - 0.12f, p.X - 0.15f, p.Y + 0.12f, tin);
                }
                else if (p.Y == 0)
                {
                    _m.Rect(p.X - 0.13f, 0.15f, p.X + 0.13f, b.MinY + 0.05f, tin);
                }
                else
                {
                    _m.Rect(p.X - 0.13f, b.MaxY - 0.05f, p.X + 0.13f, p.Y - 0.15f, tin);
                }
            }

            _m.RoundRect(b.MinX, b.MinY, b.MaxX, b.MaxY, 0.12f, _pal.icBody, 2);
            _m.RectGradient(b.MinX + 0.08f, b.MinY + 0.08f, b.MaxX - 0.08f, b.MaxY - 0.08f, _pal.icBody, _pal.icBodyHi);
            Color32 dot = Color32.Lerp(_pal.icBody, _pal.tinHi, 0.25f);
            if (part.Quad)
                _m.Disc(b.MinX + 0.45f, b.MinY + 0.45f, 0.2f, dot);
            else
                _m.Disc(b.MinX + 0.35f, b.MinY + 0.35f, 0.16f, dot);

            var h = Mathf.Min(0.55f, (b.Height) * 0.28f);
            var text = part.Value;
            while (CircuitStrokeFont.Width(text, h) > b.Width * 0.85f && h > 0.2f)
                h *= 0.9f;
            CircuitStrokeFont.DrawCentered(_m, text, b.CenterX, b.CenterY + (part.Quad ? 0.2f : 0f), h, _pal.icText, h * 0.12f);
            if (part.Quad)
                CircuitStrokeFont.DrawCentered(_m, "2026", b.CenterX, b.CenterY - h * 1.3f, h * 0.7f, _pal.icText, h * 0.09f);
        }

        void Crystal(string value)
        {
            _m.RoundRect(-0.85f, -0.72f, 3.85f, 0.72f, 0.7f, _pal.crystal, 6);
            _m.RoundRect(-0.65f, -0.52f, 3.65f, 0.52f, 0.5f, _pal.crystalHi, 6);
            _m.RoundRect(-0.5f, -0.4f, 3.5f, 0.4f, 0.4f, _pal.crystal, 6);
            CircuitStrokeFont.DrawCentered(_m, value, 1.5f, 0f, 0.36f, Color32.Lerp(_pal.crystal, _pal.hole, 0.6f), 0.055f);
        }

        void Bulb()
        {
            _m.Disc(1f, 0f, 2.4f, _pal.bulbSocket);
            _m.Ring(1f, 0f, 2.0f, 2.4f, Color32.Lerp(_pal.bulbSocket, _pal.tinHi, 0.25f));
            _m.Disc(1f, 0f, 2.0f, Color.Lerp(_pal.bulbGlass, Color.white, 0.3f), _pal.bulbGlass);
            // Posts and a coiled filament between them.
            Color32 fil = _pal.filament;
            _m.Line(0.2f, -0.9f, 0.2f, 0.4f, 0.12f, fil);
            _m.Line(1.8f, -0.9f, 1.8f, 0.4f, 0.12f, fil);
            var pts = new List<Vector2>();
            for (var i = 0; i <= 10; i++)
            {
                var x = Mathf.Lerp(0.2f, 1.8f, i / 10f);
                pts.Add(new Vector2(x, 0.4f + (i % 2 == 0 ? 0.18f : -0.12f)));
            }

            _m.Polyline(pts, 0.07f, fil);
            _m.Ellipse(0.35f, 1.0f, 0.55f, 0.3f, new Color(1f, 1f, 1f, 0.6f), new Color(1f, 1f, 1f, 0f));
        }

        void Jack()
        {
            _m.RoundRect(-1.2f, -1.5f, 4.2f, 1.6f, 0.2f, _pal.jackBody, 2);
            _m.Rect(-1.2f, 0.9f, 4.2f, 1.6f, Color.Lerp(_pal.jackBody, Color.black, 0.25f));
            foreach (var x in new[] { 0f, 3f })
            {
                _m.Disc(x, -0.2f, 0.85f, Color.Lerp(_pal.jackScrew, Color.black, 0.3f));
                _m.Disc(x, -0.2f, 0.72f, _pal.jackScrew);
                _m.Line(x - 0.55f, -0.75f, x + 0.55f, 0.35f, 0.16f, Color.Lerp(_pal.jackScrew, Color.black, 0.45f));
            }
        }
    }
}
