using System;
using System.Collections.Generic;
using Game.Core.Circuit;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Unity.Circuit
{
    /// <summary>
    /// Code-built uGUI for the circuit bench: top bar (back, title, fixed count, mistakes, timer), bottom bar
    /// (colour-code legend, POWER), a message banner, and two modals: the parts tray for swaps and the
    /// resistor colour-code card.
    /// </summary>
    public sealed class CircuitHud : MonoBehaviour
    {
        public const float ReferenceWidth = 1080f;
        public const float ReferenceHeight = 1920f;
        /// <summary>Canvas units the bars take (used to frame the board between them).</summary>
        public const float TopBar = 210f;
        public const float BottomBar = 300f;
        /// <summary>Extra canvas units under the top bar while the wave strip is shown.</summary>
        public const float WaveStrip = 150f;

        public event Action BackPressed;
        public event Action PowerPressed;

        RectTransform _root;
        Text _title;
        Text _progress;
        Text _mistakes;
        Text _timer;
        Text _banner;
        CanvasGroup _bannerGroup;
        HuntKitButton _power;
        RectTransform _modal;
        Action<int> _trayPick;
        RectTransform _waves;
        Text _waveHeader;
        readonly List<Image> _chipBg = new List<Image>();
        readonly List<Text> _chipText = new List<Text>();
        const int MaxChips = 3;

        public bool ModalOpen => _modal != null;
        public RectTransform Root => _root;

        public static CircuitHud Create()
        {
            var go = new GameObject("CircuitHUD");
            var hud = go.AddComponent<CircuitHud>();
            hud.Build();
            return hud;
        }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            _root = (RectTransform)transform;

            var theme = HuntUiTheme.Current;
            var safe = HuntUiKit.Rect("Safe", _root);
            HuntUiKit.Stretch(safe);
            HuntSafeTopInset.Ensure(safe, true);

            // Top bar
            var top = HuntUiKit.Rect("TopBar", safe);
            top.anchorMin = new Vector2(0f, 1f);
            top.anchorMax = new Vector2(1f, 1f);
            top.pivot = new Vector2(0.5f, 1f);
            top.sizeDelta = new Vector2(0f, TopBar);
            var topBg = HuntUiKit.Image(top, "Bg", HuntUiSprites.White, HuntUiTheme.WithAlpha(theme.deep, 0.82f), true);
            HuntUiKit.Stretch(topBg.rectTransform);

            var back = HuntUiKit.GlassButton(top, "‹", theme.info, new Vector2(130f, 130f), () => BackPressed?.Invoke(), fontSize: 72);
            HuntUiKit.Place(back.Root, new Vector2(0f, 0.5f), new Vector2(130f, 130f), new Vector2(95f, 0f));

            _title = HuntUiKit.Label(top, "", 46, theme.ink, TextAnchor.UpperCenter, true, FontStyle.Bold, true);
            HuntUiKit.Place(_title.rectTransform, new Vector2(0.5f, 1f), new Vector2(640f, 70f), new Vector2(0f, -45f));
            _progress = HuntUiKit.Label(top, "", 38, theme.success, TextAnchor.MiddleCenter);
            HuntUiKit.Place(_progress.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(640f, 56f), new Vector2(0f, -22f));
            _mistakes = HuntUiKit.Label(top, "", 30, theme.inkSoft, TextAnchor.MiddleCenter);
            HuntUiKit.Place(_mistakes.rectTransform, new Vector2(0.5f, 0f), new Vector2(640f, 44f), new Vector2(0f, 30f));

            _timer = HuntUiKit.Label(top, "", 52, theme.accent, TextAnchor.MiddleRight, true, FontStyle.Bold, true);
            HuntUiKit.Place(_timer.rectTransform, new Vector2(1f, 0.5f), new Vector2(220f, 90f), new Vector2(-130f, 0f));

            // Bottom bar
            var bottom = HuntUiKit.Rect("BottomBar", _root);
            bottom.anchorMin = new Vector2(0f, 0f);
            bottom.anchorMax = new Vector2(1f, 0f);
            bottom.pivot = new Vector2(0.5f, 0f);
            bottom.sizeDelta = new Vector2(0f, BottomBar);
            var bottomBg = HuntUiKit.Image(bottom, "Bg", HuntUiSprites.White, HuntUiTheme.WithAlpha(theme.deep, 0.82f), true);
            HuntUiKit.Stretch(bottomBg.rectTransform);

            var codes = HuntUiKit.GlassButton(bottom, "CODES", theme.info, new Vector2(250f, 130f), ShowLegend, fontSize: 36);
            HuntUiKit.Place(codes.Root, new Vector2(0f, 0.5f), new Vector2(250f, 130f), new Vector2(170f, 10f));

            _power = HuntUiKit.Button(bottom, "POWER", theme.success, new Vector2(440f, 170f), () => PowerPressed?.Invoke(), fontSize: 56);
            HuntUiKit.Place(_power.Root, new Vector2(0.5f, 0.5f), new Vector2(440f, 170f), new Vector2(90f, 10f));

            // Wave strip (under the top bar; hidden unless the level uses target waves)
            _waves = HuntUiKit.Rect("WaveStrip", safe);
            _waves.anchorMin = new Vector2(0f, 1f);
            _waves.anchorMax = new Vector2(1f, 1f);
            _waves.pivot = new Vector2(0.5f, 1f);
            _waves.anchoredPosition = new Vector2(0f, -TopBar);
            _waves.sizeDelta = new Vector2(0f, WaveStrip);
            var wavesBg = HuntUiKit.Image(_waves, "Bg", HuntUiSprites.White, HuntUiTheme.WithAlpha(theme.deep, 0.7f), false);
            HuntUiKit.Stretch(wavesBg.rectTransform);
            _waveHeader = HuntUiKit.Label(_waves, "", 30, theme.accent, TextAnchor.MiddleCenter, true, FontStyle.Bold, true);
            HuntUiKit.Place(_waveHeader.rectTransform, new Vector2(0.5f, 1f), new Vector2(900f, 44f), new Vector2(0f, -8f));
            for (var i = 0; i < MaxChips; i++)
            {
                var bg = HuntUiKit.Rounded(_waves, "Chip" + i, theme.panel, 28f);
                HuntUiKit.Place(bg.rectTransform, new Vector2(0.5f, 0f), new Vector2(330f, 74f), new Vector2((i - 1) * 345f, 16f));
                var t = HuntUiKit.Label(bg.rectTransform, "", 26, theme.ink, TextAnchor.MiddleCenter);
                HuntUiKit.Stretch(t.rectTransform);
                _chipBg.Add(bg);
                _chipText.Add(t);
            }

            _waves.gameObject.SetActive(false);

            // Banner
            _banner = HuntUiKit.Label(_root, "", 44, theme.ink, TextAnchor.MiddleCenter, true, FontStyle.Bold, true);
            HuntUiKit.Place(_banner.rectTransform, new Vector2(0.5f, 0f), new Vector2(1000f, 120f), new Vector2(0f, BottomBar + 70f));
            _bannerGroup = HuntUiKit.Group(_banner.gameObject);
            _bannerGroup.alpha = 0f;
        }

        public bool WavesShown => _waves != null && _waves.gameObject.activeSelf;

        public void ShowWaves(bool on) => _waves.gameObject.SetActive(on);

        /// <summary>Header plus up to three chips. Empty text hides a chip; done chips turn green.</summary>
        public void SetWaves(string header, IReadOnlyList<string> texts, IReadOnlyList<bool> done)
        {
            var theme = HuntUiTheme.Current;
            _waveHeader.text = header;
            for (var i = 0; i < MaxChips; i++)
            {
                var on = i < texts.Count;
                _chipBg[i].gameObject.SetActive(on);
                if (!on)
                    continue;
                var d = done[i];
                _chipBg[i].color = d ? HuntUiTheme.WithAlpha(theme.success, 0.55f) : theme.panel;
                _chipText[i].text = (d ? "✓ " : "") + texts[i];
                _chipText[i].color = d ? theme.ink : theme.ink;
            }
        }

        public void PopWaves() => HuntTweener.Punch(_waves, 0.2f);

        public void SetTitle(string title) => _title.text = title;

        public void SetProgress(int fixedCount, int total, int mistakes)
        {
            _progress.text = "Faults fixed  " + fixedCount + " / " + total;
            _mistakes.text = mistakes > 0 ? "Mistakes " + mistakes : "Find the faults with the lens";
        }

        public void SetTimer(float seconds, bool urgent)
        {
            var s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            _timer.text = (s / 60) + ":" + (s % 60).ToString("00");
            _timer.color = urgent ? HuntUiTheme.Current.danger : HuntUiTheme.Current.accent;
        }

        public void SetPowerInteractable(bool on)
        {
            if (_power != null)
                _power.Button.interactable = on;
        }

        public void Punch(bool power)
        {
            HuntTweener.Punch(power ? _power.Root : _progress.transform, 0.18f);
        }

        public void Banner(string text, Color color, float seconds = 2.2f)
        {
            _banner.text = text;
            _banner.color = color;
            HuntTweener.Kill(_bannerGroup);
            _bannerGroup.alpha = 1f;
            HuntTweener.Punch(_banner.transform, 0.12f);
            HuntTweener.Fade(_bannerGroup, 1f, 0f, 0.4f, seconds);
        }

        // ------------------------------------------------------------------ modals

        public void CloseModal()
        {
            if (_modal != null)
                Destroy(_modal.gameObject);
            _modal = null;
            _trayPick = null;
        }

        RectTransform OpenModal(Vector2 cardSize, out RectTransform card)
        {
            CloseModal();
            var theme = HuntUiTheme.Current;
            _modal = HuntUiKit.Rect("Modal", _root);
            HuntUiKit.Stretch(_modal);
            var dim = HuntUiKit.Image(_modal, "Dim", HuntUiSprites.White, new Color(0f, 0f, 0f, 0.62f), true);
            HuntUiKit.Stretch(dim.rectTransform);
            var cardImg = HuntUiKit.Card(_modal, cardSize, theme.panel);
            card = cardImg.rectTransform;
            HuntUiKit.NeonEdge(card, theme.glow, 48f, 0.7f);
            HuntTweener.Scale(card, Vector3.one * 0.85f, Vector3.one, 0.22f);
            return _modal;
        }

        /// <summary>
        /// Swap tray: shows the fitted part's board label and the candidate replacements. Resistors are drawn
        /// as a small banded icon plus the value in plain text, so no colour-code maths is needed.
        /// </summary>
        public void ShowTray(CircuitPartDef part, CircuitFaultDef fault, Action<int> onPick, Action onCancel)
        {
            var theme = HuntUiTheme.Current;
            var resistor = fault.Kind == CircuitFaultKind.WrongResistor;
            var rows = fault.Choices.Count;
            OpenModal(new Vector2(940f, 420f + rows * 170f), out var card);
            _trayPick = onPick;

            var title = HuntUiKit.Label(card, resistor ? "Swap resistor " + part.RefDes : "Replace capacitor " + part.RefDes, 50, theme.ink,
                TextAnchor.MiddleCenter, true, FontStyle.Bold, true);
            HuntUiKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(860f, 80f), new Vector2(0f, -70f));
            var hint = HuntUiKit.Label(card,
                resistor
                    ? "Board label says " + part.RefDes + " = " + part.Value + ". Pick the matching resistor."
                    : "The can is blown. Board label says " + part.Value + ".",
                32, theme.inkSoft, TextAnchor.MiddleCenter);
            HuntUiKit.Place(hint.rectTransform, new Vector2(0.5f, 1f), new Vector2(860f, 90f), new Vector2(0f, -150f));

            for (var i = 0; i < rows; i++)
            {
                var index = i;
                var y = -250f - i * 170f;
                var slot = HuntUiKit.GlassButton(card, "", theme.info, new Vector2(820f, 150f), () => _trayPick?.Invoke(index));
                HuntUiKit.Place(slot.Root, new Vector2(0.5f, 1f), new Vector2(820f, 150f), new Vector2(0f, y));
                if (resistor)
                    ResistorIcon(slot.Root, fault.Choices[i]);
                else
                    CapIcon(slot.Root, fault.Choices[i]);
            }

            var cancel = HuntUiKit.GlassButton(card, "BACK", theme.danger, new Vector2(320f, 110f), () =>
            {
                CloseModal();
                onCancel?.Invoke();
            }, fontSize: 36);
            HuntUiKit.Place(cancel.Root, new Vector2(0.5f, 0f), new Vector2(320f, 110f), new Vector2(0f, 85f));
        }

        static void ResistorIcon(RectTransform parent, long ohms)
        {
            var theme = HuntUiTheme.Current;
            var lead = new Color(0.78f, 0.8f, 0.82f);
            var leadImg = HuntUiKit.Image(parent, "Leads", HuntUiSprites.White, lead);
            HuntUiKit.Place(leadImg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(330f, 10f), new Vector2(-210f, 0f));
            var body = HuntUiKit.Rounded(parent, "Body", new Color(0.85f, 0.75f, 0.54f), 30f);
            HuntUiKit.Place(body.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(240f, 70f), new Vector2(-210f, 0f));
            var label = HuntUiKit.Label(parent, ResistorCode.Format(ohms) + " Ω", 60, theme.ink, TextAnchor.MiddleLeft, false, FontStyle.Bold, true);
            HuntUiKit.Place(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(300f, 100f), new Vector2(190f, 0f));
            var bands = ResistorCode.Encode(ohms);
            float[] xs = { -85f, -48f, -14f, 72f };
            for (var i = 0; i < bands.Length; i++)
            {
                var band = HuntUiKit.Image(body.rectTransform, "Band" + i, HuntUiSprites.White, CircuitPalette.Band(bands[i]));
                HuntUiKit.Place(band.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(18f, i == 0 || i == bands.Length - 1 ? 70f : 62f), new Vector2(xs[i], 0f));
            }
        }

        static void CapIcon(RectTransform parent, long microfarads)
        {
            var theme = HuntUiTheme.Current;
            var can = HuntUiKit.Image(parent, "Can", HuntUiSprites.Circle, new Color(0.11f, 0.24f, 0.49f));
            HuntUiKit.Place(can.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(110f, 110f), new Vector2(-200f, 0f));
            var top = HuntUiKit.Image(can.rectTransform, "Top", HuntUiSprites.Circle, new Color(0.8f, 0.82f, 0.85f));
            HuntUiKit.Place(top.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(80f, 80f));
            var label = HuntUiKit.Label(parent, microfarads + " µF", 52, theme.ink, TextAnchor.MiddleLeft, false, FontStyle.Bold, true);
            HuntUiKit.Place(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(360f, 100f), new Vector2(60f, 0f));
        }

        static readonly string[] Multipliers = { "×1", "×10", "×100", "×1k", "×10k", "×100k", "×1M", "×10M", "×100M", "×1G" };

        public void ShowLegend()
        {
            var theme = HuntUiTheme.Current;
            OpenModal(new Vector2(940f, 1500f), out var card);
            var title = HuntUiKit.Label(card, "RESISTOR COLOUR CODE", 46, theme.ink, TextAnchor.MiddleCenter, true, FontStyle.Bold, true);
            HuntUiKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(860f, 80f), new Vector2(0f, -70f));
            var how = HuntUiKit.Label(card, "Band 1 & 2 = digits, band 3 = multiplier, gold = ±5%\nYellow Violet Red = 47 × 100 = 4.7k", 30, theme.inkSoft);
            HuntUiKit.Place(how.rectTransform, new Vector2(0.5f, 1f), new Vector2(860f, 100f), new Vector2(0f, -150f));

            for (var d = 0; d <= 9; d++)
            {
                var y = -250f - d * 108f;
                var sw = HuntUiKit.Rounded(card, "Swatch", CircuitPalette.Band((BandColor)d), 16f);
                HuntUiKit.Place(sw.rectTransform, new Vector2(0.5f, 1f), new Vector2(150f, 80f), new Vector2(-280f, y));
                var name = HuntUiKit.Label(card, ((BandColor)d).ToString(), 38, theme.ink, TextAnchor.MiddleLeft);
                HuntUiKit.Place(name.rectTransform, new Vector2(0.5f, 1f), new Vector2(260f, 80f), new Vector2(-40f, y));
                var digit = HuntUiKit.Label(card, d.ToString(), 44, theme.accent, TextAnchor.MiddleCenter, false, FontStyle.Bold, true);
                HuntUiKit.Place(digit.rectTransform, new Vector2(0.5f, 1f), new Vector2(100f, 80f), new Vector2(150f, y));
                var mult = HuntUiKit.Label(card, Multipliers[d], 38, theme.info, TextAnchor.MiddleLeft);
                HuntUiKit.Place(mult.rectTransform, new Vector2(0.5f, 1f), new Vector2(180f, 80f), new Vector2(310f, y));
            }

            var close = HuntUiKit.Button(card, "GOT IT", theme.success, new Vector2(360f, 120f), CloseModal, fontSize: 42);
            HuntUiKit.Place(close.Root, new Vector2(0.5f, 0f), new Vector2(360f, 120f), new Vector2(0f, 90f));
        }

        /// <summary>Fraction of the screen height the bars cover (bottom, top) for camera framing.</summary>
        public void BarFractions(out float bottom, out float top)
        {
            var scale = _root.rect.height > 1f ? 1f / _root.rect.height : 1f / ReferenceHeight;
            bottom = BottomBar * scale;
            top = (TopBar + (WavesShown ? WaveStrip : 0f)) * scale;
            var safeTop = Screen.height > 0 ? (Screen.height - Screen.safeArea.yMax) / Screen.height : 0f;
            top += safeTop;
        }
    }
}
