using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Unity
{
    /// <summary>One target in the side strip: shape icon, remaining count, tick when done.</summary>
    public sealed class SkyTargetRow : MonoBehaviour
    {
        [SerializeField] Image _background;
        [SerializeField] Image _icon;
        [SerializeField] Text _count;
        [SerializeField] Image _check;
        [SerializeField] Text _name;

        public string ShapeId { get; private set; }

        public void Bind(string shapeId, Sprite icon, int remaining, string label = null)
        {
            ShapeId = shapeId;
            if (_name != null)
            {
                _name.text = label ?? "";
                _name.gameObject.SetActive(!string.IsNullOrEmpty(label));
            }
            _icon.sprite = icon;
            _icon.enabled = icon != null;
            _icon.preserveAspect = true;
            SetRemaining(remaining, false);
        }

        public void SetRemaining(int remaining, bool pulse)
        {
            var done = remaining <= 0;
            _count.text = done ? "" : remaining > 1 ? "×" + remaining : "";
            _check.gameObject.SetActive(done);
            var c = _icon.color;
            c.a = done ? 0.45f : 1f;
            _icon.color = c;
            if (pulse && isActiveAndEnabled) StartCoroutine(Pulse());
        }

        IEnumerator Pulse()
        {
            var t = 0f;
            while (t < 0.45f)
            {
                t += Time.unscaledDeltaTime;
                var s = 1f + Mathf.Sin(t / 0.45f * Mathf.PI) * 0.35f;
                transform.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            transform.localScale = Vector3.one;
        }
    }
}
