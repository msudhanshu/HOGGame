using System;
using System.Collections.Generic;
using Game.Core.Sky;
using UnityEngine;

namespace Game.Unity
{
    /// <summary>Authoring shell for <see cref="SkyLevelDef"/>. Rules read only the def.</summary>
    [CreateAssetMenu(menuName = "HiddenCloud/Sky Level", fileName = "SkyLevel")]
    public sealed class SkyLevelAsset : ScriptableObject
    {
        [Serializable]
        public sealed class Target
        {
            public string shapeId;
            [Min(1)] public int count = 1;
        }

        public string id = "level";
        public string displayName = "Level";
        public LevelMode mode = LevelMode.Clouds;
        public SkyThemeAsset theme;
        public int seed = 1;

        [Header("Pipe (mode = Pipe)")]
        public PipeThemeAsset pipeTheme;

        [Header("PCB (mode = Pcb)")]
        public PcbThemeAsset pcbTheme;

        [Header("Flight")]
        [Min(0.1f)] public float flightSpeed = 6f;
        public float farDepth = 120f;
        public float nearDepth = 2f;
        public float spreadX = 14f;
        public float spreadY = 22f;

        [Header("Spawning")]
        [Min(0.05f)] public float plainInterval = 0.6f;
        [Min(0.5f)] public float patternInterval = 7f;
        [Tooltip("Seconds of clear sky (no plain clouds) before and after each pattern cloud.")]
        [Min(0f)] public float patternClearance = 1.4f;
        [Min(1)] public int maxActivePatterns = 2;
        [Min(1)] public int maxClouds = 90;

        [Header("Targets")]
        public List<Target> targets = new List<Target>();
        [Range(0f, 0.95f)] public float decoyChance;
        public List<string> decoyShapes = new List<string>();

        [Header("Clarity (far -> near)")]
        [Range(0f, 1f)] public float coherenceAtFar = 0.25f;
        [Range(0f, 1f)] public float coherenceAtNear = 0.95f;
        [Min(0.1f)] public float clarityExponent = 1.5f;

        [Header("Scoring")]
        [Min(1)] public int baseReward = 100;
        public float earlyMultiplier = 3f;
        public float lateMultiplier = 0.5f;
        [Min(0)] public int wrongShapePenalty = 25;
        [Min(0)] public int plainPenalty = 10;

        public SkyLevelDef ToLevelDef()
        {
            var def = new SkyLevelDef
            {
                Id = id,
                Mode = mode,
                Theme = theme != null ? theme.id : ThemeId.Day,
                Seed = seed,
                FlightSpeed = flightSpeed,
                FarDepth = farDepth,
                NearDepth = nearDepth,
                SpreadX = spreadX,
                SpreadY = spreadY,
                PlainInterval = plainInterval,
                PatternInterval = patternInterval,
                PatternClearance = patternClearance,
                MaxActivePatterns = maxActivePatterns,
                MaxClouds = maxClouds,
                DecoyChance = decoyChance,
                DecoyShapes = new List<string>(decoyShapes),
                CoherenceAtFar = coherenceAtFar,
                CoherenceAtNear = coherenceAtNear,
                ClarityExponent = clarityExponent,
                BaseReward = baseReward,
                EarlyMultiplier = earlyMultiplier,
                LateMultiplier = lateMultiplier,
                WrongShapePenalty = wrongShapePenalty,
                PlainPenalty = plainPenalty,
            };
            foreach (var t in targets)
                if (t != null) def.Targets.Add(new SkyTarget(t.shapeId, t.count));
            return def;
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            foreach (var e in SkyLevelValidator.Validate(ToLevelDef()))
                Debug.LogWarning($"[{name}] {e}", this);
        }
#endif
    }
}
