using System.Numerics;

namespace YMM43D.Graphics.Models.Presets
{
    internal static class Gesture
    {
        public static Posture Nod(HumanBody body, float time)
        {
            var stand = Still(body);
            var nod = Curve.At(time, (0f, 0f), (0.16f, -3f), (0.46f, 21f), (0.78f, 2f), (1.06f, 14f), (1.45f, 0f));
            var lean = Curve.At(time, (0.05f, 0f), (0.55f, 4f), (0.85f, 1.2f), (1.12f, 2.6f), (1.6f, 0f));

            return stand with { Chest = new Vector3(lean, 0f, 0f), Head = new Vector3(lean + nod, 0f, 0f) };
        }

        public static Posture Shake(HumanBody body, float time)
        {
            var stand = Still(body);
            var turn = Curve.At(time, (0f, 0f), (0.3f, 27f), (0.7f, -27f), (1.08f, 23f), (1.42f, -12f), (1.8f, 0f));
            var chest = Curve.At(time, (0.06f, 0f), (0.38f, 4f), (0.78f, -4f), (1.16f, 3.5f), (1.5f, -1.8f), (1.9f, 0f));
            var down = Curve.At(time, (0f, 0f), (0.25f, 5f), (1.4f, 5f), (1.85f, 0f));

            return stand with { Chest = new Vector3(0f, chest, 0f), Head = new Vector3(down, turn, turn * -0.08f) };
        }

        public static Posture Bow(HumanBody body, float time)
        {
            var stand = Still(body);
            var bow = Curve.At(time, (0f, 0f), (0.95f, 1f), (1.75f, 1f), (2.9f, 0f));
            var head = Curve.At(time, (0.05f, 0f), (1.05f, 1f), (1.85f, 1f), (3f, 0f));
            var arm = ArmPose.Swing(3f + bow * 23f, float.Lerp(body.Hang, 3f, bow), 15f + bow * 30f, 13f + bow * 3f, flex: 5f);

            return stand with
            {
                Shift = new Vector3(0f, bow * -0.01f, bow * -0.085f),
                Hips = new Vector3(bow * 17f, 0f, 0f),
                Chest = new Vector3(bow * 40f, 0f, 0f),
                Head = new Vector3(bow * 34f + head * 12f, 0f, 0f),
                LeftArm = arm,
                RightArm = arm,
            };
        }

        public static Posture Wave(HumanBody body, float time)
        {
            var stand = Still(body);
            var raise = Curve.At(time, (0f, 0f), (0.5f, 1f), (2.45f, 1f), (3.1f, 0f));
            var wave = Waving(time);
            var up = ArmPose.Swing(24f, 58f, -78f, 118f + wave * 13f, roll: 6f, aside: Waving(time - 0.06f) * 12f, curl: 6f);

            return stand with
            {
                Shift = new Vector3(raise * 0.012f, 0f, 0f),
                Hips = new Vector3(0f, 0f, raise * 1.2f),
                Chest = new Vector3(raise * -2f, raise * -3f, raise * -2.5f),
                Head = new Vector3(raise * -1f, raise * -2f, raise * 6f + wave * 0.6f),
                RightArm = ArmPose.Blend(stand.RightArm, up, raise),
            };

            static float Waving(float at) => Curve.At(at, (0.3f, 0f), (0.55f, -1f), (0.8f, 1f), (1.05f, -1f), (1.3f, 1f), (1.55f, -1f), (1.8f, 1f), (2.05f, -1f), (2.3f, 0.6f), (2.55f, 0f));
        }

        public static Posture Clap(HumanBody body, float time)
        {
            const float First = 0.5f;
            const float Beat = 0.27f;
            const int Claps = 8;

            var stand = Still(body);
            var raise = Curve.At(time, (0f, 0f), (0.42f, 1f), (First + Beat * Claps, 1f), (3.25f, 0f));
            var beat = (time - First) / Beat;
            var open = beat is < -0.5f or > Claps + 0.5f ? 1f : MathF.Pow(MathF.Abs(MathF.Sin(beat * MathF.PI)), 0.7f);
            var wrist = new Vector3(0.055f + open * 0.12f, -0.3f, 0.5f);
            var fingers = new Vector3(-0.1f - open * 0.1f, 0.75f, 0.7f);
            var hands = body.Arm.Reach(wrist, new Vector3(0.75f, -1f, -0.1f), fingers, new Vector3(-1f, 0.05f, -0.12f), 6f);
            var arm = ArmPose.Blend(stand.LeftArm, hands, raise);

            return stand with
            {
                Chest = new Vector3(raise * 1.5f + open * raise * -0.8f, 0f, 0f),
                Head = new Vector3(raise * 1f + open * raise * -1.5f, 0f, raise * 3f),
                LeftArm = arm,
                RightArm = arm,
            };
        }

        public static Posture Jump(HumanBody body, float time)
        {
            const float Leave = 0.58f;
            const float Push = 0.18f;
            const float Air = 0.48f;
            const float Catch = 0.15f;
            const float Speed = 2.9f;

            var stand = Still(body);
            var tall = body.Leg.Rolled(body.Leg.Tilted(48f)).Y - 0.012f;
            var low = body.Leg.Rolled(body.Leg.Tilted(20f)).Y - 0.025f;
            var air = Math.Clamp((time - Leave) / Air, 0f, 1f);
            var rise = air * (1f - air) * Speed * Air;
            var hips = time switch
            {
                < Leave - Push => Curve.At(time, (0f, 0f), (Leave - Push, 1f)) * (tall - Speed * Push / 2f),
                < Leave => tall - (1f - Squared((time - Leave + Push) / Push)) * Speed * Push / 2f,
                < Leave + Air => float.Lerp(tall, low, air) + rise,
                < Leave + Air + Catch => low - (1f - Squared(1f - (time - Leave - Air) / Catch)) * Speed * Catch / 2f,
                _ => Curve.At(time, (Leave + Air + Catch, 1f), (1.75f, 0f)) * (low - Speed * Catch / 2f),
            };
            var tuck = Squared(MathF.Sin(air * MathF.PI)) * 0.08f;
            var lean = Curve.At(time, (0f, 0f), (0.4f, 25f), (0.62f, -3f), (1.02f, 4f), (1.24f, 16f), (1.75f, 0f));
            var arms = Curve.At(time, (0f, 0f), (0.34f, -42f), (0.7f, 112f), (0.98f, 62f), (1.28f, 8f), (1.7f, 0f));
            var side = MathF.Cos(float.DegreesToRadians(arms * 1.2f));
            var open = Curve.At(time, (0.36f, 0f), (0.5f, 42f), (1f, 42f), (1.3f, 24f), (1.7f, 0f));
            var bend = Curve.At(time, (0f, 13f), (0.36f, 32f), (0.7f, 36f), (1.2f, 38f), (1.7f, 13f));
            var pitch = body.Leg.Tilted(Curve.At(time, (0.42f, 0f), (Leave, 48f), (0.78f, 40f), (Leave + Air, 20f), (Leave + Air + 0.08f, 0f)));
            var foot = new FootPose(body.Leg.Rolled(pitch) + new Vector3(0f, rise + tuck, tuck * -0.7f), pitch, pitch * (1f - MathF.Sin(air * MathF.PI)));
            var arm = ArmPose.Swing(3f + arms, body.Hang * side, 15f * side, bend, flex: 5f, open: open);

            return stand with
            {
                Shift = new Vector3(0f, hips, lean * -0.003f),
                Hips = new Vector3(lean * 0.7f, 0f, 0f),
                Chest = new Vector3(lean, 0f, 0f),
                Head = new Vector3(lean * 0.35f - rise * 12f, 0f, 0f),
                LeftArm = arm,
                RightArm = arm,
                LeftFoot = foot,
                RightFoot = foot,
            };

            static float Squared(float value) => value * value;
        }

        public static Posture Talk(HumanBody body, float time)
        {
            var stand = Standing.At(body, time);
            var right = Curve.At(time, (0.2f, 0f), (0.8f, 1f), (3.1f, 1f), (3.8f, 0f), (4.2f, 0f), (4.8f, 1f), (6.7f, 1f), (7.5f, 0f));
            var left = Curve.At(time, (4.1f, 0f), (4.75f, 1f), (6.6f, 1f), (7.4f, 0f));
            var beat = Curve.At(time, (0.7f, 0f), (0.95f, 1f), (1.3f, 0f), (1.65f, 0.8f), (2f, 0f), (2.35f, 1f), (2.8f, 0f), (4.9f, 0f), (5.15f, 1f), (5.55f, 0f), (5.95f, 0.8f), (6.35f, 0f));
            var spread = Curve.At(time, (0.8f, 0f), (1.4f, 6f), (2.4f, 20f), (3.1f, 8f), (4.6f, 0f), (5.3f, 24f), (6.5f, 18f), (7.2f, 0f));
            var turn = Curve.At(time, (0.2f, 0f), (1f, -6f), (2.4f, -8f), (3.6f, 2f), (5f, 5f), (6.2f, 2f), (7.6f, 0f));
            var open = ArmPose.Swing(14f + beat * 5f, body.Hang + 6f, 12f - spread, 92f - beat * 15f, roll: -52f, flex: beat * 12f - 8f, curl: 16f);

            return stand with
            {
                Chest = stand.Chest + new Vector3(beat * 1.5f, turn * 0.4f, 0f),
                Head = stand.Head + new Vector3(beat * 5f, turn, turn * -0.35f),
                RightArm = ArmPose.Blend(stand.RightArm, open, right),
                LeftArm = ArmPose.Blend(stand.LeftArm, open, left),
            };
        }

        private static Posture Still(HumanBody body) => Standing.At(body, 0f);
    }
}
