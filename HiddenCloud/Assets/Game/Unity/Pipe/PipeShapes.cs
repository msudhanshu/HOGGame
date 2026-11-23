using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Unity
{
    /// <summary>
    /// Flat procedural shapes for Pipe Dive, about one unit long along +X, facing +Z. Vertex colour carries the role
    /// (r body, g accent, b white, zero black) and uv.x the wave weight; see the PipeCreature shader.
    /// </summary>
    public static class PipeShapes
    {
        static readonly Color Body = new Color(1f, 0f, 0f, 1f);
        static readonly Color Accent = new Color(0f, 1f, 0f, 1f);
        static readonly Color White = new Color(0f, 0f, 1f, 1f);
        static readonly Color Black = new Color(0f, 0f, 0f, 1f);
        static readonly Dictionary<PipeShapeKind, Mesh> Cache = new Dictionary<PipeShapeKind, Mesh>();

        public static Mesh Get(PipeShapeKind kind)
        {
            if (Cache.TryGetValue(kind, out var m) && m != null) return m;
            m = Build(kind);
            Cache[kind] = m;
            return m;
        }

        /// <summary>Roughly how far the shape reaches from its centre (for tap radius).</summary>
        public static float Radius(PipeShapeKind kind)
        {
            switch (kind)
            {
                case PipeShapeKind.Kelp: return 0.5f;
                case PipeShapeKind.Jelly: return 0.5f;
                default: return 0.5f;
            }
        }

        // ---- builders ---------------------------------------------------------------------------

        sealed class B
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Color> C = new List<Color>();
            public readonly List<Vector2> U = new List<Vector2>();
            public readonly List<int> T = new List<int>();
            public float Layer;

            public void Poly(IList<Vector2> pts, Color col, Func<Vector2, float> wave)
            {
                var c = Vector2.zero;
                foreach (var p in pts) c += p;
                c /= pts.Count;
                var start = V.Count;
                Add(c, col, wave);
                foreach (var p in pts) Add(p, col, wave);
                for (var i = 0; i < pts.Count; i++)
                {
                    T.Add(start);
                    T.Add(start + 1 + i);
                    T.Add(start + 1 + (i + 1) % pts.Count);
                }
                Layer += 0.01f;
            }

            public void Ellipse(Vector2 center, float rx, float ry, Color col, Func<Vector2, float> wave, int seg = 20, float rotDeg = 0f)
            {
                var pts = new List<Vector2>(seg);
                var rot = rotDeg * Mathf.Deg2Rad;
                for (var i = 0; i < seg; i++)
                {
                    var a = i / (float)seg * Mathf.PI * 2f;
                    var p = new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
                    p = new Vector2(p.x * Mathf.Cos(rot) - p.y * Mathf.Sin(rot), p.x * Mathf.Sin(rot) + p.y * Mathf.Cos(rot));
                    pts.Add(center + p);
                }
                Poly(pts, col, wave);
            }

            void Add(Vector2 p, Color col, Func<Vector2, float> wave)
            {
                V.Add(new Vector3(p.x, p.y, Layer));
                C.Add(col);
                U.Add(new Vector2(wave != null ? Mathf.Clamp01(wave(p)) : 0f, 0f));
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(V);
                m.SetColors(C);
                m.SetUVs(0, U);
                m.SetTriangles(T, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        static Mesh Build(PipeShapeKind kind)
        {
            var b = new B();
            switch (kind)
            {
                case PipeShapeKind.Fish: Fish(b); break;
                case PipeShapeKind.Puffer: Puffer(b); break;
                case PipeShapeKind.Jelly: Jelly(b); break;
                case PipeShapeKind.Starfish: Star(b, 5, 0.5f, 0.22f, true); break;
                case PipeShapeKind.Planet: Planet(b); break;
                case PipeShapeKind.Asteroid: Asteroid(b); break;
                case PipeShapeKind.Sparkle: Star(b, 4, 0.55f, 0.12f, false); break;
                case PipeShapeKind.Rocket: Rocket(b); break;
                case PipeShapeKind.Kelp: Kelp(b); break;
                case PipeShapeKind.Rock: Rock(b); break;
                case PipeShapeKind.Crystal: Crystal(b); break;
                default: Bubble(b); break;
            }
            return b.ToMesh("Pipe_" + kind);
        }

        static float TailWave(Vector2 p) => Mathf.Clamp01((0.05f - p.x) / 0.5f);

        static void Fish(B b)
        {
            b.Poly(new[] { new Vector2(-0.25f, 0f), new Vector2(-0.5f, 0.2f), new Vector2(-0.44f, 0f), new Vector2(-0.5f, -0.2f) }, Accent, TailWave);
            b.Poly(new[] { new Vector2(-0.05f, 0.17f), new Vector2(0.08f, 0.3f), new Vector2(0.15f, 0.17f) }, Accent, TailWave);
            b.Ellipse(new Vector2(0.02f, 0f), 0.36f, 0.2f, Body, TailWave);
            b.Ellipse(new Vector2(0.18f, 0.06f), 0.055f, 0.055f, White, null, 12);
            b.Ellipse(new Vector2(0.195f, 0.06f), 0.026f, 0.026f, Black, null, 10);
        }

        static void Puffer(B b)
        {
            for (var i = 0; i < 10; i++)
            {
                var a = i / 10f * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var perp = new Vector2(-dir.y, dir.x);
                b.Poly(new[] { dir * 0.3f + perp * 0.05f, dir * 0.46f, dir * 0.3f - perp * 0.05f }, Accent, null);
            }
            b.Poly(new[] { new Vector2(-0.28f, 0f), new Vector2(-0.46f, 0.1f), new Vector2(-0.46f, -0.1f) }, Accent, TailWave);
            b.Ellipse(Vector2.zero, 0.34f, 0.32f, Body, null, 24);
            b.Ellipse(new Vector2(0.17f, 0.1f), 0.07f, 0.07f, White, null, 12);
            b.Ellipse(new Vector2(0.19f, 0.1f), 0.035f, 0.035f, Black, null, 10);
        }

        static void Jelly(B b)
        {
            Func<Vector2, float> tent = p => Mathf.Clamp01((-p.x - 0.1f) / 0.4f);
            for (var i = -2; i <= 2; i++)
                b.Poly(new[] { new Vector2(0.02f, i * 0.07f - 0.018f), new Vector2(-0.5f, i * 0.09f - 0.012f), new Vector2(-0.5f, i * 0.09f + 0.012f), new Vector2(0.02f, i * 0.07f + 0.018f) }, Accent, tent);
            var dome = new List<Vector2>();
            for (var i = 0; i <= 14; i++)
            {
                var a = -Mathf.PI * 0.5f + i / 14f * Mathf.PI;
                dome.Add(new Vector2(Mathf.Cos(a) * 0.38f + 0.1f, Mathf.Sin(a) * 0.36f));
            }
            b.Poly(dome, Body, null);
            b.Ellipse(new Vector2(0.18f, 0.08f), 0.045f, 0.045f, White, null, 10);
            b.Ellipse(new Vector2(0.18f, -0.08f), 0.045f, 0.045f, White, null, 10);
        }

        static void Star(B b, int points, float outer, float inner, bool face)
        {
            var pts = new List<Vector2>();
            for (var i = 0; i < points * 2; i++)
            {
                var a = Mathf.PI * 0.5f + i / (float)(points * 2) * Mathf.PI * 2f;
                var r = i % 2 == 0 ? outer : inner;
                pts.Add(new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r));
            }
            b.Poly(pts, Body, p => Mathf.Clamp01(p.magnitude - 0.2f));
            b.Ellipse(Vector2.zero, inner * 0.8f, inner * 0.8f, Accent, null, 12);
            if (!face) return;
            b.Ellipse(new Vector2(-0.05f, 0.03f), 0.03f, 0.03f, Black, null, 8);
            b.Ellipse(new Vector2(0.05f, 0.03f), 0.03f, 0.03f, Black, null, 8);
        }

        static void Planet(B b)
        {
            b.Ellipse(Vector2.zero, 0.5f, 0.1f, Accent, null, 28, 18f); // ring back
            b.Ellipse(Vector2.zero, 0.3f, 0.3f, Body, null, 28);
            b.Ellipse(new Vector2(-0.08f, 0.08f), 0.1f, 0.06f, Accent, null, 14, 30f); // band highlight
            b.Poly(new[] { new Vector2(-0.46f, -0.12f), new Vector2(-0.3f, -0.05f), new Vector2(0.3f, -0.05f), new Vector2(0.46f, 0.12f), new Vector2(0.34f, 0.12f), new Vector2(0.2f, 0.0f), new Vector2(-0.3f, 0f), new Vector2(-0.4f, -0.1f) }, Accent, null);
        }

        static void Asteroid(B b)
        {
            var rng = new System.Random(7);
            var pts = new List<Vector2>();
            for (var i = 0; i < 11; i++)
            {
                var a = i / 11f * Mathf.PI * 2f;
                var r = 0.28f + 0.17f * (float)rng.NextDouble();
                pts.Add(new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.9f));
            }
            b.Poly(pts, Body, null);
            b.Ellipse(new Vector2(-0.1f, 0.08f), 0.08f, 0.06f, Accent, null, 10);
            b.Ellipse(new Vector2(0.12f, -0.1f), 0.06f, 0.05f, Accent, null, 10);
            b.Ellipse(new Vector2(0.08f, 0.14f), 0.035f, 0.03f, Accent, null, 8);
        }

        static void Rocket(B b)
        {
            Func<Vector2, float> flame = p => Mathf.Clamp01((-p.x - 0.3f) / 0.2f);
            b.Poly(new[] { new Vector2(-0.3f, 0.07f), new Vector2(-0.5f, 0f), new Vector2(-0.3f, -0.07f) }, Accent, flame);
            b.Poly(new[] { new Vector2(-0.22f, 0.12f), new Vector2(-0.38f, 0.3f), new Vector2(-0.1f, 0.12f) }, Accent, null);
            b.Poly(new[] { new Vector2(-0.22f, -0.12f), new Vector2(-0.38f, -0.3f), new Vector2(-0.1f, -0.12f) }, Accent, null);
            b.Ellipse(new Vector2(-0.02f, 0f), 0.34f, 0.14f, Body, null, 20);
            b.Poly(new[] { new Vector2(0.22f, 0.1f), new Vector2(0.5f, 0f), new Vector2(0.22f, -0.1f) }, Accent, null);
            b.Ellipse(new Vector2(0.04f, 0.01f), 0.065f, 0.065f, White, null, 12);
        }

        static void Kelp(B b)
        {
            Func<Vector2, float> sway = p => Mathf.Clamp01((p.y + 0.5f) / 1.0f);
            for (var i = -1; i <= 1; i++)
            {
                var x = i * 0.12f;
                var h = 0.5f - Mathf.Abs(i) * 0.12f;
                b.Poly(new[]
                {
                    new Vector2(x - 0.05f, -0.5f), new Vector2(x + 0.05f, -0.5f),
                    new Vector2(x + 0.035f, 0f), new Vector2(x + 0.015f, h),
                    new Vector2(x - 0.015f, h), new Vector2(x - 0.035f, 0f),
                }, i == 0 ? Body : Accent, sway);
            }
        }

        static void Rock(B b)
        {
            b.Poly(new[] { new Vector2(-0.45f, -0.3f), new Vector2(-0.3f, 0.15f), new Vector2(0f, 0.32f), new Vector2(0.32f, 0.1f), new Vector2(0.46f, -0.3f) }, Body, null);
            b.Poly(new[] { new Vector2(-0.1f, 0.05f), new Vector2(0f, 0.3f), new Vector2(0.16f, 0.06f) }, Accent, null);
        }

        static void Crystal(B b)
        {
            b.Poly(new[] { new Vector2(0f, -0.5f), new Vector2(0.14f, -0.1f), new Vector2(0f, 0.5f), new Vector2(-0.14f, -0.1f) }, Body, null);
            b.Poly(new[] { new Vector2(0f, -0.3f), new Vector2(0.07f, -0.05f), new Vector2(0f, 0.3f) }, Accent, null);
        }

        static void Bubble(B b)
        {
            b.Ellipse(Vector2.zero, 0.5f, 0.5f, Accent, null, 18);
            b.Ellipse(new Vector2(0.02f, 0f), 0.4f, 0.4f, Body, null, 18);
            b.Ellipse(new Vector2(-0.14f, 0.15f), 0.09f, 0.06f, White, null, 8, 40f);
        }
    }
}
