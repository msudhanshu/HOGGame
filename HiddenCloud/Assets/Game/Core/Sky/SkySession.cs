using System;
using System.Collections.Generic;
using Nixin.Game.Core;

namespace Game.Core.Sky
{
    public enum TapKind
    {
        /// <summary>Tapped empty sky; nothing happens.</summary>
        Miss = 0,
        /// <summary>Tapped a target pattern: reward.</summary>
        Found = 1,
        /// <summary>Tapped a decoy shape: small penalty.</summary>
        WrongShape = 2,
        /// <summary>Tapped a plain cloud: small penalty.</summary>
        Plain = 3,
        /// <summary>Tapped a cloud already claimed.</summary>
        AlreadyFound = 4,
        /// <summary>The level is already complete.</summary>
        Ignored = 5,
    }

    public readonly struct TapResult
    {
        public readonly TapKind Kind;
        public readonly int CloudId;
        public readonly string ShapeId;
        /// <summary>Score change: positive for a find, negative for a penalty.</summary>
        public readonly int Delta;

        public TapResult(TapKind kind, int cloudId, string shapeId, int delta)
        {
            Kind = kind;
            CloudId = cloudId;
            ShapeId = shapeId;
            Delta = delta;
        }
    }

    /// <summary>One flight: the cloud field plus targets, score and streak.</summary>
    public sealed class SkySession
    {
        readonly Dictionary<string, int> _remaining = new Dictionary<string, int>();

        public SkySession(SkyLevelDef def, IRandomSource rng = null)
        {
            var errors = SkyLevelValidator.Validate(def);
            if (errors.Count > 0) throw new ArgumentException($"Invalid level '{def?.Id}': {string.Join("; ", errors)}");
            Def = def;
            Field = new CloudField(def, rng ?? new XorShiftRandom(def.Seed));
            foreach (var t in def.Targets) _remaining[t.ShapeId] = t.Count;
        }

        public SkyLevelDef Def { get; }
        public CloudField Field { get; }
        public int Score { get; private set; }
        public int Streak { get; private set; }
        public int Found { get; private set; }
        public bool IsComplete { get; private set; }

        public event Action<TapResult> Tapped;
        public event Action Completed;

        public int Remaining(string shapeId) => _remaining.TryGetValue(shapeId, out var n) ? n : 0;

        public void Start() => Field.Prewarm();

        public void Tick(float dt) => Field.Tick(dt);

        /// <summary>Reward for finding a pattern at this depth: earlier (farther) pays more.</summary>
        public int RewardAt(float depth)
        {
            var t = Field.Progress(depth);
            var mult = Def.EarlyMultiplier + (Def.LateMultiplier - Def.EarlyMultiplier) * t;
            var streakBonus = 1f + 0.1f * Math.Min(Streak, 5);
            return Math.Max(1, (int)Math.Round(Def.BaseReward * mult * streakBonus));
        }

        /// <summary>Use cloudId &lt;= 0 for a tap on empty sky.</summary>
        public TapResult Tap(int cloudId)
        {
            if (IsComplete) return Emit(new TapResult(TapKind.Ignored, cloudId, null, 0));

            var c = cloudId > 0 ? Field.Find(cloudId) : null;
            if (c == null) return Emit(new TapResult(TapKind.Miss, cloudId, null, 0));
            if (c.State == CloudState.Found) return Emit(new TapResult(TapKind.AlreadyFound, c.Id, c.ShapeId, 0));

            switch (c.Kind)
            {
                case CloudKind.Pattern when Remaining(c.ShapeId) > 0:
                {
                    var reward = RewardAt(c.Depth);
                    c.State = CloudState.Found;
                    _remaining[c.ShapeId]--;
                    Found++;
                    Streak++;
                    Score += reward;
                    var result = Emit(new TapResult(TapKind.Found, c.Id, c.ShapeId, reward));
                    if (Found >= Def.TotalTargets)
                    {
                        IsComplete = true;
                        Field.PatternsEnabled = false;
                        Completed?.Invoke();
                    }
                    return result;
                }
                case CloudKind.Plain:
                    return Penalise(c, TapKind.Plain, Def.PlainPenalty);
                default:
                    return Penalise(c, TapKind.WrongShape, Def.WrongShapePenalty);
            }
        }

        TapResult Penalise(CloudInstance c, TapKind kind, int penalty)
        {
            Streak = 0;
            var applied = Math.Min(penalty, Score);
            Score -= applied;
            return Emit(new TapResult(kind, c.Id, c.ShapeId, -applied));
        }

        TapResult Emit(TapResult r)
        {
            Tapped?.Invoke(r);
            return r;
        }
    }
}
