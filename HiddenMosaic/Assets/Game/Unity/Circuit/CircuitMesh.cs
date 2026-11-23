using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Unity.Circuit
{
    /// <summary>
    /// Vertex-coloured 2D triangle builder in board units. Draw order = append order (transparent sprite
    /// shader, no depth), so later shapes sit on top. A local frame (origin + quarter turns) lets part
    /// art be authored once in its footprint space.
    /// </summary>
    public sealed class CircuitMesh
    {
        readonly List<Vector3> _v = new List<Vector3>(1 << 14);
        readonly List<Color32> _c = new List<Color32>(1 << 14);
        readonly List<int> _t = new List<int>(1 << 15);
        /// <summary>Optional per-vertex scalar kept on the CPU (glow uses it for current-flow depth).</summary>
        readonly List<float> _tags = new List<float>(1 << 14);

        float _ox, _oy;
        int _rot;
        float _tag;

        public int VertexCount => _v.Count;
        public IReadOnlyList<float> Tags => _tags;
        public IReadOnlyList<Color32> Colors => _c;

        public void Clear()
        {
            _v.Clear();
            _c.Clear();
            _t.Clear();
            _tags.Clear();
            ResetFrame();
            _tag = 0f;
        }

        public void SetFrame(float ox, float oy, int rotation)
        {
            _ox = ox;
            _oy = oy;
            _rot = ((rotation % 4) + 4) % 4;
        }

        public void ResetFrame() => SetFrame(0f, 0f, 0);

        /// <summary>Tag stored for following vertices (read back with <see cref="Tags"/>).</summary>
        public void SetTag(float tag) => _tag = tag;

        public Vector2 Map(float x, float y)
        {
            switch (_rot)
            {
                case 1: return new Vector2(_ox - y, _oy + x);
                case 2: return new Vector2(_ox - x, _oy - y);
                case 3: return new Vector2(_ox + y, _oy - x);
                default: return new Vector2(_ox + x, _oy + y);
            }
        }

        int Vert(float x, float y, Color32 c)
        {
            var p = Map(x, y);
            _v.Add(new Vector3(p.x, p.y, 0f));
            _c.Add(c);
            _tags.Add(_tag);
            return _v.Count - 1;
        }

        public void Tri(Vector2 a, Vector2 b, Vector2 c, Color32 col)
        {
            var i = Vert(a.x, a.y, col);
            Vert(b.x, b.y, col);
            Vert(c.x, c.y, col);
            _t.Add(i);
            _t.Add(i + 1);
            _t.Add(i + 2);
        }

        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 col) => Quad(a, b, c, d, col, col, col, col);

        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 ca, Color32 cb, Color32 cc, Color32 cd)
        {
            var i = Vert(a.x, a.y, ca);
            Vert(b.x, b.y, cb);
            Vert(c.x, c.y, cc);
            Vert(d.x, d.y, cd);
            _t.Add(i);
            _t.Add(i + 1);
            _t.Add(i + 2);
            _t.Add(i);
            _t.Add(i + 2);
            _t.Add(i + 3);
        }

        public void Rect(float x0, float y0, float x1, float y1, Color32 col)
        {
            Quad(new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1), col);
        }

        /// <summary>Vertical gradient rect (bottom colour, top colour).</summary>
        public void RectGradient(float x0, float y0, float x1, float y1, Color32 bottom, Color32 top)
        {
            Quad(new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1), bottom, bottom, top, top);
        }

        public void RoundRect(float x0, float y0, float x1, float y1, float r, Color32 col, int seg = 4)
        {
            r = Mathf.Min(r, (x1 - x0) * 0.5f, (y1 - y0) * 0.5f);
            if (r <= 0.001f)
            {
                Rect(x0, y0, x1, y1, col);
                return;
            }

            var cx = (x0 + x1) * 0.5f;
            var cy = (y0 + y1) * 0.5f;
            var pts = new List<Vector2>(seg * 4 + 4);
            Corner(pts, x1 - r, y1 - r, r, 0f, seg);
            Corner(pts, x0 + r, y1 - r, r, 90f, seg);
            Corner(pts, x0 + r, y0 + r, r, 180f, seg);
            Corner(pts, x1 - r, y0 + r, r, 270f, seg);
            Fan(new Vector2(cx, cy), pts, col, col);
        }

        static void Corner(List<Vector2> pts, float cx, float cy, float r, float startDeg, int seg)
        {
            for (var i = 0; i <= seg; i++)
            {
                var a = (startDeg + 90f * i / seg) * Mathf.Deg2Rad;
                pts.Add(new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r));
            }
        }

        /// <summary>Closed fan around <paramref name="center"/>; centre and rim colours may differ (radial gradient).</summary>
        public void Fan(Vector2 center, List<Vector2> rim, Color32 centerCol, Color32 rimCol)
        {
            var c = Vert(center.x, center.y, centerCol);
            var first = _v.Count;
            foreach (var p in rim)
                Vert(p.x, p.y, rimCol);
            for (var i = 0; i < rim.Count; i++)
            {
                _t.Add(c);
                _t.Add(first + i);
                _t.Add(first + (i + 1) % rim.Count);
            }
        }

        public static int Segments(float r) => Mathf.Clamp(Mathf.CeilToInt(r * 22f), 10, 48);

        public void Disc(float cx, float cy, float r, Color32 col) => Disc(cx, cy, r, col, col);

        public void Disc(float cx, float cy, float r, Color32 centerCol, Color32 rimCol)
        {
            var n = Segments(r);
            var rim = new List<Vector2>(n);
            for (var i = 0; i < n; i++)
            {
                var a = i * Mathf.PI * 2f / n;
                rim.Add(new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r));
            }

            Fan(new Vector2(cx, cy), rim, centerCol, rimCol);
        }

        public void Ellipse(float cx, float cy, float rx, float ry, Color32 centerCol, Color32 rimCol)
        {
            var n = Segments(Mathf.Max(rx, ry));
            var rim = new List<Vector2>(n);
            for (var i = 0; i < n; i++)
            {
                var a = i * Mathf.PI * 2f / n;
                rim.Add(new Vector2(cx + Mathf.Cos(a) * rx, cy + Mathf.Sin(a) * ry));
            }

            Fan(new Vector2(cx, cy), rim, centerCol, rimCol);
        }

        /// <summary>Disc with points beyond x = cx + flat pushed back onto the flat (LED flat side).</summary>
        public void DiscFlat(float cx, float cy, float r, float flat, Color32 centerCol, Color32 rimCol)
        {
            var n = Segments(r);
            var rim = new List<Vector2>(n);
            for (var i = 0; i < n; i++)
            {
                var a = i * Mathf.PI * 2f / n;
                rim.Add(new Vector2(cx + Mathf.Min(Mathf.Cos(a) * r, flat), cy + Mathf.Sin(a) * r));
            }

            Fan(new Vector2(cx, cy), rim, centerCol, rimCol);
        }

        public void Ring(float cx, float cy, float r0, float r1, Color32 col, float fromDeg = 0f, float toDeg = 360f)
        {
            var n = Mathf.Max(6, Mathf.CeilToInt(Segments(r1) * (toDeg - fromDeg) / 360f));
            for (var i = 0; i < n; i++)
            {
                var a0 = Mathf.Lerp(fromDeg, toDeg, (float)i / n) * Mathf.Deg2Rad;
                var a1 = Mathf.Lerp(fromDeg, toDeg, (float)(i + 1) / n) * Mathf.Deg2Rad;
                var c0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                var c1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                var o = new Vector2(cx, cy);
                Quad(o + c0 * r0, o + c0 * r1, o + c1 * r1, o + c1 * r0, col);
            }
        }

        public void Line(float ax, float ay, float bx, float by, float width, Color32 col)
        {
            var d = new Vector2(bx - ax, by - ay);
            var len = d.magnitude;
            if (len < 1e-5f)
                return;
            var n = new Vector2(-d.y, d.x) / len * (width * 0.5f);
            var a = new Vector2(ax, ay);
            var b = new Vector2(bx, by);
            Quad(a - n, b - n, b + n, a + n, col);
        }

        /// <summary>Thick polyline with round joints and caps.</summary>
        public void Polyline(List<Vector2> pts, float width, Color32 col, bool roundCaps = true)
        {
            for (var i = 0; i + 1 < pts.Count; i++)
                Line(pts[i].x, pts[i].y, pts[i + 1].x, pts[i + 1].y, width, col);
            var r = width * 0.5f;
            for (var i = 0; i < pts.Count; i++)
            {
                var end = i == 0 || i == pts.Count - 1;
                if (end && !roundCaps)
                    continue;
                if (!end || roundCaps)
                    Disc(pts[i].x, pts[i].y, r, col);
            }
        }

        public static Color32 ToLinear(Color32 c)
        {
            var l = ((Color)c).linear;
            return new Color32((byte)(l.r * 255f + 0.5f), (byte)(l.g * 255f + 0.5f), (byte)(l.b * 255f + 0.5f), c.a);
        }

        public static bool LinearSpace => QualitySettings.activeColorSpace == ColorSpace.Linear;

        /// <summary>Destroys a runtime mesh in play mode and in edit mode (bake tool).</summary>
        public static void Release(Mesh mesh)
        {
            if (mesh == null)
                return;
            if (Application.isPlaying)
                Object.Destroy(mesh);
            else
                Object.DestroyImmediate(mesh);
        }

        public Mesh ToMesh(Mesh mesh = null, float scale = 1f)
        {
            if (mesh == null)
                mesh = new Mesh { name = "CircuitMesh" };
            mesh.Clear();
            mesh.indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            if (Mathf.Approximately(scale, 1f))
            {
                mesh.SetVertices(_v);
            }
            else
            {
                var scaled = new List<Vector3>(_v.Count);
                foreach (var v in _v)
                    scaled.Add(v * scale);
                mesh.SetVertices(scaled);
            }

            if (QualitySettings.activeColorSpace == ColorSpace.Linear)
            {
                // Palette is authored in sRGB; vertex colours are not converted by the sprite shader.
                var linear = new List<Color32>(_c.Count);
                foreach (var c in _c)
                    linear.Add(ToLinear(c));
                mesh.SetColors(linear);
            }
            else
            {
                mesh.SetColors(_c);
            }
            mesh.SetTriangles(_t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
