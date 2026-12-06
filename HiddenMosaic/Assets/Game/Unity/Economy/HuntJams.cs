using System;
using Game.Core;
using Nixin.Game.Core;
using Nixin.Monetization;

namespace Game.Unity
{
    /// <summary>Out-of-currency flows. The game owns these (rather than the generic offer
    /// presenter) so it can offer a coins option and a Shop link.</summary>
    public static class HuntJams
    {
        /// <summary>No stock and not enough coins for a powerup. onGranted = a use was obtained (ad) and
        /// should be applied now - the caller re-checks the level is still running. onClosed = backed out.</summary>
        public static void OutOfHints(HuntHintKind kind, int coinPrice, Action onGranted, Action onClosed = null)
        {
            var name = HuntHints.Name(kind, HuntWallet.Tuning);
            HuntPopups.Jam(new HuntJamPayload
            {
                Currency = HuntHintStock.Currency(kind),
                Hint = kind,
                Title = "Out of " + Title(name) + "!",
                Message = "Costs " + coinPrice + " coins here. Watch a video for a free one, or grab a pack.",
                AdAvailable = Monetization.IsAvailable(HuntPlacements.HintAd),
                AdLabel = "FREE " + name,
                OnAd = () => Monetization.Request(HuntPlacements.HintAd, granted =>
                {
                    if (granted) onGranted?.Invoke();
                    else onClosed?.Invoke();
                }),
                OnShop = () => HuntPopups.Shop("jam_hints", onClosed),
                OnClose = onClosed
            });
        }

        static string Title(string upper) =>
            upper.Length <= 1 ? upper : upper[0] + upper.Substring(1).ToLowerInvariant();

        /// <summary>Not enough coins for `needed`. onResolved = player now has more coins.</summary>
        public static void NotEnoughCoins(int needed, Action onResolved, Action onClosed = null)
        {
            var reward = FreeCoinsReward;
            var missing = Math.Max(0, needed - HuntWallet.Coins);
            HuntPopups.Jam(new HuntJamPayload
            {
                Currency = HuntCurrencies.Coins,
                Title = "Need More Coins",
                Message = missing > 0 ? "You need " + missing + " more coins." : "Top up your coins!",
                AdAvailable = Monetization.IsAvailable(HuntPlacements.FreeCoins),
                AdLabel = "+" + reward + " FREE",
                OnAd = () => Monetization.Request(HuntPlacements.FreeCoins, granted =>
                {
                    if (granted)
                    {
                        HuntAnalytics.CurrencyEarn(HuntCurrencies.Coins, reward, "free_coins_ad");
                        onResolved?.Invoke();
                    }
                    else onClosed?.Invoke();
                }),
                OnShop = () => HuntPopups.Shop("jam_coins", onClosed),
                OnClose = onClosed
            });
        }

        public static int FreeCoinsReward =>
            GameServices.Monetization != null
            && GameServices.Monetization.Catalog.TryGetPlacement(HuntPlacements.FreeCoins, out var def)
                ? def.RewardAmount
                : 25;
    }
}
