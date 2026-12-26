using System.Numerics;
using YMM43D.Commons;
using YMM43D.Graphics.Models;

namespace YMM43D.Project.Model
{
    internal sealed class PoseCache
    {
        private const int MostRemembered = 4;

        private Posed[] remembered = [];

        public Matrix4x4[]? Get(ModelData model, ModelAnimation? motion, float seconds, IReadOnlyList<ModelBonePose> bones, in FrameContext time)
        {
            if (motion is null && bones.Count == 0)
                return null;

            var values = new BoneValues[bones.Count];

            for (var i = 0; i < values.Length; i++)
                values[i] = bones[i].ValuesAt(time);

            var known = remembered;

            foreach (var one in known)
            {
                if (one.Fits(model, motion, seconds, bones, values))
                    return one.Pose;
            }

            Matrix4x4[]? moved = null;

            if (motion is not null)
            {
                moved = BonePoses.Identity(model.Bones.Length);
                ModelAnimationSampler.Sample(motion, seconds, moved, null);
            }

            var made = new Posed(model, motion, seconds, bones, values, BonePoses.Settled(model, bones, time, moved));

            remembered = [made, .. known.Take(MostRemembered - 1)];

            return made.Pose;
        }

        private sealed record Posed(ModelData Model, ModelAnimation? Motion, float Seconds, IReadOnlyList<ModelBonePose> Bones, BoneValues[] Values, Matrix4x4[]? Pose)
        {
            public bool Fits(ModelData model, ModelAnimation? motion, float seconds, IReadOnlyList<ModelBonePose> bones, BoneValues[] values)
                => ReferenceEquals(Model, model)
                && ReferenceEquals(Motion, motion)
                && Seconds == seconds
                && ReferenceEquals(Bones, bones)
                && Values.AsSpan().SequenceEqual(values);
        }
    }
}
