using Game.Core;
using UnityEngine.SceneManagement;

namespace Game.Unity
{
    /// <summary>Scene-level navigation shared by Home, Map and Play.</summary>
    public static class HuntFlow
    {
        /// <summary>Mosaic → Play scene; image HOG → bridge (scene or "coming soon");
        /// Circuit / Drift → their own scenes, which report through <see cref="HuntModeResult"/>.</summary>
        public static void Launch(HuntNode node)
        {
            if (node == null)
                return;
            if (node.Kind == HuntNodeKind.ImageHog)
            {
                PayPhotoFee(node, () => HuntImageHogBridge.Launch(node));
                return;
            }

            HuntLaunchRequest.SetNode(node.Index);
            HuntPopups.CloseAll();
            SceneManager.LoadScene(SceneFor(node));
        }

        public static string SceneFor(HuntNode node)
        {
            if (node == null)
                return HuntScenes.Home;
            switch (node.Kind)
            {
                case HuntNodeKind.Circuit: return HuntScenes.Circuit;
                case HuntNodeKind.Drift: return HuntScenes.Drift;
                default: return HuntScenes.Play;
            }
        }

        /// <summary>Win-popup button text for the node that comes next.</summary>
        public static string NextLabel(HuntNode next)
        {
            if (next == null)
                return "HOME";
            switch (next.Kind)
            {
                case HuntNodeKind.ImageHog:
                    var fee = PhotoFee(next);
                    return fee > 0 ? "PHOTO HUNT  " + fee : "PHOTO HUNT";
                case HuntNodeKind.Circuit: return "CIRCUIT";
                case HuntNodeKind.Drift: return "DRIFT";
                default: return "NEXT";
            }
        }

        /// <summary>Short kind tag for map / Home / intro ("PHOTO HUNT 2/3", "CIRCUIT", "DRIFT"); null for mosaics.</summary>
        public static string KindTag(HuntNode node)
        {
            if (node == null)
                return null;
            switch (node.Kind)
            {
                case HuntNodeKind.ImageHog:
                    return node.VisitCount > 1 ? "PHOTO HUNT " + node.Visit + "/" + node.VisitCount : "PHOTO HUNT";
                case HuntNodeKind.Circuit: return "CIRCUIT";
                case HuntNodeKind.Drift: return "DRIFT";
                default: return null;
            }
        }

        /// <summary>Daily special: same play scene, flagged so the win pays the daily reward.</summary>
        public static void LaunchDaily(HuntNode node)
        {
            if (node == null || node.Kind != HuntNodeKind.Mosaic)
                return;
            HuntLaunchRequest.SetDaily(node.Index);
            HuntPopups.CloseAll();
            SceneManager.LoadScene(HuntScenes.Play);
        }

        /// <summary>Coin entry fee of a playable photo hunt (0 for "coming soon" placeholders).</summary>
        public static int PhotoFee(HuntNode node)
        {
            if (HuntDebugConfig.FreePlay)
                return 0;
            if (node == null || node.Kind != HuntNodeKind.ImageHog || node.IsPlaceholder
                && !HuntImageHogBridge.IsSceneAvailable(node))
                return 0;
            return HuntEconomyRules.PhotoFee(HuntRoadmapService.ToughnessOf(node), HuntWallet.Tuning);
        }

        /// <summary>Charges the photo-hunt fee, then runs proceed. Short on coins: offers the free-coins
        /// ad / shop, and re-tries once the player has topped up.</summary>
        public static void PayPhotoFee(HuntNode node, System.Action proceed)
        {
            var fee = PhotoFee(node);
            if (fee <= 0)
            {
                proceed?.Invoke();
                return;
            }

            if (HuntWallet.TrySpend(HuntCurrencies.Coins, fee, "photo_fee"))
            {
                proceed?.Invoke();
                return;
            }

            HuntJams.NotEnoughCoins(fee, () => PayPhotoFee(node, proceed));
        }

        public static void GoHome()
        {
            HuntLaunchRequest.ResetToDefaults();
            HuntPopups.CloseAll();
            SceneManager.LoadScene(HuntScenes.Home);
        }

        /// <summary>True when this node is harder than the previous mosaic level.</summary>
        public static bool IsDifficultyUp(HuntNode node)
        {
            if (node == null || node.Kind != HuntNodeKind.Mosaic)
                return false;
            var prev = HuntRoadmapService.Previous(node);
            while (prev != null && prev.Kind != HuntNodeKind.Mosaic)
                prev = HuntRoadmapService.Previous(prev);
            return prev != null && HuntRoadmapService.ToughnessOf(node) > HuntRoadmapService.ToughnessOf(prev);
        }

        public static HuntLevelIntroPayload IntroFor(HuntNode node, HuntLevelDef def)
        {
            var hog = node != null && node.Kind == HuntNodeKind.ImageHog;
            var mode = node != null && node.IsMode;
            return new HuntLevelIntroPayload
            {
                Node = node,
                Title = def != null ? def.Title : HuntRoadmapService.TitleOf(node),
                Toughness = def != null ? def.Toughness : HuntRoadmapService.ToughnessOf(node),
                Targets = def != null ? def.TargetCount : 0,
                TimeLimit = def != null ? def.TimeLimitSeconds : (hog ? node.ImageHog.TimeLimitSeconds : 0f),
                BestStars = HuntSave.StarsFor(node),
                DifficultyUp = IsDifficultyUp(node),
                EraName = node != null ? HuntMapScreen.ChapterName(node.Chapter) : null,
                Waves = def != null ? def.WaveCount : 1,
                WaveSize = def != null ? def.WaveSize : 0,
                Silhouette = hog || mode ? null : HuntMapScreen.SilhouettePreview(node),
                // Photo hunts played in this scene (reveal sets) get boosts too; scene-based ones can't apply them.
                // Circuit / Drift have no powerup dock yet.
                BoostChoices = mode || hog && !HuntImageHogBridge.HasRevealSet(node) ? new HuntHintKind[0] : IntroBoosts()
            };
        }

        /// <summary>"Take with you" picks on the level card: unlocked Time Freeze / Spotlight. Boosts never cost a star.</summary>
        static HuntHintKind[] IntroBoosts()
        {
            var list = new System.Collections.Generic.List<HuntHintKind>(2);
            foreach (var kind in new[] { HuntHintKind.FreezeTime, HuntHintKind.LockOn })
                if (HuntHintStock.IsUnlocked(kind))
                    list.Add(kind);
            return list.ToArray();
        }
    }
}
