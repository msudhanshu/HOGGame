using System.Collections.Generic;
using UnityEngine;

namespace Game.Unity
{
    /// <summary>
    /// Bakes each target motif into a round icon by rendering the Fractal shader's Icon pass (a fixed crop
    /// of the tunnel at full strength). In-game lenses sit at other places in the tunnel, so they match the
    /// icon in palette, symmetry and structure rather than pixel for pixel.
    /// </summary>
    public sealed class FractalIcons
    {
        public const int Size = 128;
        const int IconPass = 1;

        readonly FractalMotifCatalog _catalog;
        readonly Material _material;
        readonly FractalUniforms _uniforms = new FractalUniforms();
        readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>();
        // Motifs differ only in structure and the sky's palette keeps morphing, so icons are drawn in neutral
        // silver: they show the pattern (symmetry, lace) and can never clash with the colours on screen.
        static readonly FractalParams Neutral = new FractalParams
        {
            freq = 1f,
            a = new Color(0.03f, 0.04f, 0.06f),
            b = new Color(0.40f, 0.45f, 0.52f),
            d = new Color(0.95f, 0.97f, 1.00f),
        };

        public FractalIcons(FractalMotifCatalog catalog, Material fractalMaterial)
        {
            _catalog = catalog;
            _material = fractalMaterial != null ? new Material(fractalMaterial) { name = "Fractal icons (runtime)" } : null;
        }

        public Sprite Get(string id)
        {
            if (string.IsNullOrEmpty(id) || _catalog == null || _material == null) return null;
            if (_cache.TryGetValue(id, out var s)) return s;
            var entry = _catalog.Find(id);
            var p = entry != null ? entry.parameters : default;
            if (entry != null)
            {
                p.a = Neutral.a;
                p.b = Neutral.b;
                p.d = Neutral.d;
                p.freq = Neutral.freq;
            }
            s = entry != null ? Bake(p) : null;
            _cache[id] = s;
            return s;
        }

        public Sprite Bake(in FractalParams p)
        {
            _uniforms.SetMotif(0, p);
            _uniforms.ClearLensesFrom(0);
            _uniforms.LensPos[1] = Vector4.zero;
            _uniforms.Upload(_material);
            _material.SetFloat("_Flow", 0.35f);
            _material.SetFloat("_Rot", 0f);
            _material.SetFloat("_KU", FractalUniforms.RadialFrequency);
            _material.SetFloat("_Iters", 14f);

            var rt = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var prev = RenderTexture.active;
            Graphics.Blit(null, rt, _material, IconPass);
            RenderTexture.active = rt;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "Fractal icon", wrapMode = TextureWrapMode.Clamp };
            tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            tex.Apply(false, true);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
        }

        void ReleaseSprites()
        {
            foreach (var s in _cache.Values)
            {
                if (s == null) continue;
                Object.Destroy(s.texture);
                Object.Destroy(s);
            }
            _cache.Clear();
        }

        public void Release()
        {
            ReleaseSprites();
            if (_material != null) Object.Destroy(_material);
        }
    }
}
