using Microsoft.Xna.Framework;
using System.Collections.Generic;

namespace MyVoxelGame.World
{
    /// <summary>
    /// Centralized configuration for block types and their UV mappings on the texture atlas.
    /// The atlas is assumed to be a grid of 16x16 pixel tiles (16 tiles per row).
    /// UV coordinates are specified as tile indices (0-based).
    /// </summary>
    public static class BlockConfig
    {
        /// <summary>
        /// Per-block-type UV mapping. Maps block type to UV tiles for each face.
        /// Faces: Top, Bottom, Left, Right, Front, Back (in Face enum order)
        /// </summary>
        private static readonly Dictionary<BlockType, BlockUVs> BlockUVMap = new()
        {
            {
                BlockType.Grass, new BlockUVs
                {
                    Top = 0,    // Tile 0 (top left of atlas)
                    Bottom = 2, // Tile 1
                    Left = 3,   // Tile 1 (sides)
                    Right = 3,  // Tile 1
                    Front = 3,  // Tile 1
                    Back = 3    // Tile 1
                }
            },
            {
                BlockType.Dirt, new BlockUVs
                {
                    Top = 2,    // Tile 1
                    Bottom = 2, // Tile 1
                    Left = 2,   // Tile 1
                    Right = 2,  // Tile 1
                    Front = 2,  // Tile 1
                    Back = 2    // Tile 1
                }
            },
            {
                BlockType.Stone, new BlockUVs
                {
                    Top = 1,    // Tile 2
                    Bottom = 1, // Tile 2
                    Left = 1,   // Tile 2
                    Right = 1,  // Tile 2
                    Front = 1,  // Tile 2
                    Back = 1    // Tile 2
                }
            },
            {
                BlockType.Water, new BlockUVs
                {
                    Top = 3,    // Tile 3
                    Bottom = 3, // Tile 3
                    Left = 3,   // Tile 3
                    Right = 3,  // Tile 3
                    Front = 3,  // Tile 3
                    Back = 3    // Tile 3
                }
            }
        };

        /// <summary>
        /// Get the UV coordinates (as UV corners in [0,1] space) for a specific block face.
        /// </summary>
        public static Vector2[] GetFaceUV(BlockType blockType, Face face)
        {
            if (!BlockUVMap.TryGetValue(blockType, out var uvs))
                uvs = BlockUVMap[BlockType.Stone]; // fallback

            int tileIndex = face switch
            {
                Face.Top => uvs.Top,
                Face.Bottom => uvs.Bottom,
                Face.Left => uvs.Left,
                Face.Right => uvs.Right,
                Face.Front => uvs.Front,
                Face.Back => uvs.Back,
                _ => 0
            };

            return TileIndexToUV(tileIndex);
        }

        /// <summary>
        /// Convert a tile index (0-15 in a 16-wide row) to UV coordinates.
        /// Assumes tiles are arranged in a single row: tile 0 at (0,0), tile 1 at (step,0), etc.
        /// Each tile is 1/16th of the texture width and 1/16th of the texture height.
        /// </summary>
        private static Vector2[] TileIndexToUV(int tileIndex)
        {
            const int TilesPerRow = 16;
            float step = 1f / TilesPerRow;
            float u = (tileIndex % TilesPerRow) * step;
            float v = (tileIndex / TilesPerRow) * step; // handle multi-row atlases
            return new[]
            {
                new Vector2(u, v),                    // bottom-left
                new Vector2(u + step, v),             // bottom-right
                new Vector2(u + step, v + step),      // top-right
                new Vector2(u, v + step)              // top-left
            };
        }

        /// <summary>
        /// Return the tile index used for a given block face.
        /// Useful for greedy meshing decisions.
        /// </summary>
        public static int GetFaceTileIndex(BlockType blockType, Face face)
        {
            if (!BlockUVMap.TryGetValue(blockType, out var uvs))
                uvs = BlockUVMap[BlockType.Stone];

            return face switch
            {
                Face.Top => uvs.Top,
                Face.Bottom => uvs.Bottom,
                Face.Left => uvs.Left,
                Face.Right => uvs.Right,
                Face.Front => uvs.Front,
                Face.Back => uvs.Back,
                _ => 0
            };
        }

        /// <summary>
        /// Helper struct to hold UV tile indices for all 6 faces of a block.
        /// </summary>
        private struct BlockUVs
        {
            public int Top;
            public int Bottom;
            public int Left;
            public int Right;
            public int Front;
            public int Back;
        }
    }
}
