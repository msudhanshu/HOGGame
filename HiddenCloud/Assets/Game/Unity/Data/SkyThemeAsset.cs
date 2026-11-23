using Game.Core.Sky;
using UnityEngine;

namespace Game.Unity
{
    /// <summary>Look of a sky: gradient, nebula, stars, sun with god rays, rainbow, cloud colours. Rules never read this.</summary>
    [CreateAssetMenu(menuName = "HiddenCloud/Sky Theme", fileName = "SkyTheme")]
    public sealed class SkyThemeAsset : ScriptableObject
    {
        public ThemeId id = ThemeId.Day;
        public string displayName = "Day Sky";

        [Header("Backdrop gradient")]
        public Color skyTop = new Color(0.33f, 0.58f, 0.93f);
        public Color skyHorizon = new Color(0.78f, 0.88f, 0.98f);

        [Header("Nebula (0 = plain gradient)")]
        [Range(0f, 1f)] public float nebulaStrength;
        public Color nebulaA = new Color(0.55f, 0.2f, 0.8f);
        public Color nebulaB = new Color(0.1f, 0.55f, 0.8f);
        public Color nebulaC = new Color(1f, 0.5f, 0.35f);
        [Min(0.1f)] public float nebulaScale = 1.3f;
        [Range(0f, 1f)] public float fineStars;

        [Header("Star field (Stars mode)")]
        [Min(0)] public int streamStarCount = 1600;
        [Min(0.1f)] public float streamStarSize = 1f;
        [Range(0, 3)] public int planetCount;
        public Color planetA = new Color(0.85f, 0.6f, 0.4f);
        public Color planetB = new Color(0.45f, 0.3f, 0.25f);
        public Color planetAtmosphere = new Color(0.6f, 0.75f, 1f);
        [Range(0, 3)] public int galaxyCount;

        [Header("Fractal field (Fractals mode)")]
        [Tooltip("Catalog ids of the muted looks the background keeps morphing between.")]
        public System.Collections.Generic.List<string> fractalBackgrounds = new System.Collections.Generic.List<string>();
        [Min(2f)] public float fractalMorphSeconds = 18f;
        [Min(0f)] public float fractalZoomSpeed = 0.12f;
        [Range(0f, 2f)] public float fractalGlow = 1f;

        [Header("Bright stars")]
        [Min(0)] public int starCount;
        public Color starColor = Color.white;
        [Min(0f)] public float starSize = 0.9f;

        [Header("Sun")]
        [Range(0f, 2f)] public float sunStrength = 1f;
        public Color sunColor = new Color(1f, 0.9f, 0.7f);
        [Tooltip("World direction toward the sun; the camera looks down +Z.")]
        public Vector3 sunDirection = new Vector3(0.45f, 0.55f, 1f);
        [Range(0f, 3f)] public float rayStrength = 1f;

        [Header("Rainbow")]
        [Range(0f, 1f)] public float rainbowAlpha;

        [Header("Clouds")]
        public Color cloudTint = Color.white;
        public Color cloudShade = new Color(0.62f, 0.68f, 0.82f);
        [Range(0f, 1f)] public float cloudAlpha = 0.92f;
        [Tooltip("Volume density: 0.4 thin wisps … 1.5 thick cumulus.")]
        [Range(0.2f, 2f)] public float cloudDensity = 0.9f;
        [Tooltip("How strongly sunlight scatters through the cloud (glow when the sun is behind it).")]
        [Range(0f, 3f)] public float cloudScatter = 1f;
        [Tooltip("Alpha of the sparse wisps streaming past the camera; 0 disables them.")]
        [Range(0f, 0.6f)] public float wispAlpha = 0.15f;
        public Color foundGlow = new Color(1f, 0.86f, 0.45f);

        [Header("UI")]
        public Color accent = new Color(1f, 0.78f, 0.3f);

        public bool HasSun => sunStrength > 0.001f;
    }
}
