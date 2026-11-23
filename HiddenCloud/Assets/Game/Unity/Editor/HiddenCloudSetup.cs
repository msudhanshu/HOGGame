using System.Collections.Generic;
using System.IO;
using Game.Core.Sky;
using Nixin.Icons.Editor;
using Nixin.Ui;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Game.Unity.Editor
{
    /// <summary>
    /// On-demand baker for the HiddenCloud project: generated art (noise, puff), materials, post
    /// volume, sample content (themes, shapes, levels), UI prefabs, Boot + Sky scenes, build list and
    /// player settings. "Setup Everything" creates only what is missing; "Rebuild" re-applies the
    /// sample content defaults and regenerates prefabs and scenes.
    /// </summary>
    public static class HiddenCloudSetup
    {
        const string Root = "Assets/Game";
        const string ArtDir = Root + "/Art";
        const string ContentDir = Root + "/Content";
        const string ThemeDir = ContentDir + "/Themes";
        const string LevelDir = ContentDir + "/Levels";
        const string PrefabDir = Root + "/Unity/Prefabs/Ui";
        const string SceneDir = "Assets/Scenes";
        const string BootScene = SceneDir + "/Boot.unity";
        const string SkyScene = SceneDir + "/Sky.unity";

        const string NoisePath = ArtDir + "/CloudNoise.png";
        const string PuffPath = ArtDir + "/CloudPuff.png";
        const string CloudMatPath = ArtDir + "/CloudVolume.mat";
        const string WispMatPath = ArtDir + "/WispSoft.mat";
        const string Noise3DPath = ArtDir + "/CloudNoise3D.asset";
        const string StarSparkPath = ArtDir + "/StarSpark.png";
        const string StarMatPath2 = ArtDir + "/StarParticle.mat";
        const string PlanetMatPath = ArtDir + "/Planet.mat";
        const string GalaxyAPath = ArtDir + "/GalaxyA.png";
        const string GalaxyBPath = ArtDir + "/GalaxyB.png";
        const string GalaxyAMatPath = ArtDir + "/GalaxyA.mat";
        const string GalaxyBMatPath = ArtDir + "/GalaxyB.mat";
        const string ConstellationsPath = ContentDir + "/ConstellationCatalog.asset";
        const string LineMatPath = ArtDir + "/ConstellationLine.mat";
        const string FractalMatPath = ArtDir + "/Fractal.mat";
        const string FractalsPath = ContentDir + "/FractalMotifCatalog.asset";
        const string BackdropMatPath = ArtDir + "/SkyBackdrop.mat";
        const string RaysMatPath = ArtDir + "/SunRays.mat";
        const string RainbowMatPath = ArtDir + "/Rainbow.mat";
        const string StarMatPath = ArtDir + "/StarGlow.mat";
        const string VolumePath = ArtDir + "/SkyPost.asset";
        const string PackPath = ContentDir + "/SkyLevelPack.asset";
        const string PipeGlassMatPath = ArtDir + "/PipeGlass.mat";
        const string PipeCreatureMatPath = ArtDir + "/PipeCreature.mat";
        const string PcbBoardMatPath = ArtDir + "/PcbBoard.mat";
        const string PcbPartsMatPath = ArtDir + "/PcbParts.mat";
        const string PcbVolumePath = ArtDir + "/PcbPost.asset";

        static readonly Color Ink = new Color(0.12f, 0.14f, 0.24f);
        static readonly Color Panel = new Color(1f, 1f, 1f, 0.94f);
        static readonly Color Accent = new Color(0.98f, 0.72f, 0.28f);
        static readonly Color Glass = new Color(0.05f, 0.08f, 0.18f, 0.35f);

        [MenuItem("HiddenCloud/Setup Everything", false, 0)]
        public static void SetupEverything() => Run(rebuild: false);

        [MenuItem("HiddenCloud/Rebuild Content + UI + Scenes", false, 1)]
        public static void RebuildAll() => Run(rebuild: true);

        /// <summary>Batch entry: -executeMethod Game.Unity.Editor.HiddenCloudSetup.Batch</summary>
        public static void Batch() => Run(rebuild: true);

        static void Run(bool rebuild)
        {
            if (!NixinEmojiEnableMenu.TryEnable(NixinEmojiEnableMenu.DefaultDestination(), out _, out _, out var emojiError))
                Debug.LogWarning("[HiddenCloud] Shared emoji not enabled: " + emojiError);

            Directory.CreateDirectory(ArtDir);
            var noise = EnsureNoiseTexture();
            var puff = EnsurePuffTexture();
            var noise3D = EnsureNoise3D();
            EnsureMaterial(CloudMatPath, "HiddenCloud/CloudVolume", m => { m.SetTexture("_NoiseTex3D", noise3D); m.enableInstancing = true; });
            EnsureMaterial(WispMatPath, "Universal Render Pipeline/Particles/Unlit", m => ConfigureAlphaParticle(m, puff));
            EnsureMaterial(BackdropMatPath, "HiddenCloud/SkyBackdrop", m => m.SetTexture("_NoiseTex", noise));
            EnsureMaterial(RaysMatPath, "HiddenCloud/SunRays", m => m.SetTexture("_NoiseTex", noise));
            EnsureMaterial(RainbowMatPath, "HiddenCloud/Rainbow", m => m.SetTexture("_NoiseTex", noise));
            EnsureMaterial(StarMatPath, "Universal Render Pipeline/Particles/Unlit", m => ConfigureAdditiveParticle(m, puff));
            var spark = EnsureStarSpark();
            EnsureMaterial(StarMatPath2, "HiddenCloud/StarParticle", m => m.SetTexture("_BaseMap", spark));
            EnsureMaterial(PlanetMatPath, "HiddenCloud/Planet", m => m.SetTexture("_NoiseTex", noise));
            EnsureMaterial(LineMatPath, "Universal Render Pipeline/Particles/Unlit", m => ConfigureAdditiveParticle(m, null));
            EnsureMaterial(FractalMatPath, "HiddenCloud/Fractal", null);
            EnsureMaterial(PipeGlassMatPath, "Nixin/Trail/PipeGlass", null);
            EnsureMaterial(PipeCreatureMatPath, "HiddenCloud/PipeCreature", null);
            EnsureMaterial(PcbBoardMatPath, "HiddenCloud/PcbBoard", null);
            EnsureMaterial(PcbPartsMatPath, "HiddenCloud/PcbParts", null);
            EnsurePcbVolumeProfile();
            var galA = EnsureGalaxyTexture(GalaxyAPath, 3, new Color(1f, 0.85f, 0.7f), new Color(0.55f, 0.7f, 1f));
            var galB = EnsureGalaxyTexture(GalaxyBPath, 7, new Color(1f, 0.75f, 0.6f), new Color(0.75f, 0.6f, 1f));
            EnsureMaterial(GalaxyAMatPath, "Universal Render Pipeline/Particles/Unlit", m => ConfigureAdditiveParticle(m, galA));
            EnsureMaterial(GalaxyBMatPath, "Universal Render Pipeline/Particles/Unlit", m => ConfigureAdditiveParticle(m, galB));
            EnsureVolumeProfile();

            EnsureContent(rebuild);

            EnsurePrefab<HomeScreen>(PrefabDir + "/HomeScreen.prefab", BuildHome, rebuild);
            EnsurePrefab<PausePopup>(PrefabDir + "/PausePopup.prefab", BuildPause, rebuild);
            EnsurePrefab<LevelCompletePopup>(PrefabDir + "/LevelCompletePopup.prefab", BuildComplete, rebuild);

            if (rebuild || !File.Exists(BootScene)) BuildBootScene();
            if (rebuild || !File.Exists(SkyScene)) BuildSkyScene();

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(BootScene, true),
                new EditorBuildSettingsScene(SkyScene, true),
            };
            ConfigurePlayer();
            AssetDatabase.SaveAssets();
            Debug.Log("[HiddenCloud] Setup done. Open Assets/Scenes/Boot.unity (or Sky.unity) and press Play.");
        }

        // ---- generated art ----------------------------------------------------------------------

        /// <summary>Tileable Perlin fbm: R broad (4 oct, period 3), G medium (4 oct, period 5), B fine (3 oct, period 10).</summary>
        static Texture2D EnsureNoiseTexture()
        {
            if (!File.Exists(NoisePath))
            {
                const int n = 512;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                var px = new Color32[n * n];
                var r = new float[n * n];
                var g = new float[n * n];
                var b = new float[n * n];
                Fbm(r, n, 3, 4, 11);
                Fbm(g, n, 5, 4, 29);
                Fbm(b, n, 10, 3, 47);
                for (var i = 0; i < px.Length; i++)
                    px[i] = new Color32(To8(r[i]), To8(g[i]), To8(b[i]), 255);
                tex.SetPixels32(px);
                File.WriteAllBytes(NoisePath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(NoisePath);
                var imp = (TextureImporter)AssetImporter.GetAtPath(NoisePath);
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = false;
                imp.alphaIsTransparency = false;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.filterMode = FilterMode.Trilinear;
                imp.mipmapEnabled = true;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(NoisePath);
        }

        /// <summary>32³ tileable volume: R Perlin fbm (shape), G inverted Worley mid (lobes), B inverted Worley fine (detail).</summary>
        static Texture3D EnsureNoise3D()
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture3D>(Noise3DPath);
            if (tex != null) return tex;
            const int n = 32;
            var r = new float[n * n * n];
            var g = new float[n * n * n];
            var b = new float[n * n * n];
            Fbm3(r, n, 3, 4, 5);
            Worley3(g, n, 4, 17);
            Worley3(b, n, 8, 29);
            var px = new Color32[n * n * n];
            for (var i = 0; i < px.Length; i++) px[i] = new Color32(To8(r[i]), To8(g[i]), To8(b[i]), 255);
            tex = new Texture3D(n, n, n, TextureFormat.RGBA32, true)
            {
                name = "CloudNoise3D",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
            };
            tex.SetPixels32(px);
            tex.Apply(true, false);
            AssetDatabase.CreateAsset(tex, Noise3DPath);
            return tex;
        }

        static void Fbm3(float[] dst, int n, int basePeriod, int octaves, int seed)
        {
            var min = float.MaxValue;
            var max = float.MinValue;
            for (var z = 0; z < n; z++)
            for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                var sum = 0f;
                var amp = 1f;
                var norm = 0f;
                var period = basePeriod;
                for (var o = 0; o < octaves; o++)
                {
                    var f = period / (float)n;
                    sum += amp * PeriodicGradientNoise3(x * f, y * f, z * f, period, seed + o * 131);
                    norm += amp;
                    amp *= 0.5f;
                    period *= 2;
                }
                var v = sum / norm;
                dst[(z * n + y) * n + x] = v;
                if (v < min) min = v;
                if (v > max) max = v;
            }
            var range = Mathf.Max(1e-4f, max - min);
            for (var i = 0; i < dst.Length; i++) dst[i] = (dst[i] - min) / range;
        }

        static uint Hash3U(int a, int c, int e, int seed)
        {
            var h = (uint)(a * 374761393 + c * 668265263 + e * 2147483647 + seed * 2246822519u);
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }

        static float PeriodicGradientNoise3(float x, float y, float z, int period, int seed)
        {
            var xi = Mathf.FloorToInt(x);
            var yi = Mathf.FloorToInt(y);
            var zi = Mathf.FloorToInt(z);
            var fx = x - xi;
            var fy = y - yi;
            var fz = z - zi;
            float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
            var ux = Fade(fx);
            var uy = Fade(fy);
            var uz = Fade(fz);
            float Dot(int a, int c, int e, float dx, float dy, float dz)
            {
                a = ((a % period) + period) % period;
                c = ((c % period) + period) % period;
                e = ((e % period) + period) % period;
                var h = Hash3U(a, c, e, seed);
                var th = (h & 0xFFFF) / 65535f * 6.2831853f;
                var ph = Mathf.Acos(2f * ((h >> 16) / 65535f) - 1f);
                var gx = Mathf.Sin(ph) * Mathf.Cos(th);
                var gy = Mathf.Sin(ph) * Mathf.Sin(th);
                var gz = Mathf.Cos(ph);
                return gx * dx + gy * dy + gz * dz;
            }
            var c00 = Mathf.Lerp(Dot(xi, yi, zi, fx, fy, fz), Dot(xi + 1, yi, zi, fx - 1f, fy, fz), ux);
            var c10 = Mathf.Lerp(Dot(xi, yi + 1, zi, fx, fy - 1f, fz), Dot(xi + 1, yi + 1, zi, fx - 1f, fy - 1f, fz), ux);
            var c01 = Mathf.Lerp(Dot(xi, yi, zi + 1, fx, fy, fz - 1f), Dot(xi + 1, yi, zi + 1, fx - 1f, fy, fz - 1f), ux);
            var c11 = Mathf.Lerp(Dot(xi, yi + 1, zi + 1, fx, fy - 1f, fz - 1f), Dot(xi + 1, yi + 1, zi + 1, fx - 1f, fy - 1f, fz - 1f), ux);
            return Mathf.Lerp(Mathf.Lerp(c00, c10, uy), Mathf.Lerp(c01, c11, uy), uz);
        }

        /// <summary>Inverted periodic Worley: 1 at a feature point, 0 far from all of them.</summary>
        static void Worley3(float[] dst, int n, int cells, int seed)
        {
            var feats = new Vector3[cells * cells * cells];
            for (var z = 0; z < cells; z++)
            for (var y = 0; y < cells; y++)
            for (var x = 0; x < cells; x++)
            {
                var h = Hash3U(x, y, z, seed);
                var h2 = Hash3U(x + 11, y + 7, z + 3, seed * 3 + 1);
                feats[(z * cells + y) * cells + x] = new Vector3(
                    x + (h & 0xFF) / 255f, y + ((h >> 8) & 0xFF) / 255f, z + (h2 & 0xFF) / 255f);
            }
            for (var z = 0; z < n; z++)
            for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                var p = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) * cells / n;
                var cx = Mathf.FloorToInt(p.x);
                var cy = Mathf.FloorToInt(p.y);
                var cz = Mathf.FloorToInt(p.z);
                var best = float.MaxValue;
                for (var dz = -1; dz <= 1; dz++)
                for (var dy = -1; dy <= 1; dy++)
                for (var dx = -1; dx <= 1; dx++)
                {
                    var ix = cx + dx;
                    var iy = cy + dy;
                    var iz = cz + dz;
                    var f = feats[((((iz % cells) + cells) % cells) * cells + (((iy % cells) + cells) % cells)) * cells + (((ix % cells) + cells) % cells)];
                    // Wrap the feature next to the sample cell.
                    f += new Vector3(ix - (((ix % cells) + cells) % cells), iy - (((iy % cells) + cells) % cells), iz - (((iz % cells) + cells) % cells));
                    var d2 = (f - p).sqrMagnitude;
                    if (d2 < best) best = d2;
                }
                dst[(z * n + y) * n + x] = Mathf.Clamp01(1f - Mathf.Sqrt(best));
            }
        }

        static void ConfigureAlphaParticle(Material mat, Texture2D tex)
        {
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent + 1;
        }

        static byte To8(float v) => (byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255f);

        /// <summary>Periodic value-noise fbm normalised to roughly [0,1] with a 0.5 mean.</summary>
        static void Fbm(float[] dst, int n, int basePeriod, int octaves, int seed)
        {
            var min = float.MaxValue;
            var max = float.MinValue;
            for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                var sum = 0f;
                var amp = 1f;
                var norm = 0f;
                var period = basePeriod;
                for (var o = 0; o < octaves; o++)
                {
                    sum += amp * PeriodicGradientNoise(x / (float)n * period, y / (float)n * period, period, seed + o * 101);
                    norm += amp;
                    amp *= 0.5f;
                    period *= 2;
                }
                var v = sum / norm;
                dst[y * n + x] = v;
                if (v < min) min = v;
                if (v > max) max = v;
            }
            var range = Mathf.Max(1e-4f, max - min);
            for (var i = 0; i < dst.Length; i++) dst[i] = (dst[i] - min) / range;
        }

        /// <summary>Periodic gradient (Perlin) noise in [0,1]; no lattice squares, unlike value noise.</summary>
        static float PeriodicGradientNoise(float x, float y, int period, int seed)
        {
            var xi = Mathf.FloorToInt(x);
            var yi = Mathf.FloorToInt(y);
            var fx = x - xi;
            var fy = y - yi;
            var ux = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f);
            var uy = fy * fy * fy * (fy * (fy * 6f - 15f) + 10f);
            float Dot(int a, int c, float dx, float dy)
            {
                a = ((a % period) + period) % period;
                c = ((c % period) + period) % period;
                var h = (uint)(a * 374761393 + c * 668265263 + seed * 2246822519u);
                h = (h ^ (h >> 13)) * 1274126177u;
                var angle = ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0xFFFFFF * 6.2831853f;
                return Mathf.Cos(angle) * dx + Mathf.Sin(angle) * dy;
            }
            var a0 = Mathf.Lerp(Dot(xi, yi, fx, fy), Dot(xi + 1, yi, fx - 1f, fy), ux);
            var a1 = Mathf.Lerp(Dot(xi, yi + 1, fx, fy - 1f), Dot(xi + 1, yi + 1, fx - 1f, fy - 1f), ux);
            return Mathf.Lerp(a0, a1, uy) * 0.7071f + 0.5f;
        }

        /// <summary>R = soft core, G = four diffraction spikes (+ faint diagonals).</summary>
        static Texture2D EnsureStarSpark()
        {
            if (!File.Exists(StarSparkPath))
            {
                const int n = 128;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                var px = new Color32[n * n];
                for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    var dx = (x + 0.5f) / n * 2f - 1f;
                    var dy = (y + 0.5f) / n * 2f - 1f;
                    var r = Mathf.Sqrt(dx * dx + dy * dy);
                    var core = Mathf.Exp(-r * r * 28f) + 0.25f * Mathf.Exp(-r * r * 6f);
                    var ax = Mathf.Abs(dx);
                    var ay = Mathf.Abs(dy);
                    var spikeH = Mathf.Exp(-ay * ay * 900f) * Mathf.Exp(-ax * 3.2f);
                    var spikeV = Mathf.Exp(-ax * ax * 900f) * Mathf.Exp(-ay * 3.2f);
                    var d1 = Mathf.Abs(dx - dy) * 0.7071f;
                    var d2 = Mathf.Abs(dx + dy) * 0.7071f;
                    var diag = (Mathf.Exp(-d1 * d1 * 1200f) + Mathf.Exp(-d2 * d2 * 1200f)) * Mathf.Exp(-r * 4.5f) * 0.35f;
                    var spikes = Mathf.Clamp01(spikeH + spikeV + diag) * Mathf.Clamp01((1f - r) * 3f);
                    px[y * n + x] = new Color32(To8(Mathf.Clamp01(core)), To8(spikes), 0, 255);
                }
                tex.SetPixels32(px);
                File.WriteAllBytes(StarSparkPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(StarSparkPath);
                var imp = (TextureImporter)AssetImporter.GetAtPath(StarSparkPath);
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = false;
                imp.alphaIsTransparency = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(StarSparkPath);
        }

        /// <summary>Procedural spiral galaxy: bright warm core, two noisy arms, bluish outer disc, alpha fades out.</summary>
        static Texture2D EnsureGalaxyTexture(string path, int seed, Color core, Color arms)
        {
            if (!File.Exists(path))
            {
                const int n = 256;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                var px = new Color32[n * n];
                for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    var dx = (x + 0.5f) / n * 2f - 1f;
                    var dy = (y + 0.5f) / n * 2f - 1f;
                    var r = Mathf.Sqrt(dx * dx + dy * dy) + 1e-4f;
                    var ang = Mathf.Atan2(dy, dx);
                    var swirl = ang - 2.6f * Mathf.Log(r + 0.08f);
                    var armMask = Mathf.Pow(Mathf.Cos(swirl) * 0.5f + 0.5f, 3f);
                    var noise = PeriodicGradientNoise(x / (float)n * 6f, y / (float)n * 6f, 6, seed) * 0.6f
                                + PeriodicGradientNoise(x / (float)n * 14f, y / (float)n * 14f, 14, seed + 3) * 0.4f;
                    var disc = Mathf.Exp(-r * r * 3.2f);
                    var armV = armMask * disc * (0.4f + 0.9f * noise);
                    var coreV = Mathf.Exp(-r * r * 40f) * 1.3f + Mathf.Exp(-r * r * 9f) * 0.5f;
                    var v = Mathf.Clamp01(armV * 0.9f + coreV);
                    var c = Color.Lerp(arms, core, Mathf.Clamp01(coreV * 1.2f));
                    var fade = Mathf.Clamp01((1f - r) * 2.5f);
                    px[y * n + x] = new Color32(To8(c.r * v * fade), To8(c.g * v * fade), To8(c.b * v * fade), To8(v * fade));
                }
                tex.SetPixels32(px);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.textureType = TextureImporterType.Default;
                imp.alphaIsTransparency = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Texture2D EnsurePuffTexture()
        {
            if (!File.Exists(PuffPath))
            {
                const int n = 128;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                var px = new Color32[n * n];
                for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    var dx = (x + 0.5f) / n * 2f - 1f;
                    var dy = (y + 0.5f) / n * 2f - 1f;
                    var r = Mathf.Sqrt(dx * dx + dy * dy);
                    var a = Mathf.Exp(-r * r * 3.2f) * Mathf.Clamp01((1f - r) * 4f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
                tex.SetPixels32(px);
                File.WriteAllBytes(PuffPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(PuffPath);
                var imp = (TextureImporter)AssetImporter.GetAtPath(PuffPath);
                imp.textureType = TextureImporterType.Default;
                imp.alphaIsTransparency = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(PuffPath);
        }

        static Material EnsureMaterial(string path, string shaderName, System.Action<Material> init)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogError("[HiddenCloud] Shader not found: " + shaderName);
                return null;
            }
            mat = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
            init?.Invoke(mat);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static void ConfigureAdditiveParticle(Material mat, Texture2D tex)
        {
            if (tex != null) mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.One);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent - 25;
        }

        static VolumeProfile EnsureVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumePath);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.15f);
            bloom.intensity.Override(0.8f);
            bloom.scatter.Override(0.7f);
            AssetDatabase.AddObjectToAsset(bloom, profile);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.5f);
            AssetDatabase.AddObjectToAsset(vignette, profile);

            var grade = profile.Add<ColorAdjustments>(true);
            grade.saturation.Override(10f);
            grade.contrast.Override(6f);
            AssetDatabase.AddObjectToAsset(grade, profile);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        /// <summary>Tunnel-only post stack: stronger bloom for copper/pulse glints, vignette, gentle Gaussian DoF.</summary>
        static VolumeProfile EnsurePcbVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PcbVolumePath);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, PcbVolumePath);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.9f);
            bloom.intensity.Override(1.4f);
            bloom.scatter.Override(0.65f);
            AssetDatabase.AddObjectToAsset(bloom, profile);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.42f);
            vignette.smoothness.Override(0.45f);
            AssetDatabase.AddObjectToAsset(vignette, profile);

            var dof = profile.Add<DepthOfField>(true);
            dof.mode.Override(DepthOfFieldMode.Gaussian);
            dof.gaussianStart.Override(28f);
            dof.gaussianEnd.Override(85f);
            dof.gaussianMaxRadius.Override(1.2f);
            AssetDatabase.AddObjectToAsset(dof, profile);

            var grade = profile.Add<ColorAdjustments>(true);
            grade.saturation.Override(8f);
            grade.contrast.Override(10f);
            AssetDatabase.AddObjectToAsset(grade, profile);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        // ---- content ----------------------------------------------------------------------------

        static void EnsureContent(bool rebuild)
        {
            Directory.CreateDirectory(ThemeDir);
            Directory.CreateDirectory(LevelDir);
            AssetDatabase.Refresh();

            var day = Ensure<SkyThemeAsset>(ThemeDir + "/Day.asset", rebuild, t =>
            {
                t.id = ThemeId.Day;
                t.displayName = "Day Sky";
                t.skyTop = new Color(0.14f, 0.38f, 0.84f);
                t.skyHorizon = new Color(0.70f, 0.85f, 0.98f);
                t.nebulaStrength = 0f;
                t.fineStars = 0f;
                t.starCount = 0;
                t.sunStrength = 1f;
                t.sunColor = new Color(1f, 0.92f, 0.72f);
                t.sunDirection = new Vector3(0.2f, 0.42f, 1f);
                t.rayStrength = 1.0f;
                t.rainbowAlpha = 0.3f;
                t.cloudTint = new Color(1f, 0.99f, 0.97f);
                t.cloudShade = new Color(0.48f, 0.56f, 0.78f);
                t.cloudAlpha = 0.85f;
                t.cloudDensity = 0.9f;
                t.cloudScatter = 1f;
                t.wispAlpha = 0.14f;
                t.foundGlow = new Color(1f, 0.82f, 0.4f);
                t.accent = new Color(1f, 0.76f, 0.25f);
            });
            var night = Ensure<SkyThemeAsset>(ThemeDir + "/Night.asset", rebuild, t =>
            {
                t.id = ThemeId.Night;
                t.displayName = "Starry Night";
                t.skyTop = new Color(0.01f, 0.02f, 0.08f);
                t.skyHorizon = new Color(0.09f, 0.12f, 0.30f);
                t.nebulaStrength = 0.35f;
                t.nebulaA = new Color(0.16f, 0.12f, 0.42f);
                t.nebulaB = new Color(0.08f, 0.32f, 0.48f);
                t.nebulaC = new Color(0.36f, 0.18f, 0.46f);
                t.nebulaScale = 1.1f;
                t.fineStars = 0.8f;
                t.starCount = 700;
                t.starColor = new Color(1f, 1f, 1f, 0.9f);
                t.sunStrength = 0.45f;
                t.sunColor = new Color(0.78f, 0.86f, 1f);
                t.sunDirection = new Vector3(-0.22f, 0.4f, 1f);
                t.rayStrength = 0.35f;
                t.rainbowAlpha = 0f;
                t.cloudTint = new Color(0.68f, 0.74f, 0.94f);
                t.cloudShade = new Color(0.12f, 0.14f, 0.30f);
                t.cloudAlpha = 0.9f;
                t.cloudDensity = 0.7f;
                t.cloudScatter = 0.8f;
                t.wispAlpha = 0.12f;
                t.foundGlow = new Color(0.7f, 0.92f, 1f);
                t.accent = new Color(0.65f, 0.86f, 1f);
            });
            var galaxy = Ensure<SkyThemeAsset>(ThemeDir + "/Galaxy.asset", rebuild, t =>
            {
                t.id = ThemeId.Galaxy;
                t.displayName = "Milky Way";
                t.skyTop = new Color(0.03f, 0.02f, 0.09f);
                t.skyHorizon = new Color(0.12f, 0.06f, 0.22f);
                t.nebulaStrength = 1f;
                t.nebulaA = new Color(0.42f, 0.14f, 0.66f);
                t.nebulaB = new Color(0.12f, 0.42f, 0.70f);
                t.nebulaC = new Color(0.95f, 0.45f, 0.55f);
                t.nebulaScale = 1.1f;
                t.fineStars = 1f;
                t.starCount = 1200;
                t.starColor = new Color(1f, 0.95f, 0.9f, 0.85f);
                t.starSize = 0.8f;
                t.sunStrength = 0.6f;
                t.sunColor = new Color(1f, 0.62f, 0.9f);
                t.sunDirection = new Vector3(-0.18f, 0.36f, 1f);
                t.rayStrength = 0.9f;
                t.rainbowAlpha = 0f;
                t.cloudTint = new Color(0.98f, 0.76f, 0.66f);
                t.cloudShade = new Color(0.28f, 0.12f, 0.30f);
                t.cloudAlpha = 0.9f;
                t.cloudDensity = 1.1f;
                t.cloudScatter = 1.3f;
                t.wispAlpha = 0.16f;
                t.foundGlow = new Color(1f, 0.6f, 0.85f);
                t.accent = new Color(1f, 0.62f, 0.86f);
            });

            var space = Ensure<SkyThemeAsset>(ThemeDir + "/DeepSpace.asset", rebuild, t =>
            {
                t.id = ThemeId.Night;
                t.displayName = "Deep Space";
                t.skyTop = new Color(0.005f, 0.008f, 0.03f);
                t.skyHorizon = new Color(0.03f, 0.03f, 0.09f);
                t.nebulaStrength = 0.42f;
                t.nebulaA = new Color(0.07f, 0.10f, 0.26f);
                t.nebulaB = new Color(0.20f, 0.26f, 0.44f);
                t.nebulaC = new Color(0.30f, 0.30f, 0.42f);
                t.nebulaScale = 0.8f;
                t.fineStars = 1f;
                t.starCount = 400;
                t.starColor = new Color(1f, 0.97f, 0.92f, 0.8f);
                t.starSize = 0.7f;
                t.streamStarCount = 1800;
                t.streamStarSize = 1f;
                t.planetCount = 2;
                t.planetA = new Color(0.86f, 0.62f, 0.42f);
                t.planetB = new Color(0.40f, 0.26f, 0.24f);
                t.planetAtmosphere = new Color(0.55f, 0.72f, 1f);
                t.galaxyCount = 2;
                t.sunStrength = 0.25f;
                t.sunColor = new Color(1f, 0.95f, 0.85f);
                t.sunDirection = new Vector3(-0.9f, 0.35f, 0.6f);
                t.rayStrength = 0f;
                t.rainbowAlpha = 0f;
                t.cloudTint = new Color(0.7f, 0.76f, 0.95f);
                t.cloudShade = new Color(0.1f, 0.12f, 0.28f);
                t.cloudAlpha = 0.9f;
                t.cloudDensity = 0.7f;
                t.cloudScatter = 0.8f;
                t.wispAlpha = 0f;
                t.foundGlow = new Color(0.8f, 0.92f, 1f);
                t.accent = new Color(0.75f, 0.88f, 1f);
            });

            var fractals = Ensure<FractalMotifCatalog>(FractalsPath, rebuild, c =>
            {
                c.motifs.Clear();
                void M(string id, string name, bool bg, float cx, float cy, int fold, float scale, float ring, float freq, float rot,
                    Color a, Color b, Color d)
                {
                    c.motifs.Add(new FractalMotifCatalog.Entry
                    {
                        id = id, displayName = name, background = bg,
                        parameters = new FractalParams { c = new Vector2(cx, cy), fold = fold, scale = scale, ring = ring, freq = freq, rotation = rot, a = a, b = b, d = d },
                    });
                }
                Color C(float r, float g, float b) => new Color(r, g, b);
                // Backgrounds: rich, detailed looks (fold 6) the field morphs between; they carry the palettes.
                // Palette = three gradient stops: dark, mid, bright accent.
                M("bg_sapphire", "Sapphire Tide", true, 0.80f, 0.82f, 6, 2.0f, 0.95f, 1.0f, 0.5f, C(0.02f, 0.05f, 0.16f), C(0.10f, 0.34f, 0.70f), C(0.72f, 0.90f, 1.00f));
                M("bg_amber", "Amber Dusk", true, 0.76f, 0.86f, 6, 2.0f, 0.95f, 1.0f, -0.4f, C(0.12f, 0.03f, 0.06f), C(0.75f, 0.34f, 0.12f), C(1.00f, 0.86f, 0.55f));
                M("bg_jade", "Jade Glass", true, 0.84f, 0.78f, 6, 2.0f, 1.0f, 1.0f, 0.4f, C(0.02f, 0.10f, 0.10f), C(0.10f, 0.55f, 0.45f), C(0.80f, 1.00f, 0.90f));
                // Targets: structure only (symmetry, constant, scale, ring). Their colour is inherited from
                // whatever background is showing, so a motif is recognised by its pattern, not its tint.
                M("spiral_bloom", "Spiral Bloom", false, 0.80f, 0.90f, 5, 2.0f, 0.9f, 1.0f, 1.0f, Color.gray, Color.gray, Color.gray);
                M("frost_lattice", "Frost Lattice", false, 1.10f, 0.50f, 4, 1.8f, 1.1f, 1.0f, 0.3f, Color.gray, Color.gray, Color.gray);
                M("ember_mandala", "Ember Mandala", false, 0.75f, 0.75f, 8, 2.3f, 0.8f, 1.0f, -0.8f, Color.gray, Color.gray, Color.gray);
                M("jade_weave", "Jade Weave", false, 0.90f, 0.52f, 3, 1.9f, 1.0f, 1.0f, 0.5f, Color.gray, Color.gray, Color.gray);
                M("aurora_fan", "Aurora Fan", false, 0.70f, 0.95f, 7, 2.2f, 0.9f, 1.0f, 0.7f, Color.gray, Color.gray, Color.gray);
                M("solar_rose", "Solar Rose", false, 0.85f, 0.85f, 9, 2.1f, 0.9f, 1.0f, -0.4f, Color.gray, Color.gray, Color.gray);
                M("tide_glass", "Tide Glass", false, 1.00f, 0.70f, 10, 1.9f, 1.0f, 1.0f, 0.6f, Color.gray, Color.gray, Color.gray);
                M("violet_gate", "Violet Gate", false, 0.95f, 0.42f, 12, 2.0f, 1.0f, 1.0f, -0.6f, Color.gray, Color.gray, Color.gray);
                M("night_orchid", "Night Orchid", false, 0.78f, 0.50f, 11, 2.2f, 0.85f, 1.0f, 0.9f, Color.gray, Color.gray, Color.gray);
            });

            var driftTheme = Ensure<SkyThemeAsset>(ThemeDir + "/FractalDrift.asset", rebuild, t =>
            {
                t.id = ThemeId.Night;
                t.displayName = "Fractal Drift";
                t.skyTop = new Color(0.01f, 0.01f, 0.04f);
                t.skyHorizon = new Color(0.03f, 0.03f, 0.08f);
                t.nebulaStrength = 0f; t.fineStars = 0f; t.starCount = 0; t.planetCount = 0; t.galaxyCount = 0;
                t.sunStrength = 0f; t.rayStrength = 0f; t.rainbowAlpha = 0f; t.wispAlpha = 0f;
                t.fractalBackgrounds = new List<string> { "bg_sapphire", "bg_amber", "bg_jade" };
                t.fractalMorphSeconds = 22f;
                t.fractalZoomSpeed = 0.10f;
                t.fractalGlow = 1f;
                t.foundGlow = new Color(0.9f, 0.95f, 1f);
                t.accent = new Color(0.75f, 0.85f, 1f);
            });
            var pulseTheme = Ensure<SkyThemeAsset>(ThemeDir + "/FractalPulse.asset", rebuild, t =>
            {
                t.id = ThemeId.Night;
                t.displayName = "Fractal Pulse";
                t.skyTop = new Color(0.01f, 0.01f, 0.04f);
                t.skyHorizon = new Color(0.03f, 0.03f, 0.08f);
                t.nebulaStrength = 0f; t.fineStars = 0f; t.starCount = 0; t.planetCount = 0; t.galaxyCount = 0;
                t.sunStrength = 0f; t.rayStrength = 0f; t.rainbowAlpha = 0f; t.wispAlpha = 0f;
                t.fractalBackgrounds = new List<string> { "bg_amber", "bg_jade", "bg_sapphire" };
                t.fractalMorphSeconds = 12f;
                t.fractalZoomSpeed = 0.16f;
                t.fractalGlow = 1.2f;
                t.foundGlow = new Color(1f, 0.92f, 0.8f);
                t.accent = new Color(1f, 0.85f, 0.65f);
            });

            var constellations = Ensure<ConstellationCatalog>(ConstellationsPath, rebuild, c =>
            {
                c.constellations.Clear();
                ConstellationCatalog.Entry E(string id, string name, (float x, float y, float b)[] stars, int[] lines)
                {
                    var e = new ConstellationCatalog.Entry { id = id, displayName = name };
                    foreach (var (x, y, b) in stars) e.stars.Add(new ConstellationCatalog.Star(x, y, b));
                    e.lines.AddRange(lines);
                    c.constellations.Add(e);
                    return e;
                }
                E("saptarishi", "Saptarishi", new[] { (-0.45f, 0.35f, 1f), (-0.42f, 0.05f, 0.9f), (-0.15f, 0f, 0.9f), (-0.12f, 0.28f, 0.7f), (0.12f, 0.3f, 1f), (0.3f, 0.38f, 0.9f), (0.5f, 0.25f, 1f) },
                    new[] { 0, 1, 1, 2, 2, 3, 3, 0, 3, 4, 4, 5, 5, 6 });
                E("orion", "Orion", new[] { (-0.25f, 0.45f, 1f), (0.25f, 0.4f, 0.8f), (-0.1f, 0.02f, 0.8f), (0f, 0.05f, 0.85f), (0.1f, 0.08f, 0.75f), (-0.22f, -0.45f, 0.7f), (0.28f, -0.45f, 1f) },
                    new[] { 0, 1, 0, 2, 1, 4, 2, 3, 3, 4, 2, 5, 4, 6, 5, 6 });
                E("cassiopeia", "Cassiopeia", new[] { (-0.5f, 0.1f, 0.8f), (-0.25f, -0.3f, 0.9f), (0f, 0f, 1f), (0.25f, -0.25f, 0.8f), (0.5f, 0.3f, 0.9f) },
                    new[] { 0, 1, 1, 2, 2, 3, 3, 4 });
                E("cygnus", "Cygnus, the Swan", new[] { (0f, 0.5f, 1f), (0f, 0.1f, 0.8f), (0.05f, -0.5f, 0.6f), (0.45f, 0f, 0.7f), (-0.4f, 0.25f, 0.7f) },
                    new[] { 0, 1, 1, 2, 4, 1, 1, 3 });
                E("leo", "Leo", new[] { (0.35f, -0.3f, 1f), (0.3f, 0f, 0.6f), (0.25f, 0.2f, 0.8f), (0.15f, 0.35f, 0.6f), (0f, 0.4f, 0.6f), (-0.05f, 0.25f, 0.6f), (-0.3f, 0.15f, 0.7f), (-0.25f, -0.15f, 0.6f), (-0.5f, 0f, 0.8f) },
                    new[] { 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 0, 7, 2, 6, 6, 8, 7, 8, 6, 7 });
                E("scorpius", "Scorpius", new[] { (0.05f, 0.1f, 1f), (0.4f, 0.35f, 0.7f), (0.42f, 0.2f, 0.7f), (0.4f, 0.05f, 0.7f), (-0.05f, -0.05f, 0.6f), (-0.15f, -0.2f, 0.6f), (-0.2f, -0.35f, 0.6f), (-0.1f, -0.45f, 0.7f), (0.1f, -0.5f, 0.6f), (0.25f, -0.45f, 0.9f), (0.3f, -0.35f, 0.6f) },
                    new[] { 1, 2, 2, 3, 2, 0, 0, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9, 9, 10 });
                E("crux", "Crux", new[] { (0f, 0.5f, 1f), (0f, -0.5f, 0.9f), (-0.4f, -0.1f, 0.9f), (0.35f, 0f, 0.7f) },
                    new[] { 0, 1, 2, 3 });
                E("lyra", "Lyra", new[] { (0f, 0.45f, 1f), (-0.1f, 0.2f, 0.5f), (0.1f, 0.2f, 0.5f), (-0.15f, -0.3f, 0.6f), (0.15f, -0.35f, 0.6f) },
                    new[] { 0, 1, 0, 2, 1, 2, 1, 3, 2, 4, 3, 4 });
                E("gemini", "Gemini", new[] { (-0.3f, 0.45f, 0.9f), (-0.1f, 0.4f, 1f), (-0.35f, 0.1f, 0.5f), (-0.15f, 0.05f, 0.5f), (-0.4f, -0.25f, 0.6f), (-0.2f, -0.3f, 0.6f), (-0.45f, -0.5f, 0.5f), (-0.25f, -0.5f, 0.6f), (0.1f, -0.4f, 0.5f) },
                    new[] { 0, 2, 2, 4, 4, 6, 1, 3, 3, 5, 5, 7, 5, 8, 2, 3 });
                E("fox", "Vulpecula, the Fox", new[] { (-0.5f, 0.1f, 0.5f), (-0.1f, 0.2f, 0.6f), (0.3f, 0f, 0.5f), (0.5f, -0.15f, 0.4f) },
                    new[] { 0, 1, 1, 2, 2, 3 });
            });

            var shapes = Ensure<ShapeCatalog>(ContentDir + "/ShapeCatalog.asset", rebuild, c =>
            {
                c.shapes.Clear();
                void Add(string id, string name, string emoji) =>
                    c.shapes.Add(new ShapeCatalog.Entry { id = id, displayName = name, emoji = emoji });
                Add("horse", "Horse", "🐎");
                Add("fish", "Fish", "🐟");
                Add("bird", "Bird", "🐦");
                Add("rabbit", "Rabbit", "🐇");
                Add("whale", "Whale", "🐋");
                Add("elephant", "Elephant", "🐘");
                Add("butterfly", "Butterfly", "🦋");
                Add("dolphin", "Dolphin", "🐬");
                Add("turtle", "Turtle", "🐢");
                Add("cat", "Cat", "🐈");
                Add("snail", "Snail", "🐌");
                Add("duck", "Duck", "🦆");
            });

            var l1 = Ensure<SkyLevelAsset>(LevelDir + "/L01_LazyAfternoon.asset", rebuild, l =>
            {
                l.id = "l01";
                l.displayName = "Lazy Afternoon";
                l.theme = day;
                l.seed = 101;
                l.flightSpeed = 6f;
                l.plainInterval = 0.75f;
                l.maxClouds = 45;
                l.patternInterval = 6f;
                l.patternClearance = 1.5f;
                l.coherenceAtFar = 0.35f;
                l.coherenceAtNear = 1f;
                l.clarityExponent = 1.2f;
                l.targets = Targets(("horse", 1), ("fish", 1));
                l.decoyChance = 0f;
                l.decoyShapes = new List<string>();
            });
            var l2 = Ensure<SkyLevelAsset>(LevelDir + "/L02_StarlitDrift.asset", rebuild, l =>
            {
                l.id = "l02";
                l.displayName = "Starlit Drift";
                l.theme = night;
                l.seed = 202;
                l.flightSpeed = 7f;
                l.plainInterval = 0.7f;
                l.maxClouds = 45;
                l.patternInterval = 7f;
                l.patternClearance = 1.5f;
                l.coherenceAtFar = 0.25f;
                l.coherenceAtNear = 0.95f;
                l.clarityExponent = 1.5f;
                l.targets = Targets(("rabbit", 1), ("bird", 1), ("whale", 1));
                l.decoyChance = 0.15f;
                l.decoyShapes = new List<string> { "cat" };
            });
            var l3 = Ensure<SkyLevelAsset>(LevelDir + "/L03_MilkyWayDust.asset", rebuild, l =>
            {
                l.id = "l03";
                l.displayName = "Milky Way Dust";
                l.theme = galaxy;
                l.seed = 303;
                l.flightSpeed = 8f;
                l.plainInterval = 0.65f;
                l.maxClouds = 45;
                l.patternInterval = 7.5f;
                l.patternClearance = 1.4f;
                l.coherenceAtFar = 0.15f;
                l.coherenceAtNear = 0.9f;
                l.clarityExponent = 1.8f;
                l.targets = Targets(("elephant", 1), ("butterfly", 1), ("dolphin", 1), ("turtle", 1));
                l.decoyChance = 0.3f;
                l.decoyShapes = new List<string> { "cat", "snail", "duck" };
            });

            var s1 = Ensure<SkyLevelAsset>(LevelDir + "/S01_SaptarishiRising.asset", rebuild, l =>
            {
                l.id = "s01";
                l.displayName = "Saptarishi Rising";
                l.mode = LevelMode.Stars;
                l.theme = space;
                l.seed = 401;
                l.flightSpeed = 4f;
                l.plainInterval = 1.2f;
                l.maxClouds = 40;
                l.patternInterval = 8f;
                l.patternClearance = 1.5f;
                l.coherenceAtFar = 0.3f;
                l.coherenceAtNear = 1f;
                l.clarityExponent = 1.3f;
                l.targets = Targets(("saptarishi", 1), ("cassiopeia", 1));
                l.decoyChance = 0f;
                l.decoyShapes = new List<string>();
            });
            var s2 = Ensure<SkyLevelAsset>(LevelDir + "/S02_HuntersNight.asset", rebuild, l =>
            {
                l.id = "s02";
                l.displayName = "Hunter's Night";
                l.mode = LevelMode.Stars;
                l.theme = space;
                l.seed = 402;
                l.flightSpeed = 4.5f;
                l.plainInterval = 1.1f;
                l.maxClouds = 40;
                l.patternInterval = 8f;
                l.patternClearance = 1.5f;
                l.coherenceAtFar = 0.25f;
                l.coherenceAtNear = 0.95f;
                l.clarityExponent = 1.5f;
                l.targets = Targets(("orion", 1), ("cygnus", 1), ("leo", 1));
                l.decoyChance = 0.2f;
                l.decoyShapes = new List<string> { "crux" };
            });
            var s3 = Ensure<SkyLevelAsset>(LevelDir + "/S03_ZodiacDrift.asset", rebuild, l =>
            {
                l.id = "s03";
                l.displayName = "Zodiac Drift";
                l.mode = LevelMode.Stars;
                l.theme = space;
                l.seed = 403;
                l.flightSpeed = 5f;
                l.plainInterval = 1f;
                l.maxClouds = 40;
                l.patternInterval = 8.5f;
                l.patternClearance = 1.4f;
                l.coherenceAtFar = 0.2f;
                l.coherenceAtNear = 0.9f;
                l.clarityExponent = 1.7f;
                l.targets = Targets(("scorpius", 1), ("gemini", 1), ("lyra", 1), ("fox", 1));
                l.decoyChance = 0.3f;
                l.decoyShapes = new List<string> { "crux", "cassiopeia" };
            });

            SkyLevelAsset FractalLevel(string file, string id, string name, SkyThemeAsset theme, int seed, float speed, float interval,
                float cohFar, float cohNear, float exp, (string, int)[] targets, float decoy, string[] decoys)
            {
                return Ensure<SkyLevelAsset>(LevelDir + "/" + file + ".asset", rebuild, l =>
                {
                    l.id = id;
                    l.displayName = name;
                    l.mode = LevelMode.Fractals;
                    l.theme = theme;
                    l.seed = seed;
                    l.flightSpeed = speed;
                    l.plainInterval = 6f;
                    l.maxClouds = 20;
                    l.patternInterval = interval;
                    l.patternClearance = 0.5f;
                    l.maxActivePatterns = 3;
                    l.spreadX = 18f;
                    l.spreadY = 30f;
                    l.coherenceAtFar = cohFar;
                    l.coherenceAtNear = cohNear;
                    l.clarityExponent = exp;
                    l.targets = Targets(targets);
                    l.decoyChance = decoy;
                    l.decoyShapes = new List<string>(decoys);
                });
            }
            var f1 = FractalLevel("F01_GentleBloom", "f01", "Gentle Bloom", driftTheme, 501, 5f, 7f, 0.3f, 1f, 1.2f,
                new[] { ("spiral_bloom", 1), ("frost_lattice", 1) }, 0f, new string[0]);
            var f2 = FractalLevel("F02_TurningWheel", "f02", "Turning Wheel", pulseTheme, 502, 6f, 7f, 0.25f, 0.95f, 1.4f,
                new[] { ("ember_mandala", 1), ("jade_weave", 1), ("aurora_fan", 1) }, 0.2f, new[] { "violet_gate" });
            var f3 = FractalLevel("F03_InfiniteGarden", "f03", "Infinite Garden", pulseTheme, 503, 6.5f, 7.5f, 0.2f, 0.9f, 1.6f,
                new[] { ("solar_rose", 1), ("tide_glass", 1), ("night_orchid", 1), ("spiral_bloom", 1) }, 0.3f, new[] { "violet_gate", "frost_lattice" });

            var pipeAquarium = Ensure<PipeThemeAsset>(ThemeDir + "/PipeAquarium.asset", rebuild, ConfigureAquarium);
            var pipeSpace = Ensure<PipeThemeAsset>(ThemeDir + "/PipeSpace.asset", rebuild, ConfigureSpace);
            var p1 = Ensure<SkyLevelAsset>(LevelDir + "/P01_DeepDive.asset", rebuild, l =>
            {
                l.id = "p01"; l.displayName = "Deep Dive"; l.mode = LevelMode.Pipe; l.pipeTheme = pipeAquarium; l.seed = 0;
            });
            var p2 = Ensure<SkyLevelAsset>(LevelDir + "/P02_StarTunnel.asset", rebuild, l =>
            {
                l.id = "p02"; l.displayName = "Star Tunnel"; l.mode = LevelMode.Pipe; l.pipeTheme = pipeSpace; l.seed = 0;
            });

            var pcbCircuit = Ensure<PcbThemeAsset>(ThemeDir + "/PcbCircuit.asset", rebuild, ConfigurePcbCircuit);
            var pcbGold = Ensure<PcbThemeAsset>(ThemeDir + "/PcbGold.asset", rebuild, ConfigurePcbGold);
            var p3 = Ensure<SkyLevelAsset>(LevelDir + "/P03_CircuitDive.asset", rebuild, l =>
            {
                l.id = "p03"; l.displayName = "Circuit Dive"; l.mode = LevelMode.Pcb; l.pcbTheme = pcbCircuit; l.seed = 0;
            });
            var p4 = Ensure<SkyLevelAsset>(LevelDir + "/P04_GoldBoard.asset", rebuild, l =>
            {
                l.id = "p04"; l.displayName = "Gold Board"; l.mode = LevelMode.Pcb; l.pcbTheme = pcbGold; l.seed = 0;
            });

            Ensure<SkyLevelPack>(PackPath, rebuild, p =>
            {
                p.shapes = shapes;
                p.constellations = constellations;
                p.fractals = fractals;
                p.unlockAll = true;
                p.levels = new List<SkyLevelAsset> { l1, l2, l3, s1, s2, s3, f1, f2, f3, p1, p2, p3, p4 };
            });
        }

        static PipeThemeAsset.Species Sp(string name, PipeShapeKind shape, Color body, Color accent) =>
            new PipeThemeAsset.Species { displayName = name, shape = shape, body = body, accent = accent };

        static PipeThemeAsset.Prop Pr(PipeShapeKind shape, Color body, Color accent, float min, float max) =>
            new PipeThemeAsset.Prop { shape = shape, body = body, accent = accent, sizeRange = new Vector2(min, max) };

        static PcbThemeAsset.Species PcbSp(string name, Game.Core.Pcb.PcbPartKind kind, Color body, Color accent) =>
            new PcbThemeAsset.Species { displayName = name, kind = kind, body = body, accent = accent };

        static void ConfigurePcbCircuit(PcbThemeAsset t)
        {
            t.id = "pcb_circuit";
            t.displayName = "Circuit Dive";
            t.background = new Color(0.01f, 0.03f, 0.03f);
            t.solderMask = new Color(0.03f, 0.14f, 0.09f);
            t.copper = new Color(0.9f, 0.52f, 0.25f);
            t.dataGlow = new Color(0.2f, 1.6f, 2.2f);
            t.settings = new Game.Core.Pcb.PcbSettings();
            t.species = new List<PcbThemeAsset.Species>
            {
                PcbSp("Red LED", Game.Core.Pcb.PcbPartKind.Led, new Color(1f, 0.12f, 0.12f), new Color(1f, 0.8f, 0.7f)),
                PcbSp("Green LED", Game.Core.Pcb.PcbPartKind.Led, new Color(0.15f, 1f, 0.35f), new Color(0.8f, 1f, 0.85f)),
                PcbSp("Blue Capacitor", Game.Core.Pcb.PcbPartKind.Capacitor, new Color(0.15f, 0.4f, 1f), new Color(0.85f, 0.9f, 1f)),
                PcbSp("Gold Chip", Game.Core.Pcb.PcbPartKind.Chip, new Color(0.95f, 0.75f, 0.2f), new Color(1f, 0.95f, 0.7f)),
                PcbSp("Orange Fuse", Game.Core.Pcb.PcbPartKind.Fuse, new Color(1f, 0.55f, 0.1f), new Color(0.9f, 0.9f, 0.95f)),
                PcbSp("Purple Crystal", Game.Core.Pcb.PcbPartKind.Crystal, new Color(0.7f, 0.35f, 1f), new Color(1f, 0.85f, 1f)),
            };
        }

        static void ConfigurePcbGold(PcbThemeAsset t)
        {
            t.id = "pcb_gold";
            t.displayName = "Gold Board";
            t.background = new Color(0.03f, 0.02f, 0.05f);
            t.solderMask = new Color(0.07f, 0.04f, 0.12f);
            t.copper = new Color(1f, 0.75f, 0.3f);
            t.dataGlow = new Color(2.2f, 0.7f, 1.8f);
            t.settings = new Game.Core.Pcb.PcbSettings { BaseSpeed = 6f, MaxSpeed = 15f };
            t.species = new List<PcbThemeAsset.Species>
            {
                PcbSp("Cyan Transistor", Game.Core.Pcb.PcbPartKind.Transistor, new Color(0.1f, 0.9f, 1f), new Color(0.8f, 1f, 1f)),
                PcbSp("Pink Resistor", Game.Core.Pcb.PcbPartKind.Resistor, new Color(1f, 0.4f, 0.7f), new Color(1f, 0.9f, 0.3f)),
                PcbSp("Lime Chip", Game.Core.Pcb.PcbPartKind.Chip, new Color(0.6f, 1f, 0.2f), new Color(1f, 1f, 0.8f)),
                PcbSp("Yellow LED", Game.Core.Pcb.PcbPartKind.Led, new Color(1f, 0.9f, 0.1f), new Color(1f, 1f, 0.8f)),
                PcbSp("Red Capacitor", Game.Core.Pcb.PcbPartKind.Capacitor, new Color(1f, 0.2f, 0.2f), new Color(1f, 0.85f, 0.85f)),
                PcbSp("White Fuse", Game.Core.Pcb.PcbPartKind.Fuse, new Color(0.95f, 0.95f, 1f), new Color(1f, 0.6f, 0.2f)),
                PcbSp("Teal Crystal", Game.Core.Pcb.PcbPartKind.Crystal, new Color(0.1f, 0.8f, 0.7f), new Color(0.9f, 1f, 1f)),
            };
        }

        static void ConfigureAquarium(PipeThemeAsset t)
        {
            t.id = "aquarium";
            t.fadeStart = 20f; t.fadeEnd = 95f; t.pipeBaseAlpha = 0.03f; t.pipeRimAlpha = 0.24f; t.pipeBandAlpha = 0.05f; t.pipeSides = 24;
            t.displayName = "Aquarium";
            t.background = new Color(0.02f, 0.15f, 0.25f);
            t.pipeTint = new Color(0.93f, 0.98f, 1f);
            t.pipeRim = new Color(1f, 1f, 1f);
            t.pipeBand = new Color(1f, 1f, 1f);
            t.settings = new Game.Core.Pipe.PipeSettings();
            t.species = new List<PipeThemeAsset.Species>
            {
                Sp("Orange Fish", PipeShapeKind.Fish, new Color(1f, 0.5f, 0.12f), new Color(1f, 0.85f, 0.3f)),
                Sp("Blue Fish", PipeShapeKind.Fish, new Color(0.2f, 0.5f, 1f), new Color(0.6f, 0.9f, 1f)),
                Sp("Green Puffer", PipeShapeKind.Puffer, new Color(0.45f, 0.85f, 0.3f), new Color(0.95f, 0.95f, 0.5f)),
                Sp("Pink Jelly", PipeShapeKind.Jelly, new Color(1f, 0.5f, 0.75f), new Color(1f, 0.8f, 0.9f)),
                Sp("Yellow Starfish", PipeShapeKind.Starfish, new Color(1f, 0.85f, 0.2f), new Color(1f, 0.55f, 0.2f)),
                Sp("Purple Fish", PipeShapeKind.Fish, new Color(0.65f, 0.35f, 0.95f), new Color(1f, 0.6f, 0.95f)),
            };
            t.props = new List<PipeThemeAsset.Prop>
            {
                Pr(PipeShapeKind.Kelp, new Color(0.08f, 0.5f, 0.3f), new Color(0.25f, 0.75f, 0.4f), 3f, 7f),
                Pr(PipeShapeKind.Kelp, new Color(0.1f, 0.4f, 0.45f), new Color(0.3f, 0.7f, 0.65f), 2.5f, 5f),
                Pr(PipeShapeKind.Rock, new Color(0.18f, 0.25f, 0.32f), new Color(0.3f, 0.4f, 0.45f), 2.5f, 6f),
            };
        }

        static void ConfigureSpace(PipeThemeAsset t)
        {
            t.id = "space";
            t.fadeStart = 25f; t.fadeEnd = 110f; t.pipeBaseAlpha = 0.03f; t.pipeRimAlpha = 0.24f; t.pipeBandAlpha = 0.05f; t.pipeSides = 24;
            t.displayName = "Star Tunnel";
            t.background = new Color(0.03f, 0.02f, 0.1f);
            t.pipeTint = new Color(0.95f, 0.94f, 1f);
            t.pipeRim = new Color(1f, 1f, 1f);
            t.pipeBand = new Color(1f, 1f, 1f);
            t.settings = new Game.Core.Pipe.PipeSettings();
            t.species = new List<PipeThemeAsset.Species>
            {
                Sp("Red Planet", PipeShapeKind.Planet, new Color(0.9f, 0.3f, 0.25f), new Color(1f, 0.7f, 0.5f)),
                Sp("Blue Planet", PipeShapeKind.Planet, new Color(0.25f, 0.5f, 1f), new Color(0.7f, 0.9f, 1f)),
                Sp("Grey Asteroid", PipeShapeKind.Asteroid, new Color(0.55f, 0.55f, 0.6f), new Color(0.35f, 0.35f, 0.4f)),
                Sp("Gold Sparkle", PipeShapeKind.Sparkle, new Color(1f, 0.85f, 0.25f), new Color(1f, 1f, 0.8f)),
                Sp("Green Rocket", PipeShapeKind.Rocket, new Color(0.3f, 0.85f, 0.45f), new Color(1f, 0.6f, 0.2f)),
                Sp("Pink Rocket", PipeShapeKind.Rocket, new Color(1f, 0.45f, 0.75f), new Color(1f, 0.9f, 0.3f)),
            };
            t.props = new List<PipeThemeAsset.Prop>
            {
                Pr(PipeShapeKind.Crystal, new Color(0.45f, 0.3f, 0.85f), new Color(0.7f, 0.9f, 1f), 3f, 7f),
                Pr(PipeShapeKind.Rock, new Color(0.15f, 0.12f, 0.28f), new Color(0.3f, 0.25f, 0.45f), 3f, 7f),
            };
            t.bubbleDensity = 5f;
        }

        static List<SkyLevelAsset.Target> Targets(params (string id, int count)[] t)
        {
            var list = new List<SkyLevelAsset.Target>();
            foreach (var (id, count) in t) list.Add(new SkyLevelAsset.Target { shapeId = id, count = count });
            return list;
        }

        static T Ensure<T>(string path, bool reapply, System.Action<T> init) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null)
            {
                if (reapply)
                {
                    init(a);
                    EditorUtility.SetDirty(a);
                }
                return a;
            }
            a = ScriptableObject.CreateInstance<T>();
            init(a);
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        // ---- UI prefabs -------------------------------------------------------------------------

        static T EnsurePrefab<T>(string path, System.Func<GameObject> build, bool rebuild) where T : Component
        {
            if (!rebuild)
            {
                var existing = AssetDatabase.LoadAssetAtPath<T>(path);
                if (existing != null) return existing;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var go = build();
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab.GetComponent<T>();
        }

        static GameObject BuildHome()
        {
            var root = FullScreen("HomeScreen");
            var view = root.AddComponent<HomeScreen>();

            var column = Rect("Column", root.transform);
            Stretch(column, 60f, 60f, 260f, 180f);

            var title = Label(column, "Title", "Hidden Cloud", 104, FontStyle.Bold, Color.white);
            Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(900f, 140f));
            Shadow(title.gameObject);
            var tag = Label(column, "Tagline", "drift, breathe, and find the shapes in the clouds", 36, FontStyle.Italic,
                new Color(1f, 1f, 1f, 0.85f));
            Anchor(tag.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -180f), new Vector2(900f, 60f));
            Shadow(tag.gameObject);

            var list = Rect("Levels", column);
            list.anchorMin = new Vector2(0.5f, 0f);
            list.anchorMax = new Vector2(0.5f, 0f);
            list.pivot = new Vector2(0.5f, 0f);
            list.anchoredPosition = new Vector2(0f, 40f);
            list.sizeDelta = new Vector2(860f, 760f);
            var vlg = list.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 28f;
            vlg.childAlignment = TextAnchor.LowerCenter;
            vlg.childControlHeight = true;
            vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false;

            var btn = Button(list, "LevelTemplate", Panel, out var defaultLabel);
            Object.DestroyImmediate(defaultLabel.gameObject);
            btn.gameObject.AddComponent<LayoutElement>().preferredHeight = 170f;
            var name = Label(btn.transform, "Name", "1. Level", 48, FontStyle.Bold, Ink);
            name.alignment = TextAnchor.MiddleLeft;
            Stretch(name.rectTransform, 48f, 48f, 26f, 70f);
            var sub = Label(btn.transform, "Sub", "Theme", 32, FontStyle.Normal, new Color(Ink.r, Ink.g, Ink.b, 0.7f));
            sub.alignment = TextAnchor.MiddleLeft;
            Stretch(sub.rectTransform, 48f, 48f, 92f, 22f);

            Wire(view, ("_list", list), ("_levelTemplate", btn));
            return root;
        }

        static GameObject BuildPause()
        {
            var root = FullScreen("PausePopup");
            var view = root.AddComponent<PausePopup>();
            var panel = PopupPanel(root.transform, new Vector2(820f, 640f));
            var title = Label(panel, "Title", "Paused", 72, FontStyle.Bold, Ink);
            Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(700f, 100f));
            var hint = Label(panel, "Hint", "Take a breath. The clouds will wait.", 34, FontStyle.Italic,
                new Color(Ink.r, Ink.g, Ink.b, 0.7f));
            Anchor(hint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(700f, 60f));
            var resume = Button(panel, "Resume", Accent, out var rl);
            rl.text = "RESUME";
            Anchor((RectTransform)resume.transform, new Vector2(0.5f, 0f), new Vector2(0f, 230f), new Vector2(560f, 130f));
            var home = Button(panel, "Home", new Color(0.88f, 0.9f, 0.96f), out var hl);
            hl.text = "HOME";
            Anchor((RectTransform)home.transform, new Vector2(0.5f, 0f), new Vector2(0f, 80f), new Vector2(560f, 110f));
            Wire(view, ("_resume", resume), ("_home", home));
            return root;
        }

        static GameObject BuildComplete()
        {
            var root = FullScreen("LevelCompletePopup");
            var view = root.AddComponent<LevelCompletePopup>();
            var panel = PopupPanel(root.transform, new Vector2(860f, 820f));
            var head = Label(panel, "Head", "Sky cleared", 40, FontStyle.Italic, new Color(Ink.r, Ink.g, Ink.b, 0.7f));
            Anchor(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(760f, 60f));
            var title = Label(panel, "Title", "Level", 64, FontStyle.Bold, Ink);
            Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(760f, 90f));
            var score = Label(panel, "Score", "0", 120, FontStyle.Bold, Accent);
            Anchor(score.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -270f), new Vector2(760f, 150f));
            var best = Label(panel, "Best", "Best 0", 38, FontStyle.Normal, Ink);
            Anchor(best.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -400f), new Vector2(760f, 60f));
            var next = Button(panel, "Next", Accent, out var nl);
            nl.text = "NEXT SKY";
            Anchor((RectTransform)next.transform, new Vector2(0.5f, 0f), new Vector2(0f, 220f), new Vector2(600f, 130f));
            var home = Button(panel, "Home", new Color(0.88f, 0.9f, 0.96f), out var hl);
            hl.text = "HOME";
            Anchor((RectTransform)home.transform, new Vector2(0.5f, 0f), new Vector2(0f, 75f), new Vector2(600f, 110f));
            Wire(view, ("_title", title), ("_score", score), ("_best", best), ("_next", next), ("_nextLabel", nl), ("_home", home));
            return root;
        }

        // ---- scenes -----------------------------------------------------------------------------

        static void BuildBootScene()
        {
            Directory.CreateDirectory(SceneDir);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.18f, 0.42f, 0.86f);
            new GameObject("Boot", typeof(SkyBoot));
            EditorSceneManager.SaveScene(scene, BootScene);
        }

        static void BuildSkyScene()
        {
            Directory.CreateDirectory(SceneDir);
            AssetDatabase.SaveAssets();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // NewScene unloads unused assets, so load references fresh from disk afterwards.
            var pack = AssetDatabase.LoadAssetAtPath<SkyLevelPack>(PackPath);
            var cloudMat = AssetDatabase.LoadAssetAtPath<Material>(CloudMatPath);
            var wispMat = AssetDatabase.LoadAssetAtPath<Material>(WispMatPath);
            var starMat = AssetDatabase.LoadAssetAtPath<Material>(StarMatPath2);
            var planetMat = AssetDatabase.LoadAssetAtPath<Material>(PlanetMatPath);
            var lineMat = AssetDatabase.LoadAssetAtPath<Material>(LineMatPath);
            var galaxyA = AssetDatabase.LoadAssetAtPath<Material>(GalaxyAMatPath);
            var galaxyB = AssetDatabase.LoadAssetAtPath<Material>(GalaxyBMatPath);
            var constellations = AssetDatabase.LoadAssetAtPath<ConstellationCatalog>(ConstellationsPath);
            var fractalMat = AssetDatabase.LoadAssetAtPath<Material>(FractalMatPath);
            var fractalCatalog = AssetDatabase.LoadAssetAtPath<FractalMotifCatalog>(FractalsPath);
            var backdropMat = AssetDatabase.LoadAssetAtPath<Material>(BackdropMatPath);
            var raysMat = AssetDatabase.LoadAssetAtPath<Material>(RaysMatPath);
            var rainbowMat = AssetDatabase.LoadAssetAtPath<Material>(RainbowMatPath);
            var starGlowMat = AssetDatabase.LoadAssetAtPath<Material>(StarMatPath);
            var volume = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
            var home = AssetDatabase.LoadAssetAtPath<HomeScreen>(PrefabDir + "/HomeScreen.prefab");
            var pause = AssetDatabase.LoadAssetAtPath<PausePopup>(PrefabDir + "/PausePopup.prefab");
            var complete = AssetDatabase.LoadAssetAtPath<LevelCompletePopup>(PrefabDir + "/LevelCompletePopup.prefab");

            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            cam.tag = "MainCamera";
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 1100f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.allowHDR = true;
            cam.transform.position = Vector3.zero;
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.None;

            var post = new GameObject("SkyPost", typeof(Volume)).GetComponent<Volume>();
            post.isGlobal = true;
            post.sharedProfile = volume;

            var world = new GameObject("SkyWorld");
            var clouds = new GameObject("Clouds", typeof(CloudQuadRenderer)).GetComponent<CloudQuadRenderer>();
            clouds.transform.SetParent(world.transform, false);
            Wire(clouds, ("_cloudMaterial", cloudMat));
            var starField = new GameObject("StarField", typeof(StarFieldRenderer)).GetComponent<StarFieldRenderer>();
            starField.transform.SetParent(world.transform, false);
            Wire(starField, ("_starMaterial", starMat), ("_lineMaterial", lineMat), ("_catalog", constellations));
            starField.gameObject.SetActive(false);
            var fractalField = new GameObject("FractalField", typeof(FractalRenderer)).GetComponent<FractalRenderer>();
            fractalField.transform.SetParent(world.transform, false);
            Wire(fractalField, ("_material", fractalMat), ("_catalog", fractalCatalog));
            fractalField.gameObject.SetActive(false);
            var wisps = new GameObject("Wisps", typeof(WispField)).GetComponent<WispField>();
            wisps.transform.SetParent(world.transform, false);
            Wire(wisps, ("_material", wispMat));
            var backdrop = new GameObject("Backdrop", typeof(SkyBackdrop)).GetComponent<SkyBackdrop>();
            backdrop.transform.SetParent(world.transform, false);
            Wire(backdrop, ("_backdropMaterial", backdropMat), ("_starMaterial", starGlowMat),
                ("_raysMaterial", raysMat), ("_rainbowMaterial", rainbowMat), ("_planetMaterial", planetMat));
            var bso = new SerializedObject(backdrop);
            var gal = bso.FindProperty("_galaxyMaterials");
            gal.arraySize = 2;
            gal.GetArrayElementAtIndex(0).objectReferenceValue = galaxyA;
            gal.GetArrayElementAtIndex(1).objectReferenceValue = galaxyB;
            bso.ApplyModifiedPropertiesWithoutUndo();

            var pipeCtl = new GameObject("PipeDive", typeof(PipeDiveController)).GetComponent<PipeDiveController>();
            Wire(pipeCtl, ("_camera", cam),
                ("_pipeMaterial", AssetDatabase.LoadAssetAtPath<Material>(PipeGlassMatPath)),
                ("_creatureMaterial", AssetDatabase.LoadAssetAtPath<Material>(PipeCreatureMatPath)));

            var pcbCtl = new GameObject("PcbDive", typeof(PcbDiveController)).GetComponent<PcbDiveController>();
            Wire(pcbCtl, ("_camera", cam),
                ("_boardMaterial", AssetDatabase.LoadAssetAtPath<Material>(PcbBoardMatPath)),
                ("_partsMaterial", AssetDatabase.LoadAssetAtPath<Material>(PcbPartsMatPath)),
                ("_postProfile", AssetDatabase.LoadAssetAtPath<VolumeProfile>(PcbVolumePath)));

            var hud = BuildHud();
            var sfx = new GameObject("Sfx", typeof(AudioSource)).GetComponent<AudioSource>();
            sfx.playOnAwake = false;

            var director = new GameObject("SkyDirector", typeof(SkyDirector)).GetComponent<SkyDirector>();
            Wire(director,
                ("_pack", pack), ("_camera", cam), ("_cloudRenderer", clouds), ("_starRenderer", starField), ("_fractalRenderer", fractalField), ("_fractalMaterial", fractalMat), ("_backdrop", backdrop),
                ("_wisps", wisps), ("_hud", hud), ("_pipe", pipeCtl), ("_pcb", pcbCtl), ("_sfx", sfx),
                ("_homePrefab", home), ("_pausePrefab", pause), ("_completePrefab", complete));

            EditorSceneManager.SaveScene(scene, SkyScene);
        }

        static SkyHud BuildHud()
        {
            var go = new GameObject("SkyHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster), typeof(CanvasGroup), typeof(SkyHud));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0f;

            var floatLayer = Rect("Floats", go.transform);
            Stretch(floatLayer, 0f, 0f, 0f, 0f);
            var floatTemplate = Label(floatLayer, "FloatTemplate", "+100", 56, FontStyle.Bold, Color.white);
            floatTemplate.rectTransform.sizeDelta = new Vector2(700f, 90f);
            Shadow(floatTemplate.gameObject);

            var safe = Rect("SafeArea", go.transform);
            Stretch(safe, 0f, 0f, 0f, 0f);
            safe.gameObject.AddComponent<SafeAreaFitter>();

            var pause = Button(safe, "Pause", Glass, out var pl);
            Object.DestroyImmediate(pl.gameObject);
            Anchor((RectTransform)pause.transform, new Vector2(0f, 1f), new Vector2(90f, -90f), new Vector2(120f, 120f));
            var pauseIcon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            pauseIcon.transform.SetParent(pause.transform, false);
            pauseIcon.sprite = Nixin.Icons.NixinIcons.Load(Nixin.Icons.NixinIcons.Pause);
            pauseIcon.raycastTarget = false;
            Stretch(pauseIcon.rectTransform, 30f, 30f, 30f, 30f);

            var level = Label(safe, "LevelName", "Level", 38, FontStyle.Italic, new Color(1f, 1f, 1f, 0.9f));
            Anchor(level.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(620f, 60f));
            Shadow(level.gameObject);
            var score = Label(safe, "Score", "0", 84, FontStyle.Bold, Color.white);
            Anchor(score.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(620f, 110f));
            Shadow(score.gameObject);

            // Experimental: how blended the target shapes are with the clouds.
            var blendLabel = Label(safe, "BlendLabel", "blend", 28, FontStyle.Italic, new Color(1f, 1f, 1f, 0.85f));
            blendLabel.alignment = TextAnchor.MiddleRight;
            Anchor(blendLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(-250f, -225f), new Vector2(120f, 40f));
            Shadow(blendLabel.gameObject);
            var blend = BuildSlider(safe, "Blend");
            Anchor((RectTransform)blend.transform, new Vector2(0.5f, 1f), new Vector2(50f, -225f), new Vector2(440f, 40f));

            var column = Rect("Targets", safe);
            column.anchorMin = column.anchorMax = new Vector2(1f, 0.5f);
            column.pivot = new Vector2(1f, 0.5f);
            column.anchoredPosition = new Vector2(-24f, 0f);
            column.sizeDelta = new Vector2(170f, 1000f);
            var colBg = column.gameObject.AddComponent<Image>();
            colBg.color = Glass;
            colBg.raycastTarget = true;
            var vlg = column.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(15, 15, 20, 20);
            vlg.spacing = 16f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandHeight = false;
            var fitter = column.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var row = new GameObject("RowTemplate", typeof(RectTransform), typeof(Image), typeof(SkyTargetRow));
            row.transform.SetParent(column, false);
            row.AddComponent<LayoutElement>().preferredHeight = 150f;
            var rowBg = row.GetComponent<Image>();
            rowBg.color = new Color(1f, 1f, 1f, 0.16f);
            rowBg.raycastTarget = false;
            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            icon.transform.SetParent(row.transform, false);
            icon.raycastTarget = false;
            icon.preserveAspect = true;
            Stretch(icon.rectTransform, 14f, 14f, 10f, 26f);
            var count = Label(row.transform, "Count", "", 34, FontStyle.Bold, Color.white);
            Anchor(count.rectTransform, new Vector2(1f, 0f), new Vector2(-30f, 22f), new Vector2(70f, 44f));
            Shadow(count.gameObject);
            var check = new GameObject("Check", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            check.transform.SetParent(row.transform, false);
            check.sprite = Nixin.Icons.NixinIcons.Load(Nixin.Icons.NixinIcons.Check);
            check.color = new Color(0.55f, 1f, 0.6f);
            check.raycastTarget = false;
            Anchor(check.rectTransform, new Vector2(1f, 1f), new Vector2(-28f, -28f), new Vector2(52f, 52f));
            var rowName = Label(row.transform, "Name", "", 20, FontStyle.Normal, new Color(1f, 1f, 1f, 0.9f));
            rowName.horizontalOverflow = HorizontalWrapMode.Wrap;
            Anchor(rowName.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(150f, 30f));
            Shadow(rowName.gameObject);
            rowName.gameObject.SetActive(false);
            Wire(row.GetComponent<SkyTargetRow>(), ("_background", rowBg), ("_icon", icon), ("_count", count), ("_check", check), ("_name", rowName));

            var hud = go.GetComponent<SkyHud>();
            Wire(hud,
                ("_group", go.GetComponent<CanvasGroup>()), ("_score", score), ("_levelName", level),
                ("_pause", pause), ("_blend", blend), ("_targetColumn", column), ("_rowTemplate", row.GetComponent<SkyTargetRow>()),
                ("_floatLayer", floatLayer), ("_floatTemplate", floatTemplate));
            return hud;
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.productName = "Hidden Cloud";
            PlayerSettings.companyName = "Nixin Studio";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.nixin.hiddencloud");
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, "com.nixin.hiddencloud");
        }

        // ---- tiny UI kit (editor-only baking) ---------------------------------------------------

        static Font _font;
        static Font LegacyFont => _font != null ? _font : _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        static GameObject FullScreen(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            Stretch((RectTransform)go.transform, 0f, 0f, 0f, 0f);
            return go;
        }

        static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static Transform PopupPanel(Transform parent, Vector2 size)
        {
            var img = new GameObject("Panel", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(parent, false);
            img.color = Panel;
            Anchor(img.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            return img.transform;
        }

        static Text Label(Transform parent, string name, string text, int size, FontStyle style, Color color)
        {
            var t = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(parent, false);
            t.font = LegacyFont;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static Button Button(Transform parent, string name, Color color, out Text label)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            label = Label(go.transform, "Label", name.ToUpperInvariant(), 44, FontStyle.Bold, Ink);
            Stretch(label.rectTransform, 0f, 0f, 0f, 0f);
            return go.GetComponent<Button>();
        }

        static Slider BuildSlider(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Slider));
            go.transform.SetParent(parent, false);
            var bg = new GameObject("Background", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            bg.transform.SetParent(go.transform, false);
            bg.color = Glass;
            Stretch(bg.rectTransform, 0f, 0f, 12f, 12f);
            var fillArea = Rect("Fill Area", go.transform);
            Stretch(fillArea, 10f, 10f, 12f, 12f);
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            fill.transform.SetParent(fillArea, false);
            fill.color = new Color(1f, 1f, 1f, 0.7f);
            Stretch(fill.rectTransform, 0f, 0f, 0f, 0f);
            var handleArea = Rect("Handle Slide Area", go.transform);
            Stretch(handleArea, 10f, 10f, 0f, 0f);
            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            handle.transform.SetParent(handleArea, false);
            handle.color = Color.white;
            handle.rectTransform.sizeDelta = new Vector2(40f, 0f);
            Stretch(handle.rectTransform, 0f, 0f, 0f, 0f);
            handle.rectTransform.sizeDelta = new Vector2(40f, 0f);
            var slider = go.GetComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0f;
            return slider;
        }

        static void Shadow(GameObject go)
        {
            var s = go.AddComponent<Shadow>();
            s.effectColor = new Color(0f, 0f, 0.1f, 0.35f);
            s.effectDistance = new Vector2(2f, -3f);
        }

        static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        /// <summary>Stretch to parent with insets (left, right, top, bottom).</summary>
        static void Stretch(RectTransform rt, float left, float right, float top, float bottom)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        static void Wire(Object target, params (string field, Object value)[] refs)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in refs)
            {
                var p = so.FindProperty(field);
                if (p == null) Debug.LogError($"[HiddenCloud] {target.GetType().Name} has no field {field}");
                else p.objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
