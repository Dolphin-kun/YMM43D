using System.Numerics;

namespace YMM43D.Graphics.Models.Presets
{
    internal static class Standing
    {
        public const float Cycle = 8f;

        public static Posture At(HumanBody body, float time)
        {
            var sway = MathF.Sin(time / Cycle * MathF.Tau);
            var swing = 1f - MathF.Cos(time / Cycle * MathF.Tau);
            var breath = MathF.Sin(time / Cycle * MathF.Tau * 2f);
            var after = 1f - MathF.Cos(time / Cycle * MathF.Tau * 2f);
            var arm = ArmPose.Swing(3f + after * 0.6f, body.Hang + breath * 0.9f, 15f, 13f + breath * 1.2f, flex: 5f);

            return new Posture(
                new Vector3(sway * 0.012f, 0f, 0f),
                new Vector3(0f, sway * 1.2f, sway * 0.9f),
                new Vector3(breath * -1.1f, sway * -0.8f, sway * -0.8f),
                new Vector3(breath * 0.5f + after * 0.4f, swing * 1.2f, sway),
                arm,
                arm,
                new FootPose(Vector3.Zero),
                new FootPose(Vector3.Zero));
        }
    }
}
