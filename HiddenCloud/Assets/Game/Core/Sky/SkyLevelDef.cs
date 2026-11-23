using System.Collections.Generic;

namespace Game.Core.Sky
{
    /// <summary>Visual family of a level. Rules are identical; only the look changes.</summary>
    public enum ThemeId
    {
        Day = 0,
        Night = 1,
        Galaxy = 2,
    }

    /// <summary>What streams toward the camera. Rules are identical; the renderer and target art differ.</summary>
    public enum LevelMode
    {
        /// <summary>Clouds; patterns are silhouettes made of cloud.</summary>
        Clouds = 0,
        /// <summary>A star field; patterns are constellations.</summary>
        Stars = 1,
        /// <summary>An endlessly zooming fractal; patterns are fractal motifs that surface in it.</summary>
        Fractals = 2,
        /// <summary>Endless first-person ride through a translucent pipe; tap the current target (see Game.Core.Pipe).</summary>
        Pipe = 3,
        /// <summary>Endless first-person glide down a procedural circuit-board corridor; tap the current part (see Game.Core.Pcb).</summary>
        Pcb = 4,
    }

    /// <summary>One shape the player must spot, and how many times.</summary>
    public sealed class SkyTarget
    {
        public string ShapeId;
        public int Count = 1;

        public SkyTarget() { }

        public SkyTarget(string shapeId, int count = 1)
        {
            ShapeId = shapeId;
            Count = count;
        }
    }

    /// <summary>
    /// Plain-data description of one flight. Depth is distance in front of the camera:
    /// clouds spawn at <see cref="FarDepth"/> and are gone once they pass <see cref="NearDepth"/>.
    /// </summary>
    public sealed class SkyLevelDef
    {
        public string Id = "level";
        public LevelMode Mode = LevelMode.Clouds;
        public ThemeId Theme = ThemeId.Day;
        public int Seed = 1;

        // Flight
        public float FlightSpeed = 6f;
        public float FarDepth = 120f;
        public float NearDepth = 2f;
        public float SpreadX = 14f;
        public float SpreadY = 22f;

        // Spawning
        public float PlainInterval = 0.6f;
        public float PatternInterval = 7f;
        /// <summary>No plain clouds spawn this many seconds before and after a pattern, so it has clear sky around it.</summary>
        public float PatternClearance = 1.4f;
        public int MaxActivePatterns = 2;
        public int MaxClouds = 90;

        // Targets
        public List<SkyTarget> Targets = new List<SkyTarget>();

        /// <summary>Chance a pattern slot becomes a decoy (a recognisable shape that is not wanted).</summary>
        public float DecoyChance;
        public List<string> DecoyShapes = new List<string>();

        // Clarity: how strongly a pattern cloud holds its shape, from far (0) to near (1).
        public float CoherenceAtFar = 0.25f;
        public float CoherenceAtNear = 0.95f;
        public float ClarityExponent = 1.5f;

        // Scoring
        public int BaseReward = 100;
        /// <summary>Reward multiplier for a find right at the far plane.</summary>
        public float EarlyMultiplier = 3f;
        /// <summary>Reward multiplier for a find right at the near plane.</summary>
        public float LateMultiplier = 0.5f;
        public int WrongShapePenalty = 25;
        public int PlainPenalty = 10;

        public int TotalTargets
        {
            get
            {
                var n = 0;
                foreach (var t in Targets) n += t.Count;
                return n;
            }
        }
    }
}
