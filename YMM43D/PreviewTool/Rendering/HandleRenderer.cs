using System.Numerics;
using Vortice.Direct3D11;
using Vortice.Mathematics;
using YMM43D.Commons;
using YMM43D.Graphics;

namespace YMM43D.PreviewTool.Rendering
{
    internal sealed class HandleRenderer : IDisposable
    {
        private static readonly Color4 PointColor = new(1f, 0.62f, 0.16f, 1f);

        private const float Radius = 5f;

        public const float GrabThreshold = 10f;

        private readonly DeviceResourceCache<HandleResources> resources;

        public HandleRenderer()
        {
            resources = new DeviceResourceCache<HandleResources>(device => new HandleResources(device));
        }

        public void Draw(in Render3DContext render, IReadOnlyList<Vector3> points, in Vector2 viewSize)
        {
            if (points.Count == 0 || !resources.TryGet(render.Device, out var shared))
                return;

            var settings = new DrawSettings { IgnoreDepth = true };

            foreach (var point in points)
            {
                shared.Pipeline.Draw(
                    render.Context,
                    Dot.Constants(render.GetWorldViewProjection(Matrix4x4.CreateTranslation(point)), Radius, viewSize),
                    settings,
                    shared.Marker);
            }
        }

        public void Dispose() => resources.Dispose();

        private sealed class HandleResources(ID3D11Device device) : IDisposable
        {
            public RenderPipeline<TransformConstants> Pipeline { get; } = new(device, Vertex.InputElements, new DotMaterial(device));

            public FillMesh Marker { get; } = Dot.At(device, Vector3.Zero, PointColor);

            public void Dispose()
            {
                Marker.Dispose();
                Pipeline.Dispose();
            }
        }
    }
}
