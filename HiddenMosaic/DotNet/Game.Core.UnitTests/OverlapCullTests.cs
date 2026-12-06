using Game.Core;
using NUnit.Framework;

namespace Game.Core.Tests
{
    [TestFixture]
    public sealed class OverlapCullTests
    {
        [Test]
        public void ProtectedItemsAreNeverCulled_AndBlockOverlappingOthers()
        {
            var keep = OverlapCull.Keep(
                new[] { 0f, 1f, 50f }, new[] { 0f, 0f, 0f }, new[] { 10f, 10f, 10f },
                new[] { false, true, false }, 0.2f);
            Assert.IsFalse(keep[0]);
            Assert.IsTrue(keep[1]);
            Assert.IsTrue(keep[2]);
        }

        [Test]
        public void OverlapWithinAllowanceIsKept()
        {
            var keep = OverlapCull.Keep(
                new[] { 0f, 18f }, new[] { 0f, 0f }, new[] { 10f, 10f }, null, 0.25f);
            Assert.IsTrue(keep[0]);
            Assert.IsTrue(keep[1]);
        }

        [Test]
        public void KeptItemsNeverOverlapBeyondAllowance()
        {
            var xs = new float[60];
            var ys = new float[60];
            var rs = new float[60];
            for (var i = 0; i < 60; i++)
            {
                xs[i] = (i % 10) * 7f;
                ys[i] = (i / 10) * 7f;
                rs[i] = 8f;
            }

            var keep = OverlapCull.Keep(xs, ys, rs, null, 0.1f);
            for (var a = 0; a < 60; a++)
                for (var b = a + 1; b < 60; b++)
                {
                    if (!keep[a] || !keep[b])
                        continue;
                    var dx = xs[a] - xs[b];
                    var dy = ys[a] - ys[b];
                    Assert.IsTrue(dx * dx + dy * dy >= 15.2f * 15.2f - 0.01f);
                }
        }
    }
}
