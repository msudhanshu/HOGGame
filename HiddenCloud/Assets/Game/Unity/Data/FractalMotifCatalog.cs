using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Unity
{
    /// <summary>
    /// One fractal "look": the constants and palette the Fractal shader iterates with. A target motif is a
    /// set of these; a lens in the sky blends the background's params toward the motif's.
    /// Colour = a + b·cos(2π(freq·t + d)) per channel.
    /// </summary>
    [Serializable]
    public struct FractalParams
    {
        [Tooltip("Kali-set constant.")]
        public Vector2 c;
        [Range(3f, 12f)] public float fold;
        [Tooltip("Scale of the tunnel plane the iteration runs on (larger = finer detail).")]
        public float scale;
        [Tooltip("Radius of the orbit-trap ring that makes the bright filaments.")]
        public float ring;
        public float freq;
        [Tooltip("Rotation speed multiplier of the kaleidoscope.")]
        public float rotation;
        public Color a;
        public Color b;
        public Color d;

        /// <summary>Straight blend of every number, except fold, which cannot blend (it is applied per motif in the shader).</summary>
        public static FractalParams Lerp(FractalParams p, FractalParams q, float t)
        {
            return new FractalParams
            {
                c = Vector2.Lerp(p.c, q.c, t),
                fold = t < 0.5f ? p.fold : q.fold,
                scale = Mathf.Lerp(p.scale, q.scale, t),
                ring = Mathf.Lerp(p.ring, q.ring, t),
                freq = Mathf.Lerp(p.freq, q.freq, t),
                rotation = Mathf.Lerp(p.rotation, q.rotation, t),
                a = Color.Lerp(p.a, q.a, t),
                b = Color.Lerp(p.b, q.b, t),
                d = Color.Lerp(p.d, q.d, t),
            };
        }

        /// <summary>Packs into the five vectors the shader reads per slot.</summary>
        public void Pack(out Vector4 m0, out Vector4 m1, out Vector4 m2, out Vector4 m3, out Vector4 m4)
        {
            m0 = new Vector4(c.x, c.y, Mathf.Round(fold), scale);
            m1 = new Vector4(ring, freq, rotation, 0f);
            m2 = new Vector4(a.r, a.g, a.b, 0f);
            m3 = new Vector4(b.r, b.g, b.b, 0f);
            m4 = new Vector4(d.r, d.g, d.b, 0f);
        }
    }

    /// <summary>Fractal looks for fractal levels: backgrounds that keep morphing, and target motifs.</summary>
    [CreateAssetMenu(menuName = "HiddenCloud/Fractal Motif Catalog", fileName = "FractalMotifCatalog")]
    public sealed class FractalMotifCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string id;
            public string displayName;
            [Tooltip("Backgrounds are muted looks the field morphs between; targets are vivid.")]
            public bool background;
            public FractalParams parameters;
        }

        public List<Entry> motifs = new List<Entry>();

        public Entry Find(string id)
        {
            foreach (var e in motifs)
                if (e != null && e.id == id) return e;
            return null;
        }

        public string NameFor(string id)
        {
            var e = Find(id);
            return e != null && !string.IsNullOrEmpty(e.displayName) ? e.displayName : id;
        }
    }
}
