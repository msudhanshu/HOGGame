using System.Collections.Generic;
using UnityEngine;

namespace Game.Unity
{
    /// <summary>Ordered campaign of levels, plus the shared shape catalog.</summary>
    [CreateAssetMenu(menuName = "HiddenCloud/Sky Level Pack", fileName = "SkyLevelPack")]
    public sealed class SkyLevelPack : ScriptableObject
    {
        public ShapeCatalog shapes;
        public ConstellationCatalog constellations;
        public FractalMotifCatalog fractals;
        [Tooltip("Experimental phase: every level is playable regardless of progress.")]
        public bool unlockAll = true;
        public List<SkyLevelAsset> levels = new List<SkyLevelAsset>();

        public int Count => levels.Count;

        public SkyLevelAsset At(int index) =>
            index >= 0 && index < levels.Count ? levels[index] : null;
    }
}
