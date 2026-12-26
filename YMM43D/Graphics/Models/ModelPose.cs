using System.Numerics;

namespace YMM43D.Graphics.Models
{
    public static class ModelPose
    {
        public readonly record struct PoseFrames(Matrix4x4[] Frames, Matrix4x4[] Globals);

        public static Matrix4x4[] Skin(ModelData model, IReadOnlyList<Matrix4x4>? localRotations = null)
            => Skin(model.Bones, model.Root, localRotations);

        public static Matrix4x4[] Skin(IReadOnlyList<ModelBone> bones, in Matrix4x4 root, IReadOnlyList<Matrix4x4>? localRotations = null)
        {
            var pose = Compute(bones, localRotations);
            var skin = new Matrix4x4[bones.Count];

            for (var i = 0; i < bones.Count; i++)
                skin[i] = bones[i].InverseBind * pose.Globals[i] * root;

            return skin;
        }

        public static PoseFrames Compute(IReadOnlyList<ModelBone> bones, IReadOnlyList<Matrix4x4>? localRotations = null)
        {
            var frames = new Matrix4x4[bones.Count];
            var globals = new Matrix4x4[bones.Count];
            var done = new bool[bones.Count];

            for (var i = 0; i < bones.Count; i++)
                Global(bones, localRotations, frames, globals, done, i, 0);

            return new PoseFrames(frames, globals);
        }

        public static Matrix4x4 GlobalOf(IReadOnlyList<ModelBone> bones, IReadOnlyList<Matrix4x4>? pose, int bone)
        {
            var made = Matrix4x4.Identity;

            for (var steps = 0; bone >= 0 && bone < bones.Count && steps < bones.Count; steps++)
            {
                made *= pose is not null && bone < pose.Count ? pose[bone] * bones[bone].Local : bones[bone].Local;
                bone = bones[bone].Parent;
            }

            return made;
        }

        private static Matrix4x4 Global(
            IReadOnlyList<ModelBone> bones,
            IReadOnlyList<Matrix4x4>? localRotations,
            Matrix4x4[] frames,
            Matrix4x4[] globals,
            bool[] done,
            int index,
            int depth)
        {
            if (done[index])
                return globals[index];

            done[index] = true;
            frames[index] = Matrix4x4.Identity;
            globals[index] = Matrix4x4.Identity;

            var bone = bones[index];
            var parent = bone.Parent;

            var frame = parent >= 0 && parent < bones.Count && depth < bones.Count
                ? bone.Local * Global(bones, localRotations, frames, globals, done, parent, depth + 1)
                : bone.Local;

            frames[index] = frame;

            var rotation = localRotations is { } rotations && index < rotations.Count
                ? rotations[index]
                : Matrix4x4.Identity;

            return globals[index] = rotation * frame;
        }
    }
}
