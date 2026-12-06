using System.Collections;
using Nixin.Mosaic;
using Nixin.Mosaic.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Unity
{
    /// <summary>
    /// Score popup and find feedback. Mosaic stamps float away; reveal objects stay in place as a
    /// soft B&amp;W cutout (light grey wash + tiny blur) with an adaptive tick centered on the object.
    /// </summary>
    public static class HuntFindFx
    {
        public const int PointsPerFind = 4;

        /// <summary>Tick side as a fraction of the object's smaller box edge.</summary>
        public const float TickSizeFrac = 0.6f;
        /// <summary>World units (at default PPU = pixels / 100).</summary>
        public const float TickMinWorld = 0.22f;
        public const float TickMaxWorld = 0.85f;

        static readonly int DesaturateId = Shader.PropertyToID("_Desaturate");
        static readonly int GreyWashId = Shader.PropertyToID("_GreyWash");
        static readonly int BlurPxId = Shader.PropertyToID("_BlurPx");

        static Material _foundMask;
        static Sprite _tickSprite;

        public static void Play(MosaicItemView view, Camera worldCamera, Canvas overlayCanvas, MonoBehaviour runner)
        {
            if (view == null || runner == null)
                return;

            var collider = view.GetComponent<Collider2D>();
            if (collider != null)
                collider.enabled = false;

            view.Hunt = false;

            var reveal = view.GetComponent<RevealHitShape>();
            if (reveal != null && reveal.Def != null)
                runner.StartCoroutine(MarkRevealFound(view, reveal));
            else
                runner.StartCoroutine(FloatItemAway(view.transform, view.GetComponent<SpriteRenderer>()));

            if (overlayCanvas != null && worldCamera != null)
                runner.StartCoroutine(FloatScoreText(overlayCanvas, worldCamera, view.transform.position, PointsPerFind));
        }

        /// <summary>World-space tick side for an object box (image px). Exposed for EditMode tests.</summary>
        public static float TickWorldSize(int widthPx, int heightPx, float pixelsPerUnit = -1f)
        {
            var ppu = pixelsPerUnit > 0f ? pixelsPerUnit : MosaicCoords.DefaultPixelsPerUnit;
            var sidePx = Mathf.Min(Mathf.Max(1, widthPx), Mathf.Max(1, heightPx)) * TickSizeFrac;
            return Mathf.Clamp(sidePx / ppu, TickMinWorld, TickMaxWorld);
        }

        static IEnumerator MarkRevealFound(MosaicItemView view, RevealHitShape shape)
        {
            var transform = view.transform;
            var renderer = view.GetComponent<SpriteRenderer>();
            if (renderer == null)
                yield break;

            var def = shape.Def;
            // Cutout icons keep a soft B&W wash in their exact shape; rect-only crops get the tick only.
            if (!string.IsNullOrEmpty(def.Icon))
                ApplyFoundMask(renderer);

            var tickWorld = TickWorldSize(def.Width, def.Height, shape.PixelsPerUnit);
            var tick = EnsureTick(transform, renderer);
            tick.transform.position = shape.CentreWorld();
            // Tick sprite is authored at 1 world unit; scale to the adaptive size, undoing parent scale.
            var parentScale = Mathf.Max(0.0001f, transform.lossyScale.x);
            var settled = Vector3.one * (tickWorld / parentScale);
            tick.transform.localScale = settled;

            var popScale = settled * 1.35f;
            const float duration = 0.35f;
            var elapsed = 0f;
            while (elapsed < duration)
            {
                if (tick == null)
                    yield break;
                elapsed += Time.deltaTime;
                var t = Mathf.Clamp01(elapsed / duration);
                var pop = t < 0.45f
                    ? Mathf.SmoothStep(0f, 1f, t / 0.45f)
                    : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.45f) / 0.55f) * 0.26f;
                tick.transform.localScale = Vector3.LerpUnclamped(settled, popScale, pop);
                yield return null;
            }

            if (tick != null)
                tick.transform.localScale = settled;
        }

        static void ApplyFoundMask(SpriteRenderer renderer)
        {
            var mat = FoundMaskMaterial();
            if (mat != null)
                renderer.sharedMaterial = mat;
            renderer.color = Color.white;
        }

        static Material FoundMaskMaterial()
        {
            if (_foundMask != null)
                return _foundMask;
            var shader = Shader.Find("HiddenMosaic/RevealFoundMask");
            if (shader == null)
                return null;
            _foundMask = new Material(shader) { name = "RevealFoundMask" };
            _foundMask.color = Color.white;
            _foundMask.SetFloat(DesaturateId, 1f);
            _foundMask.SetFloat(GreyWashId, 0.35f);
            _foundMask.SetFloat(BlurPxId, 1.25f);
            return _foundMask;
        }

        static SpriteRenderer EnsureTick(Transform parent, SpriteRenderer source)
        {
            const string childName = "FoundTick";
            var existing = parent.Find(childName);
            SpriteRenderer tick;
            if (existing != null)
            {
                tick = existing.GetComponent<SpriteRenderer>();
                if (tick == null)
                    tick = existing.gameObject.AddComponent<SpriteRenderer>();
            }
            else
            {
                var go = new GameObject(childName);
                go.transform.SetParent(parent, false);
                tick = go.AddComponent<SpriteRenderer>();
            }

            tick.sprite = TickSprite();
            tick.sortingLayerID = source.sortingLayerID;
            tick.sortingOrder = source.sortingOrder + 2;
            tick.color = Color.white;
            tick.enabled = true;
            return tick;
        }

        static Sprite TickSprite()
        {
            if (_tickSprite != null)
                return _tickSprite;

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var clear = new Color32(0, 0, 0, 0);
            var pixels = new Color32[size * size];
            for (var i = 0; i < pixels.Length; i++)
                pixels[i] = clear;

            var green = new Color32(72, 210, 110, 255);
            DrawStroke(pixels, size, 12, 32, 26, 18, 5, green);
            DrawStroke(pixels, size, 26, 18, 52, 46, 5, green);
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _tickSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            _tickSprite.name = "FoundTick";
            return _tickSprite;
        }

        static void DrawStroke(Color32[] pixels, int size, int x0, int y0, int x1, int y1, int radius, Color32 color)
        {
            var steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)) * 2 + 1;
            for (var s = 0; s <= steps; s++)
            {
                var t = s / (float)steps;
                var cx = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
                var cy = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
                for (var dy = -radius; dy <= radius; dy++)
                for (var dx = -radius; dx <= radius; dx++)
                {
                    if (dx * dx + dy * dy > radius * radius)
                        continue;
                    var x = cx + dx;
                    var y = cy + dy;
                    if ((uint)x >= (uint)size || (uint)y >= (uint)size)
                        continue;
                    pixels[y * size + x] = color;
                }
            }
        }

        static IEnumerator FloatItemAway(Transform item, SpriteRenderer renderer)
        {
            if (item == null)
                yield break;

            var startPos = item.position;
            var lift = 0.55f;
            if (renderer != null)
                lift = Mathf.Max(0.35f, renderer.bounds.size.y * 1.15f);
            var endPos = startPos + Vector3.up * lift;

            var startScale = item.localScale;
            var endScale = startScale * 1.38f;
            Color baseColor = renderer != null ? renderer.color : Color.white;

            const float duration = 0.72f;
            var elapsed = 0f;
            while (elapsed < duration)
            {
                if (item == null)
                    yield break;
                elapsed += Time.deltaTime;
                var t = Mathf.Clamp01(elapsed / duration);
                var eased = 1f - (1f - t) * (1f - t);
                item.position = Vector3.Lerp(startPos, endPos, eased);
                item.localScale = Vector3.Lerp(startScale, endScale, eased);
                if (renderer != null)
                {
                    var alpha = Mathf.Lerp(1f, 0f, Mathf.SmoothStep(0.35f, 1f, t));
                    renderer.color = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
                }

                yield return null;
            }

            if (item != null)
                item.gameObject.SetActive(false);
        }

        static IEnumerator FloatScoreText(Canvas canvas, Camera worldCamera, Vector3 worldPos, int points)
        {
            var root = canvas.transform as RectTransform;
            if (root == null)
                yield break;

            var go = new GameObject("ScorePop", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(root, false);
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (text.font == null)
                text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            text.text = "+" + points;
            text.fontSize = 64;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;

            var startColor = new Color(1f, 0.93f, 0.38f, 1f);
            text.color = startColor;

            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(160f, 80f);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    root,
                    worldCamera.WorldToScreenPoint(worldPos),
                    null,
                    out var startLocal))
            {
                Object.Destroy(go);
                yield break;
            }

            rt.anchoredPosition = startLocal;

            const float duration = 0.9f;
            const float risePx = 140f;
            var elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                var t = Mathf.Clamp01(elapsed / duration);
                var eased = 1f - (1f - t) * (1f - t);
                rt.anchoredPosition = startLocal + new Vector2(0f, risePx * eased);
                rt.localScale = Vector3.one * Mathf.Lerp(1f, 1.12f, Mathf.Sin(t * Mathf.PI));
                text.color = new Color(startColor.r, startColor.g, startColor.b, 1f - t);
                yield return null;
            }

            Object.Destroy(go);
        }
    }
}
