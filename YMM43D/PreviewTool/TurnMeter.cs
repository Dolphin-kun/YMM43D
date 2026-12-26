using System.Numerics;

namespace YMM43D.PreviewTool
{
    internal sealed class TurnMeter
    {
        private float last;
        private float turned;

        public Vector2 Center { get; private set; }

        public void Begin(in Vector2 center, in Vector2 at)
        {
            Center = center;
            turned = 0f;
            last = 0f;
            last = AngleOf(at);
        }

        public void Follow(in Vector2 at)
        {
            var angle = AngleOf(at);
            var step = angle - last;

            last = angle;
            turned += step - MathF.Tau * MathF.Round(step / MathF.Tau);
        }

        public float Degrees(in Vector3 axis, in Vector3 toward) => float.RadiansToDegrees(Vector3.Dot(axis, toward) >= 0f ? -turned : turned);

        private float AngleOf(in Vector2 at)
        {
            var away = at - Center;

            return away.LengthSquared() < 1e-6f ? last : MathF.Atan2(away.Y, away.X);
        }
    }
}
