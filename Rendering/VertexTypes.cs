using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MyVoxelGame.Rendering
{
    public struct VertexPositionNormalTexture : IVertexType
    {
        public Vector3 Position;
        public Vector3 Normal;
        public Vector2 TextureCoord;

        public static readonly VertexDeclaration VertexDeclaration = new(
            new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
            new VertexElement(sizeof(float) * 3, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0),
            new VertexElement(sizeof(float) * 6, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0)
        );

        VertexDeclaration IVertexType.VertexDeclaration => VertexDeclaration;

        public VertexPositionNormalTexture(Vector3 pos, Vector3 normal, Vector2 tex)
        {
            Position = pos;
            Normal = normal;
            TextureCoord = tex;
        }
    }

    // Vertex for tiled/greedy meshes. Carries local tile-space UVs and atlas offset
    public struct VertexPositionNormalTextureTiled : IVertexType
    {
        public Vector3 Position;
        public Vector3 Normal;
        // Local UV in tile units (e.g. 0..width, 0..height) - shader will frac() to repeat
        public Vector2 LocalUV;
        // Normalized atlas offset (bottom-left of the tile in [0,1] space)
        public Vector2 AtlasOffset;

        public static readonly VertexDeclaration VertexDeclaration = new(
            new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
            new VertexElement(sizeof(float) * 3, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0),
            new VertexElement(sizeof(float) * 6, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0),
            new VertexElement(sizeof(float) * 8, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 1)
        );

        VertexDeclaration IVertexType.VertexDeclaration => VertexDeclaration;

        public VertexPositionNormalTextureTiled(Vector3 pos, Vector3 normal, Vector2 localUV, Vector2 atlasOffset)
        {
            Position = pos;
            Normal = normal;
            LocalUV = localUV;
            AtlasOffset = atlasOffset;
        }
    }
}
