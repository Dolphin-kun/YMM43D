using System.Numerics;
using Vortice.Direct3D11;
using Vortice.Mathematics;
using YMM43D.Graphics;

namespace YMM43D.PreviewTool.Rendering
{
    internal static class Dot
    {
        private const float LiftRatio = 1.5f;

        private static readonly Vector2[] Corners = [new(-1f, -1f), new(1f, -1f), new(1f, 1f), new(-1f, -1f), new(1f, 1f), new(-1f, 1f)];

        public static void Add(List<Vertex> into, in Vector3 at, Color4 color)
        {
            foreach (var corner in Corners)
                into.Add(new Vertex(at, color, corner));
        }

        public static FillMesh At(ID3D11Device device, in Vector3 at, Color4 color)
        {
            var vertices = new List<Vertex>();

            Add(vertices, at, color);

            return new FillMesh(device, [.. vertices]);
        }

        public static TransformConstants Constants(in Matrix4x4 transform, float radius, in Vector2 viewSize, float lift = 0f)
        {
            var constants = TransformConstants.CreateUnlit(transform, 1f);

            constants.Surface = new Vector4(0f, radius * 2f / viewSize.X, radius * 2f / viewSize.Y, lift);

            return constants;
        }

        public static float Lift(in Matrix4x4 projection, float radius, float viewHeight)
        {
            var toward = radius * 2f / viewHeight / projection.M22 * LiftRatio;

            return projection.M44 == 0f ? projection.M43 * toward / (1f - toward) : projection.M33 * toward;
        }
    }
}
