using System.Numerics;

namespace YMM43D.Commons
{
    internal static class MatrixExtensions
    {
        private const float TinyShift = 1e-4f;

        public static bool IsAlike(this in Matrix4x4 a, in Matrix4x4 b, float slack)
            => IsClose(a.X.AsVector3(), b.X.AsVector3(), slack, 0f)
            && IsClose(a.Y.AsVector3(), b.Y.AsVector3(), slack, 0f)
            && IsClose(a.Z.AsVector3(), b.Z.AsVector3(), slack, 0f)
            && IsClose(a.Translation, b.Translation, slack, TinyShift);

        private static bool IsClose(in Vector3 a, in Vector3 b, float slack, float least)
            => Vector3.Distance(a, b) <= MathF.Max(MathF.Max(a.Length(), b.Length()) * slack, least);
    }
}
