using Microsoft.Xna.Framework;
using System.Collections.Generic;

namespace MyVoxelGame.World
{
    public class Chunk
    {
        public const int Size = 16;
        public BlockType[,,] Blocks = new BlockType[Size, Size, Size];
        public Vector3 Position;

        public Chunk(Vector3 pos)
        {
            Position = pos;
            Generate();
        }

        private void Generate()
        {
            // Perlin-based terrain: compute a surface height per (worldX, worldZ) using
            // fractal brownian motion (Noise.Fbm). For each column, the surface block is Grass,
            // the two blocks below are Dirt, and anything deeper is Stone. Above surface is Air.

            // World-space chunk origin (in blocks)
            int baseWorldX = (int)Position.X * Size;
            int baseWorldZ = (int)Position.Z * Size;

            // Terrain parameters: base height and amplitude (in blocks)
            const int baseHeight = 6;   // base surface height
            const int amplitude = 20;    // noise amplitude

            for (int lx = 0; lx < Size; lx++)
            for (int lz = 0; lz < Size; lz++)
            {
                int worldX = baseWorldX + lx;
                int worldZ = baseWorldZ + lz;

                // Sample noise at a low frequency so biomes span multiple chunks
                float n = Noise.Fbm(worldX * 0.01f, worldZ * 0.01f, octaves: 4);
                int surfaceY = baseHeight + (int)(n * amplitude);

                for (int ly = 0; ly < Size; ly++)
                {
                    int worldY = (int)Position.Y * Size + ly;
                    if (worldY == surfaceY)
                        Blocks[lx, ly, lz] = BlockType.Grass;
                    else if (worldY < surfaceY && worldY >= surfaceY - 2)
                        Blocks[lx, ly, lz] = BlockType.Dirt;
                    else if (worldY < surfaceY - 2)
                        Blocks[lx, ly, lz] = BlockType.Stone;
                    else
                        Blocks[lx, ly, lz] = BlockType.Air;
                }
            }
        }
    }
}
