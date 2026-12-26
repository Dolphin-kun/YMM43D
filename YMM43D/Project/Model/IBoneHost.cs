using System.Collections.Immutable;
using System.Numerics;
using YMM43D.Commons;
using YMM43D.Graphics.Models;

namespace YMM43D.Project.Model
{
    internal interface IModelHost
    {
        ModelData? Model { get; }
    }

    internal interface IMotionHost : IModelHost
    {
        string MotionFile { get; }
    }

    internal interface IBoneHost : IModelHost
    {
        ImmutableList<ModelBonePose> Poses { get; set; }

        BonePosing Posing { get; }
    }

    internal interface IBoneSource : IModelHost
    {
        bool IsSwinging { get; }

        Matrix4x4 GetFit(in FrameContext time);

        Matrix4x4 GetTurn(in FrameContext time);

        IReadOnlyList<Matrix4x4>? GetPose(in FrameContext time);

        void Swing(in FrameContext time, in Matrix4x4 world);
    }

    internal static class BoneHosts
    {
        public static ModelBonePose? PoseOf(this IBoneHost host, string name) => host.Poses.Find(pose => pose.Name == name);

        public static IEnumerable<ModelBonePose> PosesOf(this IEnumerable<IBoneHost> hosts, string name) => hosts.Select(host => host.PoseOf(name)).OfType<ModelBonePose>();

        public static ModelBonePose BoneFor(this IBoneHost host, string name)
        {
            if (host.PoseOf(name) is { } found)
                return found;

            var made = new ModelBonePose(name);

            host.Poses = host.Poses.Add(made);

            return made;
        }

        public static void DropUntouched(this IBoneHost host) => host.Poses = host.Poses.RemoveAll(pose => pose.IsUntouched);

        public static void DropBoneIfUntouched(this IBoneHost host, string name)
        {
            if (host.PoseOf(name) is { IsUntouched: true } found)
                host.Poses = host.Poses.Remove(found);
        }
    }

    internal static class ModelMotion
    {
        public static ModelAnimation? Find(ModelData model, string file, string name)
            => ModelMotions.Find(model, file, name);

        public static string Choose(ModelData? model, string file, string name)
        {
            if (model is null)
                return name;

            var added = ModelMotions.For(model, file);

            if (added.Count > 0)
                return added.Any(one => one.Name == name) ? name : added[0].Name;

            return Find(model, file, name) is null ? string.Empty : name;
        }

        public static float SecondsOf(
            ModelAnimation motion, in FrameContext time, float speed, float start, bool loops)
        {
            var fps = Math.Max(1, time.Fps);
            var at = time.Frame / (float)fps * (speed / 100f) + start;

            if (!loops || motion.Duration <= 0f)
                return at;

            at %= motion.Duration;

            return at < 0f ? at + motion.Duration : at;
        }
    }

    internal static class BonePoses
    {
        public static Matrix4x4[]? Settled(ModelData model, IReadOnlyList<ModelBonePose> poses, in FrameContext time, Matrix4x4[]? motion)
        {
            var rig = model.Rig;
            var turns = new Dictionary<int, Matrix4x4>();

            foreach (var pose in poses)
            {
                var values = pose.ValuesAt(time);

                if (values.IsStill)
                    continue;

                var turn = Rotation3D.ForObject(values.Turn.X, values.Turn.Y, values.Turn.Z);

                foreach (var bone in rig.Named(pose.Name))
                {
                    motion ??= Identity(model.Bones.Length);

                    if (rig.IsLinked(bone) || (values.TurnsLegs && rig.IsCarrier(bone)))
                        turns[bone] = turn;
                    else
                        motion[bone] = turn * motion[bone];

                    if (values.Move != Vector3.Zero)
                        motion[bone] *= Matrix4x4.CreateTranslation(rig.MoveOf(bone, values.Move));
                }
            }

            return ModelMmd.Settle(model, motion, turns);
        }

        public static Matrix4x4[] Identity(int count)
        {
            var made = new Matrix4x4[count];

            for (var i = 0; i < count; i++)
                made[i] = Matrix4x4.Identity;

            return made;
        }
    }
}
