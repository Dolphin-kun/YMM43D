using System.Numerics;

namespace YMM43D.Graphics.Models.Presets
{
    internal static class MotionBaker
    {
        private const float Rate = 60f;

        public static ModelAnimation Bake(HumanBody body, PresetMotion motion)
        {
            var count = Math.Max(1, (int)MathF.Round(motion.Duration * Rate));
            var times = Enumerable.Range(0, count + 1).Select(step => motion.Duration * step / count).ToArray();
            var turns = new Dictionary<int, Matrix4x4>();
            var shifts = new Dictionary<int, Vector3>();
            var spins = new Dictionary<int, float[]>();
            var moves = new Dictionary<int, float[]>();

            for (var step = 0; step < times.Length; step++)
            {
                body.Solve(motion.At(body, times[step]), turns, shifts);

                foreach (var (bone, turn) in turns)
                {
                    var rest = body.TurnOf(bone);
                    var above = body.AboveOf(bone, turns);
                    var own = above >= 0 ? turn * Matrix4x4.Transpose(turns[above]) : turn;
                    var spin = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(rest * own * Matrix4x4.Transpose(rest)));

                    spin.AsVector4().CopyTo(Values(spins, bone, 4), step * 4);
                }

                foreach (var (bone, shift) in shifts)
                    body.MoveOf(bone, shift).CopyTo(Values(moves, bone, 3), step * 3);
            }

            return new ModelAnimation(
                motion.Name,
                motion.Duration,
                [.. spins.Select(one => Track(one, ModelTrackKind.Rotation, 4)), .. moves.Select(one => Track(one, ModelTrackKind.Translation, 3))],
                [.. spins.Keys.Select(bone => new ModelAnimatedBone(bone, Vector3.Zero, Quaternion.Identity, Vector3.One, Matrix4x4.Identity))])
            {
                Relative = true,
            };

            float[] Values(Dictionary<int, float[]> all, int bone, int width) => all.TryGetValue(bone, out var found) ? found : all[bone] = new float[times.Length * width];

            ModelTrack Track(KeyValuePair<int, float[]> one, ModelTrackKind kind, int width)
            {
                var values = one.Value;
                var isStill = Enumerable.Range(width, values.Length - width).All(at => MathF.Abs(values[at] - values[at - width]) < 1e-6f);

                return isStill
                    ? new ModelTrack(one.Key, -1, kind, [0f], values[..width], false)
                    : new ModelTrack(one.Key, -1, kind, times, values, false);
            }
        }
    }
}
