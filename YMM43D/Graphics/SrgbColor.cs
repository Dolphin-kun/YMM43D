using System.Numerics;

namespace YMM43D.Graphics
{
    internal static class SrgbColor
    {
        public static Vector3 FromLinear(Vector3 color) => new(Encode(color.X), Encode(color.Y), Encode(color.Z));

        public static Vector3 ToLinear(Vector3 color) => new(Decode(color.X), Decode(color.Y), Decode(color.Z));

        private static float Encode(float value)
            => value <= 0.0031308f ? value * 12.92f : 1.055f * MathF.Pow(value, 1f / 2.4f) - 0.055f;

        private static float Decode(float value)
            => value <= 0.04045f ? value / 12.92f : MathF.Pow((value + 0.055f) / 1.055f, 2.4f);
    }
}
