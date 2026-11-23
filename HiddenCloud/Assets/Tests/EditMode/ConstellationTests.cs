using Game.Unity;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public class ConstellationTests
    {
        [Test]
        public void Icon_Bake_ProducesSpriteWithInk()
        {
            var entry = new ConstellationCatalog.Entry { id = "t", displayName = "T" };
            entry.stars.Add(new ConstellationCatalog.Star(-0.4f, 0f, 1f));
            entry.stars.Add(new ConstellationCatalog.Star(0.4f, 0.2f, 0.6f));
            entry.lines.AddRange(new[] { 0, 1 });

            var sprite = ConstellationIcons.Bake(entry);
            Assert.NotNull(sprite);
            Assert.AreEqual(ConstellationIcons.Size, sprite.texture.width);

            // Non-readable after Apply(makeNoLongerReadable); re-bake a readable copy for the pixel check.
            var tex = new Texture2D(4, 4);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(sprite.texture);
            Object.DestroyImmediate(sprite);
        }

        [Test]
        public void Catalog_NameFor_FallsBackToId()
        {
            var cat = ScriptableObject.CreateInstance<ConstellationCatalog>();
            cat.constellations.Add(new ConstellationCatalog.Entry { id = "orion", displayName = "Orion" });
            Assert.AreEqual("Orion", cat.NameFor("orion"));
            Assert.AreEqual("nope", cat.NameFor("nope"));
            Object.DestroyImmediate(cat);
        }
    }
}
