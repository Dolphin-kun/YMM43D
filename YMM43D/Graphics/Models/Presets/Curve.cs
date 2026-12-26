namespace YMM43D.Graphics.Models.Presets
{
    internal static class Curve
    {
        public static float At(float time, params ReadOnlySpan<(float Time, float Value)> keys)
        {
            if (time <= keys[0].Time)
                return keys[0].Value;

            for (var i = 1; i < keys.Length; i++)
            {
                if (time < keys[i].Time)
                    return Between(time, keys[Math.Max(i - 2, 0)], keys[i - 1], keys[i], keys[Math.Min(i + 1, keys.Length - 1)]);
            }

            return keys[^1].Value;
        }

        public static float Loop(float phase, params ReadOnlySpan<(float Time, float Value)> keys)
        {
            phase -= MathF.Floor(phase);

            var next = 0;

            while (next < keys.Length && keys[next].Time <= phase)
                next++;

            return Between(phase, Round(keys, next - 2), Round(keys, next - 1), Round(keys, next), Round(keys, next + 1));
        }

        public static float Least(float give, params ReadOnlySpan<float> values)
        {
            var least = values[0];

            foreach (var value in values)
                least = MathF.Min(least, value);

            var sum = 0f;

            foreach (var value in values)
                sum += MathF.Exp((least - value) / give);

            return least - give * MathF.Log(sum);
        }

        private static (float Time, float Value) Round(ReadOnlySpan<(float Time, float Value)> keys, int index)
        {
            var turns = (int)MathF.Floor(index / (float)keys.Length);
            var (time, value) = keys[index - turns * keys.Length];

            return (time + turns, value);
        }

        private static float Between(float time, (float Time, float Value) before, (float Time, float Value) from, (float Time, float Value) onto, (float Time, float Value) after)
        {
            var span = onto.Time - from.Time;
            var at = (time - from.Time) / span;
            var leaving = Slope(before, from, onto) * span;
            var arriving = Slope(from, onto, after) * span;
            var rest = 1f - at;

            return from.Value * (1f + 2f * at) * rest * rest + leaving * at * rest * rest + onto.Value * at * at * (3f - 2f * at) - arriving * at * at * rest;
        }

        private static float Slope((float Time, float Value) before, (float Time, float Value) at, (float Time, float Value) after)
        {
            var first = at.Time - before.Time;
            var second = after.Time - at.Time;

            if (first <= 0f || second <= 0f)
                return 0f;

            var rise = (at.Value - before.Value) / first;
            var fall = (after.Value - at.Value) / second;

            return rise * fall <= 0f ? 0f : 3f * (first + second) / ((2f * second + first) / rise + (second + 2f * first) / fall);
        }
    }
}
