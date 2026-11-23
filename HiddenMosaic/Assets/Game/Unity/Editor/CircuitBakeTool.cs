using System.Collections.Generic;
using System.IO;
using Game.Core.Circuit;
using Game.Unity.Circuit;
using UnityEditor;
using UnityEngine;

namespace Game.Unity.Editor
{
    /// <summary>
    /// Renders generated boards to PNG at any resolution (level thumbnails, store art, eyeballing the
    /// generator across seeds). Output: HiddenMosaic/Builds/CircuitPreviews (outside Assets).
    /// </summary>
    public static class CircuitBakeTool
    {
        const int PreviewLayer = 30;
        public static readonly string OutputDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds/CircuitPreviews"));

        [MenuItem("Nixin Studio/Hidden Mosaic/Circuit/Bake Level Previews (4k PNG)")]
        public static void BakeLevels()
        {
            var set = CircuitSceneBuilder.EnsureLevelSet();
            Directory.CreateDirectory(OutputDir);
            for (var i = 0; i < set.Count; i++)
            {
                var level = set.Get(i);
                var board = CircuitGenerator.Generate(level.generator);
                var all = new List<int>();
                foreach (var f in board.Faults)
                    all.Add(f.Id);
                Save(board, all, set.palette, 4096, Path.Combine(OutputDir, level.id + "_broken.png"));
                Save(board, null, set.palette, 4096, Path.Combine(OutputDir, level.id + "_fixed.png"));
            }

            Debug.Log("Circuit previews written to " + OutputDir);
            EditorUtility.RevealInFinder(OutputDir);
        }

        [MenuItem("Nixin Studio/Hidden Mosaic/Circuit/Bake Seed Sheet (level 4, 6 seeds)")]
        public static void BakeSeeds()
        {
            Directory.CreateDirectory(OutputDir);
            var palette = CircuitSceneBuilder.EnsureLevelSet().palette;
            for (var seed = 1; seed <= 6; seed++)
            {
                var board = CircuitGenerator.Generate(CircuitLevelPresets.Get(3, seed));
                Save(board, null, palette, 2048, Path.Combine(OutputDir, "seed_" + seed + ".png"));
            }

            Debug.Log("Seed sheet written to " + OutputDir);
        }

        /// <summary>Batch mode: -executeMethod Game.Unity.Editor.CircuitBakeTool.BakeAndQuit</summary>
        public static void BakeAndQuit()
        {
            BakeLevels();
            EditorApplication.Exit(0);
        }

        public static void Save(CircuitBoardDef board, ICollection<int> activeFaults, CircuitPalette palette, int height, string path)
        {
            var tex = Render(board, activeFaults, palette, height);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        public static Texture2D Render(CircuitBoardDef board, ICollection<int> activeFaults, CircuitPalette palette, int height)
        {
            var root = new GameObject("CircuitBakeRoot");
            var camGo = new GameObject("CircuitBakeCam");
            RenderTexture rt = null;
            try
            {
                var renderer = CircuitBoardRenderer.Create(root.transform, board, palette, MosaicGlass.PlainSpriteMaterial());
                renderer.gameObject.layer = PreviewLayer;
                renderer.Redraw(activeFaults);
                var rect = renderer.WorldRect;
                var width = Mathf.Max(64, Mathf.RoundToInt(height * rect.width / rect.height));

                var cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = rect.height * 0.5f;
                cam.aspect = (float)width / height;
                cam.transform.position = new Vector3(rect.center.x, rect.center.y, -10f);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.07f, 0.09f, 0.08f, 1f);
                cam.cullingMask = 1 << PreviewLayer;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 40f;
                rt = new RenderTexture(width, height, 16, RenderTextureFormat.ARGB32) ;
                cam.targetTexture = rt;
                cam.Render();

                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                cam.targetTexture = null;
                return tex;
            }
            finally
            {
                if (rt != null)
                    Object.DestroyImmediate(rt);
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(root);
            }
        }
    }
}
