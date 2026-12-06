using Game.Core;
using Nixin.CrossPromo;
using Nixin.Game.Core;
using Nixin.Icons;
using Nixin.Monetization;
using Nixin.StoreEngagement;
using Nixin.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Unity
{
    /// <summary>Home + level map, code-built and themed (HuntUiTheme). Popups (shop, settings,
    /// chapter, coming soon) open through HuntPopups over this canvas.</summary>
    public sealed class HuntHomeScreen : MonoBehaviour
    {
        const string HomePanelName = "HomePanel";
        const string MapPanelName = "MapPanel";

        /// <summary>Canvas pixels held for the LevelPlay bottom banner (about 50dp on a phone).</summary>
        // Home tiles sit flush with the screen bottom; the banner (if any) overlays them instead of pushing the layout up.
        const float BannerReserve = 0f;

        [SerializeField] HuntCatalogAsset catalogAsset;

        static HuntHomeScreen _instance;

        RectTransform _home;
        RectTransform _map;
        CanvasGroup _homeGroup;
        CanvasGroup _mapGroup;
        HuntMapScreen _mapScreen;
        RectTransform _aboveBanner;
        Text _playSub;
        GameObject _dailyDot;
        RectTransform _gamesTile;
        GameObject _gamesDot;
        Image _preview;
        bool _mapOpen;

        void OnEnable()
        {
            GameServices.Entitlements.OnEntitlementChanged += OnEntitlementChanged;
            HuntBackgrounds.Changed += ApplyBackground;
            NixinCrossPromo.Changed += RefreshGamesTile;
        }

        void OnDisable()
        {
            GameServices.Entitlements.OnEntitlementChanged -= OnEntitlementChanged;
            HuntBackgrounds.Changed -= ApplyBackground;
            NixinCrossPromo.Changed -= RefreshGamesTile;
        }

        void Awake()
        {
            _instance = this;
        }

        void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
            Monetization.HideBanner();
        }

        void Start()
        {
            HuntUiInput.EnsureEventSystem();
            HuntMenuUi.EnsureCanvas(gameObject);
            var scaler = GetComponent<CanvasScaler>();
            if (scaler != null)
                scaler.matchWidthOrHeight = 0f;

            HuntRoadmapService.Use(catalogAsset);
            HuntWallet.EnsureStarterGrant();
            HuntCrossPromoHost.EnsureCreated();
            NixinAppUpdate.Init();
            NixinRateUs.Init();
            HuntAudio.EnsureMusic();

            HuntPopups.CloseAll();
            HuntPopups.Navigator.UnhandledBack = OnBack;

            Build();
            ApplyHomeBanner();
            RefreshHome();
            PlayIntro();
            GameServices.Analytics.TrackScreenView("HuntHomeScreen");
            ConsumePendingResult();
        }

        Image _bg;

        void ApplyBackground()
        {
            if (_bg == null)
                return;
            var theme = HuntUiTheme.Current;
            var def = HuntBackgrounds.Selected;
            _bg.sprite = HuntUiSprites.Gradient(def != null ? def.Top : theme.bgTop, def != null ? def.Bottom : theme.bgBottom);
        }

        public void Build()
        {
            HuntMenuUi.EnsureCanvas(gameObject);
            for (var i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);

            var theme = HuntUiTheme.Current;
            _bg = HuntUiKit.GradientBg(transform, theme.bgTop, theme.bgBottom);
            ApplyBackground();

            var safe = HuntUiKit.Stretch(HuntUiKit.Rect("SafeArea", transform));
            safe.gameObject.AddComponent<SafeAreaFitter>();
            _aboveBanner = HuntUiKit.Stretch(HuntUiKit.Rect("AboveBanner", safe));

            _home = HuntUiKit.Stretch(HuntUiKit.Rect(HomePanelName, _aboveBanner));
            _homeGroup = HuntUiKit.Group(_home.gameObject);
            BuildHome(_home);

            _map = HuntUiKit.Stretch(HuntUiKit.Rect(MapPanelName, _aboveBanner));
            _mapGroup = HuntUiKit.Group(_map.gameObject);
            _mapScreen = _map.gameObject.AddComponent<HuntMapScreen>();
            _mapScreen.Build(_map, OnNodePicked, CloseMap);
            _map.gameObject.SetActive(false);
        }

        const float MedalSize = 520f;
        /// <summary>Shared centre of the lens medallion and the time dials (anchored at the panel centre).</summary>
        static readonly Vector2 MedalCentre = new Vector2(0f, 70f);
        public const string GameTitle = "Hide In Time";

        void BuildHome(RectTransform panel)
        {
            var theme = HuntUiTheme.Current;
            // The time dials live in the same panel as the medallion so both share one centre (concentric).
            HuntUiKit.FloatingTiles(panel, 14, MedalCentre);

            var top = HuntUiKit.Rect("TopBar", panel);
            top.anchorMin = new Vector2(0f, 1f);
            top.anchorMax = new Vector2(1f, 1f);
            top.pivot = new Vector2(0.5f, 1f);
            top.sizeDelta = new Vector2(0f, 170f);
            var coins = HuntCurrencyPill.Build(top, HuntCurrencies.Coins, () => HuntPopups.Shop("home_coins"));
            HuntUiKit.Place((RectTransform)coins.transform, new Vector2(0f, 0.5f), new Vector2(300f, 92f), new Vector2(190f, 0f));
            var hints = HuntCurrencyPill.Build(top, HuntCurrencyPill.TotalHints, () => HuntPopups.Shop("home_hints"), 270f);
            HuntUiKit.Place((RectTransform)hints.transform, new Vector2(0f, 0.5f), new Vector2(270f, 92f), new Vector2(520f, 0f));
            var settings = HuntUiKit.IconButton(top, NixinIcons.Load(NixinIcons.Settings), theme.glow, 110f,
                () => HuntPopups.Settings("home"));
            HuntUiKit.Place(settings.Root, new Vector2(1f, 0.5f), new Vector2(110f, 110f), new Vector2(-90f, 0f));

            // Logo: tagline + single-line gold gradient title.
            var logo = HuntUiKit.Rect("Logo", panel);
            HuntUiKit.Place(logo, new Vector2(0.5f, 1f), new Vector2(1000f, 260f), new Vector2(0f, -250f), new Vector2(0.5f, 1f));
            if (theme.logo != null)
            {
                var art = HuntUiKit.Image(logo, "Art", theme.logo, Color.white);
                art.preserveAspect = true;
                HuntUiKit.Stretch(art.rectTransform);
            }
            else
            {
                var tagline = HuntUiKit.Label(logo, "HUNT THROUGH TIME", 34, theme.glow, TextAnchor.MiddleCenter, false,
                    FontStyle.Bold, true);
                tagline.rectTransform.anchorMin = new Vector2(0f, 0.74f);
                var title = HuntUiKit.Label(logo, GameTitle, 122, Color.white, TextAnchor.MiddleCenter, false, FontStyle.Bold, true);
                title.rectTransform.anchorMax = new Vector2(1f, 0.76f);
                title.horizontalOverflow = HorizontalWrapMode.Overflow;
                title.resizeTextForBestFit = true;
                title.resizeTextMinSize = 60;
                title.resizeTextMaxSize = 122;
                var grad = title.gameObject.AddComponent<HuntTextGradient>();
                grad.top = HuntUiTheme.Hex("#FFF2B8");
                grad.bottom = HuntUiTheme.Hex("#E08A00");
                var glow = title.gameObject.AddComponent<Shadow>();
                glow.effectColor = HuntUiTheme.WithAlpha(theme.accent, 0.5f);
                glow.effectDistance = new Vector2(0f, -4f);
            }

            logo.gameObject.AddComponent<HuntFloatBob>().amplitude = 8f;

            // Current-level medallion = lens. Concentric with the time dials (same centre); PLAY button sits under it.
            var medal = HuntUiKit.Rect("Medal", panel);
            HuntUiKit.Place(medal, new Vector2(0.5f, 0.5f), new Vector2(MedalSize, MedalSize), MedalCentre);
            var hit = HuntUiKit.Image(medal, "Hit", null, Color.clear, true);
            HuntUiKit.Stretch(hit.rectTransform, -30f);

            var lens = HuntUiKit.Rect("Lens", medal);
            HuntUiKit.Stretch(lens);
            var arm = HuntUiKit.Rect("HandleArm", lens);
            HuntUiKit.Place(arm, new Vector2(0.5f, 0.5f), Vector2.zero);
            arm.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var handle = HuntUiKit.Rounded(arm, "Handle", HuntUiTheme.Darken(theme.glow, 0.2f), 36f);
            HuntUiKit.Place(handle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(72f, 250f), new Vector2(0f, -MedalSize * 0.5f - 6f), new Vector2(0.5f, 1f));
            HuntUiKit.NeonEdge(handle.transform, theme.glow, 36f, 0.7f);
            var sway = lens.gameObject.AddComponent<HuntFloatBob>();
            sway.amplitude = 0f;
            sway.rotate = 8f;

            var halo = HuntUiKit.Image(medal, "Halo", HuntUiSprites.Radial, HuntUiTheme.WithAlpha(theme.glow, 0.55f));
            HuntUiKit.Stretch(halo.rectTransform, -MedalSize * 0.3f);
            var ring = HuntUiKit.Image(medal, "Ring", HuntUiSprites.Circle, theme.glow);
            HuntUiKit.Stretch(ring.rectTransform, -14f);
            var ringViolet = HuntUiKit.Image(medal, "RingTint", HuntUiSprites.RoundedFade, HuntUiTheme.WithAlpha(theme.violet, 0.0f));
            ringViolet.gameObject.SetActive(false);
            var gap = HuntUiKit.Image(medal, "Gap", HuntUiSprites.Circle, theme.deep);
            HuntUiKit.Stretch(gap.rectTransform, 6f);
            var inner = HuntUiKit.Image(medal, "Inner", HuntUiSprites.Circle, HuntUiTheme.Hex("#0B1C5A"));
            HuntUiKit.Stretch(inner.rectTransform, 22f);
            _preview = HuntUiKit.Image(medal, "Preview", null, theme.glow);
            _preview.preserveAspect = true;
            HuntUiKit.Stretch(_preview.rectTransform, MedalSize * 0.2f);

            var playBtn = HuntUiKit.Button(panel, "PLAY", theme.glow, new Vector2(640f, 180f), OnPlay, null, 70);
            playBtn.Root.name = "PlayButton";
            HuntUiKit.Place(playBtn.Root, new Vector2(0.5f, 0.5f), new Vector2(640f, 180f),
                MedalCentre + new Vector2(0f, -MedalSize * 0.5f - 150f));
            playBtn.Root.gameObject.AddComponent<HuntIdlePulse>().amount = 0.035f;
            playBtn.Label.rectTransform.offsetMin = new Vector2(0f, 46f);
            _playSub = HuntUiKit.Label(playBtn.Root, "ERA 1 · LEVEL 1", 30, HuntUiTheme.Hex("#0A2A5E"), TextAnchor.MiddleCenter,
                false, FontStyle.Bold, true);
            _playSub.rectTransform.offsetMax = new Vector2(0f, -112f);

            var playButton = medal.gameObject.AddComponent<Button>();
            playButton.targetGraphic = hit;
            playButton.transition = Selectable.Transition.None;
            playButton.onClick.AddListener(OnPlay);
            medal.gameObject.AddComponent<HuntButtonJuice>().pressedScale = 0.97f;

            // Levels: a tilted mosaic tile drifting in the background.
            var levels = HuntUiKit.GlassButton(panel, "LEVELS", theme.glow, new Vector2(225f, 174f), OpenMap, NixinIcons.Load(NixinIcons.Grid), 32, 44f, true);
            levels.Root.name = "LevelsTile";
            HuntUiKit.Place(levels.Root, new Vector2(0.2f, 0f), new Vector2(225f, 174f), new Vector2(0f, 140f));

            // Nixin Games: other studio games with Try It. Hidden until the list has a game; red dot while one is new.
            var games = HuntUiKit.GlassButton(panel, "", theme.violet, new Vector2(225f, 174f), OnGames, null, 32, 44f, true);
            var badge = HuntUiKit.Image(games.Root, "Badge", CrossPromoArt.BadgeStarSprite(), Color.white);
            badge.preserveAspect = true;
            badge.raycastTarget = false;
            HuntUiKit.Stretch(badge.rectTransform, 10f);
            games.Root.name = "GamesTile";
            HuntUiKit.Place(games.Root, new Vector2(0.8f, 0f), new Vector2(225f, 174f), new Vector2(0f, 140f));
            var dot = HuntUiKit.Image(games.Root, "NewDot", HuntUiSprites.Circle, theme.danger);
            HuntUiKit.Place(dot.rectTransform, new Vector2(1f, 1f), new Vector2(46f, 46f), new Vector2(-10f, -10f));
            _gamesTile = games.Root;
            _gamesDot = dot.gameObject;
            RefreshGamesTile();

            // Daily Hunt: today's special + login streak. Red dot while something is waiting.
            var daily = HuntUiKit.GlassButton(panel, "DAILY", theme.accent, new Vector2(225f, 174f), OpenDaily, HuntUiSprites.Star, 32, 44f, true);
            daily.Root.name = "DailyTile";
            HuntUiKit.Place(daily.Root, new Vector2(0.5f, 0f), new Vector2(225f, 174f), new Vector2(0f, 140f));
            var dailyDot = HuntUiKit.Image(daily.Root, "NewDot", HuntUiSprites.Circle, theme.danger);
            HuntUiKit.Place(dailyDot.rectTransform, new Vector2(1f, 1f), new Vector2(46f, 46f), new Vector2(-10f, -10f));
            _dailyDot = dailyDot.gameObject;

            // Trial modes, only while DebugConfig 'Show Trial Modes' is on: experimental drift hunt (moving targets, lock-on picks).
            if (HuntDebugConfig.ShowTrialModes)
            {
                var driftLab = HuntUiKit.Button(panel, "Drift (lab)", theme.danger, new Vector2(300f, 110f), OnDriftLab, fontSize: 40);
                driftLab.Root.name = "DriftLab";
                HuntUiKit.Place(driftLab.Root, new Vector2(0.5f, 0.28f), new Vector2(300f, 100f));
                var circuitLab = HuntUiKit.Button(panel, "Circuit (lab)", theme.success, new Vector2(300f, 110f), OnCircuitLab, fontSize: 36);
                circuitLab.Root.name = "CircuitLab";
                HuntUiKit.Place(circuitLab.Root, new Vector2(0.5f, 0.21f), new Vector2(300f, 100f));
            }
        }

        void OpenDaily()
        {
            GameServices.Analytics.TrackButtonClick("daily_hunt", "HuntHomeScreen");
            HuntPopups.Daily("home");
        }

        void OnDriftLab()
        {
            GameServices.Analytics.TrackButtonClick("drift_lab", "HuntHomeScreen");
            HuntPopups.CloseAll();
            UnityEngine.SceneManagement.SceneManager.LoadScene(HuntScenes.Drift);
        }

        void OnCircuitLab()
        {
            GameServices.Analytics.TrackButtonClick("circuit_lab", "HuntHomeScreen");
            HuntPopups.CloseAll();
            UnityEngine.SceneManagement.SceneManager.LoadScene(HuntScenes.Circuit);
        }

        void RefreshGamesTile()
        {
            if (_gamesTile == null)
                return;
            _gamesTile.gameObject.SetActive(NixinCrossPromo.IsAvailable);
            _gamesDot.SetActive(NixinCrossPromo.HasNew);
        }

        void OnGames()
        {
            GameServices.Analytics.TrackButtonClick("nixin_games", "HuntHomeScreen");
            HuntCrossPromoHost.Open();
        }

        void ApplyHomeBanner()
        {
            var adsOn = !Monetization.IsOwned(EntitlementKeys.RemoveAds);
            if (_aboveBanner != null)
                _aboveBanner.offsetMin = new Vector2(0f, adsOn ? BannerReserve : 0f);
            if (adsOn)
                Monetization.Request(HuntPlacements.HomeBanner);
            else
                Monetization.HideBanner();
        }

        void OnEntitlementChanged(string key)
        {
            if (key == EntitlementKeys.RemoveAds)
                ApplyHomeBanner();
        }

        void PlayIntro()
        {
            var items = new[] { "Logo", "Medal", "TopBar" };
            for (var i = 0; i < items.Length; i++)
            {
                var t = _home.Find(items[i]);
                if (t == null)
                    continue;
                t.localScale = Vector3.zero;
                HuntTweener.Scale(t, Vector3.zero, Vector3.one, 0.5f, Ease.OutBack, 0.05f + i * 0.08f);
            }
        }

        void RefreshHome()
        {
            var node = HuntSave.CurrentNode;
            if (node == null)
                return;
            if (_dailyDot != null)
                _dailyDot.SetActive(HuntDailyStore.HasAttention);
            var allDone = HuntSave.IsCleared(node);
            _playSub.text = allDone ? "ALL CLEARED · REPLAY" : HuntFlow.KindTag(node) ?? "ERA " + (node.Chapter + 1) + " · LEVEL " + node.Number;
            var def = HuntRoadmapService.LevelFor(node);
            _preview.sprite = null;
            _preview.enabled = false;
            if (def != null)
            {
                var stem = System.IO.Path.GetFileNameWithoutExtension(def.FileName);
                var tex = Resources.Load<Texture2D>(HuntContentResources.TextKey(HuntCatalogLoader.SilhouetteFolder, stem + ".png"));
                if (tex != null)
                {
                    _preview.sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                    _preview.enabled = true;
                }
            }
            else
            {
                _preview.sprite = HuntUiSprites.Star;
                _preview.color = HuntUiTheme.Current.accent;
                _preview.enabled = true;
            }
        }

        void OnPlay()
        {
            GameServices.Analytics.TrackButtonClick("play", "HuntHomeScreen");
            HuntFlow.Launch(HuntSave.CurrentNode);
        }

        void OnNodePicked(HuntNode node)
        {
            GameServices.Analytics.TrackButtonClick("map_node", "HuntHomeScreen");
            HuntFlow.Launch(node);
        }

        void OpenMap()
        {
            if (_mapOpen)
                return;
            _mapOpen = true;
            GameServices.Analytics.TrackButtonClick("select_levels", "HuntHomeScreen");
            _map.gameObject.SetActive(true);
            _mapScreen.FocusCurrent();
            var width = ((RectTransform)transform).rect.width;
            HuntTweener.Move(_map, new Vector2(width, 0f), Vector2.zero, 0.35f, Ease.OutCubic);
            HuntTweener.Fade(_mapGroup, 0f, 1f, 0.25f);
            HuntTweener.Fade(_homeGroup, 1f, 0f, 0.2f, 0f, () => _home.gameObject.SetActive(false));
        }

        void CloseMap()
        {
            if (!_mapOpen)
                return;
            _mapOpen = false;
            _home.gameObject.SetActive(true);
            RefreshHome();
            var width = ((RectTransform)transform).rect.width;
            HuntTweener.Fade(_homeGroup, 0f, 1f, 0.25f);
            HuntTweener.Move(_map, Vector2.zero, new Vector2(width, 0f), 0.3f, Ease.InQuad, 0f,
                () => _map.gameObject.SetActive(false));
        }

        void OnBack()
        {
            if (HuntSettingsLauncher.TryHandleBack())
                return;
            if (NixinStoreEngagement.TryHandleBack())
                return;
            if (HuntCrossPromoHost.TryHandleBack())
                return;
            if (_mapOpen)
            {
                if (!_mapScreen.TryCloseDrawer())
                    CloseMap();
            }
            else
                AppShell.Minimize();
        }

        /// <summary>Applies an image-HOG result (scene or placeholder): stars, chest coins,
        /// unlock, then the Chapter Complete popup.</summary>
        public static void ConsumePendingResult()
        {
            var result = HuntImageHogBridge.TakePending();
            if (result == null)
                return;
            var node = HuntRoadmapService.Node(result.NodeIndex);
            if (node == null || node.Kind != HuntNodeKind.ImageHog)
                return;
            HuntAnalytics.ImageHogComplete(node.ImageHog.Id, result.Success);
            if (!result.Success)
            {
                HuntToast.Show("So close! Try the Photo Hunt again.");
                return;
            }

            var tuning = HuntWallet.Tuning;
            var stars = result.TimeLeftFraction > 0f ? HuntEconomyRules.StarsFor(result.TimeLeftFraction, result.HintsUsed, tuning) : 0;
            var prevBest = HuntSave.StarsFor(node);
            var first = HuntSave.RecordWin(node, stars);
            if (first)
                NixinRateUs.ReportLevelCompleted();
            var coins = HuntEconomyRules.CoinsForPhoto(stars, first, prevBest, tuning);
            HuntCurrencyPill.HoldOn(HuntCurrencies.Coins, coins);
            HuntWallet.Earn(HuntCurrencies.Coins, coins, "chapter_chest");
            var next = HuntRoadmapService.Next(node);
            var closesChapter = next == null || next.Chapter != node.Chapter;
            HuntPopups.Chapter(new HuntChapterPayload
            {
                Chapter = node.Chapter,
                Coins = coins,
                Title = closesChapter ? null : "Photo Hunt Cleared!",
                OnContinue = () =>
                {
                    if (_instance == null)
                        return;
                    _instance.RefreshHome();
                    if (_instance._mapOpen)
                    {
                        _instance._mapScreen.Rebuild();
                        _instance._mapScreen.ScrollTo(HuntSave.CurrentNode);
                    }
                }
            });
        }
    }
}
