using NUnit.Framework;

namespace Game.Core.Tests
{
    public sealed class HuntBoardViewTests
    {
        // Landscape board 16x9 world units on a portrait view (aspect 0.5): byHeight 4.5, byWidth 16.
        const float W = 16f, H = 9f, Aspect = 0.5f;

        [Test]
        public void FitHeight_IsHalfHeight() => Assert.AreEqual(4.5f, HuntBoardView.OrthoSize(W, H, Aspect, HuntBoardFit.FitHeight, 0f), 1e-4f);

        [Test]
        public void FitWidth_IsWidthOverTwoAspect() => Assert.AreEqual(16f, HuntBoardView.OrthoSize(W, H, Aspect, HuntBoardFit.FitWidth, 0f), 1e-4f);

        [Test]
        public void FitAll_IsLargerSideWithMargin() => Assert.AreEqual(16f * 1.02f, HuntBoardView.OrthoSize(W, H, Aspect, HuntBoardFit.FitAll, 0f), 1e-4f);

        [Test]
        public void Fill_IsSmallerSideWithOverscan() => Assert.AreEqual(4.5f * 0.995f, HuntBoardView.OrthoSize(W, H, Aspect, HuntBoardFit.Fill, 0f), 1e-4f);

        [Test]
        public void FillZoom_IsFillOverOnePlusZoom() =>
            Assert.AreEqual(4.5f * 0.995f / 1.5f, HuntBoardView.OrthoSize(W, H, Aspect, HuntBoardFit.FillZoom, 0.5f), 1e-4f);

        [Test]
        public void ZoomIsIgnoredOutsideFillZoom() =>
            Assert.AreEqual(HuntBoardView.OrthoSize(W, H, Aspect, HuntBoardFit.Fill, 0f), HuntBoardView.OrthoSize(W, H, Aspect, HuntBoardFit.Fill, 2f), 1e-6f);

        [TestCase(16f, 9f, 0.5f)]   // landscape board, portrait view
        [TestCase(9f, 16f, 0.5f)]   // portrait board, portrait view
        [TestCase(9f, 16f, 2f)]     // portrait board, landscape view
        [TestCase(9f, 9f, 1f)]
        public void FillAndFillZoom_NeverLeaveEmptySpace(float w, float h, float aspect)
        {
            foreach (var fit in new[] { HuntBoardFit.Fill, HuntBoardFit.FillZoom })
            {
                var size = HuntBoardView.OrthoSize(w, h, aspect, fit, 0.5f);
                Assert.LessOrEqual(size, h * 0.5f, fit + " height");
                Assert.LessOrEqual(size * aspect, w * 0.5f, fit + " width");
            }
        }

        [Test]
        public void FitAll_NeverOverflows()
        {
            var size = HuntBoardView.OrthoSize(W, H, Aspect, HuntBoardFit.FitAll, 0f);
            HuntBoardView.Overflow(W, H, size, Aspect, out var x, out var y);
            Assert.IsFalse(x);
            Assert.IsFalse(y);
        }

        [Test]
        public void Fill_PansSidewaysOnlyOnLandscapeBoard()
        {
            var size = HuntBoardView.OrthoSize(W, H, Aspect, HuntBoardFit.Fill, 0f);
            HuntBoardView.Overflow(W, H, size, Aspect, out var x, out var y);
            Assert.IsTrue(x);
            Assert.IsFalse(y); // touching axis: the 0.5% overscan is under the 1% pan threshold
        }

        [Test]
        public void FillZoom_PansBothWays()
        {
            var size = HuntBoardView.OrthoSize(W, H, Aspect, HuntBoardFit.FillZoom, 0.5f);
            HuntBoardView.Overflow(W, H, size, Aspect, out var x, out var y);
            Assert.IsTrue(x);
            Assert.IsTrue(y);
        }

        [Test]
        public void ScrollRoom_IsBoardHalfMinusViewHalf_OnPannableAxesOnly()
        {
            HuntBoardView.ScrollRoom(W, H, 4.5f, Aspect, true, false, out var rx, out var ry);
            Assert.AreEqual(8f - 2.25f, rx, 1e-4f);
            Assert.AreEqual(0f, ry);
            HuntBoardView.ScrollRoom(W, H, 3f, Aspect, true, true, out rx, out ry);
            Assert.AreEqual(8f - 1.5f, rx, 1e-4f);
            Assert.AreEqual(4.5f - 3f, ry, 1e-4f);
        }

        [Test]
        public void Clamp_KeepsViewInsideBoard_AndCentresAxisWithRoom()
        {
            float cx = 100f, cy = 100f;
            HuntBoardView.ClampCenter(ref cx, ref cy, W, H, 4.5f, Aspect);
            Assert.AreEqual(8f - 2.25f, cx, 1e-4f);
            Assert.AreEqual(0f, cy, 1e-4f);
        }

        [Test]
        public void EdgeScroll_DeadZoneAndRamp()
        {
            Assert.AreEqual(0f, HuntBoardView.EdgeScroll(0.5f, 0.1f, 2f));
            Assert.AreEqual(-2f, HuntBoardView.EdgeScroll(0f, 0.1f, 2f), 1e-4f);
            Assert.AreEqual(1f, HuntBoardView.EdgeScroll(0.95f, 0.1f, 2f), 1e-4f);
        }

        [TestCase(null, HuntBoardFit.Fill)]
        [TestCase("", HuntBoardFit.Fill)]
        [TestCase("nonsense", HuntBoardFit.Fill)]
        [TestCase("fit_height", HuntBoardFit.FitHeight)]
        [TestCase("FitWidth", HuntBoardFit.FitWidth)]
        [TestCase("fit-all", HuntBoardFit.FitAll)]
        [TestCase("FILL", HuntBoardFit.Fill)]
        [TestCase("fill_zoom", HuntBoardFit.FillZoom)]
        public void Parse(string text, HuntBoardFit expected) => Assert.AreEqual(expected, HuntBoardView.Parse(text));

        [Test]
        public void LevelDef_DefaultsToFill_NormalizesZoom_AndKeepsBoth()
        {
            Assert.AreEqual(HuntBoardFit.Fill, new HuntLevelDef("a", "a").BoardFit);
            Assert.AreEqual(0f, new HuntLevelDef("a", "a", boardZoom: -0.3f).BoardZoom);
            Assert.AreEqual(3f, new HuntLevelDef("a", "a", boardZoom: 9f).BoardZoom);
            var def = new HuntLevelDef("a", "a", boardFit: HuntBoardFit.FillZoom, boardZoom: 0.5f).WithOverrides(4, 0, 0f);
            Assert.AreEqual(HuntBoardFit.FillZoom, def.BoardFit);
            Assert.AreEqual(0.5f, def.BoardZoom);
        }
    }
}
