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
            // Simple flat generation: a single grass layer with stone underneath
            int groundHeight = 2; // top-most solid block y-index
            for (int x = 0; x < Size; x++)
            for (int y = 0; y < Size; y++)
            for (int z = 0; z < Size; z++)
            {
                if (y == groundHeight)
                    Blocks[x, y, z] = BlockType.Grass;
                else if (y < groundHeight)
                    Blocks[x, y, z] = BlockType.Stone;
                else
                    Blocks[x, y, z] = BlockType.Air;
            }
        }
    }
}
