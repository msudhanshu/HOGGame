using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.Unity
{
    /// <summary>
    /// Four small chevrons at the middle of each edge of the play viewport. An arrow shows only while the board can
    /// still scroll that way; pressing and holding it scrolls the board (HuntBoardCamera.SetHoldScroll).
    /// </summary>
    public sealed class HuntPanArrows : MonoBehaviour
    {
        const float ButtonSize = 84f;
        const float EdgeGap = 14f;

        sealed class Arrow
        {
            public Vector2Int Dir;
            public RectTransform Rect;
            public CanvasGroup Group;
            public HuntHoldButton Button;
        }

        readonly Arrow[] _arrows = new Arrow[4];
        HuntBoardCamera _board;
        static Sprite _chevron;

        public static HuntPanArrows Build(RectTransform parent)
        {
            var root = HuntUiKit.Stretch(HuntUiKit.Rect("PanArrows", parent));
            var arrows = root.gameObject.AddComponent<HuntPanArrows>();
            arrows.Create(root);
            return arrows;
        }

        public void Bind(HuntBoardCamera board)
        {
            ReleaseAll();
            _board = board;
        }

        void Create(RectTransform root)
        {
            var theme = HuntUiTheme.Current;
            var dirs = new[] { new Vector2Int(-1, 0), new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
            for (var i = 0; i < dirs.Length; i++)
            {
                var dir = dirs[i];
                var rect = HuntUiKit.Rect("Arrow_" + dir.x + "_" + dir.y, root);
                rect.sizeDelta = new Vector2(ButtonSize, ButtonSize);
                var bg = HuntUiKit.Image(rect, "Bg", HuntUiSprites.Circle, new Color(0.04f, 0.05f, 0.09f, 0.42f), true);
                HuntUiKit.Stretch(bg.rectTransform);
                var ring = HuntUiKit.Image(rect, "Ring", HuntUiSprites.Ring, HuntUiTheme.WithAlpha(theme.glow, 0.7f));
                HuntUiKit.Stretch(ring.rectTransform);
                var glyph = HuntUiKit.Image(rect, "Chevron", Chevron(), Color.white);
                HuntUiKit.Stretch(glyph.rectTransform, 14f);
                glyph.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                var pulse = glyph.gameObject.AddComponent<HuntIdlePulse>();
                pulse.amount = 0.08f;
                pulse.speed = 3f;

                var button = rect.gameObject.AddComponent<HuntHoldButton>();
                var arrow = new Arrow { Dir = dir, Rect = rect, Group = HuntUiKit.Group(rect.gameObject), Button = button };
                var captured = arrow;
                button.HoldChanged = held =>
                {
                    if (_board != null)
                        _board.SetHoldScroll(held ? new Vector2(captured.Dir.x, captured.Dir.y) : Vector2.zero);
                };
                arrow.Group.alpha = 0f;
                arrow.Group.blocksRaycasts = false;
                _arrows[i] = arrow;
            }
        }

        void LateUpdate()
        {
            var cam = _board != null ? _board.Cam : null;
            var live = cam != null && _board.isActiveAndEnabled && _board.CanScroll && _board.PanningAllowed;
            var rect = cam != null ? cam.rect : new Rect(0f, 0f, 1f, 1f);
            for (var i = 0; i < _arrows.Length; i++)
            {
                var a = _arrows[i];
                if (a == null)
                    continue;
                Place(a, rect);
                var show = live && _board.CanScrollToward(a.Dir.x, a.Dir.y);
                var k = 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
                a.Group.alpha = Mathf.Lerp(a.Group.alpha, show ? 1f : 0f, k);
                var wasBlocking = a.Group.blocksRaycasts;
                a.Group.blocksRaycasts = show && a.Group.alpha > 0.3f;
                if (wasBlocking && !a.Group.blocksRaycasts)
                    a.Button.Release(); // arrow vanished under the finger (reached the end / paused)
            }
        }

        static void Place(Arrow a, Rect view)
        {
            var d = a.Dir;
            var anchor = new Vector2(
                d.x < 0 ? 0f : (d.x > 0 ? 1f : 0.5f),
                d.y > 0 ? view.yMax : (d.y < 0 ? view.yMin : view.center.y));
            var r = a.Rect;
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = new Vector2(d.x < 0 ? 0f : (d.x > 0 ? 1f : 0.5f), d.y > 0 ? 1f : (d.y < 0 ? 0f : 0.5f));
            // Inset from the edge it sits on: left arrow +gap, right arrow -gap, top arrow -gap, bottom arrow +gap.
            r.anchoredPosition = new Vector2(-d.x * EdgeGap, -d.y * EdgeGap);
        }

        void ReleaseAll()
        {
            for (var i = 0; i < _arrows.Length; i++)
                if (_arrows[i] != null)
                    _arrows[i].Button.Release();
        }

        void OnDisable() => ReleaseAll();

        /// <summary>Soft-edged right-pointing chevron (rotated per arrow).</summary>
        static Sprite Chevron()
        {
            if (_chevron != null)
                return _chevron;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = "HuntPanChevron",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var a = new Vector2(0.38f, 0.22f);
            var b = new Vector2(0.64f, 0.5f);
            var c = new Vector2(0.38f, 0.78f);
            const float half = 0.055f;
            const float soft = 1.6f / n;
            var px = new Color32[n * n];
            for (var y = 0; y < n; y++)
            {
                for (var x = 0; x < n; x++)
                {
                    var p = new Vector2((x + 0.5f) / n, (y + 0.5f) / n);
                    var d = Mathf.Min(SegDist(p, a, b), SegDist(p, b, c));
                    var alpha = Mathf.Clamp01((half + soft - d) / (soft * 2f));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            _chevron = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return _chevron;
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }
    }

    /// <summary>Press-and-hold button: reports held=true on press, false on release (also if it is disabled while held).</summary>
    public sealed class HuntHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public System.Action<bool> HoldChanged;
        bool _held;

        public void OnPointerDown(PointerEventData eventData)
        {
            _held = true;
            HoldChanged?.Invoke(true);
        }

        public void OnPointerUp(PointerEventData eventData) => Release();

        public void Release()
        {
            if (!_held)
                return;
            _held = false;
            HoldChanged?.Invoke(false);
        }

        void OnDisable() => Release();
    }
}
