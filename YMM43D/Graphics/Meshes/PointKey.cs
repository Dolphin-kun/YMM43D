using System.Numerics;

namespace YMM43D.Graphics.Meshes
{
    internal readonly record struct PointKey(long X, long Y, long Z)
    {
        public const float Weld = 1e-4f;

        public static PointKey Of(in Vector3 point, float weld = Weld) => new((long)MathF.Round(point.X / weld), (long)MathF.Round(point.Y / weld), (long)MathF.Round(point.Z / weld));
    }
}
