namespace YMM43D.Graphics.Models.Presets
{
    internal static class PresetMotions
    {
        private const float Stride = 1.1f;
        private const float Dash = 0.68f;

        public static readonly PresetMotion[] All =
        [
            new("立つ", Standing.Cycle, Standing.At),
            new("歩く", Stride, (body, time) => Gait.Walk(body, time / Stride)),
            new("走る", Dash, (body, time) => Gait.Run(body, time / Dash)),
            new("話す", Standing.Cycle, Gesture.Talk),
            new("うなずく", 2f, Gesture.Nod),
            new("首を振る", 2.2f, Gesture.Shake),
            new("お辞儀", 3.4f, Gesture.Bow),
            new("手を振る", 3.4f, Gesture.Wave),
            new("拍手", 3.4f, Gesture.Clap),
            new("ジャンプ", 1.9f, Gesture.Jump),
        ];
    }
}
