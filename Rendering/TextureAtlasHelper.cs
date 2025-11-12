using Microsoft.Xna.Framework;

namespace MyVoxelGame.Rendering
{
    public static class TextureAtlasHelper
    {
        public const int TilesPerRow = 16; // depends on your atlas layout
        public static Vector2[] GetUV(int tileX, int tileY)
        {
            float step = 1f / TilesPerRow;
            float u = tileX * step;
            float v = tileY * step;
            return new[]
            {
                new Vector2(u, v),
                new Vector2(u + step, v),
                new Vector2(u + step, v + step),
                new Vector2(u, v + step)
            };
        }
    }
}
