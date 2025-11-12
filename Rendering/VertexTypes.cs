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
}
