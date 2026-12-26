using System.Numerics;

namespace YMM43D.Graphics.Models
{
    public sealed record ModelSpringLimit(Vector3 X, Vector3 Y, Vector3 Z, Vector3 Least, Vector3 Most)
    {
        internal Vector3 Hold(in Vector3 axis, in Vector3 aim)
        {
            var side = Vector3.Cross(axis, aim);
            var sine = side.Length();
            var angle = MathF.Atan2(sine, Vector3.Dot(axis, aim));

            if (sine < 1e-6f)
                return angle < 1f ? aim : axis;

            var turn = side * (angle / sine);
            var held = X * Within(turn, X, Least.X, Most.X) + Y * Within(turn, Y, Least.Y, Most.Y) + Z * Within(turn, Z, Least.Z, Most.Z);
            var size = held.Length();

            return size > 1e-6f ? Vector3.Transform(axis, Quaternion.CreateFromAxisAngle(held / size, size)) : axis;
        }

        private static float Within(in Vector3 turn, in Vector3 around, float least, float most)
            => Math.Clamp(Vector3.Dot(turn, around), least, most);
    }
}
