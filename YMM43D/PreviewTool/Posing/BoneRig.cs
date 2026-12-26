using System.Numerics;
using YMM43D.Commons;
using YMM43D.Graphics.Models;
using YMM43D.Player;
using YMM43D.Project.Model;
using YMM43D.Project.Tachie;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.PreviewTool.Posing
{
    internal sealed class BoneRig
    {
        private readonly Matrix4x4[] pose;
        private readonly ModelPose.PoseFrames frames;
        private readonly Matrix4x4 fromScene;
        private readonly Dictionary<int, (Matrix4x4 Turn, Vector3 Move)> starts = [];

        private BoneRig(IVideoItem item, IBoneHost host, in FrameContext time, ModelData model, IReadOnlyList<Matrix4x4>? pose, in Matrix4x4 place)
        {
            Item = item;
            Host = host;
            Time = time;
            Model = model;
            ToScene = model.Root * place;

            this.pose = pose is null ? ModelMmd.Settle(model, BonePoses.Identity(model.Bones.Length))! : [.. pose];
            frames = ModelPose.Compute(model.Bones, this.pose);
            fromScene = Matrix4x4.Invert(ToScene, out var back) ? back : Matrix4x4.Identity;
        }

        public IVideoItem Item { get; }

        public IBoneHost Host { get; }

        public FrameContext Time { get; }

        public ModelData Model { get; }

        public Matrix4x4 ToScene { get; }

        public static IBoneHost? HostOf(IVideoItem item) => item switch
        {
            ShapeItem { ShapeParameter: IBoneHost host } => host,
            TachieItem { Character.TachieCharacterParameter: Model3DCharacterParameter, TachieItemParameter: IBoneHost host } => host,
            _ => null,
        };

        public static BoneRig? Of(IVideoItem item, in FrameContext time, in Matrix4x4 world)
            => HostOf(item) is { } host && BoneSources.Of(item) is { Model: { HasBones: true } model } source
                ? new BoneRig(item, host, time, model, source.GetPose(time), source.GetFit(time) * source.GetTurn(time) * world)
                : null;

        public IReadOnlyList<PreviewBone> Bones(bool all)
        {
            var bones = Model.Bones;
            var tails = Enumerable.Range(0, bones.Length).Select(bone => InScene(TailOf(bone))).ToArray();

            return
            [
                .. Enumerable.Range(0, bones.Length).Select(bone => new PreviewBone(
                    this,
                    bone,
                    InScene(HeadOf(bone)),
                    tails[bone],
                    bones[bone].Parent is >= 0 and var parent && IsShown(parent, all) ? tails[parent] : null,
                    IsShown(bone, all))),
            ];
        }

        public Vector3 HeadOf(int bone) => frames.Globals[bone].Translation;

        public Vector3 TailOf(int bone) => Vector3.Transform(Model.Rig.TailOf(bone), frames.Globals[bone]);

        public Vector3 FrontOf(int bone) => Model.Rig.FrontOf(bone, frames.Globals[bone]);

        public Vector3 InScene(in Vector3 point) => Vector3.Transform(point, ToScene);

        public Vector3 InModel(in Vector3 point) => Vector3.Transform(point, fromScene);

        public Matrix4x4 AxesOf(int bone) => Rotation3D.Of(Model.Rig.AxesOf(bone) * frames.Globals[bone] * ToScene);

        public bool IsTurned(int bone) => !StartOf(bone).Turn.IsIdentity;

        public Matrix4x4 Turned(int bone, in Vector3 axisInScene, float radians)
        {
            var axis = Vector3.TransformNormal(axisInScene, fromScene);

            if (axis.LengthSquared() < 1e-20f)
                return StartOf(bone).Turn;

            return Turned(bone, Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(axis), ToScene.GetDeterminant() < 0f ? -radians : radians));
        }

        public Matrix4x4 Turned(int bone, in Matrix4x4 turnInModel)
        {
            var own = StartOf(bone).Turn;
            var basis = Matrix4x4.Transpose(Rotation3D.Of(AddedTo(bone) * own)) * Rotation3D.Of(frames.Globals[bone]);

            return own * basis * turnInModel * Matrix4x4.Transpose(basis);
        }

        public Vector3 Moved(int bone, in Vector3 shiftInScene)
        {
            var shift = Vector3.TransformNormal(shiftInScene, fromScene);
            var start = StartOf(bone).Move;

            return Matrix4x4.Invert(frames.Frames[bone] * CarryOf(bone), out var back)
                ? start + Model.Rig.PixelsOf(bone, Vector3.TransformNormal(shift, back))
                : start;
        }

        private Matrix4x4 CarryOf(int bone)
        {
            if (Model.Rig.Carries.FirstOrDefault(carry => carry.Goal == bone) is not { Carriers: { } carriers } carry)
                return Matrix4x4.Identity;

            var before = (Matrix4x4[])pose.Clone();

            foreach (var carrier in carriers)
            {
                if (Host.PoseOf(Model.Bones[carrier].Name) is { TurnsLegs: true })
                    before[carrier] = Matrix4x4.Transpose(StartOf(carrier).Turn) * before[carrier];
            }

            return ModelMmd.CarriedBy(Model, before, pose, carry);
        }

        private (Matrix4x4 Turn, Vector3 Move) StartOf(int bone)
        {
            if (!starts.TryGetValue(bone, out var start))
            {
                var pose = Host.PoseOf(Model.Bones[bone].Name);

                starts[bone] = start = (pose?.GetRotation(Time) ?? Matrix4x4.Identity, pose?.GetMove(Time) ?? Vector3.Zero);
            }

            return start;
        }

        private bool IsShown(int bone, bool all) => Model.Rig.IsMain(bone) || (all && !Model.Bones[bone].IsHidden);

        private Matrix4x4 AddedTo(int bone)
            => !Model.Rig.IsLinked(bone) && Model.InheritOf.TryGetValue(bone, out var inherit)
                ? ModelMmd.AddedBy(pose, inherit)
                : Matrix4x4.Identity;
    }
}
