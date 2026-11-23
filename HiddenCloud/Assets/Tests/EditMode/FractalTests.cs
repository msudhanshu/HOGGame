using Game.Unity;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public class FractalTests
    {
        static FractalParams A() => new FractalParams { c = new Vector2(1f, 0.5f), fold = 4, scale = 1f, ring = 1f, freq = 1f, rotation = 0f, a = Color.black, b = Color.white, d = Color.black };
        static FractalParams B() => new FractalParams { c = new Vector2(0f, 1.5f), fold = 8, scale = 3f, ring = 2f, freq = 2f, rotation = 1f, a = Color.white, b = Color.black, d = Color.white };

        [Test]
        public void Lerp_HitsEndpointsAndMidpoint()
        {
            var a = A();
            var b = B();
            Assert.AreEqual(a.c, FractalParams.Lerp(a, b, 0f).c);
            Assert.AreEqual(b.c, FractalParams.Lerp(a, b, 1f).c);
            var mid = FractalParams.Lerp(a, b, 0.5f);
            Assert.AreEqual(2f, mid.scale, 1e-5f);
            Assert.AreEqual(0.5f, mid.a.r, 1e-5f);
        }

        [Test]
        public void Pack_RoundsFoldAndKeepsScale()
        {
            var p = A();
            p.fold = 5.4f;
            p.Pack(out var m0, out _, out _, out _, out _);
            Assert.AreEqual(5f, m0.z);
            Assert.AreEqual(p.scale, m0.w);
        }

        [Test]
        public void Catalog_Find_And_NameFor()
        {
            var cat = ScriptableObject.CreateInstance<FractalMotifCatalog>();
            cat.motifs.Add(new FractalMotifCatalog.Entry { id = "x", displayName = "Ex", parameters = A() });
            Assert.NotNull(cat.Find("x"));
            Assert.IsNull(cat.Find("y"));
            Assert.AreEqual("Ex", cat.NameFor("x"));
            Assert.AreEqual("y", cat.NameFor("y"));
            Object.DestroyImmediate(cat);
        }

        [Test]
        public void Uniforms_SlotsAreSeparate()
        {
            var u = new FractalUniforms();
            u.SetLens(0, A(), new Vector2(0.1f, 0.2f), 0.3f, 0.9f, 0.5f);
            Assert.AreEqual(0.9f, u.LensPos[FractalUniforms.FirstLens].w);
            u.ClearLensesFrom(0);
            Assert.AreEqual(0f, u.LensPos[FractalUniforms.FirstLens].w);
            u.SetMorphPartner(B(), 0.4f);
            Assert.AreEqual(0.4f, u.LensPos[1].w);
        }
    }
}
