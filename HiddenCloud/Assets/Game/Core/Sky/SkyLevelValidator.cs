using System.Collections.Generic;

namespace Game.Core.Sky
{
    public static class SkyLevelValidator
    {
        /// <summary>Returns every problem with the def; empty when it is playable.</summary>
        public static List<string> Validate(SkyLevelDef def)
        {
            var errors = new List<string>();
            if (def == null)
            {
                errors.Add("def is null");
                return errors;
            }

            if (string.IsNullOrEmpty(def.Id)) errors.Add("id is empty");
            if (def.Mode == LevelMode.Pipe || def.Mode == LevelMode.Pcb) return errors; // pipe levels are tuned by their theme, not by cloud fields
            if (def.FlightSpeed <= 0f) errors.Add("flight speed must be > 0");
            if (def.NearDepth < 0f) errors.Add("near depth must be >= 0");
            if (def.FarDepth <= def.NearDepth) errors.Add("far depth must be beyond near depth");
            if (def.SpreadX <= 0f || def.SpreadY <= 0f) errors.Add("spread must be > 0");
            if (def.PlainInterval <= 0f) errors.Add("plain interval must be > 0");
            if (def.PatternInterval <= 0f) errors.Add("pattern interval must be > 0");
            if (def.PatternClearance < 0f) errors.Add("pattern clearance must be >= 0");
            if (def.PatternClearance * 2f >= def.PatternInterval) errors.Add("pattern clearance must be less than half the pattern interval");
            if (def.MaxActivePatterns < 1) errors.Add("max active patterns must be >= 1");
            if (def.MaxClouds < 1) errors.Add("max clouds must be >= 1");

            if (def.Targets == null || def.Targets.Count == 0) errors.Add("no targets");
            else
            {
                var seen = new HashSet<string>();
                foreach (var t in def.Targets)
                {
                    if (t == null || string.IsNullOrEmpty(t.ShapeId)) { errors.Add("target with empty shape"); continue; }
                    if (t.Count < 1) errors.Add($"target {t.ShapeId} count must be >= 1");
                    if (!seen.Add(t.ShapeId)) errors.Add($"target {t.ShapeId} listed twice");
                }
            }

            if (def.DecoyChance < 0f || def.DecoyChance >= 1f) errors.Add("decoy chance must be in [0, 1)");
            if (def.DecoyChance > 0f && (def.DecoyShapes == null || def.DecoyShapes.Count == 0))
                errors.Add("decoy chance set but no decoy shapes");
            if (def.DecoyShapes != null && def.Targets != null)
                foreach (var d in def.DecoyShapes)
                    foreach (var t in def.Targets)
                        if (t != null && t.ShapeId == d) errors.Add($"decoy {d} is also a target");

            if (def.CoherenceAtFar < 0f || def.CoherenceAtFar > 1f) errors.Add("coherence at far must be in [0, 1]");
            if (def.CoherenceAtNear < 0f || def.CoherenceAtNear > 1f) errors.Add("coherence at near must be in [0, 1]");
            if (def.ClarityExponent <= 0f) errors.Add("clarity exponent must be > 0");

            if (def.BaseReward < 1) errors.Add("base reward must be >= 1");
            if (def.EarlyMultiplier < def.LateMultiplier) errors.Add("early multiplier must be >= late multiplier");
            if (def.LateMultiplier < 0f) errors.Add("late multiplier must be >= 0");
            if (def.WrongShapePenalty < 0 || def.PlainPenalty < 0) errors.Add("penalties must be >= 0");
            return errors;
        }
    }
}
