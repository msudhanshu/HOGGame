using Game.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Unity
{
    /// <summary>
    /// Frames the play camera on the board with a per-level <see cref="HuntLevelDef.BoardFit"/> / <see cref="HuntLevelDef.BoardZoom"/> and pans it when the
    /// board overflows the view: edge scroll while the lens is held near a viewport edge, two-finger drag (touch) or
    /// right/middle-mouse drag (Editor). Runs in Update before MosaicGlass so the lens reads this frame's camera.
    /// Moves the camera relatively so HuntCameraShake (also relative) composes with it.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class HuntBoardCamera : MonoBehaviour
    {
        [Tooltip("Outer fraction of the play viewport (each side) where a held lens scrolls the board.")]
        [SerializeField, Range(0.04f, 0.3f)] float edgeBand = 0.12f;
        [Tooltip("Edge-scroll top speed in view-heights per second.")]
        [SerializeField] float edgeSpeed = 0.9f;
        [Tooltip("Seconds a press must be held before edge scroll starts (a quick tap near the edge never scrolls).")]
        [SerializeField] float edgeDelay = 0.15f;

        /// <summary>True from the moment a pan gesture (two fingers / mouse drag) starts until the release after it.
        /// The release must not count as a pick, and the lens must not paint memory meanwhile.</summary>
        public static bool GestureActive { get; private set; }

        /// <summary>PlayHost: false while paused, in popups, between levels.</summary>
        public System.Func<bool> CanPan;

        Camera _cam;
        float _boardW, _boardH, _boardZoom, _lastAspect;
        HuntBoardFit _fit;
        bool _panX, _panY;
        Vector2 _center;
        float _pressTime = -1f;
        bool _pressInView;
        bool _panning;
        Vector2 _panFrom, _panTo;
        float _panT, _panDuration;

        public bool CanScroll => _panX || _panY;
        public Camera Cam => _cam;
        /// <summary>False while paused / in popups / between levels (same gate as every pan input).</summary>
        public bool PanningAllowed => CanPan == null || CanPan();

        Vector2 _hold;

        /// <summary>Scroll arrows: keep scrolling toward dir (unit axis) until set to zero.</summary>
        public void SetHoldScroll(Vector2 dir)
        {
            _hold = dir;
            if (dir != Vector2.zero)
                GestureActive = true; // the press is on an arrow: no pick, no lens memory
        }

        /// <summary>True while the view can still move that way (more board lies beyond the screen edge).</summary>
        public bool CanScrollToward(int dx, int dy)
        {
            if (_cam == null || !CanScroll)
                return false;
            HuntBoardView.ScrollRoom(_boardW, _boardH, _cam.orthographicSize, _cam.aspect, _panX, _panY, out var rx, out var ry);
            var eps = _cam.orthographicSize * 0.02f;
            if (dx > 0) return rx - _center.x > eps;
            if (dx < 0) return rx + _center.x > eps;
            if (dy > 0) return ry - _center.y > eps;
            if (dy < 0) return ry + _center.y > eps;
            return false;
        }

        public static HuntBoardCamera For(Camera cam)
        {
            if (cam == null)
                return null;
            var c = cam.GetComponent<HuntBoardCamera>();
            return c != null ? c : cam.gameObject.AddComponent<HuntBoardCamera>();
        }

        /// <summary>Sets the ortho size for the board (world units) per <paramref name="fit"/> and centres the view.
        /// Pan is possible on each axis the board overflows. boardZoom is only used by FillZoom.</summary>
        public void Frame(float boardW, float boardH, HuntBoardFit fit, float boardZoom)
        {
            _cam = GetComponent<Camera>();
            _cam.orthographic = true;
            _boardW = boardW;
            _boardH = boardH;
            _fit = fit;
            _boardZoom = boardZoom;
            _center = Vector2.zero;
            _hold = Vector2.zero;
            ApplySize();
            _panning = false;
            GestureActive = false;
            var shake = GetComponent<HuntCameraShake>();
            if (shake != null)
                shake.Stop();
            transform.position = new Vector3(0f, 0f, -10f);
        }

        void ApplySize()
        {
            _lastAspect = _cam.aspect;
            _cam.orthographicSize = HuntBoardView.OrthoSize(_boardW, _boardH, _cam.aspect, _fit, _boardZoom);
            HuntBoardView.Overflow(_boardW, _boardH, _cam.orthographicSize, _cam.aspect, out _panX, out _panY);
        }

        /// <summary>Screen rotated / Game view resized: re-fit, keep the view centre (clamped) and move the camera to it.</summary>
        void ReframeIfAspectChanged()
        {
            if (_cam == null || Mathf.Abs(_cam.aspect - _lastAspect) < 0.001f)
                return;
            ApplySize();
            var c = _center;
            Clamp(ref c);
            var d = c - _center;
            _center = c;
            transform.position += new Vector3(d.x, d.y, 0f);
        }

        public bool IsVisible(Vector3 world, float marginFraction = 0.1f)
        {
            if (_cam == null)
                return true;
            var v = _cam.WorldToViewportPoint(world);
            return v.x > marginFraction && v.x < 1f - marginFraction && v.y > marginFraction && v.y < 1f - marginFraction;
        }

        /// <summary>Smooth pan so <paramref name="world"/> is centred (clamped to the board).</summary>
        public void PanTo(Vector3 world, float seconds = 0.45f)
        {
            if (!CanScroll)
                return;
            _panFrom = _center;
            _panTo = new Vector2(_panX ? world.x : 0f, _panY ? world.y : 0f);
            Clamp(ref _panTo);
            _panT = 0f;
            _panDuration = Mathf.Max(0.05f, seconds);
            _panning = true;
        }

        void Update()
        {
            UpdateGestureFlag();
            ReframeIfAspectChanged();
            if (_cam == null || !CanScroll)
                return;

            var next = _center;
            if (_panning)
            {
                _panT += Time.unscaledDeltaTime / _panDuration;
                var k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_panT));
                next = Vector2.Lerp(_panFrom, _panTo, k);
                if (_panT >= 1f)
                    _panning = false;
            }
            else if (CanPan == null || CanPan())
            {
                next += DragDelta() + (_hold != Vector2.zero ? HoldDelta() : EdgeDelta());
            }

            Clamp(ref next);
            var d = next - _center;
            _center = next;
            if (d.sqrMagnitude > 0f)
                transform.position += new Vector3(d.x, d.y, 0f);
        }

        void Clamp(ref Vector2 c)
        {
            var x = _panX ? c.x : 0f;
            var y = _panY ? c.y : 0f;
            HuntBoardView.ClampCenter(ref x, ref y, _boardW, _boardH, _cam.orthographicSize, _cam.aspect);
            c = new Vector2(x, y);
        }

        float WorldPerPixel => _cam.orthographicSize * 2f / Mathf.Max(1f, _cam.pixelRect.height);

        /// <summary>Two-finger (touch) or right/middle-mouse drag: the board follows the fingers.</summary>
        Vector2 DragDelta()
        {
            var ts = Touchscreen.current;
            if (ts != null)
            {
                var sum = Vector2.zero;
                var n = 0;
                foreach (var t in ts.touches)
                {
                    if (!t.press.isPressed)
                        continue;
                    sum += t.delta.ReadValue();
                    n++;
                }

                if (n >= 2)
                {
                    GestureActive = true;
                    return Mask(-(sum / n) * WorldPerPixel);
                }
            }

            var mouse = Mouse.current;
            if (mouse != null && (mouse.rightButton.isPressed || mouse.middleButton.isPressed))
            {
                GestureActive = true;
                return Mask(-mouse.delta.ReadValue() * WorldPerPixel);
            }

            return Vector2.zero;
        }

        Vector2 HoldDelta() => Mask(_hold * (edgeSpeed * _cam.orthographicSize * 2f * Time.unscaledDeltaTime));

        /// <summary>Near a play-viewport edge the board scrolls that way. Desktop: the mouse hovering there is enough
        /// (the lens follows the mouse without a click). Touch: the finger must be down and held past edgeDelay.</summary>
        Vector2 EdgeDelta()
        {
            if (GestureActive)
                return Vector2.zero;

            var touchDown = false;
            var ts = Touchscreen.current;
            if (ts != null)
            {
                foreach (var t in ts.touches)
                {
                    if (t.press.isPressed)
                    {
                        touchDown = true;
                        break;
                    }
                }
            }

            var mouse = Mouse.current;
            var hover = !touchDown && !Application.isMobilePlatform && mouse != null && Application.isFocused;
            Vector2 screen;
            if (hover)
            {
                screen = mouse.position.ReadValue();
            }
            else
            {
                var pointer = Pointer.current;
                if (pointer == null || !pointer.press.isPressed)
                    return Vector2.zero;
                screen = pointer.position.ReadValue();
            }

            var rect = _cam.pixelRect;
            if (!hover)
            {
                var pointer = Pointer.current;
                if (pointer.press.wasPressedThisFrame || _pressTime < 0f)
                {
                    _pressTime = Time.unscaledTime;
                    _pressInView = rect.Contains(screen);
                }

                if (!_pressInView || Time.unscaledTime - _pressTime < edgeDelay)
                    return Vector2.zero;
            }

            if (!rect.Contains(screen))
                return Vector2.zero;
            var p = new Vector2((screen.x - rect.x) / rect.width, (screen.y - rect.y) / rect.height);
            var speed = edgeSpeed * _cam.orthographicSize * 2f * Time.unscaledDeltaTime;
            return Mask(new Vector2(
                HuntBoardView.EdgeScroll(p.x, edgeBand, speed),
                HuntBoardView.EdgeScroll(p.y, edgeBand, speed)));
        }

        Vector2 Mask(Vector2 v) => new Vector2(_panX ? v.x : 0f, _panY ? v.y : 0f);

        /// <summary>Gesture flag survives the release frame (PlayHost reads it in LateUpdate), then clears.</summary>
        static void UpdateGestureFlag()
        {
            var pointer = Pointer.current;
            var mouse = Mouse.current;
            var ts = Touchscreen.current;
            var anyTouch = false;
            if (ts != null)
            {
                foreach (var t in ts.touches)
                {
                    if (t.press.isPressed || t.press.wasReleasedThisFrame)
                    {
                        anyTouch = true;
                        break;
                    }
                }
            }

            var mouseBusy = mouse != null && (mouse.rightButton.isPressed || mouse.middleButton.isPressed
                || mouse.rightButton.wasReleasedThisFrame || mouse.middleButton.wasReleasedThisFrame);
            var pressBusy = pointer != null && (pointer.press.isPressed || pointer.press.wasReleasedThisFrame);
            if (!anyTouch && !mouseBusy && !pressBusy)
                GestureActive = false;
        }

        void LateUpdate()
        {
            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.isPressed)
                _pressTime = -1f;
        }

        void OnDestroy()
        {
            GestureActive = false;
        }
    }
}
