using System;
using System.Collections.Generic;
using Game.Core.Pcb;
using UnityEngine;

namespace Game.Unity
{
    /// <summary>Look + tuning of one PCB Dive world. Rules read only <see cref="settings"/>.</summary>
    [CreateAssetMenu(menuName = "HiddenCloud/PCB Theme", fileName = "PcbTheme")]
    public sealed class PcbThemeAsset : ScriptableObject
    {
        [Serializable]
        public sealed class Species
        {
            public string displayName = "Red LED";
            public PcbPartKind kind = PcbPartKind.Led;
            public Color body = new Color(1f, 0.15f, 0.15f);
            public Color accent = new Color(1f, 0.8f, 0.7f);
        }

        public string id = "pcb";
        public string displayName = "Circuit Dive";

        [Header("Board")]
        public Color background = new Color(0.01f, 0.03f, 0.03f);
        public Color solderMask = new Color(0.03f, 0.13f, 0.09f);
        public Color copper = new Color(0.9f, 0.52f, 0.25f);
        [ColorUsage(false, true)] public Color dataGlow = new Color(0.2f, 1.6f, 2.2f);
        [Min(0.05f)] public float lanePitch = 0.24f;
        [Min(0.02f)] public float traceWidth = 0.1f;
        public float pulseSpeed = 0.9f;

        [Header("Depth")]
        public float fadeStart = 12f;
        public float fadeEnd = 95f;

        [Header("Corridor")]
        [Min(8f)] public float chunkLength = 32f;
        [Range(4, 10)] public int poolSize = 6;
        [Tooltip("Scenery parts per metre of tunnel (all four faces together).")]
        [Min(0f)] public float decorDensity = 1.1f;

        [Header("Camera")]
        public float fieldOfView = 72f;

        [Header("Gameplay")]
        public PcbSettings settings = new PcbSettings();

        [Header("Content")]
        public List<Species> species = new List<Species>();
    }
}
