using System;
using System.Collections.Generic;

namespace Game.Core.Pcb
{
    /// <summary>One non-interactive part on the board (scenery).</summary>
    public struct PcbDecor
    {
        public PcbPartKind Kind;
        public PcbSurface Surface;
        /// <summary>-1..1 across the face.</summary>
        public float Lane;
        /// <summary>Metres from the chunk start, 0..ChunkLength.</summary>
        public float Z;
        public float Yaw;
        public float Scale;
        /// <summary>Colour variation index (0..3) the renderer maps to a palette.</summary>
        public int Variant;
    }

    /// <summary>
    /// Deterministic scenery layout for one corridor chunk. Same (seed, chunkIndex) always gives the same parts, so
    /// recycled chunks look new every lap but a run is reproducible. Traces themselves are drawn by the board shader.
    /// </summary>
    public static class PcbChunkLayout
    {
        /// <summary>Fills <paramref name="into"/> (cleared first); no allocations beyond list growth.</summary>
        public static void Generate(int seed, int chunkIndex, float chunkLength, float density, List<PcbDecor> into)
        {
            into.Clear();
            var rng = new Random(Mix(seed, chunkIndex));
            var perFace = Math.Max(0, (int)Math.Round(density * chunkLength * 0.25f));
            for (var face = 0; face < 4; face++)
            {
                // a "bank" of parts sharing a row, like a real board: parts line up along the travel direction
                var bankLane = (float)(rng.NextDouble() * 1.8 - 0.9);
                var bankKind = (PcbPartKind)rng.Next(7);
                var z = (float)rng.NextDouble() * 1.5f;
                for (var i = 0; i < perFace && z < chunkLength - 0.5f; i++)
                {
                    var inBank = rng.NextDouble() < 0.45;
                    var kind = inBank ? bankKind : (PcbPartKind)rng.Next(7);
                    var lane = inBank ? bankLane : (float)(rng.NextDouble() * 1.8 - 0.9);
                    into.Add(new PcbDecor
                    {
                        Kind = kind,
                        Surface = (PcbSurface)face,
                        Lane = lane,
                        Z = z,
                        Yaw = rng.Next(4) * (float)(Math.PI * 0.5),
                        Scale = 0.55f + 0.5f * (float)rng.NextDouble() + (kind == PcbPartKind.Chip ? 0.5f : 0f),
                        Variant = rng.Next(4),
                    });
                    z += chunkLength / perFace * (0.6f + 0.8f * (float)rng.NextDouble());
                }
            }
        }

        static int Mix(int seed, int index)
        {
            unchecked
            {
                var h = (uint)seed * 2654435761u ^ (uint)index * 40503u + 0x9E3779B9u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
                return (int)(h & 0x7fffffff);
            }
        }
    }
}
