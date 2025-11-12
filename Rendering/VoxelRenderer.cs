using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MyVoxelGame.World;
using System.Collections.Generic;

namespace MyVoxelGame.Rendering
{
    public class VoxelRenderer
    {
        private GraphicsDevice _device;
        private BasicEffect _effect;
        private Texture2D _atlas;
        // Cache meshes per-chunk key
        private readonly Dictionary<string, ChunkMesh> _meshCache = new();

        public VoxelRenderer(GraphicsDevice device, Texture2D atlas)
        {
            _device = device;
            _atlas = atlas;
            _effect = new BasicEffect(device)
            {
                TextureEnabled = true,
                Texture = atlas,
                LightingEnabled = true,
                AmbientLightColor = new Vector3(0.6f, 0.6f, 0.6f),
                DirectionalLight0 = { Enabled = true, Direction = new Vector3(1, -1, -1), DiffuseColor = new Vector3(0.8f, 0.8f, 0.8f) }
            };
        }

        public void DrawWorld(List<Chunk> chunks, Camera.ThirdPersonCamera camera)
        {
            _effect.View = camera.View;
            _effect.Projection = camera.Projection;
            
            // Configure rasterizer state: cull back-facing triangles for performance
            var rasterizer = new RasterizerState
            {
                CullMode = CullMode.CullClockwiseFace,
                FillMode = FillMode.Solid
            };
            _device.RasterizerState = rasterizer;
            
            // Build frustum for culling
            var frustum = new BoundingFrustum(camera.View * camera.Projection);

            foreach (var chunk in chunks)
            {
                // Chunk bounds
                Vector3 chunkMin = new Vector3(chunk.Position.X * Chunk.Size, chunk.Position.Y * Chunk.Size, chunk.Position.Z * Chunk.Size);
                BoundingBox chunkBox = new BoundingBox(chunkMin, chunkMin + new Vector3(Chunk.Size));
                if (!frustum.Intersects(chunkBox))
                    continue; // culled

                string key = ChunkKey(chunk.Position);
                int checksum = ComputeChunkChecksum(chunk);

                if (!_meshCache.TryGetValue(key, out var mesh) || mesh.Checksum != checksum)
                {
                    // rebuild mesh and replace cache
                    var (verts, indices) = BuildGreedyMesh(chunk);

                    mesh?.Dispose();

                    if (verts.Count == 0)
                    {
                        // store empty mesh to avoid rebuilding repeatedly
                        _meshCache[key] = new ChunkMesh(null, null, 0, checksum);
                        continue;
                    }

                    var vb = new VertexBuffer(_device, VertexPositionNormalTexture.VertexDeclaration, verts.Count, BufferUsage.WriteOnly);
                    vb.SetData(verts.ToArray());
                    var ib = new IndexBuffer(_device, IndexElementSize.ThirtyTwoBits, indices.Count, BufferUsage.WriteOnly);
                    ib.SetData(indices.ToArray());

                    mesh = new ChunkMesh(vb, ib, indices.Count / 3, checksum);
                    _meshCache[key] = mesh;
                }

                if (mesh.VertexBuffer == null || mesh.IndexBuffer == null || mesh.PrimitiveCount == 0)
                    continue;

                _device.SetVertexBuffer(mesh.VertexBuffer);
                _device.Indices = mesh.IndexBuffer;

                // Use point sampling (nearest-neighbor) to avoid texture bleeding at block boundaries
                _device.SamplerStates[0] = SamplerState.PointClamp;

                foreach (var pass in _effect.CurrentTechnique.Passes)
                {
                    pass.Apply();
                    // use non-obsolete overload
                    _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, mesh.PrimitiveCount);
                }
            }
        }

        private static string ChunkKey(Vector3 pos) => $"{(int)pos.X},{(int)pos.Y},{(int)pos.Z}";

        private static int ComputeChunkChecksum(Chunk chunk)
        {
            unchecked
            {
                int hash = 17;
                for (int x = 0; x < Chunk.Size; x++)
                for (int y = 0; y < Chunk.Size; y++)
                for (int z = 0; z < Chunk.Size; z++)
                    hash = hash * 31 + (int)chunk.Blocks[x, y, z];
                return hash;
            }
        }

        private (List<VertexPositionNormalTexture> verts, List<int> indices) BuildGreedyMesh(Chunk chunk)
        {
            var verts = new List<VertexPositionNormalTexture>();
            var indices = new List<int>();

            Vector3 worldOffset = new Vector3(chunk.Position.X * Chunk.Size, chunk.Position.Y * Chunk.Size, chunk.Position.Z * Chunk.Size);

            for (int x = 0; x < Chunk.Size; x++)
            for (int y = 0; y < Chunk.Size; y++)
            for (int z = 0; z < Chunk.Size; z++)
            {
                var block = chunk.Blocks[x, y, z];
                if (block == World.BlockType.Air) continue;

                Vector3 basePos = new Vector3(x, y, z) + worldOffset;

                // Add faces where neighbor is air
                if (IsTransparent(chunk, x, y + 1, z))
                    AddBlockFace(verts, indices, basePos, Face.Top, block, normal: Vector3.UnitY);
                if (IsTransparent(chunk, x, y - 1, z))
                    AddBlockFace(verts, indices, basePos, Face.Bottom, block, normal: -Vector3.UnitY);
                if (IsTransparent(chunk, x - 1, y, z))
                    AddBlockFace(verts, indices, basePos, Face.Left, block, normal: -Vector3.UnitX);
                if (IsTransparent(chunk, x + 1, y, z))
                    AddBlockFace(verts, indices, basePos, Face.Right, block, normal: Vector3.UnitX);
                if (IsTransparent(chunk, x, y, z - 1))
                    AddBlockFace(verts, indices, basePos, Face.Front, block, normal: -Vector3.UnitZ);
                if (IsTransparent(chunk, x, y, z + 1))
                    AddBlockFace(verts, indices, basePos, Face.Back, block, normal: Vector3.UnitZ);
            }

            return (verts, indices);
        }

        private void AddBlockFace(List<VertexPositionNormalTexture> verts, List<int> indices, Vector3 basePos, Face face, World.BlockType block, Vector3 normal)
        {
            var faceUV = World.BlockConfig.GetFaceUV(block, face);
            
            Vector3 v0, v1, v2, v3;

            // All vertices defined in counter-clockwise order when viewed from OUTSIDE the block
            // This ensures correct winding for face culling
            switch (face)
            {
                case Face.Top:
                    // Looking down at top from above: +Y normal
                    // Counter-clockwise from outside: (0,1,0) -> (0,1,1) -> (1,1,1) -> (1,1,0)
                    v0 = basePos + new Vector3(0, 1, 0);
                    v1 = basePos + new Vector3(0, 1, 1);
                    v2 = basePos + new Vector3(1, 1, 1);
                    v3 = basePos + new Vector3(1, 1, 0);
                    break;
                case Face.Bottom:
                    // Looking up at bottom from below: -Y normal
                    // Counter-clockwise from outside: (0,0,0) -> (0,0,1) -> (1,0,1) -> (1,0,0)
                    v0 = basePos + new Vector3(0, 0, 0);
                    v1 = basePos + new Vector3(0, 0, 1);
                    v2 = basePos + new Vector3(1, 0, 1);
                    v3 = basePos + new Vector3(1, 0, 0);
                    break;
                case Face.Left:
                    // Looking at left face from left (negative X): -X normal
                    // Counter-clockwise from outside: (0,0,0) -> (0,0,1) -> (0,1,1) -> (0,1,0)
                    v0 = basePos + new Vector3(0, 0, 0);
                    v1 = basePos + new Vector3(0, 0, 1);
                    v2 = basePos + new Vector3(0, 1, 1);
                    v3 = basePos + new Vector3(0, 1, 0);
                    break;
                case Face.Right:
                    // Looking at right face from right (positive X): +X normal
                    // Counter-clockwise from outside: (1,0,1) -> (1,0,0) -> (1,1,0) -> (1,1,1)
                    v0 = basePos + new Vector3(1, 0, 1);
                    v1 = basePos + new Vector3(1, 0, 0);
                    v2 = basePos + new Vector3(1, 1, 0);
                    v3 = basePos + new Vector3(1, 1, 1);
                    break;
                case Face.Front:
                    // Looking at front face from front (negative Z): -Z normal
                    // Counter-clockwise from outside: (0,0,0) -> (1,0,0) -> (1,1,0) -> (0,1,0)
                    v0 = basePos + new Vector3(0, 0, 0);
                    v1 = basePos + new Vector3(1, 0, 0);
                    v2 = basePos + new Vector3(1, 1, 0);
                    v3 = basePos + new Vector3(0, 1, 0);
                    break;
                case Face.Back:
                    // Looking at back face from back (positive Z): +Z normal
                    // Counter-clockwise from outside: (1,0,1) -> (0,0,1) -> (0,1,1) -> (1,1,1)
                    v0 = basePos + new Vector3(1, 0, 1);
                    v1 = basePos + new Vector3(0, 0, 1);
                    v2 = basePos + new Vector3(0, 1, 1);
                    v3 = basePos + new Vector3(1, 1, 1);
                    break;
                default:
                    return;
            }

            // Ensure winding is correct: compute triangle normal and compare to desired normal.
            // If the computed normal points opposite, swap v1<->v3 and UVs so winding becomes correct.
            Vector3 edge1 = v1 - v0;
            Vector3 edge2 = v2 - v0;
            Vector3 computedNormal = Vector3.Cross(edge1, edge2);
            if (Vector3.Dot(computedNormal, normal) < 0)
            {
                // swap v1 and v3
                var tmpV = v1; v1 = v3; v3 = tmpV;
                // swap UVs as well
                var tmpUV = faceUV[1]; faceUV[1] = faceUV[3]; faceUV[3] = tmpUV;
            }

            int start = verts.Count;
            // Map UV corners to vertices consistently:
            // v0 -> faceUV[0] (bottom-left)
            // v1 -> faceUV[1] (bottom-right)
            // v2 -> faceUV[2] (top-right)
            // v3 -> faceUV[3] (top-left)
            verts.Add(new VertexPositionNormalTexture(v0, normal, faceUV[0]));
            verts.Add(new VertexPositionNormalTexture(v1, normal, faceUV[1]));
            verts.Add(new VertexPositionNormalTexture(v2, normal, faceUV[2]));
            verts.Add(new VertexPositionNormalTexture(v3, normal, faceUV[3]));

            indices.Add(start + 0);
            indices.Add(start + 1);
            indices.Add(start + 2);
            indices.Add(start + 0);
            indices.Add(start + 2);
            indices.Add(start + 3);
        }

        private static bool IsTransparent(Chunk chunk, int x, int y, int z)
        {
            if (x < 0 || x >= Chunk.Size || y < 0 || y >= Chunk.Size || z < 0 || z >= Chunk.Size)
                return true; // treat out-of-bounds as air (single chunk world)
            return chunk.Blocks[x, y, z] == World.BlockType.Air;
        }

        // Per-chunk GPU mesh container
        private class ChunkMesh
        {
            public VertexBuffer VertexBuffer { get; }
            public IndexBuffer IndexBuffer { get; }
            public int PrimitiveCount { get; }
            public int Checksum { get; }

            public ChunkMesh(VertexBuffer vb, IndexBuffer ib, int primitiveCount, int checksum)
            {
                VertexBuffer = vb;
                IndexBuffer = ib;
                PrimitiveCount = primitiveCount;
                Checksum = checksum;
            }

            public void Dispose()
            {
                try
                {
                    VertexBuffer?.Dispose();
                }
                catch { }
                try
                {
                    IndexBuffer?.Dispose();
                }
                catch { }
            }
        }
    }
}
