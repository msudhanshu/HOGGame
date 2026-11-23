using System.Collections.Generic;
using UnityEngine;

namespace Game.Unity
{
    /// <summary>
    /// Bakes each shape's alpha silhouette into its own small, clamped, mipmapped R8 texture, so the
    /// cloud shader can blur it (mip bias) without bleeding into atlas neighbours. Works on
    /// non-readable sprite atlases by blitting the sprite rect through a RenderTexture.
    /// </summary>
    public sealed class ShapeSilhouettes
    {
        public const int Size = 256;
        /// <summary>Box-blur radius (texels) applied at bake so edges are soft, never stair-stepped.</summary>
        public const int BlurRadius = 3;
        /// <summary>Empty border around the shape, as a fraction of the texture, so blur has room.</summary>
        public const float Padding = 0.12f;

        readonly ShapeCatalog _catalog;
        readonly Dictionary<string, Texture2D> _cache = new Dictionary<string, Texture2D>();

        public ShapeSilhouettes(ShapeCatalog catalog)
        {
            _catalog = catalog;
        }

        public Texture2D Get(string shapeId)
        {
            if (string.IsNullOrEmpty(shapeId) || _catalog == null) return null;
            if (_cache.TryGetValue(shapeId, out var tex)) return tex;
            var entry = _catalog.Find(shapeId);
            tex = Bake(_catalog.SpriteFor(shapeId), entry != null && entry.flipX);
            if (tex == null) Debug.LogWarning($"[HiddenCloud] Shape '{shapeId}' has no silhouette art.");
            _cache[shapeId] = tex;
            return tex;
        }

        public void Release()
        {
            foreach (var t in _cache.Values)
                if (t != null) Object.Destroy(t);
            _cache.Clear();
        }

        public static Texture2D Bake(Sprite sprite, bool flipX)
        {
            if (sprite == null || sprite.texture == null) return null;
            var src = sprite.texture;
            var rect = sprite.textureRect;
            var scale = new Vector2(rect.width / src.width, rect.height / src.height);
            var offset = new Vector2(rect.x / src.width, rect.y / src.height);
            if (flipX)
            {
                offset.x += scale.x;
                scale.x = -scale.x;
            }

            var inner = Mathf.RoundToInt(Size * (1f - 2f * Padding));
            var pad = (Size - inner) / 2;
            var rt = RenderTexture.GetTemporary(inner, inner, 0, RenderTextureFormat.ARGB32);
            var prev = RenderTexture.active;
            Graphics.Blit(src, rt, scale, offset);
            RenderTexture.active = rt;
            var read = new Texture2D(inner, inner, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0, 0, inner, inner), 0, 0);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);

            var px = read.GetPixels32();
            if (Application.isPlaying) Object.Destroy(read);
            else Object.DestroyImmediate(read);
            var any = false;
            var field = new float[Size * Size];
            for (var y = 0; y < inner; y++)
            for (var x = 0; x < inner; x++)
            {
                var a = px[y * inner + x].a;
                if (a > 8) any = true;
                field[(y + pad) * Size + x + pad] = a / 255f;
            }
            if (!any) return null;

            // Two separable box blurs approximate a gaussian; soft edge, no staircase when scaled up.
            var tmp = new float[Size * Size];
            for (var pass = 0; pass < 2; pass++)
            {
                BlurAxis(field, tmp, true);
                BlurAxis(tmp, field, false);
            }

            var outPx = new Color32[Size * Size];
            for (var i = 0; i < field.Length; i++)
            {
                var a = (byte)Mathf.RoundToInt(Mathf.Clamp01(field[i]) * 255f);
                outPx[i] = new Color32(a, a, a, a);
            }

            var tex = new Texture2D(Size, Size, TextureFormat.R8, true, true)
            {
                name = "Silhouette " + sprite.name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 0,
            };
            tex.SetPixels32(outPx);
            tex.Apply(true, true);
            return tex;
        }

        static void BlurAxis(float[] src, float[] dst, bool horizontal)
        {
            var r = BlurRadius;
            var norm = 1f / (2 * r + 1);
            for (var y = 0; y < Size; y++)
            for (var x = 0; x < Size; x++)
            {
                var sum = 0f;
                for (var k = -r; k <= r; k++)
                {
                    var sx = horizontal ? Mathf.Clamp(x + k, 0, Size - 1) : x;
                    var sy = horizontal ? y : Mathf.Clamp(y + k, 0, Size - 1);
                    sum += src[sy * Size + sx];
                }
                dst[y * Size + x] = sum * norm;
            }
        }
    }
}
