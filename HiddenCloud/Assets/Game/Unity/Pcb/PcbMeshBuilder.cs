using System.Collections.Generic;
using UnityEngine;

namespace Game.Unity
{
    /// <summary>
    /// Tiny lit-mesh accumulator: boxes and cylinders with flat/smooth normals and vertex colours (alpha = shininess),
    /// each pushed through a transform. Lists are reused, so rebuilding a chunk's scenery costs no managed garbage.
    /// </summary>
    public sealed class PcbMeshBuilder
    {
        public readonly List<Vector3> V = new List<Vector3>(4096);
        public readonly List<Vector3> N = new List<Vector3>(4096);
        public readonly List<Color32> C = new List<Color32>(4096);
        public readonly List<int> T = new List<int>(8192);

        Matrix4x4 _xf = Matrix4x4.identity;

        public int VertexCount => V.Count;

        public void Clear()
        {
            V.Clear(); N.Clear(); C.Clear(); T.Clear();
            _xf = Matrix4x4.identity;
        }

        public void SetTransform(Matrix4x4 xf) => _xf = xf;

        public void Apply(Mesh mesh)
        {
            mesh.Clear();
            mesh.indexFormat = V.Count > 60000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(V);
            mesh.SetNormals(N);
            mesh.SetColors(C);
            mesh.SetTriangles(T, 0, false);
            mesh.RecalculateBounds();
        }

        int Add(Vector3 p, Vector3 n, Color32 c)
        {
            V.Add(_xf.MultiplyPoint3x4(p));
            N.Add(_xf.MultiplyVector(n).normalized);
            C.Add(c);
            return V.Count - 1;
        }

        /// <summary>Adds a triangle wound so its front (clockwise-seen, Unity) side faces the vertices' normal.</summary>
        void Tri(int a, int b, int c)
        {
            var geo = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
            if (Vector3.Dot(geo, N[a]) >= 0f) { T.Add(a); T.Add(b); T.Add(c); }
            else { T.Add(a); T.Add(c); T.Add(b); }
        }

        void Quad(int a, int b, int c, int d)
        {
            Tri(a, b, c);
            Tri(a, c, d);
        }

        /// <summary>Axis-aligned box in local space; <paramref name="shine"/> 0..1 goes into the vertex alpha.</summary>
        public void Box(Vector3 centre, Vector3 size, Color colour, float shine = 0f)
        {
            var c = (Color32)new Color(colour.r, colour.g, colour.b, shine);
            var h = size * 0.5f;
            // +X, -X, +Y, -Y, +Z, -Z faces (wound clockwise seen from outside)
            Face(centre, new Vector3(h.x, 0, 0), new Vector3(0, h.y, 0), new Vector3(0, 0, h.z), c, 1);
            Face(centre, new Vector3(-h.x, 0, 0), new Vector3(0, h.y, 0), new Vector3(0, 0, -h.z), c, 1);
            Face(centre, new Vector3(0, h.y, 0), new Vector3(0, 0, h.z), new Vector3(h.x, 0, 0), c, 1);
            Face(centre, new Vector3(0, -h.y, 0), new Vector3(0, 0, -h.z), new Vector3(h.x, 0, 0), c, 1);
            Face(centre, new Vector3(0, 0, h.z), new Vector3(h.x, 0, 0), new Vector3(0, h.y, 0), c, 1);
            Face(centre, new Vector3(0, 0, -h.z), new Vector3(-h.x, 0, 0), new Vector3(0, h.y, 0), c, 1);
        }

        // face centred at centre+n, spanned by u and v around that point, outward normal n
        void Face(Vector3 centre, Vector3 n, Vector3 u, Vector3 v, Color32 c, int _)
        {
            var nn = n.normalized;
            var o = centre + n;
            var a = Add(o - u - v, nn, c);
            var b = Add(o - u + v, nn, c);
            var d = Add(o + u + v, nn, c);
            var e = Add(o + u - v, nn, c);
            Quad(a, b, d, e);
        }

        /// <summary>Cylinder with its axis along local Y, base at <paramref name="baseCentre"/>.</summary>
        public void Cylinder(Vector3 baseCentre, float radius, float height, int sides, Color colour, float shine = 0f, bool caps = true)
        {
            var c = (Color32)new Color(colour.r, colour.g, colour.b, shine);
            var first = V.Count;
            for (var i = 0; i <= sides; i++)
            {
                var a = i / (float)sides * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Add(baseCentre + dir * radius, dir, c);
                Add(baseCentre + dir * radius + Vector3.up * height, dir, c);
            }
            for (var i = 0; i < sides; i++)
            {
                var k = first + i * 2;
                Quad(k, k + 2, k + 3, k + 1);
            }
            if (!caps) return;
            for (var top = 0; top < 2; top++)
            {
                var y = top == 0 ? 0f : height;
                var nrm = top == 0 ? Vector3.down : Vector3.up;
                var ctr = Add(baseCentre + Vector3.up * y, nrm, c);
                var ring = V.Count;
                for (var i = 0; i < sides; i++)
                {
                    var a = i / (float)sides * Mathf.PI * 2f;
                    Add(baseCentre + Vector3.up * y + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius, nrm, c);
                }
                for (var i = 0; i < sides; i++)
                {
                    var p0 = ring + i;
                    var p1 = ring + (i + 1) % sides;
                    Tri(ctr, p0, p1);
                }
            }
        }
    }
}
