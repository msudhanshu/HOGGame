using System;

namespace Game.Core
{
    /// <summary>How a level's board is framed in the play viewport. The numbers are persisted by Unity: never reorder.</summary>
    public enum HuntBoardFit
    {
        /// <summary>Height touches the screen; width overflows (pans) or leaves empty bars.</summary>
        FitHeight = 0,
        /// <summary>Width touches the screen; height overflows (pans) or leaves empty bars.</summary>
        FitWidth = 1,
        /// <summary>Whole board visible, nothing overflows; the other side has empty space.</summary>
        FitAll = 2,
        /// <summary>Auto: the side that fits tighter touches the screen edge, the other overflows and pans. Never any empty space.</summary>
        Fill = 3,
        /// <summary><see cref="Fill"/>, then extra zoom of (1 + boardZoom)x so both axes can pan.</summary>
        FillZoom = 4
    }

    /// <summary>Board framing + pan math for the play camera. All sizes are world units;
    /// orthoSize is the half-height of the view.</summary>
    public static class HuntBoardView
    {
        public const float FitAllMargin = 1.02f;
        /// <summary>Fill zooms in a hair so rounding never shows a 1px sliver of empty space.</summary>
        public const float FillOverscan = 0.995f;
        public const float MaxBoardZoom = 3f;

        /// <summary>Extra zoom for FillZoom: negative / NaN becomes 0, clamped to [0, MaxBoardZoom].</summary>
        public static float Normalize(float boardZoom)
        {
            if (boardZoom < 0f || float.IsNaN(boardZoom))
                return 0f;
            return boardZoom > MaxBoardZoom ? MaxBoardZoom : boardZoom;
        }

        /// <summary>fit_height / fit_width / fit_all / fill / fill_zoom (case and separators ignored). Unknown = Fill.</summary>
        public static HuntBoardFit Parse(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return HuntBoardFit.Fill;
            switch (value.Trim().Replace("_", "").Replace("-", "").Replace(" ", "").ToLowerInvariant())
            {
                case "fitheight": return HuntBoardFit.FitHeight;
                case "fitwidth": return HuntBoardFit.FitWidth;
                case "fitall": return HuntBoardFit.FitAll;
                case "fillzoom": return HuntBoardFit.FillZoom;
                default: return HuntBoardFit.Fill;
            }
        }

        public static float OrthoSize(float boardW, float boardH, float viewAspect, HuntBoardFit fit, float boardZoom)
        {
            var aspect = Math.Max(viewAspect, 0.01f);
            var byHeight = boardH * 0.5f;
            var byWidth = boardW / (2f * aspect);
            float size;
            switch (fit)
            {
                case HuntBoardFit.FitHeight: size = byHeight; break;
                case HuntBoardFit.FitWidth: size = byWidth; break;
                case HuntBoardFit.FitAll: size = Math.Max(byHeight, byWidth) * FitAllMargin; break;
                case HuntBoardFit.FillZoom: size = Math.Min(byHeight, byWidth) * FillOverscan / (1f + Normalize(boardZoom)); break;
                default: size = Math.Min(byHeight, byWidth) * FillOverscan; break;
            }

            return Math.Max(0.01f, size);
        }

        /// <summary>True on each axis where the board is meaningfully larger than the view (panning is possible).
        /// Under 1% counts as "touching" so Fill's 0.5% overscan does not give the touching axis a pointless nudge.</summary>
        public static void Overflow(float boardW, float boardH, float orthoSize, float viewAspect,
            out bool x, out bool y)
        {
            const float slack = 1.01f;
            x = boardW * 0.5f > orthoSize * viewAspect * slack;
            y = boardH * 0.5f > orthoSize * slack;
        }

        /// <summary>How far the view centre can travel from the board centre on each axis (0 when that axis can't pan).</summary>
        public static void ScrollRoom(float boardW, float boardH, float orthoSize, float viewAspect, bool panX, bool panY,
            out float roomX, out float roomY)
        {
            roomX = panX ? Math.Max(0f, boardW * 0.5f - orthoSize * viewAspect) : 0f;
            roomY = panY ? Math.Max(0f, boardH * 0.5f - orthoSize) : 0f;
        }

        /// <summary>Keeps the view inside the board; an axis that does not overflow is centred (0).</summary>
        public static void ClampCenter(ref float cx, ref float cy, float boardW, float boardH, float orthoSize, float viewAspect)
        {
            cx = ClampAxis(cx, boardW * 0.5f, orthoSize * viewAspect);
            cy = ClampAxis(cy, boardH * 0.5f, orthoSize);
        }

        static float ClampAxis(float c, float boardHalf, float viewHalf)
        {
            var room = boardHalf - viewHalf;
            if (room <= 0f)
                return 0f;
            return c < -room ? -room : (c > room ? room : c);
        }

        /// <summary>
        /// Edge-scroll speed for one axis. p01 is the finger position inside the play viewport (0..1).
        /// Zero inside the middle; ramps to ±maxSpeed at the edge across the outer <paramref name="band"/>.
        /// </summary>
        public static float EdgeScroll(float p01, float band, float maxSpeed)
        {
            if (band <= 0f)
                return 0f;
            if (p01 < band)
                return -maxSpeed * Clamp01((band - p01) / band);
            if (p01 > 1f - band)
                return maxSpeed * Clamp01((p01 - (1f - band)) / band);
            return 0f;
        }

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
