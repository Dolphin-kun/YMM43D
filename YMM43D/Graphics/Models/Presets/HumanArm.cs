using System.Numerics;

namespace YMM43D.Graphics.Models.Presets
{
    internal sealed class HumanArm
    {
        private const float Apart = 0.02f;

        private static readonly string[][] fingerNames =
        [
            ["thumb", "親指", "finger0"],
            ["index", "人指", "人差指", "finger1"],
            ["middle", "中指", "finger2"],
            ["ring", "薬指", "finger3"],
            ["little", "pinky", "小指", "finger4"],
        ];

        private readonly ModelLimb limb;
        private readonly int shoulder;
        private readonly int upperTwist;
        private readonly int lowerTwist;
        private readonly (int Bone, Vector3 Axis, float Share)[] fingers;
        private readonly Vector3 mirror;
        private readonly Vector3 shoulderAt;
        private readonly Vector3 upperAt;
        private readonly float upperLength;
        private readonly float lowerLength;
        private readonly Matrix4x4 upperRest;
        private readonly Matrix4x4 lowerRest;
        private readonly Matrix4x4 twistRest;
        private readonly Matrix4x4 handRest;
        private readonly float restLift;

        public HumanArm(HumanBody body, ModelRig rig, ModelLimb limb, int chest)
        {
            var upper = body.PlaceOf(limb.Upper);
            var lower = body.PlaceOf(limb.Lower);
            var hand = body.PlaceOf(limb.End);

            this.limb = limb;
            mirror = new Vector3(limb.IsLeft ? 1f : -1f, 1f, 1f);
            upperLength = Vector3.Distance(upper, lower);
            lowerLength = Vector3.Distance(lower, hand);
            shoulder = rig.Upward(limb.Upper).TakeWhile(bone => bone != chest).FirstOrDefault(IsApart, -1);
            upperTwist = rig.Upward(limb.Lower).TakeWhile(bone => bone != limb.Upper).Skip(1).FirstOrDefault(rig.IsTwist, -1);
            lowerTwist = rig.Upward(limb.End).TakeWhile(bone => bone != limb.Lower).Skip(1).FirstOrDefault(rig.IsTwist, -1);
            upperAt = upper * mirror;
            shoulderAt = shoulder >= 0 ? body.PlaceOf(shoulder) * mirror : upperAt;

            var roots = fingerNames.Select(Named).ToArray();
            var along = roots[2].Length > 0 ? body.PlaceOf(roots[2][0]) - hand : hand - lower;
            var toward = roots[1].Length > 0 && roots[4].Length > 0
                ? body.PlaceOf(roots[1][0]) - body.PlaceOf(roots[4][0])
                : Vector3.UnitZ;

            upperRest = Limb.Frame(lower - upper, Vector3.UnitZ);
            lowerRest = Limb.Frame(hand - lower, Vector3.UnitZ);
            twistRest = Limb.Frame(hand - lower, toward);
            handRest = Limb.Frame(along, toward);
            restLift = Lift((lower - upper) / upperLength);
            fingers = [.. Fingers(body, rig, roots, Vector3.Cross(Vector3.Normalize(along * mirror), Vector3.Normalize(toward * mirror)))];

            bool IsApart(int bone) => Vector3.Distance(body.PlaceOf(bone), upper) > Length * Apart;

            int[] Named(string[] names) => [.. rig.Under(limb.End).Where(bone => names.Any(rig.PlainOf(bone).Contains))];
        }

        public float Length => upperLength + lowerLength;

        public Vector3 ShoulderAt => upperAt;

        public bool Owns(ModelRig rig, int bone) => rig.IsUnder(bone, limb.Upper);

        public ArmPose Reach(in Vector3 wrist, in Vector3 elbow, in Vector3 fingers, in Vector3 palm, float curl)
        {
            var goal = wrist * Length + new Vector3(0f, upperAt.Y, upperAt.Z);
            var lift = Lift(Limb.Bend(upperAt, goal, upperLength, lowerLength, elbow).Upper) - restLift;
            var root = shoulderAt + Vector3.Transform(upperAt - shoulderAt, Limb.Turn(Vector3.UnitZ, lift));
            var (upper, lower) = Limb.Bend(root, goal, upperLength, lowerLength, elbow);

            return ArmPose.Of(Limb.Frame(upper, -elbow), Limb.Frame(lower, -elbow), Limb.Frame(fingers, Vector3.Cross(palm, fingers)), curl);
        }

        public void Solve(in ArmPose pose, in Matrix4x4 chest, Dictionary<int, Matrix4x4> turns, HumanBody body)
        {
            var upper = Sided(pose.Upper);
            var lower = Sided(pose.Lower);
            var hand = Sided(pose.Hand);
            var upperTurn = Limb.Between(upperRest, upper) * chest;
            var lowerTurn = Limb.Between(lowerRest, lower) * chest;
            var twistTurn = Limb.Between(twistRest, Limb.Frame(lower.X.AsVector3(), hand.Y.AsVector3())) * chest;

            if (shoulder >= 0)
                turns[shoulder] = Limb.Turn(Vector3.UnitZ, (Lift(upper.X.AsVector3()) - restLift) * mirror.X) * chest;

            if (upperTwist >= 0)
            {
                turns[limb.Upper] = Limb.Aimed(upperRest.X.AsVector3(), upper.X.AsVector3()) * chest;
                turns[upperTwist] = upperTurn;
            }
            else
            {
                turns[limb.Upper] = upperTurn;
            }

            if (lowerTwist >= 0)
            {
                turns[limb.Lower] = lowerTurn;
                turns[lowerTwist] = twistTurn;
            }
            else
            {
                turns[limb.Lower] = Limb.Blend(lowerTurn, twistTurn, 0.5f);
            }

            turns[limb.End] = Limb.Between(handRest, hand) * chest;

            foreach (var (bone, axis, share) in fingers)
                turns[bone] = Limb.Turn(axis, pose.Curl * share) * turns[body.AboveOf(bone, turns)];
        }

        private Matrix4x4 Sided(in Quaternion canonical)
        {
            var frame = Matrix4x4.CreateFromQuaternion(canonical);

            return Limb.Frame(frame.X.AsVector3() * mirror, frame.Y.AsVector3() * mirror);
        }

        private static float Lift(in Vector3 along)
        {
            var raised = float.RadiansToDegrees(MathF.Acos(Math.Clamp(-along.Y, -1f, 1f))) - 90f;

            return raised * (raised > 0f ? 0.3f : 0.1f);
        }

        private IEnumerable<(int Bone, Vector3 Axis, float Share)> Fingers(HumanBody body, ModelRig rig, int[][] roots, Vector3 palm)
        {
            for (var finger = 0; finger < roots.Length; finger++)
            {
                foreach (var bone in roots[finger])
                {
                    var tail = Vector3.TransformNormal(rig.TailOf(bone), body.TurnOf(bone)) * mirror;

                    if (tail.LengthSquared() < 1e-12f)
                        continue;

                    var axis = Vector3.Normalize(Vector3.Cross(Vector3.Normalize(tail), palm)) * new Vector3(1f, mirror.X, mirror.X);

                    yield return (bone, axis, finger == 0 ? 0.35f : 1f);
                }
            }
        }
    }
}
