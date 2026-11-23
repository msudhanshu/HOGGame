using System.Collections;
using System.Linq;
using Game.Unity.Circuit;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Unity.PlayTests
{
    /// <summary>Loads the circuit bench, checks the board renders and the lens uses live zoom, repairs everything, powers on, expects a win.</summary>
    public sealed class CircuitSmokeTests
    {
        static IEnumerator Frames(int n)
        {
            for (var i = 0; i < n; i++)
                yield return null;
        }

        [UnityTest]
        public IEnumerator RepairAndPowerOnWins()
        {
            SceneManager.LoadScene(HuntScenes.Circuit);
            yield return Frames(20);
            var host = Object.FindAnyObjectByType<CircuitHost>();
            Assert.IsNotNull(host, "host");
            Assert.IsTrue(host.Running, "level running");
            Assert.Greater(host.Session.FaultCount, 0, "faults planted");
            var mesh = host.BoardRenderer.GetComponent<MeshFilter>().sharedMesh;
            Assert.Greater(mesh.vertexCount, 1000, "board mesh");
            Assert.IsTrue(Object.FindAnyObjectByType<MosaicGlass>().LiveZoom, "live zoom lens");

            Assert.IsFalse(host.Session.PowerOn().AllLit, "broken board must stay dark");
            host.DebugFixAll();
            Assert.IsTrue(host.Session.AllFixed);
            host.DebugPower();
            yield return new WaitForSeconds(5f);
            Assert.IsFalse(host.Running, "power-on with every fault fixed should win");
            Assert.IsTrue(HuntPopups.AnyOpen, "win popup");
            // Popups live across scenes; leave a clean slate for the next test.
            HuntPopups.CloseAll();
            yield return Frames(10);
        }
    
        [UnityTest]
        public IEnumerator WavesBlockOffWaveFixesThenFinalSweepWins()
        {
            SceneManager.LoadScene(HuntScenes.Circuit);
            yield return Frames(20);
            var host = Object.FindAnyObjectByType<CircuitHost>();
            host.LoadLevel(3);
            yield return Frames(5);
            var s = host.Session;
            Assert.IsTrue(s.WavesEnabled, "level 4 uses waves");
            Assert.GreaterOrEqual(s.WaveCount, 2);
            var blocked = s.Board.Faults.First(f => !s.CanFix(f.Id));
            var pick = blocked.Kind == Game.Core.Circuit.CircuitFaultKind.TraceGap
                ? new Game.Core.Circuit.CircuitPick { Kind = Game.Core.Circuit.CircuitPickKind.TraceGap, FaultId = blocked.Id, PartId = -1 }
                : new Game.Core.Circuit.CircuitPick { Kind = Game.Core.Circuit.CircuitPickKind.Part, PartId = blocked.PartId, FaultId = -1 };
            Assert.AreEqual(Game.Core.Circuit.CircuitPickOutcome.NotYet, s.Pick(pick, out _));
            Assert.AreEqual(0, s.Mistakes);
            host.DebugFixAll();
            Assert.IsTrue(s.AllFixed);
            Assert.IsTrue(s.InFinalSweep);
            host.DebugPower();
            yield return new WaitForSeconds(6f);
            Assert.IsFalse(host.Running, "win after waves + final sweep");
            HuntPopups.CloseAll();
            yield return Frames(10);
        }
    }
}
