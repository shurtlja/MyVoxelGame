using Microsoft.Xna.Framework;
using System.Collections.Generic;

namespace MyVoxelGame.World
{
    public class ChunkManager
    {
        public List<Chunk> VisibleChunks = new();

        public void UpdateVisibleChunks(Vector3 playerPos)
        {
            VisibleChunks.Clear();
            Vector3 chunkCoord = new Vector3(
                (int)(playerPos.X / Chunk.Size),
                0,
                (int)(playerPos.Z / Chunk.Size));
            // Only create the single chunk the player is standing in.
            VisibleChunks.Add(new Chunk(new Vector3(chunkCoord.X, 0, chunkCoord.Z)));
        }
    }
}
