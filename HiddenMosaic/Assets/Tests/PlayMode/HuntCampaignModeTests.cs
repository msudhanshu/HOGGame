using System.Collections;
using System.Linq;
using Game.Core;
using Game.Unity.Circuit;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Unity.PlayTests
{
    /// <summary>Circuit and Drift launched from their roadmap nodes: the right level loads, a win records stars
    /// and unlocks the next node. The player's save is restored afterwards.</summary>
    public sealed class HuntCampaignModeTests
    {
        const string SaveKey = "hunt.save.v2";
        string _savedProgress;

        static IEnumerator Frames(int n)
        {
            for (var i = 0; i < n; i++)
                yield return null;
        }

        [SetUp]
        public void BackupSave()
        {
            _savedProgress = PlayerPrefs.GetString(SaveKey, null);
#if UNITY_EDITOR
            HuntRoadmapService.Use(UnityEditor.AssetDatabase.LoadAssetAtPath<HuntCatalogAsset>("Assets/Game/Unity/Data/HuntCatalog.asset"));
#endif
        }

        [TearDown]
        public void RestoreSave()
        {
            HuntPopups.CloseAll();
            HuntLaunchRequest.ResetToDefaults();
            if (_savedProgress == null)
                PlayerPrefs.DeleteKey(SaveKey);
            else
                PlayerPrefs.SetString(SaveKey, _savedProgress);
        }

        static HuntNode First(HuntNodeKind kind) => HuntRoadmapService.Nodes.First(n => n.Kind == kind);

        [UnityTest]
        public IEnumerator CircuitNodeLoadsItsBoardAndWinUnlocksNext()
        {
            var node = HuntRoadmapService.Nodes.Where(n => n.Kind == HuntNodeKind.Circuit).Skip(1).First();
            HuntLaunchRequest.SetNode(node.Index);
            SceneManager.LoadScene(HuntScenes.Circuit);
            yield return Frames(20);
            var host = Object.FindAnyObjectByType<CircuitHost>();
            Assert.IsNotNull(host);
            Assert.AreEqual(node.Id, host.CampaignNode?.Id);
            Assert.AreEqual(node.ModeLevel.Id, host.Level.id, "second circuit node plays the second circuit level");

            host.DebugFixAll();
            host.DebugPower();
            yield return new WaitForSeconds(5f);
            Assert.IsFalse(host.Running);
            Assert.IsTrue(HuntSave.IsCleared(node), "win recorded");
            Assert.GreaterOrEqual(HuntSave.State.HighestUnlocked, node.Index + 1, "next node unlocked");
            yield return Frames(5);
        }

        [UnityTest]
        public IEnumerator DriftNodeLoadsItsLevelAndWinUnlocksNext()
        {
            var node = First(HuntNodeKind.Drift);
            HuntLaunchRequest.SetNode(node.Index);
            SceneManager.LoadScene(HuntScenes.Drift);
            yield return Frames(30);
            var host = Object.FindAnyObjectByType<DriftHost>();
            Assert.IsNotNull(host);
            Assert.AreEqual(node.Id, host.CampaignNode?.Id);
            Assert.AreEqual(node.ModeLevel.Title, host.Level.title);

            host.DebugWin();
            yield return new WaitForSeconds(2f);
            Assert.IsTrue(HuntSave.IsCleared(node), "win recorded");
            Assert.GreaterOrEqual(HuntSave.State.HighestUnlocked, node.Index + 1, "next node unlocked");
            yield return Frames(5);
        }
    }
}
