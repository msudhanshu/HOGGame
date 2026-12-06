namespace Game.Core
{
    /// <summary>The four in-level powerups. Enum values are stable (save / analytics / currency ids);
    /// dock order is <see cref="HuntHints.All"/>.</summary>
    public enum HuntHintKind
    {
        /// <summary>Spotlight: pins a HUD marker on one remaining target until it is found.</summary>
        LockOn = 0,
        /// <summary>Wide Lens: the magnifier grows for a few seconds.</summary>
        WideLens = 1,
        /// <summary>Radar: soft zones around every target of the current wave (not exact spots).</summary>
        Radar = 2,
        /// <summary>Time Freeze: the clock stops for a few seconds.</summary>
        FreezeTime = 3
    }

    public static class HuntHints
    {
        /// <summary>Dock order = unlock order.</summary>
        public static readonly HuntHintKind[] All =
        {
            HuntHintKind.FreezeTime, HuntHintKind.LockOn, HuntHintKind.WideLens, HuntHintKind.Radar
        };

        public static string Name(HuntHintKind kind, HuntEconomyTuning t = null)
        {
            switch (kind)
            {
                case HuntHintKind.LockOn: return "SPOTLIGHT";
                case HuntHintKind.WideLens: return "WIDE LENS";
                case HuntHintKind.Radar: return "RADAR";
                default: return "FREEZE";
            }
        }

        public static string Description(HuntHintKind kind, HuntEconomyTuning t = null)
        {
            t = t ?? new HuntEconomyTuning();
            switch (kind)
            {
                case HuntHintKind.LockOn: return "Marks one target until you find it";
                case HuntHintKind.WideLens: return "Bigger lens for " + (int)t.WideLensSeconds + "s";
                case HuntHintKind.Radar: return "Shows the area of every target for " + (int)t.RadarSeconds + "s";
                default: return "Stops the clock for " + (int)t.FreezeSeconds + "s";
            }
        }

        /// <summary>Hints per shop pack.</summary>
        public const int PackSize = 3;

        /// <summary>Shop packs are priced at this toughness (mid band).</summary>
        public const int PackReferenceToughness = 3;

        public static int ClampToughness(int toughness) => toughness < 1 ? 1 : (toughness > 5 ? 5 : toughness);

        /// <summary>Coin price of a <see cref="PackSize"/> pack: 15% under buying singly at the
        /// reference toughness, rounded to 5.</summary>
        public static int PackPrice(HuntHintKind kind, HuntEconomyTuning t = null)
        {
            var raw = CoinPrice(kind, PackReferenceToughness, t) * PackSize * 0.85f;
            return System.Math.Max(5, (int)System.Math.Round(raw / 5f) * 5);
        }

        /// <summary>Coins for one use when the player owns none: base + perToughness * toughness (1-5).</summary>
        public static int CoinPrice(HuntHintKind kind, int toughness, HuntEconomyTuning t = null)
        {
            t = t ?? new HuntEconomyTuning();
            var tough = ClampToughness(toughness);
            int b, per;
            switch (kind)
            {
                case HuntHintKind.LockOn: b = t.SpotlightBase; per = t.SpotlightPerT; break;
                case HuntHintKind.WideLens: b = t.WideLensBase; per = t.WideLensPerT; break;
                case HuntHintKind.Radar: b = t.RadarBase; per = t.RadarPerT; break;
                default: b = t.FreezeBase; per = t.FreezePerT; break;
            }

            return System.Math.Max(1, b + per * tough);
        }

        /// <summary>1-based level number at which the powerup becomes usable.</summary>
        public static int UnlockLevel(HuntHintKind kind, HuntEconomyTuning t = null)
        {
            t = t ?? new HuntEconomyTuning();
            switch (kind)
            {
                case HuntHintKind.LockOn: return t.UnlockSpotlight;
                case HuntHintKind.WideLens: return t.UnlockWideLens;
                case HuntHintKind.Radar: return t.UnlockRadar;
                default: return t.UnlockFreeze;
            }
        }

        public static bool IsUnlocked(HuntHintKind kind, int highestLevelReached, HuntEconomyTuning t = null) =>
            highestLevelReached >= UnlockLevel(kind, t);

        /// <summary>True for effects that run for a while (dock shows a countdown, re-press is blocked).</summary>
        public static bool IsTimed(HuntHintKind kind) => kind != HuntHintKind.LockOn;

        /// <summary>Seconds a timed powerup runs (0 for Spotlight, which lasts until its target is found).</summary>
        public static float Duration(HuntHintKind kind, HuntEconomyTuning t = null)
        {
            t = t ?? new HuntEconomyTuning();
            switch (kind)
            {
                case HuntHintKind.WideLens: return t.WideLensSeconds;
                case HuntHintKind.Radar: return t.RadarSeconds;
                case HuntHintKind.FreezeTime: return t.FreezeSeconds;
                default: return 0f;
            }
        }

        /// <summary>Radar zone centre for a target: offset from the target by a seeded random amount
        /// (at most <paramref name="maxOffsetFrac"/> of the zone radius) so the target is always inside
        /// the zone but rarely at its centre.</summary>
        public static void RadarZoneCenter(float targetX, float targetY, float zoneRadius, int seed,
            out float centerX, out float centerY, float maxOffsetFrac = 0.6f)
        {
            var rng = new System.Random(seed);
            var angle = rng.NextDouble() * System.Math.PI * 2.0;
            var frac = 0.25 + rng.NextDouble() * 0.75; // 25-100% of the max offset
            var dist = zoneRadius * maxOffsetFrac * frac;
            centerX = targetX + (float)(System.Math.Cos(angle) * dist);
            centerY = targetY + (float)(System.Math.Sin(angle) * dist);
        }
    }
}
