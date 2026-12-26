using System.Numerics;

namespace YMM43D.Graphics.Models.Presets
{
    internal static class Limb
    {
        private const float Longest = 0.9999f;
        private const float TinyAxis = 1e-10f;

        public static Matrix4x4 Turn(in Vector3 axis, float degrees) => Matrix4x4.CreateFromAxisAngle(axis, float.DegreesToRadians(degrees));

        public static Matrix4x4 Turn(in Vector3 angles) => Turn(Vector3.UnitX, angles.X) * Turn(Vector3.UnitZ, angles.Z) * Turn(Vector3.UnitY, angles.Y);

        public static Matrix4x4 Frame(in Vector3 along, in Vector3 toward)
        {
            var x = Vector3.Normalize(along);
            var side = Vector3.Cross(x, toward);

            if (side.LengthSquared() <= TinyAxis)
                side = Vector3.Cross(x, MathF.Abs(x.Z) < 0.9f ? Vector3.UnitZ : Vector3.UnitX);

            var z = Vector3.Normalize(side);
            var y = Vector3.Cross(z, x);

            return new Matrix4x4(x.X, x.Y, x.Z, 0f, y.X, y.Y, y.Z, 0f, z.X, z.Y, z.Z, 0f, 0f, 0f, 0f, 1f);
        }

        public static Matrix4x4 Between(in Matrix4x4 rest, in Matrix4x4 onto) => Matrix4x4.Transpose(rest) * onto;

        public static Matrix4x4 Blend(in Matrix4x4 from, in Matrix4x4 onto, float amount)
            => Matrix4x4.CreateFromQuaternion(Quaternion.Slerp(Quaternion.CreateFromRotationMatrix(from), Quaternion.CreateFromRotationMatrix(onto), amount));

        public static Matrix4x4 Aimed(in Vector3 from, in Vector3 onto)
        {
            var axis = Vector3.Cross(from, onto);

            if (axis.LengthSquared() <= TinyAxis)
                return Matrix4x4.Identity;

            var cos = Vector3.Dot(Vector3.Normalize(from), Vector3.Normalize(onto));

            return Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Acos(Math.Clamp(cos, -1f, 1f)));
        }

        public static (Vector3 Upper, Vector3 Lower) Bend(in Vector3 root, in Vector3 goal, float upper, float lower, in Vector3 pole)
        {
            var way = goal - root;
            var reach = Math.Clamp(way.Length(), MathF.Abs(upper - lower) + upper * 0.01f, (upper + lower) * Longest);
            var along = Vector3.Normalize(way);
            var aside = Vector3.Normalize(pole - along * Vector3.Dot(pole, along));
            var cos = Math.Clamp((upper * upper + reach * reach - lower * lower) / (2f * upper * reach), -1f, 1f);
            var first = along * cos + aside * MathF.Sqrt(1f - cos * cos);

            return (first, Vector3.Normalize(along * reach - first * upper));
        }
    }
}
