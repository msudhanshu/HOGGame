using System.Collections;
using System.IO;
using System.Linq;
using Game.Core.Sky;
using Game.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    /// <summary>
    /// Loads the Sky scene, plays level 1 to completion by picking pattern clouds through the renderer,
    /// and checks the complete popup. Set HC_SHOTS=/some/dir to also save screenshots.
    /// </summary>
    public class SkySmokeTests
    {
        static readonly string ShotDir = System.Environment.GetEnvironmentVariable("HC_SHOTS");

        [UnityTest]
        public IEnumerator Level1_PlaysToCompletion()
        {
            PlayerPrefs.DeleteAll();
            SceneManager.LoadScene("Sky");
            yield return null;
            yield return null;

            var director = Object.FindAnyObjectByType<SkyDirector>();
            Assert.NotNull(director, "SkyDirector missing");
            Assert.IsFalse(director.Playing);
            Assert.Greater(director.Session.Field.Clouds.Count, 10, "home sky should be prewarmed");
            Assert.NotNull(Object.FindAnyObjectByType<HomeScreen>(), "home screen not open");
            yield return Shot("0_home");

            director.Play(0);
            Assert.IsTrue(director.Playing);
            var session = director.Session;
            var renderer = Object.FindAnyObjectByType<CloudQuadRenderer>();
            var cam = Camera.main;
            Time.timeScale = 4f;

            var shotTaken = false;
            var t = 0f;
            while (!session.IsComplete && t < 120f)
            {
                t += Time.unscaledDeltaTime;
                var pattern = session.Field.Clouds.FirstOrDefault(c =>
                    c.Kind == CloudKind.Pattern && c.State == CloudState.Approaching
                    && session.Field.Progress(c.Depth) > 0.55f);
                if (pattern != null)
                {
                    if (!shotTaken)
                    {
                        Time.timeScale = 0.0001f;
                        yield return Shot("1_pattern_" + pattern.ShapeId);
                        Time.timeScale = 4f;
                        shotTaken = true;
                    }
                    var sp = cam.WorldToScreenPoint(new Vector3(pattern.X, pattern.Y, pattern.Depth));
                    if (sp.z > 0f && renderer.TryPick(sp, out var picked))
                    {
                        Assert.AreEqual(pattern.Id, picked, "picking a pattern's centre should return it");
                        var r = session.Tap(picked);
                        Assert.AreEqual(TapKind.Found, r.Kind);
                        Assert.Greater(r.Delta, 0);
                    }
                }
                yield return null;
            }

            Assert.IsTrue(session.IsComplete, "level 1 did not complete within the time limit");
            Time.timeScale = 1f;
            yield return new WaitForSeconds(2.2f);
            var popup = Object.FindAnyObjectByType<LevelCompletePopup>();
            Assert.NotNull(popup, "level complete popup not shown");
            Assert.IsTrue(popup.IsOpen);
            Assert.AreEqual(1, SkyProgress.Unlocked);
            yield return Shot("2_complete");
        }

        [UnityTest]
        public IEnumerator Themes_RenderNightAndGalaxy()
        {
            SceneManager.LoadScene("Sky");
            yield return null;
            var director = Object.FindAnyObjectByType<SkyDirector>();
            for (var i = 1; i <= 2; i++)
            {
                director.Play(i);
                Time.timeScale = 4f;
                var waited = 0f;
                while (waited < 6f && !director.Session.Field.Clouds.Any(c => c.HasShape && director.Session.Field.Progress(c.Depth) > 0.5f))
                {
                    waited += Time.unscaledDeltaTime;
                    yield return null;
                }
                Time.timeScale = 1f;
                yield return Shot("3_theme_" + i);
            }
            PlayerPrefs.DeleteAll();
        }

        static IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            if (string.IsNullOrEmpty(ShotDir)) yield break;
            Directory.CreateDirectory(ShotDir);
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(ShotDir, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
        }
    }
}
