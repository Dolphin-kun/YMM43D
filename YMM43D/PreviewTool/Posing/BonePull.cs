using System.Numerics;
using YMM43D.Graphics.Models;

namespace YMM43D.PreviewTool.Posing
{
    internal sealed class BonePull
    {
        private const float ElbowReach = 0.3f;
        private const float LeastReach = 0.5f;
        private const float Straightness = 0.02f;
        private const float Stretched = 0.9999f;
        private const float Tiny = 1e-12f;

        private readonly BoneRig rig;
        private readonly int bone;
        private readonly Vector3 from;
        private readonly bool moves;
        private readonly ModelLimb? limb;

        private BonePull(BoneRig rig, int bone, in Vector3 from, bool moves = false, ModelLimb? limb = null)
        {
            this.rig = rig;
            this.bone = bone;
            this.from = from;
            this.moves = moves;
            this.limb = limb;
        }

        public Vector3 Grip => rig.InScene(from);

        public static BonePull Of(BoneRig rig, int bone, Vector3? grabbed = null)
        {
            var model = rig.Model;

            if (model.Rig.CanMove(bone))
                return new BonePull(rig, bone, rig.HeadOf(bone), moves: true);

            if (model.Rig.IkOnto(bone) is { } chain && !chain.Links.Any(link => rig.IsTurned(link.Bone)))
                return new BonePull(rig, chain.Bone, rig.HeadOf(bone), moves: true);

            while (model.Rig.IsTwist(bone) && model.Bones[bone].Parent is >= 0 and var parent)
                bone = parent;

            foreach (var limb in model.Rig.Limbs)
            {
                if (limb.End == bone)
                    return new BonePull(rig, limb.Lower, rig.HeadOf(limb.End), limb: limb);

                if (limb.Lower != bone)
                    continue;

                var elbow = rig.HeadOf(limb.Lower);
                var wrist = rig.HeadOf(limb.End);
                var reach = Reach(rig, elbow, wrist, grabbed);

                return reach < ElbowReach
                    ? new BonePull(rig, limb.Upper, elbow)
                    : new BonePull(rig, limb.Lower, Vector3.Lerp(elbow, wrist, reach), limb: limb);
            }

            var head = rig.HeadOf(bone);
            var tail = rig.TailOf(bone);

            return new BonePull(rig, bone, Vector3.Lerp(head, tail, MathF.Max(Reach(rig, head, tail, grabbed), LeastReach)));
        }

        public IReadOnlyList<BoneChange> By(in Vector3 shiftInScene)
        {
            if (moves)
                return [BoneChange.Moving(bone, rig.Moved(bone, shiftInScene))];

            var onto = rig.InModel(Grip + shiftInScene);

            if (limb is { } bent)
                return Bend(bent, onto);

            var head = rig.HeadOf(bone);

            return [BoneChange.Turning(bone, rig.Turned(bone, TurnBetween(from - head, onto - head)))];
        }

        private IReadOnlyList<BoneChange> Bend(in ModelLimb bent, in Vector3 onto)
        {
            var root = rig.HeadOf(bent.Upper);
            var joint = rig.HeadOf(bent.Lower);
            var upper = Vector3.Distance(joint, root);
            var lower = Vector3.Distance(from, joint);
            var before = from - root;
            var after = onto - root;

            if (upper * upper < Tiny || lower * lower < Tiny || before.LengthSquared() < Tiny || after.LengthSquared() < Tiny)
                return [];

            var swing = TurnBetween(before, after);
            var along = Vector3.Normalize(after);
            var span = Math.Clamp(after.Length(), MathF.Abs(upper - lower) + (upper + lower) * (1f - Stretched), (upper + lower) * Stretched);
            var side = Vector3.TransformNormal(Side(bent, joint - root, Vector3.Normalize(before), upper + lower), swing);

            var cosine = Math.Clamp((upper * upper + span * span - lower * lower) / (2f * upper * span), -1f, 1f);
            var bentJoint = (along * cosine + side * MathF.Sqrt(1f - cosine * cosine)) * upper;
            var tip = along * span;

            var turnUpper = swing * TurnBetween(Vector3.TransformNormal(joint - root, swing), bentJoint);
            var turnLower = swing * TurnBetween(Vector3.TransformNormal(from - joint, swing), tip - bentJoint);

            return
            [
                BoneChange.Turning(bent.Upper, rig.Turned(bent.Upper, turnUpper)),
                BoneChange.Turning(bent.Lower, rig.Turned(bent.Lower, turnLower * Matrix4x4.Transpose(turnUpper))),
            ];
        }

        private Vector3 Side(in ModelLimb bent, in Vector3 toJoint, in Vector3 along, float length)
        {
            var side = toJoint - along * Vector3.Dot(toJoint, along);

            if (side.Length() > length * Straightness)
                return Vector3.Normalize(side);

            var front = rig.FrontOf(bent.Upper) * (bent.IsLeg ? 1f : -1f);

            side = front - along * Vector3.Dot(front, along);

            return side.LengthSquared() > Tiny ? Vector3.Normalize(side) : Vector3.Normalize(Vector3.Cross(along, MathF.Abs(along.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX));
        }

        private static float Reach(BoneRig rig, in Vector3 head, in Vector3 tail, Vector3? grabbed)
        {
            if (grabbed is not { } point)
                return 1f;

            var span = tail - head;
            var length = span.LengthSquared();

            return length > Tiny ? Math.Clamp(Vector3.Dot(rig.InModel(point) - head, span) / length, 0f, 1f) : 1f;
        }

        private static Matrix4x4 TurnBetween(in Vector3 from, in Vector3 onto)
        {
            if (from.LengthSquared() < Tiny || onto.LengthSquared() < Tiny)
                return Matrix4x4.Identity;

            var one = Vector3.Normalize(from);
            var other = Vector3.Normalize(onto);
            var axis = Vector3.Cross(one, other);
            var angle = MathF.Atan2(axis.Length(), Vector3.Dot(one, other));

            if (axis.LengthSquared() < Tiny)
            {
                if (angle < 1f)
                    return Matrix4x4.Identity;

                axis = Vector3.Cross(one, MathF.Abs(one.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX);
            }

            return Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(axis), angle);
        }
    }
}
