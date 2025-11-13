using Microsoft.Xna.Framework;
using System.Collections.Generic;

namespace MyVoxelGame.World
{
    public class ChunkManager
    {
        // Loaded chunks keyed by "x,y,z" chunk coordinates
        private readonly Dictionary<string, Chunk> _loaded = new();
        public List<Chunk> VisibleChunks = new();

        /// <summary>
        /// Update the loaded / visible chunk set based on the player's world position.
        /// Loads/generates chunks in a radius of loadRadius (in chunks) and unloads chunks
        /// whose chunk-distance is greater than unloadRadius.
        /// </summary>
        public void UpdateVisibleChunks(Vector3 playerPos, int loadRadius = 5, int unloadRadius = 6)
        {
            // Compute player's chunk-space coordinates
            int cx = (int)System.Math.Floor(playerPos.X / Chunk.Size);
            int cz = (int)System.Math.Floor(playerPos.Z / Chunk.Size);
            int cy = 0; // single vertical layer for now

            // Ensure chunks within loadRadius exist
            for (int dx = -loadRadius; dx <= loadRadius; dx++)
            for (int dz = -loadRadius; dz <= loadRadius; dz++)
            {
                int x = cx + dx;
                int z = cz + dz;
                string key = Key(x, cy, z);
                if (!_loaded.ContainsKey(key))
                {
                    var chunk = new Chunk(new Vector3(x, cy, z));
                    _loaded[key] = chunk;
                }
            }

            // Unload chunks that are beyond unloadRadius
            var keys = new List<string>(_loaded.Keys);
            foreach (var k in keys)
            {
                var parts = k.Split(',');
                int x = int.Parse(parts[0]);
                int y = int.Parse(parts[1]);
                int z = int.Parse(parts[2]);
                float dist = System.MathF.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
                if (dist > unloadRadius)
                {
                    _loaded.Remove(k);
                }
            }

            // Build VisibleChunks list from loaded chunks within loadRadius
            VisibleChunks.Clear();
            foreach (var kv in _loaded)
            {
                var parts = kv.Key.Split(',');
                int x = int.Parse(parts[0]);
                int z = int.Parse(parts[2]);
                float dist = System.MathF.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
                if (dist <= loadRadius)
                    VisibleChunks.Add(kv.Value);
            }
        }

        private static string Key(int x, int y, int z) => $"{x},{y},{z}";
    }
}
