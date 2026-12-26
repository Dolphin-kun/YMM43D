using System.Numerics;

namespace YMM43D.Graphics.Models.Presets
{
    internal static class Gait
    {
        private const float Moment = 0.004f;

        public static Posture Walk(HumanBody body, float phase)
        {
            var twice = MathF.Cos((phase - 0.3f) * MathF.Tau * 2f);
            var side = MathF.Cos(phase * MathF.Tau);
            var over = MathF.Sin((phase - 0.03f) * MathF.Tau);

            return new Posture(
                new Vector3(over * 0.022f, -0.0255f + twice * 0.0155f, 0f),
                new Vector3(3f, side * -5f, over * 3.5f),
                new Vector3(3f + twice * -1f, side * 6f, over * -1.5f),
                new Vector3(2f + twice * 0.8f, side * 1.5f, over * -0.8f),
                Swinging(phase + 0.5f),
                Swinging(phase),
                Step(body.Leg, phase, 0.62f, 0.29f, 1.12f, 0.45f, 0.05f, 0.62f, Pitch),
                Step(body.Leg, phase + 0.5f, 0.62f, 0.29f, 1.12f, 0.45f, 0.05f, 0.62f, Pitch));

            ArmPose Swinging(float at)
            {
                var forward = MathF.Cos(at * MathF.Tau);
                var late = MathF.Cos((at - 0.07f) * MathF.Tau);

                return ArmPose.Swing(-2f + forward * 21f, body.Hang - MathF.Abs(forward) * 1.5f, 12f + late * 5f, 24f + late * 12f, flex: 6f - late * 5f, curl: 22f);
            }

            static float Pitch(float at) => Curve.Loop(at, (0f, -18f), (0.09f, 0f), (0.34f, 0f), (0.5f, 14f), (0.62f, 44f), (0.69f, 52f), (0.86f, -4f), (0.96f, -20f));
        }

        public static Posture Run(HumanBody body, float phase)
        {
            var twice = MathF.Cos((phase - 0.44f) * MathF.Tau * 2f);
            var side = MathF.Cos(phase * MathF.Tau);
            var over = MathF.Sin((phase - 0.02f) * MathF.Tau);

            return new Posture(
                new Vector3(over * 0.012f, -0.056f + twice * 0.036f, 0f),
                new Vector3(8f, side * -7f, over * 3f),
                new Vector3(13f + twice * -1.5f, side * 9f, over * -1.5f),
                new Vector3(3f + twice * 1f, side * 2f, 0f),
                Swinging(phase + 0.5f),
                Swinging(phase),
                Step(body.Leg, phase, 0.38f, 0.18f, 1.55f, 0.5f, 0.38f, 0.75f, Pitch),
                Step(body.Leg, phase + 0.5f, 0.38f, 0.18f, 1.55f, 0.5f, 0.38f, 0.75f, Pitch));

            ArmPose Swinging(float at)
            {
                var forward = MathF.Cos(at * MathF.Tau);
                var late = MathF.Cos((at - 0.06f) * MathF.Tau);

                return ArmPose.Swing(-8f + forward * 38f, body.Hang + 5f, 30f + late * 10f, 92f + late * 12f, flex: 4f, curl: 45f);
            }

            static float Pitch(float at) => Curve.Loop(at, (0f, -8f), (0.06f, 0f), (0.18f, 0f), (0.38f, 50f), (0.6f, 98f), (0.82f, 28f), (0.94f, -6f));
        }

        private static FootPose Step(HumanLeg leg, float phase, float off, float reach, float span, float narrow, float lift, float early, Func<float, float> pitchOf)
        {
            var at = phase - MathF.Floor(phase);
            var pitch = Pitch(at);

            if (at <= off)
                return new FootPose(Planted(at), pitch, MathF.Max(pitch, 0f));

            var swing = 1f - off;
            var u = (at - off) / swing;
            var leaving = (Planted(off) - Planted(off - Moment)) * (swing / Moment);
            var arriving = (Planted(Moment) - Planted(0f)) * (swing / Moment);
            var clear = MathF.Sin(MathF.Pow(u, early) * MathF.PI);

            return new FootPose(Between(u, Planted(off), Planted(0f), leaving, arriving) + new Vector3(0f, clear * clear * lift, 0f), pitch, Pitch(off) * (1f - u) * (1f - u));

            float Pitch(float time) => leg.Tilted(pitchOf(time));

            Vector3 Planted(float time) => leg.Rolled(Pitch(time)) + new Vector3(leg.Aside * -narrow, 0f, reach - time * span);
        }

        private static Vector3 Between(float at, in Vector3 from, in Vector3 onto, in Vector3 leaving, in Vector3 arriving)
        {
            var rest = 1f - at;

            return from * ((1f + 2f * at) * rest * rest) + leaving * (at * rest * rest) + onto * (at * at * (3f - 2f * at)) - arriving * (at * at * rest);
        }
    }
}
