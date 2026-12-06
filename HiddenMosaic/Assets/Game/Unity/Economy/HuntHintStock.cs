using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace Game.Unity
{
    /// <summary>Per-powerup stock over the wallet (one currency per kind), toughness pricing and unlocks.</summary>
    public static class HuntHintStock
    {
        const string GiftKeyPrefix = "hunt.eco.hintgift.";
        const string CoachKeyPrefix = "hunt.eco.hintcoach.";

        public static string Currency(HuntHintKind kind)
        {
            switch (kind)
            {
                case HuntHintKind.WideLens: return HuntCurrencies.HintPeek;
                case HuntHintKind.Radar: return HuntCurrencies.HintRadar;
                case HuntHintKind.FreezeTime: return HuntCurrencies.HintFreeze;
                default: return HuntCurrencies.Hints;
            }
        }

        public static bool IsHintCurrency(string currency)
        {
            return currency == HuntCurrencies.Hints || currency == HuntCurrencies.HintPeek
                || currency == HuntCurrencies.HintRadar || currency == HuntCurrencies.HintFreeze;
        }

        public static int Count(HuntHintKind kind) => HuntWallet.Balance(Currency(kind));

        /// <summary>Coin price of one use on a level of this toughness (1-5).</summary>
        public static int Price(HuntHintKind kind, int toughness) => HuntHints.CoinPrice(kind, toughness, HuntWallet.Tuning);

        /// <summary>Highest 1-based level number the player has reached (unlocked).</summary>
        public static int HighestLevelReached => HuntSave.State.HighestUnlocked + 1;

        public static int UnlockLevel(HuntHintKind kind) => HuntHints.UnlockLevel(kind, HuntWallet.Tuning);

        public static bool IsUnlocked(HuntHintKind kind) =>
            HuntSave.AllUnlocked || HuntHints.IsUnlocked(kind, HighestLevelReached, HuntWallet.Tuning);

        /// <summary>Uses one from stock; false when empty (caller then offers the coin price).</summary>
        public static bool TryUseStock(HuntHintKind kind) =>
            HuntDebugConfig.FreePlay || HuntWallet.TrySpend(Currency(kind), 1, "hint_" + kind);

        /// <summary>Pays the toughness coin price for one use.</summary>
        public static bool TryBuyUse(HuntHintKind kind, int toughness) =>
            HuntDebugConfig.FreePlay || HuntWallet.TrySpend(HuntCurrencies.Coins, Price(kind, toughness), "hint_coins_" + kind);

        /// <summary>Grants the one-time unlock gift for every powerup the player has reached and not been
        /// gifted yet. Safe to call often (Home, level load, after a win).</summary>
        public static void GrantUnlockGifts()
        {
            var t = HuntWallet.Tuning;
            var any = false;
            foreach (var kind in HuntHints.All)
            {
                var key = GiftKeyPrefix + (int)kind;
                if (PlayerPrefs.GetInt(key, 0) == 1 || !IsUnlocked(kind))
                    continue;
                HuntWallet.Earn(Currency(kind), t.UnlockGift, "unlock_gift");
                PlayerPrefs.SetInt(key, 1);
                any = true;
            }

            if (any)
                PlayerPrefs.Save();
        }

        /// <summary>Unlocked powerups (unlock level above 1) whose "new powerup" card has not been shown.</summary>
        public static List<HuntHintKind> PendingCoach()
        {
            var list = new List<HuntHintKind>();
            foreach (var kind in HuntHints.All)
                if (UnlockLevel(kind) > 1 && IsUnlocked(kind) && PlayerPrefs.GetInt(CoachKeyPrefix + (int)kind, 0) != 1)
                    list.Add(kind);
            return list;
        }

        public static void MarkCoached(IEnumerable<HuntHintKind> kinds)
        {
            foreach (var kind in kinds)
                PlayerPrefs.SetInt(CoachKeyPrefix + (int)kind, 1);
            PlayerPrefs.Save();
        }
    }
}
