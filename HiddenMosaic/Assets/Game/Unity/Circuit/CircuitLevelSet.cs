using System;
using System.Collections.Generic;
using Game.Core.Circuit;
using UnityEngine;

namespace Game.Unity.Circuit
{
    [Serializable]
    public sealed class CircuitWaveOptions
    {
        [Tooltip("Targets listed at once. 0 = no waves (fix anything in any order).")]
        public int waveSize;
        [Tooltip("Number of waves. Listed targets = waveSize x waveCount; any other fault on the board is an unlisted extra, fixable only in the final sweep.")]
        public int waveCount;
        [Tooltip("Seconds the lens must rest on a part before it glows.")]
        public float dwellSeconds = 0.6f;
        public bool glowTarget = true;
        public bool glowOther = true;
    }

    [Serializable]
    public sealed class CircuitLevel
    {
        public string id = "circuit_1";
        public string title = "Repair Bench 1";
        [Tooltip("1-5 campaign difficulty band (coins, map ring colour).")]
        [Range(1, 5)] public int toughness = 1;
        public CircuitGenParams generator = new CircuitGenParams();
        [Range(0.05f, 0.3f)] public float glassRadius = 0.13f;
        [Range(1f, 14f)] public float zoom = 4f;
        public float timeLimitSeconds = 150f;
        public string scanner = "";
        /// <summary>Each retry rolls a fresh board (seed + attempt) when true; same board when false.</summary>
        public bool newBoardOnRetry;
        public CircuitWaveOptions waves = new CircuitWaveOptions();
    }

    /// <summary>Circuit repair levels for the lab scene; boards are generated from these params at load.</summary>
    [CreateAssetMenu(menuName = "Nixin Studio/Hidden Mosaic/Circuit Level Set", fileName = "CircuitLevels")]
    public sealed class CircuitLevelSet : ScriptableObject
    {
        public CircuitPalette palette = new CircuitPalette();
        public List<CircuitLevel> levels = new List<CircuitLevel>();

        public int Count => levels.Count > 0 ? levels.Count : CircuitLevelPresets.Count;

        public CircuitLevel Get(int index)
        {
            if (levels.Count > 0)
                return levels[Mathf.Clamp(index, 0, levels.Count - 1)];
            return Default(index);
        }

        /// <summary>Built-in curve used when the asset has no levels (and to seed a new asset).</summary>
        public static CircuitLevel Default(int index)
        {
            index = Mathf.Clamp(index, 0, CircuitLevelPresets.Count - 1);
            CircuitLevelPresets.Waves(index, out var waveSize, out var waveCount);
            return new CircuitLevel
            {
                id = "circuit_" + (index + 1),
                title = "Repair Bench " + (index + 1),
                toughness = Mathf.Clamp(1 + index * 4 / 5, 1, 5),
                generator = CircuitLevelPresets.Get(index, 1000 + index * 37),
                glassRadius = Mathf.Lerp(0.15f, 0.12f, index / 5f),
                zoom = Mathf.Lerp(3f, 6.5f, index / 5f),
                timeLimitSeconds = 120f + index * 30f,
                waves = new CircuitWaveOptions { waveSize = waveSize, waveCount = waveCount }
            };
        }

        public void ResetToDefaults()
        {
            levels.Clear();
            for (var i = 0; i < CircuitLevelPresets.Count; i++)
                levels.Add(Default(i));
        }
    }
}
