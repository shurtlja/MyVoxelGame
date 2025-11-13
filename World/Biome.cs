using Microsoft.Xna.Framework;
using System;

namespace MyVoxelGame.World
{
    /// <summary>
    /// Very small biome helper: deterministically pick a grass tint from world coordinates.
    /// This is intentionally simple: it uses a pair of low-frequency sin/cos waves to
    /// create smoothly varying colors across world X/Z. You can replace this with
    /// noise (Perlin/Simplex) later for more natural results.
    /// </summary>
    public static class Biome
    {
        /// <summary>
        /// Return a grass tint (RGB in 0..1) for the chunk at the given chunk-space position.
        /// The input is the chunk position (in chunks). We map that to world coordinates and
        /// compute a smooth value that drives a color gradient between several grassy hues.
        /// </summary>
        public static Vector3 GetGrassTintForChunk(Vector3 chunkPosition)
        {
            // Convert chunk position to approximate world-space center coordinates
            float worldX = chunkPosition.X * Chunk.Size + Chunk.Size * 0.5f;
            float worldZ = chunkPosition.Z * Chunk.Size + Chunk.Size * 0.5f;

            // Low frequency to make biomes span several chunks
            const float freq = 0.08f;

            float sx = MathF.Sin(worldX * freq) * 0.5f + 0.5f;
            float sz = MathF.Cos(worldZ * freq) * 0.5f + 0.5f;

            // blend factor 0..1
            float t = (sx * 0.6f + sz * 0.4f);
            if (t < 0f) t = 0f;
            else if (t > 1f) t = 1f;

            // Define two/three representative grass colors to blend between.
            // Colors chosen as slightly different greens/yellows to simulate biome variation.
            Vector3 lushGreen = new Vector3(0.16f, 0.64f, 0.18f);   // bright lush
            Vector3 temperateGreen = new Vector3(0.28f, 0.58f, 0.20f); // normal
            Vector3 dryYellow = new Vector3(0.58f, 0.50f, 0.18f);    // dry/savanna

            // Map t into a two-stage blend: [0..0.5] lush->temperate, [0.5..1] temperate->dry
            Vector3 color;
            if (t < 0.5f)
            {
                float tt = t / 0.5f;
                color = Vector3.Lerp(lushGreen, temperateGreen, tt);
            }
            else
            {
                float tt = (t - 0.5f) / 0.5f;
                color = Vector3.Lerp(temperateGreen, dryYellow, tt);
            }

            // Slight randomization based on chunk coords so adjacent chunks don't look too uniform
            // Use simple hashing to get a small perturbation in the range [-0.03, +0.03]
            int ix = (int)chunkPosition.X;
            int iz = (int)chunkPosition.Z;
            int hash = (ix * 73856093) ^ (iz * 19349663);
            float jitter = ((hash & 0xFF) / 255f - 0.5f) * 0.06f;
            color += new Vector3(jitter);

            // Clamp to valid 0..1 range
            if (color.X < 0f) color.X = 0f; else if (color.X > 1f) color.X = 1f;
            if (color.Y < 0f) color.Y = 0f; else if (color.Y > 1f) color.Y = 1f;
            if (color.Z < 0f) color.Z = 0f; else if (color.Z > 1f) color.Z = 1f;

            return color;
        }
    }
}
