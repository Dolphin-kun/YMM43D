using System.Collections.Immutable;
using System.Numerics;
using YMM43D.Commons;
using YMM43D.Project.Model;
using YukkuriMovieMaker.Commons;

namespace YMM43D.PreviewTool.Posing
{
    internal sealed class BoneEdit(BoneRig rig, EditScope scope)
    {
        private const float Tiny = 1e-4f;

        private readonly Dictionary<int, Held> held = [];

        public bool Apply(IEnumerable<BoneChange> changes)
        {
            var changed = false;

            foreach (var change in changes)
            {
                var known = Hold(change.Bone);

                changed |= Nudge(
                    known,
                    change.Turn is { } turn ? Rotation3D.Nearest(Rotation3D.ToAngles(turn), known.Turn) : known.Turn,
                    change.Move ?? known.Move);
            }

            return changed;
        }

        public void Set(int bone, in Vector3 turn, in Vector3 move) => Nudge(Hold(bone), turn, move);

        public void Close()
        {
            foreach (var known in held.Values.Where(known => known.IsNew))
                rig.Host.DropBoneIfUntouched(known.Pose.Name);

            held.Clear();
        }

        public static ImmutableList<ModelBonePose> Drafted(BoneRig rig, IEnumerable<BoneChange> changes)
        {
            var list = rig.Host.Poses;

            foreach (var change in changes)
            {
                var name = rig.Model.Bones[change.Bone].Name;
                var before = list.Find(pose => pose.Name == name);
                var made = new ModelBonePose(name) { Swings = before is { Swings: true }, TurnsLegs = before is not { TurnsLegs: false } };
                var turn = change.Turn is { } turned ? Rotation3D.ToAngles(turned) : before?.GetTurn(rig.Time) ?? Vector3.Zero;
                var move = change.Move ?? before?.GetMove(rig.Time) ?? Vector3.Zero;

                foreach (var (value, wanted) in new[] { (made.RotationX, turn.X), (made.RotationY, turn.Y), (made.RotationZ, turn.Z), (made.MoveX, move.X), (made.MoveY, move.Y), (made.MoveZ, move.Z) })
                    value.Values[0].Value = wanted;

                list = before is null ? list.Add(made) : list.Replace(before, made);
            }

            return list;
        }

        private Held Hold(int bone)
        {
            if (held.TryGetValue(bone, out var known))
                return known;

            var name = rig.Model.Bones[bone].Name;
            var isNew = rig.Host.PoseOf(name) is null;

            return held[bone] = new Held(rig.Host.BoneFor(name), rig.Time, isNew);
        }

        private bool Nudge(Held known, in Vector3 turn, in Vector3 move)
        {
            var pose = known.Pose;
            var turned = Nudge(pose.RotationX, pose.RotationY, pose.RotationZ, turn - known.Turn);
            var moved = Nudge(pose.MoveX, pose.MoveY, pose.MoveZ, move - known.Move);

            known.Turn += turned;
            known.Move += moved;

            return turned != Vector3.Zero || moved != Vector3.Zero;
        }

        private Vector3 Nudge(Animation x, Animation y, Animation z, in Vector3 change)
            => new(Nudge(x, change.X), Nudge(y, change.Y), Nudge(z, change.Z));

        private float Nudge(Animation value, float amount)
        {
            if (MathF.Abs(amount) < Tiny)
                return 0f;

            scope.Nudge(value, amount);

            return amount;
        }

        private sealed class Held(ModelBonePose pose, in FrameContext time, bool isNew)
        {
            public ModelBonePose Pose { get; } = pose;

            public bool IsNew { get; } = isNew;

            public Vector3 Turn { get; set; } = pose.GetTurn(time);

            public Vector3 Move { get; set; } = pose.GetMove(time);
        }
    }
}
