using Game.Core.Sky;
using UnityEngine;

namespace Game.Unity
{
    /// <summary>What a cloud renderer gets to know about the flight.</summary>
    public sealed class CloudRenderContext
    {
        public Camera Camera;
        public ShapeSilhouettes Shapes;
        public SkyThemeAsset Theme;
        public float FarDepth;
        public float NearDepth;
    }

    /// <summary>
    /// Draws the Core cloud field. The director calls Spawn/Despawn from field events and Sync every
    /// frame with the Core's coherence (0 loose blob, 1 exact shape). Swap the implementation to change
    /// how clouds look; rules and input stay the same.
    /// </summary>
    public interface ICloudRenderer
    {
        void Begin(CloudRenderContext context);
        void Spawn(CloudInstance cloud);
        void Sync(CloudInstance cloud, float coherence);
        /// <summary>Player claimed this cloud: celebrate and dissolve it.</summary>
        void MarkFound(int cloudId);
        /// <summary>Player tapped this cloud but it was wrong: a small visual no.</summary>
        void MarkWrong(int cloudId);
        void Despawn(int cloudId);
        /// <summary>The cloud under a screen point, preferring shaped clouds; false for empty sky.</summary>
        bool TryPick(Vector2 screenPosition, out int cloudId);
        /// <summary>World position of a cloud's centre, for floating feedback.</summary>
        bool TryGetCenter(int cloudId, out Vector3 world);
        void Clear();
    }
}
