using UnityEngine;
using UnityEngine.UI;

namespace Game.Unity
{
    /// <summary>Arena timer as designed: glass pill (clock icon + glowing Orbitron digits) with a thin progress bar under it.
    /// Turns pink when urgent.</summary>
    public sealed class HuntTimerChip : MonoBehaviour
    {
        public const float ChipHeight = 120f;
        public const float BarWidth = 400f;

        Text _text;
        Image _icon;
        Image _edge;
        Image _fill;
        Outline _glow;
        bool _frozen;
        static readonly Color Ice = new Color(0.62f, 0.9f, 1f);

        /// <summary>Time Freeze: icy tint + snowflake icon; the digits hold.</summary>
        public void SetFrozen(bool frozen)
        {
            if (_frozen == frozen)
                return;
            _frozen = frozen;
            _icon.sprite = frozen ? HuntUiSprites.GlyphSnowflake : HuntUiSprites.GlyphClock;
            _icon.color = frozen ? Ice : HuntUiTheme.Current.glow;
            _edge.color = HuntUiTheme.WithAlpha(frozen ? Ice : HuntUiTheme.Current.glow, 0.9f);
            _fill.color = frozen ? Ice : HuntUiTheme.Current.glow;
            if (frozen)
                HuntTweener.Punch(transform, 0.12f, 0.35f);
        }

        public static HuntTimerChip Build(RectTransform parent)
        {
            var theme = HuntUiTheme.Current;
            var root = HuntUiKit.Rect("TimerChip", parent);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
            root.pivot = new Vector2(0.5f, 1f);
            root.sizeDelta = new Vector2(BarWidth, ChipHeight + 36f);
            root.anchoredPosition = new Vector2(0f, -18f);

            var chip = HuntUiKit.Rounded(root, "Chip", HuntUiTheme.WithAlpha(theme.deep, 0.82f), ChipHeight * 0.5f);
            HuntUiKit.Place(chip.rectTransform, new Vector2(0.5f, 1f), new Vector2(330f, ChipHeight), Vector2.zero, new Vector2(0.5f, 1f));
            var comp = root.gameObject.AddComponent<HuntTimerChip>();
            comp._edge = HuntUiKit.NeonEdge(chip.transform, theme.glow, ChipHeight * 0.5f, 0.9f);

            comp._icon = HuntUiKit.Icon(chip.transform, HuntUiSprites.GlyphClock, theme.glow, new Vector2(62f, 62f));
            comp._icon.rectTransform.anchorMin = comp._icon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            comp._icon.rectTransform.anchoredPosition = new Vector2(58f, 0f);

            comp._text = HuntUiKit.Label(chip.transform, "00:00", 62, Color.white, TextAnchor.MiddleCenter, false, FontStyle.Bold, true);
            comp._text.rectTransform.offsetMin = new Vector2(100f, 0f);
            comp._text.rectTransform.offsetMax = new Vector2(-24f, 0f);
            comp._text.horizontalOverflow = HorizontalWrapMode.Overflow;
            comp._glow = comp._text.gameObject.AddComponent<Outline>();
            comp._glow.effectColor = HuntUiTheme.WithAlpha(theme.glow, 0.35f);
            comp._glow.effectDistance = new Vector2(0f, 0f);
            var sh = comp._text.gameObject.AddComponent<Shadow>();
            sh.effectColor = HuntUiTheme.WithAlpha(theme.glow, 0.55f);
            sh.effectDistance = new Vector2(0f, -3f);

            var barBg = HuntUiKit.Rounded(root, "BarBg", HuntUiTheme.WithAlpha(theme.glow, 0.18f), 6f);
            HuntUiKit.Place(barBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(BarWidth * 0.6f, 12f), new Vector2(0f, 4f), new Vector2(0.5f, 0f));
            comp._fill = HuntUiKit.Rounded(barBg.transform, "Fill", theme.glow, 6f);
            comp._fill.rectTransform.anchorMin = Vector2.zero;
            comp._fill.rectTransform.anchorMax = new Vector2(1f, 1f);
            comp._fill.rectTransform.offsetMin = comp._fill.rectTransform.offsetMax = Vector2.zero;
            return comp;
        }

        public void SetTime(float seconds, bool urgent, float fraction)
        {
            var theme = HuntUiTheme.Current;
            var whole = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            _text.text = (whole / 60).ToString("00") + ":" + (whole % 60).ToString("00");
            var tint = _frozen ? Ice : urgent ? theme.danger : theme.glow;
            _icon.color = tint;
            _edge.color = HuntUiTheme.WithAlpha(tint, 0.9f);
            _text.color = _frozen ? Color.white : urgent ? new Color(1f, 0.85f, 0.9f) : Color.white;
            if (fraction >= 0f)
            {
                _fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
                _fill.color = tint;
            }
        }
    }
}
