using System.Numerics;

namespace YMM43D.Commons
{
    public static class Rotation3D
    {
        private const float TinyAxis = 1e-20f;

        public static float Wrap(float degrees) => degrees - 360f * MathF.Round(degrees / 360f);

        public static Matrix4x4 ForCamera(float yaw, float pitch, float roll)
            => Matrix4x4.CreateRotationZ(float.DegreesToRadians(roll))
             * Matrix4x4.CreateRotationX(float.DegreesToRadians(pitch))
             * Matrix4x4.CreateRotationY(float.DegreesToRadians(yaw));

        public static Matrix4x4 ForObject(float x, float y, float z)
            => Matrix4x4.CreateRotationX(float.DegreesToRadians(x))
             * Matrix4x4.CreateRotationY(float.DegreesToRadians(y))
             * Matrix4x4.CreateRotationZ(float.DegreesToRadians(z));

        public static Vector3 Nearest(in Vector3 angles, in Vector3 near)
        {
            var one = near + Wrapped(angles - near);
            var other = near + Wrapped(new Vector3(angles.X + 180f, 180f - angles.Y, angles.Z + 180f) - near);

            return Vector3.DistanceSquared(one, near) <= Vector3.DistanceSquared(other, near) ? one : other;
        }

        public static Matrix4x4 Of(in Matrix4x4 matrix)
        {
            var x = Straight(new Vector3(matrix.M11, matrix.M12, matrix.M13), Vector3.UnitX);
            var row = new Vector3(matrix.M21, matrix.M22, matrix.M23);
            var y = Straight(row - x * Vector3.Dot(row, x), Vector3.UnitY);
            var z = Vector3.Cross(x, y);

            return new Matrix4x4(x.X, x.Y, x.Z, 0f, y.X, y.Y, y.Z, 0f, z.X, z.Y, z.Z, 0f, 0f, 0f, 0f, 1f);
        }

        private static Vector3 Straight(in Vector3 value, in Vector3 fallback) => value.LengthSquared() > TinyAxis ? Vector3.Normalize(value) : fallback;

        private static Vector3 Wrapped(in Vector3 degrees) => new(Wrap(degrees.X), Wrap(degrees.Y), Wrap(degrees.Z));

        public static Vector3 ToAngles(in Matrix4x4 rotation)
        {
            var y = MathF.Asin(Math.Clamp(-rotation.M13, -1f, 1f));

            var (x, z) = MathF.Abs(MathF.Cos(y)) < 1e-6f
                ? (MathF.Atan2(-rotation.M32, rotation.M22), 0f)
                : (MathF.Atan2(rotation.M23, rotation.M33), MathF.Atan2(rotation.M12, rotation.M11));

            return new Vector3(float.RadiansToDegrees(x), float.RadiansToDegrees(y), float.RadiansToDegrees(z));
        }
    }
}
