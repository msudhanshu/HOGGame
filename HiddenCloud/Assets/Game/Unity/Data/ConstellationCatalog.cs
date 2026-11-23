using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Unity
{
    /// <summary>
    /// Star patterns for star-field levels. Positions are normalised to roughly [-0.5, 0.5] with +Y up;
    /// brightness 1 = the pattern's brightest star. Lines are index pairs, used for the target icon
    /// and for the reveal when a pattern is found; the player never sees them in the sky before that.
    /// </summary>
    [CreateAssetMenu(menuName = "HiddenCloud/Constellation Catalog", fileName = "ConstellationCatalog")]
    public sealed class ConstellationCatalog : ScriptableObject
    {
        [Serializable]
        public struct Star
        {
            public Vector2 position;
            [Range(0.1f, 1f)] public float brightness;

            public Star(float x, float y, float brightness)
            {
                position = new Vector2(x, y);
                this.brightness = brightness;
            }
        }

        [Serializable]
        public sealed class Entry
        {
            public string id;
            public string displayName;
            public List<Star> stars = new List<Star>();
            [Tooltip("Pairs of star indices.")]
            public List<int> lines = new List<int>();
        }

        public List<Entry> constellations = new List<Entry>();

        public Entry Find(string id)
        {
            foreach (var e in constellations)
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
