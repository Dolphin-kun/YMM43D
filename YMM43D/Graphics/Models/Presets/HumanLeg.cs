using System.Numerics;

namespace YMM43D.Graphics.Models.Presets
{
    internal sealed class HumanLeg
    {
        private const int LeastRoll = -60;
        private const int MostRoll = 120;
        private const float Grain = 0.01f;
        private const float Upright = 97f;
        private const float WholeTilt = 50f;
        private const float LeastTilt = 0.3f;
        private const float Straightest = 0.9992f;

        private static readonly string[] toeNames = ["toe", "ball", "足先"];

        private readonly ModelLimb limb;
        private readonly int toes;
        private readonly int goal;
        private readonly Vector3 mirror;
        private readonly Vector3 upperAt;
        private readonly Vector3 ankleAt;
        private readonly float upperLength;
        private readonly float lowerLength;
        private readonly Matrix4x4 upperRest;
        private readonly Matrix4x4 lowerRest;
        private readonly Vector3[] rolls;
        private readonly float tilt;

        public HumanLeg(HumanBody body, ModelRig rig, ModelLimb limb)
        {
            var upper = body.PlaceOf(limb.Upper);
            var lower = body.PlaceOf(limb.Lower);

            this.limb = limb;
            mirror = new Vector3(limb.IsLeft ? 1f : -1f, 1f, 1f);
            upperAt = upper;
            ankleAt = body.PlaceOf(limb.End);
            upperLength = Vector3.Distance(upper, lower);
            lowerLength = Vector3.Distance(lower, ankleAt);
            upperRest = Limb.Frame(lower - upper, Vector3.UnitZ);
            lowerRest = Limb.Frame(ankleAt - lower, Vector3.UnitZ);
            goal = rig.IkOnto(limb.End)?.Bone ?? -1;

            var foot = body.FollowersOf(limb.End);

            toes = foot.FirstOrDefault(bone => toeNames.Any(rig.PlainOf(bone).Contains) && body.SkinOf([bone]).Any(), -1);

            var outline = Outline(body.SkinOf(foot));
            var hinge = toes >= 0 ? body.PlaceOf(toes) - ankleAt : outline.MaxBy(place => place.Z);

            rolls = Rolls(outline, toes >= 0 ? hinge : null);
            tilt = Math.Clamp((Upright - float.RadiansToDegrees(MathF.Atan2(-hinge.Y, hinge.Z))) / WholeTilt, LeastTilt, 1f);
        }

        public float Length => upperLength + lowerLength;

        public float Aside => ankleAt.X * mirror.X / Length;

        public float Tilted(float pitch) => pitch > 0f ? pitch * tilt : pitch;

        public Vector3 Rolled(float pitch)
        {
            var at = Math.Clamp(pitch, LeastRoll, MostRoll - 1f) - LeastRoll;

            return Vector3.Lerp(rolls[(int)at], rolls[(int)at + 1], at - (int)at) / Length;
        }

        public float RoomOf(in FootPose pose, in Vector3 root)
        {
            var way = root - GoalOf(pose);
            var most = Length * Straightest;

            return MathF.Sqrt(MathF.Max(most * most - way.X * way.X - way.Z * way.Z, 0f)) - way.Y;
        }

        public Vector3 RootOf(in Matrix4x4 hips, in Vector3 hipsAt) => hipsAt + Vector3.Transform(upperAt - hipsAt, hips);

        public void Solve(in FootPose pose, in Vector3 root, float yaw, Dictionary<int, Matrix4x4> turns, Dictionary<int, Vector3> shifts, HumanBody body)
        {
            var foot = Limb.Turn(Vector3.UnitX, pose.Pitch);

            if (goal >= 0)
            {
                turns[goal] = foot;
                shifts[goal] = GoalOf(pose) - ankleAt;
            }
            else
            {
                var pole = Vector3.Transform(Vector3.UnitZ, Limb.Turn(Vector3.UnitY, yaw / 2f));
                var (upper, lower) = Limb.Bend(root, GoalOf(pose), upperLength, lowerLength, pole);

                turns[limb.Upper] = Limb.Between(upperRest, Limb.Frame(upper, pole));
                turns[limb.Lower] = Limb.Between(lowerRest, Limb.Frame(lower, pole));
                turns[limb.End] = foot;
            }

            if (toes >= 0)
                turns[toes] = Limb.Turn(Vector3.UnitX, -pose.ToeBend) * turns[body.AboveOf(toes, turns)];
        }

        private Vector3 GoalOf(in FootPose pose) => ankleAt + pose.Shift * mirror * Length;

        private Vector3[] Outline(IEnumerable<Vector3> foot)
        {
            var step = Length * Grain;
            var found = foot
                .Select(place => place - ankleAt)
                .GroupBy(place => MathF.Floor(place.Z / step))
                .Select(slice => slice.MinBy(place => place.Y))
                .ToArray();

            return found.Length > 0 ? found : [new Vector3(0f, -0.09f, -0.06f) * Length, new Vector3(0f, -0.09f, 0.16f) * Length];
        }

        private static Vector3[] Rolls(Vector3[] outline, Vector3? hinge)
        {
            var made = new Vector3[MostRoll - LeastRoll + 1];

            Roll(1, MostRoll);
            Roll(-1, LeastRoll);

            return made;

            void Roll(int step, int last)
            {
                var at = Vector3.Zero;

                for (var pitch = 0; pitch != last; pitch += step)
                {
                    var now = Limb.Turn(Vector3.UnitX, pitch);
                    var pivot = step > 0 && hinge is { } own
                        ? own
                        : outline.MinBy(place => Vector3.Transform(place, now).Y) with { X = 0f };

                    at += Vector3.Transform(pivot, now) - Vector3.Transform(pivot, Limb.Turn(Vector3.UnitX, pitch + step));
                    made[pitch + step - LeastRoll] = at;
                }
            }
        }
    }
}
