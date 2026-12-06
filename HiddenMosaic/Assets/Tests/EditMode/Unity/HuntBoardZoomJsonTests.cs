using Game.Core;
using NUnit.Framework;
using UnityEngine;

namespace Game.Unity.EditTests
{
    public sealed class HuntBoardZoomJsonTests
    {
        static HuntLevelDef Def(string levelJson) =>
            HuntSilhouetteEntry.FromJson(JsonUtility.FromJson<HuntCatalogLoader.CatalogJson>("{\"levels\":[" + levelJson + "]}").levels[0]).ToDef();

        [Test]
        public void MissingKeys_AreFill()
        {
            var def = Def("{\"file\":\"a.json\"}");
            Assert.AreEqual(HuntBoardFit.Fill, def.BoardFit);
            Assert.AreEqual(0f, def.BoardZoom);
        }

        [Test]
        public void FitAll_IsRead() => Assert.AreEqual(HuntBoardFit.FitAll, Def("{\"file\":\"a.json\",\"board_fit\":\"fit_all\"}").BoardFit);

        [Test]
        public void FillZoom_ReadsZoom()
        {
            var def = Def("{\"file\":\"a.json\",\"board_fit\":\"fill_zoom\",\"board_zoom\":0.5}");
            Assert.AreEqual(HuntBoardFit.FillZoom, def.BoardFit);
            Assert.AreEqual(0.5f, def.BoardZoom);
        }
    }
}
