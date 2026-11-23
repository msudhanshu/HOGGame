using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Unity
{
    /// <summary>Code-built HUD for PCB Dive: score, streak, lives, pause and the "tap this part" panel.</summary>
    public sealed class PcbHud
    {
        sealed class Float
        {
            public RectTransform Rt;
            public Text Text;
            public float Age;
        }

        public event Action PauseRequested;

        Canvas _canvas;
        Font _font;
        Text _score, _streak, _targetName;
        Image _swatch, _swatchBack, _damage;
        RectTransform _panel;
        readonly List<Image> _hearts = new List<Image>();
        readonly List<Float> _floats = new List<Float>();
        float _targetPulse, _damagePulse;
        string _shownScore = "";

        public bool Built => _canvas != null;

        public void Build(Transform parent, int lives)
        {
            Destroy();
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("PcbHud", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 20;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            var sf = Mathf.Sqrt((Screen.width / 1080f) * (Screen.height / 1920f));
            var inset = Mathf.Max(0f, Screen.height - Screen.safeArea.yMax) / Mathf.Max(0.01f, sf);
            var top = -(40f + inset);

            _damage = Img(go.transform, "Damage", new Color(1f, 0.1f, 0.1f, 0f));
            Stretch(_damage.rectTransform);

            _score = Lbl(go.transform, "Score", "0", 84, FontStyle.Bold, Color.white);
            Anchor(_score.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, top - 20f), new Vector2(500f, 110f));
            _streak = Lbl(go.transform, "Streak", "", 44, FontStyle.Bold, new Color(1f, 0.9f, 0.4f));
            Anchor(_streak.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, top - 120f), new Vector2(500f, 60f));

            _hearts.Clear();
            for (var i = 0; i < lives; i++)
            {
                var h = Img(go.transform, "Heart" + i, new Color(1f, 0.3f, 0.4f));
                Anchor(h.rectTransform, new Vector2(0f, 1f), new Vector2(70f + i * 70f, top - 50f), new Vector2(46f, 46f));
                h.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                _hearts.Add(h);
            }

            var pause = Img(go.transform, "Pause", new Color(0f, 0f, 0f, 0.35f));
            pause.raycastTarget = true;
            Anchor(pause.rectTransform, new Vector2(1f, 1f), new Vector2(-80f, top - 50f), new Vector2(90f, 90f));
            var btn = pause.gameObject.AddComponent<Button>();
            btn.targetGraphic = pause;
            btn.onClick.AddListener(() => PauseRequested?.Invoke());
            Stretch(Lbl(pause.transform, "Label", "II", 44, FontStyle.Bold, Color.white).rectTransform);

            var panel = Img(go.transform, "TargetPanel", new Color(0f, 0f, 0f, 0.45f));
            _panel = panel.rectTransform;
            Anchor(_panel, new Vector2(0.5f, 1f), new Vector2(0f, top - 270f), new Vector2(720f, 150f));
            _swatchBack = Img(panel.transform, "SwatchBack", Color.white);
            Anchor(_swatchBack.rectTransform, new Vector2(0f, 0.5f), new Vector2(95f, 0f), new Vector2(110f, 110f));
            _swatch = Img(panel.transform, "Swatch", Color.white);
            Anchor(_swatch.rectTransform, new Vector2(0f, 0.5f), new Vector2(95f, 0f), new Vector2(70f, 70f));
            var find = Lbl(panel.transform, "Find", "TAP THE", 34, FontStyle.Bold, new Color(1f, 1f, 1f, 0.7f));
            find.alignment = TextAnchor.MiddleLeft;
            Anchor(find.rectTransform, new Vector2(0f, 0.5f), new Vector2(430f, 38f), new Vector2(520f, 50f));
            _targetName = Lbl(panel.transform, "Name", "", 58, FontStyle.Bold, Color.white);
            _targetName.alignment = TextAnchor.MiddleLeft;
            Anchor(_targetName.rectTransform, new Vector2(0f, 0.5f), new Vector2(430f, -22f), new Vector2(520f, 70f));
        }

        public void Destroy()
        {
            if (_canvas != null) UnityEngine.Object.Destroy(_canvas.gameObject);
            _canvas = null;
            _hearts.Clear();
            _floats.Clear();
        }

        public void SetTarget(string name, Color body, Color accent)
        {
            if (_canvas == null) return;
            _targetName.text = name.ToUpperInvariant();
            _swatch.color = body;
            _swatchBack.color = accent;
            _targetPulse = 1f;
        }

        public void Refresh(int score, int streak, int lives)
        {
            if (_canvas == null) return;
            _shownScore = score.ToString("N0");
            _score.text = _shownScore;
            _streak.text = streak >= 2 ? "streak x" + streak : "";
            for (var i = 0; i < _hearts.Count; i++)
                _hearts[i].color = i < lives ? new Color(1f, 0.3f, 0.4f) : new Color(1f, 1f, 1f, 0.18f);
        }

        public void Damage() => _damagePulse = 1f;

        public void SpawnFloat(Vector2 screen, string text, Color color)
        {
            if (_canvas == null) return;
            var t = Lbl(_canvas.transform, "Float", text, 64, FontStyle.Bold, color);
            var rt = t.rectTransform;
            rt.sizeDelta = new Vector2(400f, 90f);
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)_canvas.transform, screen, null, out var local);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = local;
            _floats.Add(new Float { Rt = rt, Text = t });
        }

        public void Tick(float dt)
        {
            if (_canvas == null) return;
            if (_targetPulse > 0f)
            {
                _targetPulse = Mathf.Max(0f, _targetPulse - dt * 2.2f);
                _panel.localScale = Vector3.one * (1f + 0.18f * Mathf.Sin(_targetPulse * Mathf.PI));
            }
            if (_damagePulse > 0f)
            {
                _damagePulse = Mathf.Max(0f, _damagePulse - dt * 2.5f);
                var c = _damage.color;
                c.a = _damagePulse * 0.35f;
                _damage.color = c;
            }
            for (var i = _floats.Count - 1; i >= 0; i--)
            {
                var f = _floats[i];
                f.Age += dt;
                var t = f.Age / 0.9f;
                if (t >= 1f) { UnityEngine.Object.Destroy(f.Rt.gameObject); _floats.RemoveAt(i); continue; }
                f.Rt.anchoredPosition += Vector2.up * (140f * dt);
                var c = f.Text.color;
                c.a = 1f - t * t;
                f.Text.color = c;
            }
        }

        Text Lbl(Transform parent, string name, string text, int size, FontStyle style, Color color)
        {
            var t = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Shadow)).GetComponent<Text>();
            t.transform.SetParent(parent, false);
            t.font = _font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var sh = t.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.55f);
            sh.effectDistance = new Vector2(2f, -3f);
            return t;
        }

        static Image Img(Transform parent, string name, Color color)
        {
            var i = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            i.transform.SetParent(parent, false);
            i.color = color;
            i.raycastTarget = false;
            return i;
        }

        static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
