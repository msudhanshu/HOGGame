using System;
using System.Collections;
using System.Collections.Generic;
using Game.Core.Sky;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Unity
{
    /// <summary>
    /// Play HUD on the sky: score and level name on top, pause button, a vertical strip of targets on
    /// the right edge, and floating "+N" text over clouds. Shows state; never changes it.
    /// </summary>
    public sealed class SkyHud : MonoBehaviour
    {
        [SerializeField] CanvasGroup _group;
        [SerializeField] Text _score;
        [SerializeField] Text _levelName;
        [SerializeField] Button _pause;
        [SerializeField] Slider _blend;
        [SerializeField] RectTransform _targetColumn;
        [SerializeField] SkyTargetRow _rowTemplate;
        [SerializeField] RectTransform _floatLayer;
        [SerializeField] Text _floatTemplate;

        readonly List<SkyTargetRow> _rows = new List<SkyTargetRow>();
        int _shownScore;
        int _targetScore;

        public event Action PauseClicked;
        /// <summary>Experimental difficulty: how blended the target shapes are with the clouds (0..1).</summary>
        public event Action<float> BlendChanged;

        const string BlendKey = "hc.blend";
        public float Blend => _blend != null ? _blend.value : 0f;

        void Awake()
        {
            _rowTemplate.gameObject.SetActive(false);
            _floatTemplate.gameObject.SetActive(false);
            Hide();
        }

        void OnEnable()
        {
            _pause.onClick.AddListener(OnPause);
            if (_blend != null)
            {
                _blend.SetValueWithoutNotify(PlayerPrefs.GetFloat(BlendKey, 0f));
                _blend.onValueChanged.AddListener(OnBlend);
            }
        }

        void OnDisable()
        {
            _pause.onClick.RemoveListener(OnPause);
            if (_blend != null) _blend.onValueChanged.RemoveListener(OnBlend);
        }

        void OnBlend(float v)
        {
            PlayerPrefs.SetFloat(BlendKey, v);
            BlendChanged?.Invoke(v);
        }
        void OnPause() => PauseClicked?.Invoke();

        public void Show(SkyLevelDef def, string levelName, Func<string, Sprite> icon, Func<string, string> label)
        {
            foreach (var r in _rows) Destroy(r.gameObject);
            _rows.Clear();
            foreach (var t in def.Targets)
            {
                var row = Instantiate(_rowTemplate, _targetColumn);
                row.gameObject.SetActive(true);
                row.name = "Target " + t.ShapeId;
                row.Bind(t.ShapeId, icon?.Invoke(t.ShapeId), t.Count, label?.Invoke(t.ShapeId));
                _rows.Add(row);
            }
            _levelName.text = levelName;
            _shownScore = _targetScore = 0;
            _score.text = "0";
            _group.alpha = 1f;
            _group.interactable = true;
            _group.blocksRaycasts = true;
        }

        public void Hide()
        {
            _group.alpha = 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;
        }

        public void SetScore(int score) => _targetScore = score;

        public void SetRemaining(string shapeId, int remaining)
        {
            foreach (var r in _rows)
                if (r.ShapeId == shapeId) r.SetRemaining(remaining, true);
        }

        /// <summary>Floating text that rises from a world position (a cloud's centre).</summary>
        public void Float(Camera cam, Vector3 world, string text, Color color, float size = 1f)
        {
            if (cam == null) return;
            var sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0f) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_floatLayer, sp, null, out var local)) return;
            var label = Instantiate(_floatTemplate, _floatLayer);
            label.gameObject.SetActive(true);
            label.text = text;
            label.color = color;
            label.rectTransform.anchoredPosition = local;
            label.rectTransform.localScale = Vector3.one * size;
            StartCoroutine(Rise(label));
        }

        void Update()
        {
            if (_shownScore == _targetScore) return;
            var step = Mathf.Max(1, Mathf.Abs(_targetScore - _shownScore) / 8);
            _shownScore = _shownScore < _targetScore
                ? Mathf.Min(_targetScore, _shownScore + step)
                : Mathf.Max(_targetScore, _shownScore - step);
            _score.text = _shownScore.ToString("N0");
        }

        static IEnumerator Rise(Text label)
        {
            var rt = label.rectTransform;
            var start = rt.anchoredPosition;
            var baseColor = label.color;
            var t = 0f;
            const float duration = 1.1f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                var k = t / duration;
                rt.anchoredPosition = start + new Vector2(0f, 140f * Mathf.Sqrt(k));
                var c = baseColor;
                c.a = baseColor.a * (1f - k * k);
                label.color = c;
                yield return null;
            }
            Destroy(label.gameObject);
        }
    }
}
