using System.Collections.Generic;
using Game.Core.Sky;
using Game.Unity;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public class SkyUnityTests
    {
        [Test]
        public void LevelAsset_ToLevelDef_CopiesFields()
        {
            var theme = ScriptableObject.CreateInstance<SkyThemeAsset>();
            theme.id = ThemeId.Galaxy;
            var a = ScriptableObject.CreateInstance<SkyLevelAsset>();
            a.id = "x";
            a.theme = theme;
            a.flightSpeed = 9f;
            a.targets = new List<SkyLevelAsset.Target> { new SkyLevelAsset.Target { shapeId = "horse", count = 2 } };
            a.decoyChance = 0.2f;
            a.decoyShapes = new List<string> { "cat" };

            var def = a.ToLevelDef();
            Assert.AreEqual("x", def.Id);
            Assert.AreEqual(ThemeId.Galaxy, def.Theme);
            Assert.AreEqual(9f, def.FlightSpeed);
            Assert.AreEqual(2, def.TotalTargets);
            Assert.AreEqual("cat", def.DecoyShapes[0]);
            Assert.IsEmpty(SkyLevelValidator.Validate(def));

            Object.DestroyImmediate(a);
            Object.DestroyImmediate(theme);
        }

        [Test]
        public void Silhouette_Bake_KeepsAlphaInsidePadding()
        {
            const int n = 64;
            var src = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
                px[y * n + x] = x < n / 2 ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
            src.SetPixels32(px);
            src.Apply();
            var sprite = Sprite.Create(src, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));

            var baked = ShapeSilhouettes.Bake(sprite, false);
            Assert.NotNull(baked);
            Assert.AreEqual(ShapeSilhouettes.Size, baked.width);
            Assert.AreEqual(TextureWrapMode.Clamp, baked.wrapMode);

            Object.DestroyImmediate(sprite);
            Object.DestroyImmediate(src);
            Object.DestroyImmediate(baked);
        }
    }
}
