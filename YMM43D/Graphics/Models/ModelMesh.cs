using System.Numerics;
using Vortice.DXGI;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.Mathematics;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Graphics.Models
{
    public sealed class ModelMesh : IDisposable
    {
        private readonly DisposeCollector disposer = new();

        public ModelData Source { get; }

        public Vector4 Tint { get; }

        public IReadOnlyList<ModelImage?> Replacements { get; }

        public IReadOnlyList<(IMesh Mesh, ModelTextures Textures, ModelPart Part)> Parts { get; }

        public ModelMesh(
            ID3D11Device device,
            ID3D11DeviceContext context,
            ModelData source,
            Vector4 tint,
            IReadOnlyList<ModelImage?>? replacements = null)
        {
            Source = source;
            Tint = tint;
            Replacements = replacements ?? [];

            var vertices = (Vertex[])source.Vertices.Clone();
            var painted = new bool[vertices.Length];

            foreach (var part in source.Parts)
            {
                var color = part.Color * tint;

                for (var i = part.IndexStart; i < part.IndexStart + part.IndexCount; i++)
                {
                    var index = source.Indices[i];

                    if (painted[index])
                        continue;

                    painted[index] = true;

                    ref var vertex = ref vertices[index];
                    vertex.Color = new Color4(vertex.Color.ToVector4() * color);
                }
            }

            var vertexBuffer = source.IsDeformed
                ? D3D11Buffers.Create(device, Skinned(vertices, source), BindFlags.VertexBuffer)
                : D3D11Buffers.Create(device, vertices, BindFlags.VertexBuffer);

            disposer.Collect(vertexBuffer);

            var shared = SharedTextures.For(device);
            var textures = Array.ConvertAll(source.Images, Take);
            var replaced = Replacements.Take(source.Materials.Length).Select(image => image is null ? null : Take(image)).ToArray();

            var parts = new List<(IMesh, ModelTextures, ModelPart)>();

            foreach (var part in source.Parts)
            {
                var indices = source.Indices.AsSpan(part.IndexStart, part.IndexCount).ToArray();
                var mesh = new PartMesh(vertexBuffer, D3D11Buffers.Create(device, indices, BindFlags.IndexBuffer), indices.Length, source.IsDeformed);
                disposer.Collect(mesh);

                var texture = At(replaced, part.Material) ?? At(textures, part.Image);
                var surface = part.Surface;

                parts.Add((
                    mesh,
                    new ModelTextures(
                        texture?.View,
                        At(textures, surface.BumpImage)?.View,
                        At(textures, surface.GlowImage)?.View,
                        At(textures, surface.FeelImage)?.View,
                        At(textures, surface.ShadeImage)?.View,
                        At(textures, surface.SphereImage)?.View,
                        texture?.IsFaint ?? false),
                    part));
            }

            Parts = parts;

            SharedTextures.Texture? Take(ModelImage image)
            {
                var taken = shared.Take(context, image);

                if (taken is not null)
                    disposer.Collect(taken);

                return taken;
            }
        }

        private static SharedTextures.Texture? At(SharedTextures.Texture?[] textures, int index)
            => index >= 0 && index < textures.Length ? textures[index] : null;

        private static SkinnedVertex[] Skinned(Vertex[] vertices, ModelData source)
        {
            var skinned = new SkinnedVertex[vertices.Length];

            for (var i = 0; i < vertices.Length; i++)
            {
                var influence = source.HasBones ? source.Influences[i] : ModelInfluence.None;

                skinned[i] = new SkinnedVertex(vertices[i], influence.Bone0, influence.Bone1, influence.Bone2, influence.Bone3, influence.Weights);
            }

            return skinned;
        }

        public void Dispose() => disposer.Dispose();

        private sealed class PartMesh(
            ID3D11Buffer vertexBuffer, ID3D11Buffer indexBuffer, int count, bool skinned) : IMesh
        {
            public ID3D11Buffer VertexBuffer { get; } = vertexBuffer;

            public ID3D11Buffer? IndexBuffer { get; } = indexBuffer;

            public int DrawCount { get; } = count;

            public int VertexStride => skinned ? SkinnedVertex.Stride : Vertex.Stride;

            public InputElementDescription[] InputElements => skinned ? SkinnedVertex.InputElements : Vertex.InputElements;

            public PrimitiveTopology Topology => PrimitiveTopology.TriangleList;

            public Format IndexFormat => Format.R32_UInt;

            public void Dispose() => IndexBuffer?.Dispose();
        }
    }
}
