using System.Collections.Generic;
using UnityEngine;

namespace Game.Unity
{
    /// <summary>Bakes a target icon (glowing dots joined by thin lines) for each constellation, once.</summary>
    public sealed class ConstellationIcons
    {
        public const int Size = 128;

        readonly ConstellationCatalog _catalog;
        readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>();

        public ConstellationIcons(ConstellationCatalog catalog)
        {
            _catalog = catalog;
        }

        public Sprite Get(string id)
        {
            if (string.IsNullOrEmpty(id) || _catalog == null) return null;
            if (_cache.TryGetValue(id, out var s)) return s;
            var entry = _catalog.Find(id);
            s = entry != null ? Bake(entry) : null;
            _cache[id] = s;
            return s;
        }

        public void Release()
        {
            foreach (var s in _cache.Values)
            {
                if (s == null) continue;
                Object.Destroy(s.texture);
                Object.Destroy(s);
            }
            _cache.Clear();
        }

        public static Sprite Bake(ConstellationCatalog.Entry entry)
        {
            const int n = Size;
            var px = new Color[n * n];
            var ink = new Color(1f, 1f, 1f, 1f);
            var line = new Color(0.75f, 0.85f, 1f, 1f);

            Vector2 P(Vector2 p) => new Vector2((p.x + 0.5f) * (n - 24) + 12f, (p.y + 0.5f) * (n - 24) + 12f);

            for (var i = 0; i + 1 < entry.lines.Count; i += 2)
            {
                var a = entry.lines[i];
                var b = entry.lines[i + 1];
                if (a < 0 || b < 0 || a >= entry.stars.Count || b >= entry.stars.Count) continue;
                DrawLine(px, n, P(entry.stars[a].position), P(entry.stars[b].position), line, 0.35f);
            }
            foreach (var s in entry.stars)
            {
                var c = P(s.position);
                var radius = 2.2f + 3.8f * s.brightness;
                DrawDot(px, n, c, radius, ink);
            }

            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Icon " + entry.id, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        static void DrawDot(Color[] px, int n, Vector2 c, float radius, Color col)
        {
            var r2 = radius + 1.5f;
            for (var y = Mathf.Max(0, (int)(c.y - r2)); y <= Mathf.Min(n - 1, (int)(c.y + r2)); y++)
            for (var x = Mathf.Max(0, (int)(c.x - r2)); x <= Mathf.Min(n - 1, (int)(c.x + r2)); x++)
            {
                var d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c);
                var a = Mathf.Clamp01(1f - (d - radius * 0.55f) / (radius * 0.6f));
                a = a * a;
                var glow = Mathf.Exp(-d * d / (radius * radius * 1.6f)) * 0.5f;
                Blend(ref px[y * n + x], col, Mathf.Clamp01(a + glow));
            }
        }

        static void DrawLine(Color[] px, int n, Vector2 a, Vector2 b, Color col, float alpha)
        {
            var len = Vector2.Distance(a, b);
            var steps = Mathf.Max(2, (int)(len * 2f));
            for (var i = 0; i <= steps; i++)
            {
                var p = Vector2.Lerp(a, b, i / (float)steps);
                for (var dy = -1; dy <= 1; dy++)
                for (var dx = -1; dx <= 1; dx++)
                {
                    var x = (int)p.x + dx;
                    var y = (int)p.y + dy;
                    if (x < 0 || y < 0 || x >= n || y >= n) continue;
                    var d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), p);
                    Blend(ref px[y * n + x], col, alpha * Mathf.Clamp01(1.2f - d));
                }
            }
        }

        static void Blend(ref Color dst, Color src, float a)
        {
            if (a <= 0f) return;
            var outA = a + dst.a * (1f - a);
            dst = new Color(
                Mathf.Max(dst.r, src.r * a + dst.r * (1f - a)),
                Mathf.Max(dst.g, src.g * a + dst.g * (1f - a)),
                Mathf.Max(dst.b, src.b * a + dst.b * (1f - a)),
                outA);
        }
    }
}
