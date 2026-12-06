using Game.Core;
using Game.Unity;
using Nixin.Mosaic.Core;
using NUnit.Framework;
using UnityEngine;

namespace Game.Unity.EditTests
{
    /// <summary>Found-marker sizing and centering for reveal objects.</summary>
    public sealed class RevealFoundFxTests
    {
        const float Ppu = MosaicCoords.DefaultPixelsPerUnit;

        [Test]
        public void TickWorldSizeScalesWithObjectAndClamps()
        {
            // 100×80 px → min side 80 → 0.6 * 0.8 = 0.48 world
            Assert.That(HuntFindFx.TickWorldSize(100, 80, Ppu), Is.EqualTo(0.48f).Within(0.001f));

            // Tiny insect: clamps to minimum
            Assert.That(HuntFindFx.TickWorldSize(10, 8, Ppu), Is.EqualTo(HuntFindFx.TickMinWorld));

            // Huge tree: clamps to maximum
            Assert.That(HuntFindFx.TickWorldSize(900, 700, Ppu), Is.EqualTo(HuntFindFx.TickMaxWorld));
        }

        [Test]
        public void CentreWorldMatchesAuthoredBoundingBoxMidpoint()
        {
            const int w = 400, h = 300;
            var def = new RevealObjectDef("bird", 100, 50, 80, 60);
            var root = new GameObject("LevelRoot");
            var go = new GameObject("bird");
            go.transform.SetParent(root.transform, false);
            MosaicCoords.ToWorld(140, 80, w, h, Ppu, out var ax, out var ay);
            go.transform.localPosition = new Vector3(ax, ay, 0f);
            var shape = go.AddComponent<RevealHitShape>();
            shape.Init(def, w, h, Ppu);

            var centre = shape.CentreWorld();
            MosaicCoords.ToWorld(140, 80, w, h, Ppu, out var cx, out var cy);
            Assert.That(centre.x, Is.EqualTo(cx).Within(0.001f));
            Assert.That(centre.y, Is.EqualTo(cy).Within(0.001f));

            Object.DestroyImmediate(root);
        }
    }
}
