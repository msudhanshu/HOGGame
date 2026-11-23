using Game.Core.Circuit;
using UnityEngine;

namespace Game.Unity.Circuit
{
    /// <summary>
    /// Soft border drawn around the part or trace gap under the lens after a dwell. Blue = current target,
    /// amber = faulty but not in this wave. Child of the board root so the live-zoom lens renders it.
    /// </summary>
    public sealed class CircuitGlowFx : MonoBehaviour
    {
        const float FadeIn = 0.18f;

        Mesh _mesh;
        readonly CircuitMesh _m = new CircuitMesh();
        CircuitPalette _pal;
        BoardRect _rect;
        bool _gap;
        Color _color;
        float _shownAt = -1f;

        public bool Visible => _shownAt >= 0f;

        public static CircuitGlowFx Create(CircuitBoardRenderer board, Material material)
        {
            var go = new GameObject("CircuitGlowFx");
            go.layer = board.gameObject.layer;
            go.transform.SetParent(board.transform, false);
            var fx = go.AddComponent<CircuitGlowFx>();
            fx._pal = board.Palette;
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.sortingOrder = 15;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            fx._mesh = new Mesh { name = "Glow" };
            fx._mesh.MarkDynamic();
            mf.sharedMesh = fx._mesh;
            return fx;
        }

        void OnDestroy() => CircuitMesh.Release(_mesh);

        public void ShowPart(BoardRect body, bool target)
        {
            _rect = body;
            _gap = false;
            Begin(target);
        }

        public void ShowGap(float x, float y, bool target)
        {
            _rect = new BoardRect(x, y, x, y);
            _gap = true;
            Begin(target);
        }

        void Begin(bool target)
        {
            _color = target ? _pal.glowTarget : _pal.glowOther;
            _shownAt = Time.unscaledTime;
            Draw();
        }

        public void Hide()
        {
            _shownAt = -1f;
            _mesh.Clear();
        }

        void Update()
        {
            if (_shownAt >= 0f)
                Draw();
        }

        void Draw()
        {
            var t = Time.unscaledTime - _shownAt;
            var k = Mathf.Clamp01(t / FadeIn) * (0.82f + 0.18f * Mathf.Sin(t * 6f));
            _m.Clear();
            if (_gap)
            {
                for (var i = 0; i < 3; i++)
                    _m.Ring(_rect.MinX, _rect.MinY, 1.1f + i * 0.35f, 1.4f + i * 0.5f, Alpha(i, k));
            }
            else
            {
                for (var i = 0; i < 3; i++)
                {
                    var g = 0.35f + i * 0.35f;
                    Outline(_rect.MinX - g, _rect.MinY - g, _rect.MaxX + g, _rect.MaxY + g, 0.3f + i * 0.12f, Alpha(i, k));
                }
            }

            _m.ToMesh(_mesh);
        }

        Color32 Alpha(int layer, float k)
        {
            var c = _color;
            c.a = Mathf.Clamp01(c.a * k * (layer == 0 ? 1f : layer == 1 ? 0.5f : 0.25f));
            return c;
        }

        void Outline(float x0, float y0, float x1, float y1, float t, Color32 col)
        {
            _m.Rect(x0, y0, x1, y0 + t, col);
            _m.Rect(x0, y1 - t, x1, y1, col);
            _m.Rect(x0, y0 + t, x0 + t, y1 - t, col);
            _m.Rect(x1 - t, y0 + t, x1, y1 - t, col);
        }
    }
}
