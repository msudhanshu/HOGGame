using System;
using Game.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Unity
{
    /// <summary>Bottom dock of the four powerup buttons: glyph, name, owned-count badge or a coin price chip
    /// (priced for the current level's toughness), a padlock + "LV N" while locked, and a countdown ring
    /// while the effect runs. Pure view - the host decides what a press does.</summary>
    public sealed class HuntHintDock : MonoBehaviour
    {
        sealed class Slot
        {
            public HuntHintKind Kind;
            public RectTransform Root;
            public Button Button;
            public CanvasGroup Group;
            public Image Edge;
            public Image Glyph;
            public Text Name;
            public RectTransform CountBadge;
            public Text Count;
            public RectTransform PriceChip;
            public Text Price;
            public Image Ring;
            public RectTransform LockBadge;
            public Text LockText;
            public HuntIdlePulse Pulse;
            public Color Color;
            public bool Running;
        }

        readonly Slot[] _slots = new Slot[4];
        int _toughness = 1;
        public event Action<HuntHintKind> Pressed;

        public static Color ColorOf(HuntHintKind kind)
        {
            var t = HuntUiTheme.Current;
            switch (kind)
            {
                case HuntHintKind.WideLens: return t.info;
                case HuntHintKind.Radar: return t.violet;
                case HuntHintKind.FreezeTime: return t.glow;
                default: return t.accent;
            }
        }

        public static Sprite GlyphOf(HuntHintKind kind)
        {
            switch (kind)
            {
                case HuntHintKind.WideLens: return HuntUiSprites.GlyphMagnifier;
                case HuntHintKind.Radar: return HuntUiSprites.GlyphRadar;
                case HuntHintKind.FreezeTime: return HuntUiSprites.GlyphSnowflake;
                default: return HuntUiSprites.GlyphCrosshair;
            }
        }

        public static HuntHintDock Build(RectTransform parent)
        {
            var root = HuntUiKit.Rect("HintDock", parent);
            HuntUiKit.Stretch(root);
            root.offsetMin = new Vector2(20f, 10f);
            root.offsetMax = new Vector2(-20f, -10f);
            var layout = root.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 44f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            var dock = root.gameObject.AddComponent<HuntHintDock>();
            for (var i = 0; i < HuntHints.All.Length; i++)
                dock._slots[i] = dock.BuildSlot(root, HuntHints.All[i]);
            dock.Refresh();
            return dock;
        }

        Slot BuildSlot(RectTransform parent, HuntHintKind kind)
        {
            var theme = HuntUiTheme.Current;
            var color = ColorOf(kind);
            var slot = new Slot { Kind = kind, Color = color };

            var root = HuntUiKit.Rect(kind + "Hint", parent);
            slot.Root = root;
            slot.Group = root.gameObject.AddComponent<CanvasGroup>();
            var bg = HuntUiKit.Rounded(root, "Bg", HuntUiTheme.WithAlpha(theme.deep, 0.88f), 44f, true);
            HuntUiKit.Stretch(bg.rectTransform);
            slot.Edge = HuntUiKit.NeonEdge(bg.transform, color, 44f, 0.85f);
            var glow = HuntUiKit.Image(root, "Glow", HuntUiSprites.Radial, HuntUiTheme.WithAlpha(color, 0.22f));
            HuntUiKit.Place(glow.rectTransform, new Vector2(0.5f, 0.62f), new Vector2(150f, 150f));

            // countdown ring around the glyph while the effect runs
            slot.Ring = HuntUiKit.Image(root, "Ring", HuntUiSprites.Ring, HuntUiTheme.WithAlpha(color, 0.95f));
            HuntUiKit.Place(slot.Ring.rectTransform, new Vector2(0.5f, 0.64f), new Vector2(96f, 96f));
            slot.Ring.type = Image.Type.Filled;
            slot.Ring.fillMethod = Image.FillMethod.Radial360;
            slot.Ring.fillOrigin = (int)Image.Origin360.Top;
            slot.Ring.fillClockwise = false;
            slot.Ring.gameObject.SetActive(false);

            slot.Glyph = HuntUiKit.Icon(root, GlyphOf(kind), color, new Vector2(60f, 60f));
            slot.Glyph.rectTransform.anchorMin = slot.Glyph.rectTransform.anchorMax = new Vector2(0.5f, 0.64f);
            slot.Glyph.rectTransform.anchoredPosition = Vector2.zero;

            slot.Name = HuntUiKit.Label(root, HuntHints.Name(kind, HuntWallet.Tuning), 20, Color.white,
                TextAnchor.MiddleCenter, false, FontStyle.Bold, true);
            slot.Name.rectTransform.anchorMin = new Vector2(0f, 0f);
            slot.Name.rectTransform.anchorMax = new Vector2(1f, 0.32f);
            slot.Name.rectTransform.offsetMin = new Vector2(4f, 3f);
            slot.Name.rectTransform.offsetMax = new Vector2(-4f, 0f);
            slot.Name.resizeTextForBestFit = true;
            slot.Name.resizeTextMinSize = 14;
            slot.Name.resizeTextMaxSize = 20;

            // owned count (top-right)
            var badge = HuntUiKit.Image(root, "Count", HuntUiSprites.Circle, color);
            HuntUiKit.Place(badge.rectTransform, new Vector2(1f, 1f), new Vector2(42f, 42f), new Vector2(-4f, -4f));
            slot.CountBadge = badge.rectTransform;
            slot.Count = HuntUiKit.Label(badge.transform, "0", 26, theme.deep, TextAnchor.MiddleCenter, false,
                FontStyle.Bold, true);

            // empty -> coin price chip (top)
            var chip = HuntUiKit.Rounded(root, "Price", HuntUiTheme.WithAlpha(theme.accent, 1f), 28f);
            HuntUiKit.Place(chip.rectTransform, new Vector2(0.5f, 1f), new Vector2(124f, 40f), new Vector2(0f, 10f));
            slot.PriceChip = chip.rectTransform;
            var coin = HuntUiKit.CoinIcon(chip.transform, 30f);
            HuntUiKit.Place(coin, new Vector2(0f, 0.5f), new Vector2(30f, 30f), new Vector2(24f, 0f));
            slot.Price = HuntUiKit.Label(chip.transform, "0", 24, theme.deep, TextAnchor.MiddleCenter, false,
                FontStyle.Bold, true);
            slot.Price.rectTransform.offsetMin = new Vector2(38f, 0f);

            // locked -> padlock chip (top) with the unlock level
            var lockChip = HuntUiKit.Rounded(root, "Lock", HuntUiTheme.WithAlpha(theme.deep, 1f), 28f);
            HuntUiKit.Place(lockChip.rectTransform, new Vector2(0.5f, 1f), new Vector2(124f, 40f), new Vector2(0f, 10f));
            HuntUiKit.NeonEdge(lockChip.transform, HuntUiTheme.WithAlpha(Color.white, 0.6f), 28f, 0.6f);
            var padlock = HuntUiKit.Icon(lockChip.transform, HuntUiSprites.GlyphLock, Color.white, new Vector2(30f, 30f));
            padlock.rectTransform.anchorMin = padlock.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            padlock.rectTransform.anchoredPosition = new Vector2(24f, 0f);
            slot.LockBadge = lockChip.rectTransform;
            slot.LockText = HuntUiKit.Label(lockChip.transform, "LV 1", 22, Color.white, TextAnchor.MiddleCenter, false,
                FontStyle.Bold, true);
            slot.LockText.rectTransform.offsetMin = new Vector2(38f, 0f);

            slot.Button = root.gameObject.AddComponent<Button>();
            slot.Button.targetGraphic = bg;
            slot.Button.transition = Selectable.Transition.None;
            root.gameObject.AddComponent<HuntButtonJuice>();
            slot.Pulse = root.gameObject.AddComponent<HuntIdlePulse>();
            slot.Pulse.amount = 0.06f;
            slot.Pulse.enabled = false;
            var captured = kind;
            slot.Button.onClick.AddListener(() => Pressed?.Invoke(captured));
            return slot;
        }

        /// <summary>Toughness (1-5) of the level being played; prices on the chips follow it.</summary>
        public void SetToughness(int toughness)
        {
            _toughness = HuntHints.ClampToughness(toughness);
            Refresh();
        }

        /// <summary>Re-reads stock, prices and unlocks.</summary>
        public void Refresh()
        {
            for (var i = 0; i < _slots.Length; i++)
            {
                var s = _slots[i];
                if (s == null)
                    continue;
                var unlocked = HuntHintStock.IsUnlocked(s.Kind);
                var count = HuntHintStock.Count(s.Kind);
                s.LockBadge.gameObject.SetActive(!unlocked);
                s.CountBadge.gameObject.SetActive(unlocked && count > 0);
                s.PriceChip.gameObject.SetActive(unlocked && count <= 0);
                s.LockText.text = "LV " + HuntHintStock.UnlockLevel(s.Kind);
                s.Count.text = count.ToString();
                s.Price.text = HuntHintStock.Price(s.Kind, _toughness).ToString();
                s.Name.text = HuntHints.Name(s.Kind, HuntWallet.Tuning);
                s.Glyph.color = unlocked ? s.Color : HuntUiTheme.WithAlpha(Color.white, 0.35f);
                s.Edge.color = HuntUiTheme.WithAlpha(unlocked ? s.Color : Color.white, unlocked ? (s.Running ? 1f : 0.85f) : 0.25f);
                s.Group.alpha = unlocked ? 1f : 0.55f;
            }
        }

        /// <summary>Shows a slot's effect running: <paramref name="remainingFrac"/> 0..1 fills the countdown ring;
        /// a negative value = not running.</summary>
        public void SetRunning(HuntHintKind kind, float remainingFrac)
        {
            var s = Find(kind);
            if (s == null)
                return;
            var running = remainingFrac >= 0f;
            s.Ring.gameObject.SetActive(running);
            if (running)
                s.Ring.fillAmount = Mathf.Clamp01(remainingFrac);
            if (s.Running == running)
                return;
            s.Running = running;
            s.Edge.color = HuntUiTheme.WithAlpha(s.Color, running ? 1f : 0.85f);
            s.Glyph.rectTransform.localScale = running ? Vector3.one * 0.8f : Vector3.one;
        }

        public void ClearRunning()
        {
            for (var i = 0; i < _slots.Length; i++)
                if (_slots[i] != null)
                    SetRunning(_slots[i].Kind, -1f);
        }

        /// <summary>Draws the eye to a slot (just unlocked): gentle pulse for a few seconds.</summary>
        public void Highlight(HuntHintKind kind, float seconds = 4f)
        {
            var s = Find(kind);
            if (s == null)
                return;
            s.Pulse.enabled = true;
            HuntTweener.Delay(this, seconds, () =>
            {
                if (s.Pulse != null)
                    s.Pulse.enabled = false;
            });
        }

        public void SetInteractable(bool on)
        {
            for (var i = 0; i < _slots.Length; i++)
                if (_slots[i] != null)
                    _slots[i].Button.interactable = on;
        }

        /// <summary>Screen-space rect of a slot (flying-text anchor, tutorials).</summary>
        public RectTransform SlotRect(HuntHintKind kind) => Find(kind)?.Root;

        Slot Find(HuntHintKind kind)
        {
            for (var i = 0; i < _slots.Length; i++)
                if (_slots[i] != null && _slots[i].Kind == kind)
                    return _slots[i];
            return null;
        }
    }
}
