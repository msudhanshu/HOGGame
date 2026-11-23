using System;
using System.Collections.Generic;
using Nixin.Icons;
using UnityEngine;

namespace Game.Unity
{
    /// <summary>
    /// Every shape a cloud can form. A shape's silhouette is the alpha of its art: either an explicit
    /// sprite, or (placeholder) a shared Noto emoji from com.nixin.icons. The same sprite is the menu icon.
    /// </summary>
    [CreateAssetMenu(menuName = "HiddenCloud/Shape Catalog", fileName = "ShapeCatalog")]
    public sealed class ShapeCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string id;
            public string displayName;
            [Tooltip("Placeholder art: a keyboard emoji resolved through NixinEmoji.")]
            public string emoji;
            [Tooltip("Optional real silhouette art; wins over the emoji.")]
            public Sprite silhouette;
            [Tooltip("Mirror the silhouette horizontally (most emoji animals face left).")]
            public bool flipX;
        }

        public List<Entry> shapes = new List<Entry>();

        public Entry Find(string id)
        {
            foreach (var e in shapes)
                if (e != null && e.id == id) return e;
            return null;
        }

        public Sprite SpriteFor(string id)
        {
            var e = Find(id);
            if (e == null) return null;
            if (e.silhouette != null) return e.silhouette;
            return string.IsNullOrEmpty(e.emoji) ? null : NixinEmoji.Get(e.emoji);
        }

        public string NameFor(string id)
        {
            var e = Find(id);
            return e != null && !string.IsNullOrEmpty(e.displayName) ? e.displayName : id;
        }
    }
}
