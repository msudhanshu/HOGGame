using System;
using System.Collections.Generic;
using Game.Core.Pipe;
using UnityEngine;

namespace Game.Unity
{
    public enum PipeShapeKind
    {
        Fish, Puffer, Jelly, Starfish,
        Planet, Asteroid, Sparkle, Rocket,
        Kelp, Rock, Crystal, Bubble,
    }

    /// <summary>Look + tuning of one Pipe Dive world (aquarium, space...). Rules read only <see cref="settings"/>.</summary>
    [CreateAssetMenu(menuName = "HiddenCloud/Pipe Theme", fileName = "PipeTheme")]
    public sealed class PipeThemeAsset : ScriptableObject
    {
        [Serializable]
        public sealed class Species
        {
            public string displayName = "Orange Fish";
            public PipeShapeKind shape = PipeShapeKind.Fish;
            public Color body = new Color(1f, 0.5f, 0.15f);
            public Color accent = new Color(1f, 0.85f, 0.3f);
        }

        [Serializable]
        public sealed class Prop
        {
            public PipeShapeKind shape = PipeShapeKind.Kelp;
            public Color body = new Color(0.1f, 0.6f, 0.3f);
            public Color accent = new Color(0.4f, 0.9f, 0.4f);
            public Vector2 sizeRange = new Vector2(2f, 5f);
        }

        public string id = "aquarium";
        public string displayName = "Aquarium";

        [Header("World")]
        public Color background = new Color(0.02f, 0.16f, 0.26f);
        [Tooltip("Things fade to the background colour with distance (underwater haze / space depth).")]
        public float fadeStart = 6f;
        public float fadeEnd = 55f;

        [Header("Pipe")]
        public Color pipeTint = new Color(0.45f, 0.85f, 1f);
        public Color pipeRim = new Color(0.8f, 0.97f, 1f);
        public Color pipeBand = new Color(1f, 1f, 1f);
        public float pipeBaseAlpha = 0.05f;
        public float pipeRimAlpha = 0.45f;
        public float pipeBandAlpha = 0.28f;
        [Range(8, 24)] public int pipeSides = 16;

        [Header("Loop")]
        public Vector3 loopExtents = new Vector3(42f, 15f, 42f);
        [Range(0f, 1f)] public float loopComplexity = 0.65f;

        [Header("Gameplay")]
        public PipeSettings settings = new PipeSettings();

        [Header("Content")]
        public List<Species> species = new List<Species>();
        public List<Prop> props = new List<Prop>();
        [Tooltip("Props placed per 10 metres of tunnel.")]
        [Min(0f)] public float propDensity = 2.2f;
        [Min(0f)] public float bubbleDensity = 3f;
    }
}
