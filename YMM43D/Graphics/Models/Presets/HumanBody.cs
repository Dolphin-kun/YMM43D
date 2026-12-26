using System.Numerics;
using YMM43D.Commons;

namespace YMM43D.Graphics.Models.Presets
{
    internal sealed class HumanBody
    {
        private const float LeastHang = 8f;
        private const float MostHang = 24f;
        private const float HandRoom = 0.06f;
        private const float Give = 0.002f;

        private readonly ModelData model;
        private readonly ModelPose.PoseFrames rest;
        private readonly Matrix4x4 axes;
        private readonly Vector3[] skin;
        private readonly int mover;
        private readonly int hips;
        private readonly int[] spine;
        private readonly int[] neck;
        private readonly HumanArm leftArm;
        private readonly HumanArm rightArm;
        private readonly HumanLeg leftLeg;
        private readonly HumanLeg rightLeg;

        public static HumanBody? Of(ModelData model)
        {
            var rig = model.Rig;

            if (!model.HasBones
                || Pick(true, true) is not { } leftLeg
                || Pick(true, false) is not { } rightLeg
                || Pick(false, true) is not { } leftArm
                || Pick(false, false) is not { } rightArm)
            {
                return null;
            }

            var hips = Shared(leftLeg.Upper, rightLeg.Upper);
            var chest = Shared(leftArm.Upper, rightArm.Upper);

            return hips < 0 || chest < 0 || rig.IsUnder(hips, chest)
                ? null
                : new HumanBody(model, hips, chest, leftArm, rightArm, leftLeg, rightLeg);

            ModelLimb? Pick(bool isLeg, bool isLeft)
                => rig.Limbs.Where(limb => limb.IsLeg == isLeg && limb.IsLeft == isLeft).Cast<ModelLimb?>().FirstOrDefault();

            int Shared(int a, int b) => rig.Upward(a).FirstOrDefault(bone => rig.IsUnder(b, bone), -1);
        }

        private HumanBody(ModelData model, int hips, int chest, ModelLimb leftArm, ModelLimb rightArm, ModelLimb leftLeg, ModelLimb rightLeg)
        {
            var rig = model.Rig;
            var goals = new[] { leftLeg, rightLeg }.Select(leg => rig.IkOnto(leg.End)).OfType<ModelIk>().Select(chain => chain.Bone).ToArray();

            this.model = model;
            this.hips = hips;
            rest = ModelPose.Compute(model.Bones);
            axes = Axes();
            skin = Skin();
            mover = rig.Upward(hips).SkipWhile(bone => !rig.IsUnder(chest, bone)).TakeWhile((bone, index) => index == 0 || LeavesFeet(bone)).Last();
            spine = [.. rig.Upward(chest).TakeWhile(bone => !rig.IsUnder(hips, bone)).Reverse()];
            neck = rig.Head is >= 0 and var head ? [.. rig.Upward(head).TakeWhile(bone => bone != hips && !spine.Contains(bone)).Reverse()] : [];

            this.leftArm = new HumanArm(this, rig, leftArm, chest);
            this.rightArm = new HumanArm(this, rig, rightArm, chest);
            this.leftLeg = new HumanLeg(this, rig, leftLeg);
            this.rightLeg = new HumanLeg(this, rig, rightLeg);
            Hang = Opening();

            bool LeavesFeet(int bone) => goals.Length > 0 && !goals.Any(goal => rig.IsUnder(goal, bone));

            Matrix4x4 Axes()
            {
                var across = Placed(leftArm.Upper) + Placed(leftLeg.Upper) - Placed(rightArm.Upper) - Placed(rightLeg.Upper);
                var left = Vector3.Normalize(across with { Y = 0f });

                return Limb.Frame(left, Vector3.UnitY);
            }

            Vector3 Placed(int bone) => Vector3.Transform(rest.Globals[bone].Translation, model.Root);

            Vector3[] Skin()
            {
                var bones = ModelPose.Skin(model);
                var back = Matrix4x4.Transpose(axes);

                return [.. model.Vertices.Select((vertex, i) => Vector3.Transform(ModelData.Place(vertex.Position, model.Influences[i], bones), back))];
            }
        }

        public HumanArm Arm => leftArm;

        public HumanLeg Leg => leftLeg;

        public float Hang { get; }

        public Vector3 PlaceOf(int bone) => Vector3.Transform(Vector3.Transform(rest.Globals[bone].Translation, model.Root), Matrix4x4.Transpose(axes));

        public Matrix4x4 TurnOf(int bone) => Rotation3D.Of(rest.Globals[bone] * model.Root) * Matrix4x4.Transpose(axes);

        public Vector3 MoveOf(int bone, in Vector3 shift)
            => Matrix4x4.Invert(rest.Frames[bone] * model.Root, out var back)
                ? Vector3.TransformNormal(Vector3.TransformNormal(shift, axes), back)
                : Vector3.Zero;

        public IEnumerable<Vector3> SkinOf(IEnumerable<int> bones)
        {
            var owns = bones.ToHashSet();

            return skin.Where((_, i) => !model.Influences[i].IsEmpty && owns.Contains(model.Influences[i].Bone0));
        }

        public int[] FollowersOf(int bone)
        {
            return [.. Enumerable.Range(0, model.Bones.Length).Where(one => model.Rig.Upward(one).Any(Follows))];

            bool Follows(int one) => one == bone || model.InheritOf.TryGetValue(one, out var inherit) && inherit.Rotation && inherit.From == bone;
        }

        public int AboveOf(int bone, IReadOnlyDictionary<int, Matrix4x4> turns)
            => model.Rig.Upward(model.Bones[bone].Parent).FirstOrDefault(turns.ContainsKey, -1);

        public void Solve(in Posture posture, Dictionary<int, Matrix4x4> turns, Dictionary<int, Vector3> shifts)
        {
            var hipsTurn = Limb.Turn(posture.Hips);
            var chestTurn = Limb.Turn(posture.Chest);
            var headTurn = Limb.Turn(posture.Head);
            var shift = posture.Shift * leftLeg.Length;
            var leftRoot = leftLeg.RootOf(hipsTurn, PlaceOf(hips)) + shift;
            var rightRoot = rightLeg.RootOf(hipsTurn, PlaceOf(hips)) + shift;
            var leftRoom = leftLeg.RoomOf(posture.LeftFoot, leftRoot);
            var rightRoom = rightLeg.RoomOf(posture.RightFoot, rightRoot);
            var drop = Vector3.UnitY * Curve.Least(leftLeg.Length * Give, 0f, leftRoom, rightRoom);

            turns.Clear();
            shifts.Clear();
            shifts[mover] = shift + drop;
            turns[mover] = Matrix4x4.Identity;
            turns[hips] = hipsTurn;

            for (var i = 0; i < spine.Length; i++)
                turns[spine[i]] = Limb.Blend(hipsTurn, chestTurn, (i + 1f) / spine.Length);

            for (var i = 0; i < neck.Length; i++)
                turns[neck[i]] = Limb.Blend(chestTurn, headTurn, (i + 1f) / neck.Length);

            leftArm.Solve(posture.LeftArm, chestTurn, turns, this);
            rightArm.Solve(posture.RightArm, chestTurn, turns, this);
            leftLeg.Solve(posture.LeftFoot, leftRoot + drop, posture.Hips.Y, turns, shifts, this);
            rightLeg.Solve(posture.RightFoot, rightRoot + drop, posture.Hips.Y, turns, shifts, this);
        }

        private float Opening()
        {
            var shoulder = leftArm.ShoulderAt;
            var length = leftArm.Length;
            var widths = SkinOf(Enumerable.Range(0, model.Bones.Length).Where(IsTrunk)).Where(IsLow).Select(place => MathF.Abs(place.X)).Order().ToArray();

            if (widths.Length == 0)
                return LeastHang;

            var aside = (widths[widths.Length * 9 / 10] - shoulder.X) / length + HandRoom;

            return Math.Clamp(float.RadiansToDegrees(MathF.Asin(Math.Clamp(aside, 0f, 1f))), LeastHang, MostHang);

            bool IsTrunk(int bone)
                => !leftArm.Owns(model.Rig, bone) && !rightArm.Owns(model.Rig, bone) && (neck.Length == 0 || !model.Rig.IsUnder(bone, neck[0]));

            bool IsLow(Vector3 place) => place.Y < shoulder.Y - length * 0.7f && place.Y > shoulder.Y - length * 1.1f;
        }
    }
}
