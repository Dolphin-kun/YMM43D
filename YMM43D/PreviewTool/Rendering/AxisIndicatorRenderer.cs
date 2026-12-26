using System.Numerics;
using Vortice.Direct3D11;
using Vortice.Mathematics;
using YMM43D.Commons;
using YMM43D.Graphics;
using YMM43D.Graphics.Materials;
using YMM43D.Graphics.Meshes;

namespace YMM43D.PreviewTool.Rendering
{
    internal sealed class AxisIndicatorRenderer : IDisposable
    {
        private const float PositiveArm = 1f;

        private const float NegativeArm = 0.45f;
        private const float CapRadius = 0.17f;
        private const float ViewSize = 2.7f;
        private const float ViewDistance = 4f;
        private const float SizeRatio = 0.2f;
        private const float MinSize = 52f;
        private const float MaxSize = 108f;
        private const float Margin = 10f;
        private const float PickSlop = 1.6f;
        private const float MinPickRadius = 8f;

        private static readonly (Vector3 Tip, ViewDirection Direction)[] Tips =
        [
            (Vector3.UnitX * PositiveArm, ViewDirection.Right),
            (Vector3.UnitY * PositiveArm, ViewDirection.Top),
            (Vector3.UnitZ * PositiveArm, ViewDirection.Front),
            (-Vector3.UnitX * NegativeArm, ViewDirection.Left),
            (-Vector3.UnitY * NegativeArm, ViewDirection.Bottom),
            (-Vector3.UnitZ * NegativeArm, ViewDirection.Back),
        ];

        private readonly DeviceResourceCache<IndicatorResources> resources;

        private Matrix4x4? lastTransform;
        private Vector2 lastOrigin;
        private float lastSize;

        public AxisIndicatorRenderer()
        {
            resources = new DeviceResourceCache<IndicatorResources>(device => new IndicatorResources(device));
        }

        public void Place(in CameraPose pose, float width, float height)
        {
            lastTransform = null;

            if (width <= 0f || height <= 0f)
                return;

            var size = Math.Clamp(MathF.Min(width, height) * SizeRatio, MinSize, MaxSize);
            if (size + Margin * 2f > width || size + Margin * 2f > height)
                return;

            var forward = Vector3.Transform(new Vector3(0f, 0f, -1f), pose.Rotation);
            var up = Vector3.Transform(Vector3.UnitY, pose.Rotation);

            var view = Matrix4x4.CreateLookAt(-forward * ViewDistance, Vector3.Zero, up);
            var projection = Matrix4x4.CreateOrthographic(ViewSize, ViewSize, 0.1f, ViewDistance * 2f);

            lastTransform = view * projection;
            lastOrigin = new Vector2(width - size - Margin, height - size - Margin);
            lastSize = size;
        }

        public void Draw(in Render3DContext render, float width, float height, float pixelScale)
        {
            if (lastTransform is not { } transform)
                return;

            var shared = resources.Get(render.Device);
            var settings = new DrawSettings { IgnoreDepth = true, SkipDepthWrite = true };

            render.Context.RSSetViewport(new Viewport(lastOrigin.X * pixelScale, lastOrigin.Y * pixelScale, lastSize * pixelScale, lastSize * pixelScale));

            foreach (var (_, line, cap) in shared.Axes.OrderByDescending(shown => Vector4.Transform(shown.Axis, transform).Z))
            {
                shared.Lines.Draw(render.Context, TransformConstants.CreateUnlit(transform, 1f), settings, line);
                shared.Dots.Draw(render.Context, Dot.Constants(transform, CapRadius / ViewSize * lastSize, new Vector2(lastSize)), settings, cap);
            }

            render.Context.RSSetViewport(new Viewport(0, 0, width * pixelScale, height * pixelScale));
        }

        public ViewDirection? Pick(Vector2 position)
        {
            if (lastTransform is not { } transform)
                return null;

            var radius = MathF.Max(CapRadius / ViewSize * lastSize * PickSlop, MinPickRadius);

            ViewDirection? found = null;
            var nearest = radius;

            foreach (var (tip, direction) in Tips)
            {
                var clip = Vector4.Transform(new Vector4(tip, 1f), transform);
                var spot = lastOrigin + new Vector2(clip.X + 1f, 1f - clip.Y) / 2f * lastSize;
                var distance = Vector2.Distance(position, spot);

                if (distance >= nearest)
                    continue;

                nearest = distance;
                found = direction;
            }

            return found;
        }

        public void Dispose() => resources.Dispose();

        private sealed class IndicatorResources(ID3D11Device device) : IDisposable
        {
            public RenderPipeline<TransformConstants> Lines { get; } = new(device, Vertex.InputElements, new VertexColorMaterial(device));

            public RenderPipeline<TransformConstants> Dots { get; } = new(device, Vertex.InputElements, new DotMaterial(device));

            public (Vector3 Axis, LineMesh Line, FillMesh Cap)[] Axes { get; } =
            [
                Build(device, Vector3.UnitX, AxisColors.X),
                Build(device, Vector3.UnitY, AxisColors.Y),
                Build(device, Vector3.UnitZ, AxisColors.Z),
            ];

            private static (Vector3 Axis, LineMesh Line, FillMesh Cap) Build(ID3D11Device device, Vector3 axis, Color4 color)
                => (axis, new LineMesh(device, [-axis * NegativeArm, axis * PositiveArm], color), Dot.At(device, axis * PositiveArm, color));

            public void Dispose()
            {
                foreach (var (_, line, cap) in Axes)
                {
                    line.Dispose();
                    cap.Dispose();
                }

                Lines.Dispose();
                Dots.Dispose();
            }
        }
    }
}
