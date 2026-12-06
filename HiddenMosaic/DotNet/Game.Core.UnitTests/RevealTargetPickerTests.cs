using System.Collections.Generic;
using System.Linq;
using Game.Core;
using NUnit.Framework;

namespace Game.Core.UnitTests
{
    public sealed class RevealTargetPickerTests
    {
        static RevealObjectDef Obj(string name, int x, int y, int w = 20, int h = 20) =>
            new RevealObjectDef(name, x, y, w, h);

        [Test]
        public void PickCountAddsBufferAndCaps()
        {
            Assert.That(RevealTargetPicker.PickCount(50, 6, 2), Is.EqualTo(8));
            Assert.That(RevealTargetPicker.PickCount(7, 6, 2), Is.EqualTo(7));
            Assert.That(RevealTargetPicker.PickCount(0, 6, 2), Is.EqualTo(0));
        }

        [Test]
        public void PickSpreadPrefersDistantCentres()
        {
            // Four corners + a cluster in the middle.
            var objects = new List<RevealObjectDef>
            {
                Obj("tl", 0, 0),
                Obj("tr", 900, 0),
                Obj("bl", 0, 700),
                Obj("br", 900, 700),
                Obj("m1", 450, 350),
                Obj("m2", 460, 360),
                Obj("m3", 440, 340),
            };
            var picked = RevealTargetPicker.PickSpread(objects, 4, seed: 1);
            Assert.That(picked.Count, Is.EqualTo(4));
            // At most one of the clustered middle items should appear among four corner-biased picks.
            var middle = picked.Count(n => n.StartsWith("m"));
            Assert.That(middle, Is.LessThanOrEqualTo(1));
            Assert.That(picked.Distinct().Count(), Is.EqualTo(4));
        }

        [Test]
        public void SameSeedIsDeterministic_DifferentSeedsVary()
        {
            var objects = new List<RevealObjectDef>();
            for (var i = 0; i < 20; i++)
                objects.Add(Obj("o" + i, (i % 5) * 100, (i / 5) * 100));

            var a = RevealTargetPicker.PickSpread(objects, 6, 42);
            var b = RevealTargetPicker.PickSpread(objects, 6, 42);
            var c = RevealTargetPicker.PickSpread(objects, 6, 99);
            Assert.That(a, Is.EqualTo(b));
            Assert.That(a, Is.Not.EqualTo(c));
        }

        [Test]
        public void PickForLevelUsesTargetPlusBuffer()
        {
            var objs = new List<RevealObjectDef>();
            for (var i = 0; i < 30; i++)
                objs.Add(Obj("n" + i, i * 40, (i % 3) * 200));
            var set = new RevealSetDef("forest", 1200, 800, objs);
            var names = RevealTargetPicker.PickForLevel(set, targetCount: 6, seed: 7);
            Assert.That(names.Count, Is.EqualTo(8));
        }
    }
}
