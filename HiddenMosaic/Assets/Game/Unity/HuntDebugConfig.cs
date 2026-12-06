using Nixin.Game.Core;
using UnityEngine;

namespace Game.Unity
{
    /// <summary>HiddenMosaic debug flags. Lives in the shared DebugConfig asset (Resources/DebugConfig.asset).
    /// Every flag reads as off in release builds (see DebugConfig.Get).</summary>
    [CreateAssetMenu(fileName = DebugConfig.AssetName, menuName = "Hidden Mosaic/Debug Config")]
    public sealed class HuntDebugConfig : DebugConfig
    {
        [Header("Play costs")]
        [Tooltip("Level play costs nothing: no photo-hunt fee, no continue cost, hints used free (stock is not spent).")]
        [SerializeField] bool freePlay;

        [Header("Home screen")]
        [Tooltip("Show the Drift and Circuit trial-mode buttons on the home screen.")]
        [SerializeField] bool showTrialModes;

        /// <summary>True when the trial-mode (Drift / Circuit) home buttons should show. Read through this property only.</summary>
        public static bool ShowTrialModes => Get<HuntDebugConfig>()?.showTrialModes ?? false;

        /// <summary>True when level play should be free. Read through this property only.</summary>
        public static bool FreePlay => Get<HuntDebugConfig>()?.freePlay ?? false;
    }
}
