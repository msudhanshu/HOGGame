using System;
using Game.Core;
using Nixin.Monetization;
using Nixin.StoreEngagement;

namespace Game.Unity
{
    /// <summary>
    /// Campaign glue for the Circuit and Drift scenes. When the map launched the scene for one of its nodes
    /// (<see cref="HuntLaunchRequest.NodeIndex"/>), wins record stars / unlock / coins like a mosaic and
    /// Next goes to the following roadmap node; fails use the paid continue. Without a node (lab buttons)
    /// the scenes keep their own lab flow.
    /// </summary>
    public static class HuntModeCampaign
    {
        /// <summary>The roadmap node this scene was launched for, or null in lab mode.</summary>
        public static HuntNode NodeFor(HuntNodeKind kind)
        {
            if (HuntLaunchRequest.NodeIndex < 0)
                return null;
            var node = HuntRoadmapService.Node(HuntLaunchRequest.NodeIndex);
            return node != null && node.Kind == kind ? node : null;
        }

        /// <summary>Records the win (stars, unlock, coins) and builds the Win popup payload.</summary>
        public static HuntWinPayload Win(HuntNode node, int stars, float timeLeftSeconds, string title, Action onHome)
        {
            var tuning = HuntWallet.Tuning;
            var prevBest = HuntSave.StarsFor(node);
            var first = HuntSave.RecordWin(node, stars);
            if (first)
                NixinRateUs.ReportLevelCompleted();
            var coins = HuntEconomyRules.CoinsForWin(HuntRoadmapService.ToughnessOf(node), stars, first, prevBest, tuning);
            HuntCurrencyPill.HoldOn(HuntCurrencies.Coins, coins);
            HuntWallet.Earn(HuntCurrencies.Coins, coins, first ? "level_win" : "level_replay");
            HuntAnalytics.StarsAwarded(node.Id, stars, first);

            var next = HuntRoadmapService.Next(node);
            return new HuntWinPayload
            {
                Title = next == null ? "ALL LEVELS DONE" : title,
                Stars = stars,
                TimeLeftSeconds = timeLeftSeconds,
                Coins = coins,
                FirstClear = first,
                CanDouble = Monetization.IsAvailable(HuntPlacements.DoubleCoins),
                RequestDouble = done => Monetization.Request(HuntPlacements.DoubleCoins, granted =>
                {
                    if (!granted)
                    {
                        done(0);
                        return;
                    }

                    HuntCurrencyPill.HoldOn(HuntCurrencies.Coins, coins);
                    HuntWallet.Earn(HuntCurrencies.Coins, coins, "double_coins_ad");
                    done(coins);
                }),
                NextLabel = HuntFlow.NextLabel(next),
                OnNext = () =>
                {
                    if (!NixinRateUs.TryShow(() => GoTo(next)))
                        GoTo(next);
                },
                OnHome = onHome
            };
        }

        /// <summary>Fail popup with the campaign's paid / ad continue. <paramref name="reshow"/> re-opens it
        /// after a cancelled top-up or ad.</summary>
        public static HuntFailPayload Fail(int found, int total, int continuesSoFar, bool adContinueUsed,
            Action<float, bool> onContinue, Action reshow, Action onRetry, Action onHome)
        {
            var t = HuntWallet.Tuning;
            var cost = HuntDebugConfig.FreePlay ? 0 : HuntEconomyRules.ContinueCost(continuesSoFar, t);
            return new HuntFailPayload
            {
                Found = found,
                Total = total,
                ContinueCost = cost,
                ContinueSeconds = t.ContinueSeconds,
                AdContinueSeconds = t.AdContinueSeconds,
                AdContinueAvailable = !adContinueUsed && Monetization.IsAvailable(HuntPlacements.ContinueAd),
                OnContinueCoins = () =>
                {
                    if (HuntWallet.TrySpend(HuntCurrencies.Coins, cost, "continue"))
                        onContinue(t.ContinueSeconds, false);
                    else
                        HuntJams.NotEnoughCoins(cost, reshow, reshow);
                },
                OnContinueAd = () => Monetization.Request(HuntPlacements.ContinueAd, granted =>
                {
                    if (granted)
                        onContinue(t.AdContinueSeconds, true);
                    else
                        reshow();
                }),
                OnRetry = onRetry,
                OnHome = onHome
            };
        }

        public static void GoTo(HuntNode next)
        {
            if (next == null)
            {
                HuntFlow.GoHome();
                return;
            }

            HuntFlow.Launch(next);
        }
    }
}
