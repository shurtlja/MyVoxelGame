using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using MyVoxelGame.World;
using System.Collections.Generic;

namespace MyVoxelGame.Rendering
{
    public class VoxelRenderer
    {
        private GraphicsDevice _device;
        private BasicEffect _effect;
        private Effect _tileEffect;
        private bool _useTiledEffect = false;
        private readonly int _tilesPerRow = 16;
        private Vector2 _tileSize;
        private Texture2D _atlas;
    private Texture2D[] _tileTextures;
    private bool _flipSideUVs = true; // toggle to invert vertical UVs on side faces if needed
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

            // Keep using the safe BasicEffect fallback for now
            _useTiledEffect = false;  // don't use the tiled shader path until shader toolchain is fixed
            _tileSize = new Vector2(1f / _tilesPerRow, 1f / _tilesPerRow);

            // Slice the atlas into individual tile textures so we can group meshes per-tile
            try
            {
                SliceAtlasIntoTiles();
            }
            catch
            {
                // If slicing fails, leave _tileTextures null and fallback to atlas sampling
                _tileTextures = null;
            }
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

                // Compute biome-based grass tint for this chunk (used when drawing grass-top tiles)
                Vector3 chunkTint = World.Biome.GetGrassTintForChunk(chunk.Position);

                string key = ChunkKey(chunk.Position);
                int checksum = ComputeChunkChecksum(chunk);

                if (!_meshCache.TryGetValue(key, out var mesh) || mesh.Checksum != checksum)
                {
                    // rebuild mesh and replace cache
                    if (_tileTextures != null)
                    {
                        // Build greedy meshes grouped by tile index and create per-tile GPU buffers
                        var grouped = BuildGreedyMeshesByTile(chunk);

                        mesh?.Dispose();

                        if (grouped.Count == 0)
                        {
                            _meshCache[key] = new ChunkMesh(new List<ChunkMesh.PerTextureMesh>(), checksum);
                            continue;
                        }

                        // Create per-tile buffers
                        var perList = new List<ChunkMesh.PerTextureMesh>();
                        foreach (var kv in grouped)
                        {
                            int tileIndex = kv.Key;
                            var vertsList = kv.Value.verts;
                            var indicesList = kv.Value.indices;
                            if (vertsList.Count == 0 || indicesList.Count == 0) continue;

                            var vb = new VertexBuffer(_device, VertexPositionNormalTexture.VertexDeclaration, vertsList.Count, BufferUsage.WriteOnly);
                            vb.SetData(vertsList.ToArray());
                            var ib = new IndexBuffer(_device, IndexElementSize.ThirtyTwoBits, indicesList.Count, BufferUsage.WriteOnly);
                            ib.SetData(indicesList.ToArray());

                            perList.Add(new ChunkMesh.PerTextureMesh(tileIndex, vb, ib, indicesList.Count / 3));
                        }

                        mesh = new ChunkMesh(perList, checksum);
                        _meshCache[key] = mesh;
                    }
                    else
                    {
                        var (verts, indices) = BuildGreedyMesh(chunk);

                        mesh?.Dispose();

                        if (verts.Count == 0)
                        {
                            // store empty mesh to avoid rebuilding repeatedly
                            _meshCache[key] = new ChunkMesh(new List<ChunkMesh.PerTextureMesh>(), checksum);
                            continue;
                        }

                        var vb = new VertexBuffer(_device, VertexPositionNormalTexture.VertexDeclaration, verts.Count, BufferUsage.WriteOnly);
                        vb.SetData(verts.ToArray());
                        var ib = new IndexBuffer(_device, IndexElementSize.ThirtyTwoBits, indices.Count, BufferUsage.WriteOnly);
                        ib.SetData(indices.ToArray());

                        // Fallback: single mesh using the atlas texture (tileIndex = -1)
                        var singleList = new List<ChunkMesh.PerTextureMesh>
                        {
                            new ChunkMesh.PerTextureMesh(-1, vb, ib, indices.Count / 3)
                        };
                        mesh = new ChunkMesh(singleList, checksum);
                        _meshCache[key] = mesh;
                    }
                }

                if (mesh == null || mesh.PerMeshes == null || mesh.PerMeshes.Count == 0)
                    continue;

                // Draw each per-texture mesh (bind texture per mesh)
                foreach (var pm in mesh.PerMeshes)
                {
                    if (pm.VertexBuffer == null || pm.IndexBuffer == null || pm.PrimitiveCount == 0) continue;

                    _device.SetVertexBuffer(pm.VertexBuffer);
                    _device.Indices = pm.IndexBuffer;

                    // For per-tile textures we want UV wrap so we can repeat tiles across merged quads
                    var samplerState = new SamplerState
                    {
                        Filter = TextureFilter.Point,
                        AddressU = TextureAddressMode.Wrap,
                        AddressV = TextureAddressMode.Wrap
                    };
                    _device.SamplerStates[0] = samplerState;

                    // set texture (guard index)
                    if (_tileTextures != null && pm.TileIndex >= 0 && pm.TileIndex < _tileTextures.Length)
                        _effect.Texture = _tileTextures[pm.TileIndex];

                    // Tint grass-top tiles based on chunk biome. If this per-texture mesh corresponds
                    // to the grass-top tile, apply the chunk grass tint; otherwise use neutral white.
                    // We compute the tint once per-chunk above (see chunkTint variable).
                    if (pm.TileIndex == World.BlockConfig.GetFaceTileIndex(World.BlockType.Grass, World.Face.Top))
                    {
                        _effect.DiffuseColor = chunkTint;
                    }
                    else
                    {
                        _effect.DiffuseColor = Vector3.One;
                    }

                    foreach (var pass in _effect.CurrentTechnique.Passes)
                    {
                        pass.Apply();
                        _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, pm.PrimitiveCount);
                    }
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

        private enum Axis { X, Y, Z }

        // Greedy meshing that groups quads by tile and emits BasicEffect-compatible vertex data.
        // The LocalUV and AtlasOffset are pre-computed into final atlas UVs here.
        // Build greedy meshes grouped per tile index (tileIndex -> verts+indices)
        private Dictionary<int, (List<VertexPositionNormalTexture> verts, List<int> indices)> BuildGreedyMeshesByTile(Chunk chunk)
        {
            var meshDict = new Dictionary<int, (List<VertexPositionNormalTexture>, List<int>)>();

            Vector3 worldOffset = new Vector3(chunk.Position.X * Chunk.Size, chunk.Position.Y * Chunk.Size, chunk.Position.Z * Chunk.Size);

            // Axis Y (top/bottom)
            for (int y = 0; y < Chunk.Size; y++)
            {
                var mask = new (bool visible, World.BlockType type, int tileIndex)[Chunk.Size, Chunk.Size];
                for (int x = 0; x < Chunk.Size; x++)
                for (int z = 0; z < Chunk.Size; z++)
                {
                    var b = chunk.Blocks[x, y, z];
                    bool vis = b != World.BlockType.Air && IsTransparent(chunk, x, y + 1, z);
                    int tile = vis ? World.BlockConfig.GetFaceTileIndex(b, Face.Top) : 0;
                    mask[x, z] = (vis, b, tile);
                }
                ApplyGreedyOnMaskGrouped(mask, meshDict, worldOffset, Axis.Y, y, positiveFace: true);

                for (int x = 0; x < Chunk.Size; x++)
                for (int z = 0; z < Chunk.Size; z++)
                {
                    var b = chunk.Blocks[x, y, z];
                    bool vis = b != World.BlockType.Air && IsTransparent(chunk, x, y - 1, z);
                    int tile = vis ? World.BlockConfig.GetFaceTileIndex(b, Face.Bottom) : 0;
                    mask[x, z] = (vis, b, tile);
                }
                ApplyGreedyOnMaskGrouped(mask, meshDict, worldOffset, Axis.Y, y, positiveFace: false);
            }

            // Axis X (left/right)
            for (int x = 0; x < Chunk.Size; x++)
            {
                var mask = new (bool visible, World.BlockType type, int tileIndex)[Chunk.Size, Chunk.Size];
                for (int z = 0; z < Chunk.Size; z++)
                for (int y = 0; y < Chunk.Size; y++)
                {
                    var b = chunk.Blocks[x, y, z];
                    bool visR = b != World.BlockType.Air && IsTransparent(chunk, x + 1, y, z);
                    int tileR = visR ? World.BlockConfig.GetFaceTileIndex(b, Face.Right) : 0;
                    mask[z, y] = (visR, b, tileR);
                }
                ApplyGreedyOnMaskGrouped(mask, meshDict, worldOffset, Axis.X, x, positiveFace: true);

                for (int z = 0; z < Chunk.Size; z++)
                for (int y = 0; y < Chunk.Size; y++)
                {
                    var b = chunk.Blocks[x, y, z];
                    bool visL = b != World.BlockType.Air && IsTransparent(chunk, x - 1, y, z);
                    int tileL = visL ? World.BlockConfig.GetFaceTileIndex(b, Face.Left) : 0;
                    mask[z, y] = (visL, b, tileL);
                }
                ApplyGreedyOnMaskGrouped(mask, meshDict, worldOffset, Axis.X, x, positiveFace: false);
            }

            // Axis Z (front/back)
            for (int z = 0; z < Chunk.Size; z++)
            {
                var mask = new (bool visible, World.BlockType type, int tileIndex)[Chunk.Size, Chunk.Size];
                for (int x = 0; x < Chunk.Size; x++)
                for (int y = 0; y < Chunk.Size; y++)
                {
                    var b = chunk.Blocks[x, y, z];
                    bool visB = b != World.BlockType.Air && IsTransparent(chunk, x, y, z + 1);
                    int tileB = visB ? World.BlockConfig.GetFaceTileIndex(b, Face.Back) : 0;
                    mask[x, y] = (visB, b, tileB);
                }
                ApplyGreedyOnMaskGrouped(mask, meshDict, worldOffset, Axis.Z, z, positiveFace: true);

                for (int x = 0; x < Chunk.Size; x++)
                for (int y = 0; y < Chunk.Size; y++)
                {
                    var b = chunk.Blocks[x, y, z];
                    bool visF = b != World.BlockType.Air && IsTransparent(chunk, x, y, z - 1);
                    int tileF = visF ? World.BlockConfig.GetFaceTileIndex(b, Face.Front) : 0;
                    mask[x, y] = (visF, b, tileF);
                }
                ApplyGreedyOnMaskGrouped(mask, meshDict, worldOffset, Axis.Z, z, positiveFace: false);
            }

            return meshDict;
        }
        
        

        private void ApplyGreedyOnMaskTiled((bool visible, World.BlockType type, int tileIndex)[,] mask, List<VertexPositionNormalTexture> verts, List<int> indices, Vector3 worldOffset, Axis axis, int sliceIndex, bool positiveFace)
        {
            int dim0 = mask.GetLength(0);
            int dim1 = mask.GetLength(1);
            var used = new bool[dim0, dim1];

            for (int i = 0; i < dim0; i++)
            for (int j = 0; j < dim1; j++)
            {
                if (used[i, j]) continue;
                var cell = mask[i, j];
                if (!cell.visible) continue;

                // find width
                int w;
                for (w = 1; i + w < dim0; w++)
                {
                    var c2 = mask[i + w, j];
                    if (!c2.visible || c2.tileIndex != cell.tileIndex || c2.type != cell.type) break;
                }

                // find height
                int h;
                bool done = false;
                for (h = 1; j + h < dim1 && !done; h++)
                {
                    for (int k = 0; k < w; k++)
                    {
                        var c2 = mask[i + k, j + h];
                        if (!c2.visible || c2.tileIndex != cell.tileIndex || c2.type != cell.type) { done = true; break; }
                    }
                }
                // the loop increments h once after finding a mismatch; step back so h equals the number of good rows
                if (done) h--;

                // mark used
                for (int dx = 0; dx < w; dx++)
                for (int dy = 0; dy < h; dy++)
                    used[i + dx, j + dy] = true;

                // Build quad coordinates depending on axis
                Vector3 v0, v1, v2, v3;
                Vector3 normal;

                // Compute atlas UVs for this tile repeated w x h times
                // Each tile occupies (1/_tilesPerRow) of the atlas horizontally. We support
                // multi-row atlases by computing atlasX/Y from tileIndex.
                float tileWidth = 1f / _tilesPerRow;
                float tileHeight = 1f / _tilesPerRow; // assume square tiles; rows = cols

                float atlasX = (cell.tileIndex % _tilesPerRow) * tileWidth;
                float atlasY = (cell.tileIndex / _tilesPerRow) * tileHeight;

                // UV goes from (0,0) to (w,h) in tile units, then multiplied by tile size.
                // For vertical faces we flip the V direction so textures are upright.
                Vector2 uv0, uv1, uv2, uv3;
                if (axis == Axis.Y)
                {
                    uv0 = new Vector2(atlasX + 0 * tileWidth, atlasY + 0 * tileHeight);
                    uv1 = new Vector2(atlasX + w * tileWidth, atlasY + 0 * tileHeight);
                    uv2 = new Vector2(atlasX + w * tileWidth, atlasY + h * tileHeight);
                    uv3 = new Vector2(atlasX + 0 * tileWidth, atlasY + h * tileHeight);
                }
                else
                {
                    // flip V for vertical faces
                    uv0 = new Vector2(atlasX + 0 * tileWidth, atlasY + h * tileHeight);
                    uv1 = new Vector2(atlasX + w * tileWidth, atlasY + h * tileHeight);
                    uv2 = new Vector2(atlasX + w * tileWidth, atlasY + 0 * tileHeight);
                    uv3 = new Vector2(atlasX + 0 * tileWidth, atlasY + 0 * tileHeight);
                }

                if (axis == Axis.Y)
                {
                    int x0 = i;
                    int z0 = j;
                    int x1 = i + w;
                    int z1 = j + h;

                    if (positiveFace)
                    {
                        normal = Vector3.UnitY;
                        v0 = new Vector3(x0, sliceIndex + 1, z0) + worldOffset;
                        v1 = new Vector3(x1, sliceIndex + 1, z0) + worldOffset;
                        v2 = new Vector3(x1, sliceIndex + 1, z1) + worldOffset;
                        v3 = new Vector3(x0, sliceIndex + 1, z1) + worldOffset;
                    }
                    else
                    {
                        normal = -Vector3.UnitY;
                        v0 = new Vector3(x1, sliceIndex, z0) + worldOffset;
                        v1 = new Vector3(x0, sliceIndex, z0) + worldOffset;
                        v2 = new Vector3(x0, sliceIndex, z1) + worldOffset;
                        v3 = new Vector3(x1, sliceIndex, z1) + worldOffset;
                    }
                }
                else if (axis == Axis.X)
                {
                    int z0 = i;
                    int y0 = j;
                    int z1 = i + w;
                    int y1 = j + h;

                    if (positiveFace)
                    {
                        normal = Vector3.UnitX;
                        v0 = new Vector3(sliceIndex + 1, y0, z0) + worldOffset;
                        v1 = new Vector3(sliceIndex + 1, y0, z1) + worldOffset;
                        v2 = new Vector3(sliceIndex + 1, y1, z1) + worldOffset;
                        v3 = new Vector3(sliceIndex + 1, y1, z0) + worldOffset;
                    }
                    else
                    {
                        normal = -Vector3.UnitX;
                        v0 = new Vector3(sliceIndex, y0, z1) + worldOffset;
                        v1 = new Vector3(sliceIndex, y0, z0) + worldOffset;
                        v2 = new Vector3(sliceIndex, y1, z0) + worldOffset;
                        v3 = new Vector3(sliceIndex, y1, z1) + worldOffset;
                    }
                }
                else // Axis.Z
                {
                    int x0 = i;
                    int y0 = j;
                    int x1 = i + w;
                    int y1 = j + h;

                    if (positiveFace)
                    {
                        normal = Vector3.UnitZ;
                        v0 = new Vector3(x0, y0, sliceIndex + 1) + worldOffset;
                        v1 = new Vector3(x1, y0, sliceIndex + 1) + worldOffset;
                        v2 = new Vector3(x1, y1, sliceIndex + 1) + worldOffset;
                        v3 = new Vector3(x0, y1, sliceIndex + 1) + worldOffset;
                    }
                    else
                    {
                        normal = -Vector3.UnitZ;
                        v0 = new Vector3(x1, y0, sliceIndex) + worldOffset;
                        v1 = new Vector3(x0, y0, sliceIndex) + worldOffset;
                        v2 = new Vector3(x0, y1, sliceIndex) + worldOffset;
                        v3 = new Vector3(x1, y1, sliceIndex) + worldOffset;
                    }
                }

                int start = verts.Count;
                verts.Add(new VertexPositionNormalTexture(v0, normal, uv0));
                verts.Add(new VertexPositionNormalTexture(v1, normal, uv1));
                verts.Add(new VertexPositionNormalTexture(v2, normal, uv2));
                verts.Add(new VertexPositionNormalTexture(v3, normal, uv3));

                indices.Add(start + 0);
                indices.Add(start + 1);
                indices.Add(start + 2);
                indices.Add(start + 0);
                indices.Add(start + 2);
                indices.Add(start + 3);
            }
        }

        // Helper that applies greedy merging on a 2D mask and appends quads into per-tile lists
        private void ApplyGreedyOnMaskGrouped((bool visible, World.BlockType type, int tileIndex)[,] mask, Dictionary<int, (List<VertexPositionNormalTexture> verts, List<int> indices)> meshDict, Vector3 worldOffset, Axis axis, int sliceIndex, bool positiveFace)
        {
            int dim0 = mask.GetLength(0);
            int dim1 = mask.GetLength(1);
            var used = new bool[dim0, dim1];

            for (int i = 0; i < dim0; i++)
            for (int j = 0; j < dim1; j++)
            {
                if (used[i, j]) continue;
                var cell = mask[i, j];
                if (!cell.visible) continue;

                // find width
                int w;
                for (w = 1; i + w < dim0; w++)
                {
                    var c2 = mask[i + w, j];
                    if (!c2.visible || c2.tileIndex != cell.tileIndex || c2.type != cell.type) break;
                }

                // find height
                int h;
                bool done = false;
                for (h = 1; j + h < dim1 && !done; h++)
                {
                    for (int k = 0; k < w; k++)
                    {
                        var c2 = mask[i + k, j + h];
                        if (!c2.visible || c2.tileIndex != cell.tileIndex || c2.type != cell.type) { done = true; break; }
                    }
                }
                // the loop increments h once after finding a mismatch; step back so h equals the number of good rows
                if (done) h--;

                // mark used
                for (int dx = 0; dx < w; dx++)
                for (int dy = 0; dy < h; dy++)
                    used[i + dx, j + dy] = true;

                // Build quad coordinates depending on axis
                Vector3 v0, v1, v2, v3;
                Vector3 normal;

                // Per-tile UVs: we will use tile-local repeated UVs (0..w, 0..h).
                // For vertical faces (Axis.X or Axis.Z) the V orientation needs to be flipped
                // relative to horizontal (Y) faces so the texture appears upright.
                Vector2 uv0, uv1, uv2, uv3;
                if (axis == Axis.Y)
                {
                    uv0 = new Vector2(0, 0);
                    uv1 = new Vector2(w, 0);
                    uv2 = new Vector2(w, h);
                    uv3 = new Vector2(0, h);
                }
                else
                {
                    // flip V for vertical faces
                    uv0 = new Vector2(0, h);
                    uv1 = new Vector2(w, h);
                    uv2 = new Vector2(w, 0);
                    uv3 = new Vector2(0, 0);
                }

                if (axis == Axis.Y)
                {
                    int x0 = i;
                    int z0 = j;
                    int x1 = i + w;
                    int z1 = j + h;

                    if (positiveFace)
                    {
                        normal = Vector3.UnitY;
                        v0 = new Vector3(x0, sliceIndex + 1, z0) + worldOffset;
                        v1 = new Vector3(x1, sliceIndex + 1, z0) + worldOffset;
                        v2 = new Vector3(x1, sliceIndex + 1, z1) + worldOffset;
                        v3 = new Vector3(x0, sliceIndex + 1, z1) + worldOffset;
                    }
                    else
                    {
                        normal = -Vector3.UnitY;
                        v0 = new Vector3(x1, sliceIndex, z0) + worldOffset;
                        v1 = new Vector3(x0, sliceIndex, z0) + worldOffset;
                        v2 = new Vector3(x0, sliceIndex, z1) + worldOffset;
                        v3 = new Vector3(x1, sliceIndex, z1) + worldOffset;
                    }
                }
                else if (axis == Axis.X)
                {
                    int z0 = i;
                    int y0 = j;
                    int z1 = i + w;
                    int y1 = j + h;

                    if (positiveFace)
                    {
                        normal = Vector3.UnitX;
                        v0 = new Vector3(sliceIndex + 1, y0, z0) + worldOffset;
                        v1 = new Vector3(sliceIndex + 1, y0, z1) + worldOffset;
                        v2 = new Vector3(sliceIndex + 1, y1, z1) + worldOffset;
                        v3 = new Vector3(sliceIndex + 1, y1, z0) + worldOffset;
                    }
                    else
                    {
                        normal = -Vector3.UnitX;
                        v0 = new Vector3(sliceIndex, y0, z1) + worldOffset;
                        v1 = new Vector3(sliceIndex, y0, z0) + worldOffset;
                        v2 = new Vector3(sliceIndex, y1, z0) + worldOffset;
                        v3 = new Vector3(sliceIndex, y1, z1) + worldOffset;
                    }
                }
                else // Axis.Z
                {
                    int x0 = i;
                    int y0 = j;
                    int x1 = i + w;
                    int y1 = j + h;

                    if (positiveFace)
                    {
                        normal = Vector3.UnitZ;
                        v0 = new Vector3(x0, y0, sliceIndex + 1) + worldOffset;
                        v1 = new Vector3(x1, y0, sliceIndex + 1) + worldOffset;
                        v2 = new Vector3(x1, y1, sliceIndex + 1) + worldOffset;
                        v3 = new Vector3(x0, y1, sliceIndex + 1) + worldOffset;
                    }
                    else
                    {
                        normal = -Vector3.UnitZ;
                        v0 = new Vector3(x1, y0, sliceIndex) + worldOffset;
                        v1 = new Vector3(x0, y0, sliceIndex) + worldOffset;
                        v2 = new Vector3(x0, y1, sliceIndex) + worldOffset;
                        v3 = new Vector3(x1, y1, sliceIndex) + worldOffset;
                    }
                }

                int tileIndex = cell.tileIndex;

                // Ensure correct winding: vertices must be counter-clockwise when viewed from outside (in direction of normal)
                Vector3 edge1 = v1 - v0;
                Vector3 edge2 = v2 - v0;
                Vector3 computedNormal = Vector3.Cross(edge1, edge2);
                if (Vector3.Dot(computedNormal, normal) < 0)
                {
                    // swap v1 and v3
                    var tmpV = v1; v1 = v3; v3 = tmpV;
                    // swap uv1 and uv3
                    var tmpUV = uv1; uv1 = uv3; uv3 = tmpUV;
                }

                var entry = meshDict.ContainsKey(tileIndex) ? meshDict[tileIndex] : (new List<VertexPositionNormalTexture>(), new List<int>());
                int start = entry.Item1.Count;
                entry.Item1.Add(new VertexPositionNormalTexture(v0, normal, uv0));
                entry.Item1.Add(new VertexPositionNormalTexture(v1, normal, uv1));
                entry.Item1.Add(new VertexPositionNormalTexture(v2, normal, uv2));
                entry.Item1.Add(new VertexPositionNormalTexture(v3, normal, uv3));

                entry.Item2.Add(start + 0);
                entry.Item2.Add(start + 1);
                entry.Item2.Add(start + 2);
                entry.Item2.Add(start + 0);
                entry.Item2.Add(start + 2);
                entry.Item2.Add(start + 3);

                meshDict[tileIndex] = entry;
            }
        }

        // Slice the atlas Texture2D into individual tile textures (square tiles) using _tilesPerRow
        private void SliceAtlasIntoTiles()
        {
            if (_atlas == null) return;
            int tilePx = Math.Max(1, _atlas.Width / _tilesPerRow);
            int rows = Math.Max(1, _atlas.Height / tilePx);
            int total = rows * _tilesPerRow;
            _tileTextures = new Texture2D[total];

            for (int t = 0; t < total; t++)
            {
                int col = t % _tilesPerRow;
                int row = t / _tilesPerRow;
                var rect = new Rectangle(col * tilePx, row * tilePx, tilePx, tilePx);
                Color[] pixels = new Color[tilePx * tilePx];
                try
                {
                    _atlas.GetData(0, rect, pixels, 0, pixels.Length);
                    var tex = new Texture2D(_device, tilePx, tilePx, false, SurfaceFormat.Color);
                    tex.SetData(pixels);
                    _tileTextures[t] = tex;
                }
                catch
                {
                    _tileTextures[t] = null;
                }
            }
        }

        private void AddBlockFace(List<VertexPositionNormalTexture> verts, List<int> indices, Vector3 basePos, Face face, World.BlockType block, Vector3 normal)
        {
            var faceUV = World.BlockConfig.GetFaceUV(block, face);

            // If configured, flip vertical UVs for side faces so textures appear upright.
            if (_flipSideUVs && (face == Face.Left || face == Face.Right || face == Face.Front || face == Face.Back))
            {
                // faceUV order: [bottom-left, bottom-right, top-right, top-left]
                // swap bottom<->top to flip vertically
                var tmp0 = faceUV[0];
                var tmp1 = faceUV[1];
                faceUV[0] = faceUV[3];
                faceUV[1] = faceUV[2];
                faceUV[2] = tmp1;
                faceUV[3] = tmp0;
            }
            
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

        // Per-chunk GPU mesh container. Holds one or more per-texture meshes
        private class ChunkMesh
        {
            public readonly List<PerTextureMesh> PerMeshes;
            public int Checksum { get; }

            public ChunkMesh(List<PerTextureMesh> perMeshes, int checksum)
            {
                PerMeshes = perMeshes ?? new List<PerTextureMesh>();
                Checksum = checksum;
            }

            public void Dispose()
            {
                if (PerMeshes == null) return;
                foreach (var m in PerMeshes)
                {
                    try { m.VertexBuffer?.Dispose(); } catch { }
                    try { m.IndexBuffer?.Dispose(); } catch { }
                }
            }

            // Single per-texture mesh container
            public class PerTextureMesh
            {
                public int TileIndex { get; }
                public VertexBuffer VertexBuffer { get; }
                public IndexBuffer IndexBuffer { get; }
                public int PrimitiveCount { get; }

                public PerTextureMesh(int tileIndex, VertexBuffer vb, IndexBuffer ib, int primitiveCount)
                {
                    TileIndex = tileIndex;
                    VertexBuffer = vb;
                    IndexBuffer = ib;
                    PrimitiveCount = primitiveCount;
                }
            }
        }
    }
}
