using Nixin.Boot;
using UnityEngine;

namespace Game.Unity
{
    /// <summary>Boot scene entry: shared Nixin loading screen, then the sky.</summary>
    public sealed class SkyBoot : MonoBehaviour
    {
        public const string SkyScene = "Sky";

        void Start() => GameBoot.ToScene(SkyScene, null, "Hidden Cloud");
    }
}
