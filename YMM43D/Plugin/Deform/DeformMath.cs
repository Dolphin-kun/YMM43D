using System.Numerics;

namespace YMM43D.Plugin.Deform
{
    public static class DeformMath
    {
        public static Vector2 Turn(Vector2 v, float angle)
        {
            var (s, c) = MathF.SinCos(angle);

            return new Vector2(v.X * c - v.Y * s, v.X * s + v.Y * c);
        }

        public static Vector3 PieceNoise(Vector3 piece, float seed)
        {
            var p = piece * 127.1f + new Vector3(seed);

            return new Vector3(
                Fraction(MathF.Sin(Vector3.Dot(p, new Vector3(12.9898f, 78.233f, 37.719f))) * 43758.5453f),
                Fraction(MathF.Sin(Vector3.Dot(p, new Vector3(93.9898f, 67.345f, 24.113f))) * 43758.5453f),
                Fraction(MathF.Sin(Vector3.Dot(p, new Vector3(45.1641f, 19.873f, 83.155f))) * 43758.5453f));
        }

        public static Vector3 RotateAround(Vector3 position, Vector3 axis, float angle)
        {
            var (s, c) = MathF.SinCos(angle);

            return position * c + Vector3.Cross(axis, position) * s + axis * Vector3.Dot(axis, position) * (1f - c);
        }

        public static Vector3 SafeNormalize(Vector3 value, Vector3 fallback)
            => value.LengthSquared() > 1e-20f ? Vector3.Normalize(value) : fallback;

        private static float Fraction(float value) => value - MathF.Floor(value);
    }
}
