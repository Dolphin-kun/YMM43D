using System.Numerics;
using YMM43D.Commons;

namespace YMM43D.Graphics.Models
{
    internal sealed class ModelRig
    {
        private const float Stub = 0.25f;
        private const float Together = 1e-4f;
        private const float WholeCopy = 0.99f;
        private const float TinyAxis = 1e-12f;
        private const string Biped = "bip0";

        private static readonly string[][] HumanChains =
        [
            ["hips", "spine", "chest", "upperChest", "neck", "head"],
            ["leftShoulder", "leftUpperArm", "leftLowerArm", "leftHand", "leftMiddleProximal"],
            ["rightShoulder", "rightUpperArm", "rightLowerArm", "rightHand", "rightMiddleProximal"],
            ["leftUpperLeg", "leftLowerLeg", "leftFoot", "leftToes"],
            ["rightUpperLeg", "rightLowerLeg", "rightFoot", "rightToes"],
        ];

        private static readonly string[][] ArmNames =
        [
            ["左腕", "左ひじ", "左手首"],
            ["右腕", "右ひじ", "右手首"],
            ["leftarm", "leftforearm", "lefthand"],
            ["rightarm", "rightforearm", "righthand"],
            ["leftupperarm", "leftlowerarm", "lefthand"],
            ["rightupperarm", "rightlowerarm", "righthand"],
            ["leftarm", "leftelbow", "leftwrist"],
            ["rightarm", "rightelbow", "rightwrist"],
            ["upperarml", "forearml", "handl"],
            ["upperarmr", "forearmr", "handr"],
            ["upperarml", "lowerarml", "handl"],
            ["upperarmr", "lowerarmr", "handr"],
            ["lupperarm", "lforearm", "lhand"],
            ["rupperarm", "rforearm", "rhand"],
        ];

        private static readonly string[][] LegNames =
        [
            ["左足", "左ひざ", "左足首"],
            ["右足", "右ひざ", "右足首"],
            ["leftupleg", "leftleg", "leftfoot"],
            ["rightupleg", "rightleg", "rightfoot"],
            ["leftupperleg", "leftlowerleg", "leftfoot"],
            ["rightupperleg", "rightlowerleg", "rightfoot"],
            ["leftleg", "leftknee", "leftankle"],
            ["rightleg", "rightknee", "rightankle"],
            ["thighl", "shinl", "footl"],
            ["thighr", "shinr", "footr"],
            ["thighl", "calfl", "footl"],
            ["thighr", "calfr", "footr"],
            ["upperlegl", "lowerlegl", "footl"],
            ["upperlegr", "lowerlegr", "footr"],
            ["lthigh", "lcalf", "lfoot"],
            ["rthigh", "rcalf", "rfoot"],
        ];

        private readonly ModelData model;
        private readonly ModelPose.PoseFrames rest;
        private readonly ILookup<string, int> named;
        private readonly HashSet<int> linked;
        private readonly HashSet<int> carriers;
        private readonly HashSet<int> movable;
        private readonly HashSet<int> main;
        private readonly Vector3[] tails;
        private readonly Vector3 front;

        public ModelRig(ModelData model)
        {
            this.model = model;

            rest = ModelPose.Compute(model.Bones);
            named = Enumerable.Range(0, model.Bones.Length).ToLookup(bone => model.Bones[bone].Name);
            linked = [.. model.Iks.SelectMany(chain => chain.Links).Select(link => link.Bone)];
            Carries = FindCarries();
            carriers = [.. Carries.SelectMany(carry => carry.Carriers)];
            movable = Movable();
            main = Main();
            tails = Tails();
            Limbs = FindLimbs();
            Head = FindHead();
            front = Front();
        }

        public ModelLimb[] Limbs { get; }

        public int Head { get; }

        public ModelCarry[] Carries { get; }

        public IEnumerable<int> Named(string name) => named[name];

        public int Find(string name) => named[name].FirstOrDefault(-1);

        public bool IsLinked(int bone) => linked.Contains(bone);

        public bool IsCarrier(int bone) => carriers.Contains(bone);

        public bool CanMove(int bone) => movable.Contains(bone);

        public bool IsMain(int bone) => main.Contains(bone);

        public bool IsTwist(int bone) => model.Bones[bone].TurnAxis is not null;

        public Vector3 TailOf(int bone) => tails[bone];

        public Vector3 HeadOf(int bone) => rest.Globals[bone].Translation;

        public Vector3 PlaceOf(int bone, in Matrix4x4 fit) => Vector3.Transform(HeadOf(bone), model.Root * fit);

        public Matrix4x4? ShiftOf(int bone, IReadOnlyList<Matrix4x4>? pose, in Matrix4x4 fit)
        {
            var place = model.Root * fit;

            return Matrix4x4.Invert(rest.Globals[bone] * place, out var back) ? back * ModelPose.GlobalOf(model.Bones, pose, bone) * place : null;
        }

        public Vector3 MoveOf(int bone, in Vector3 pixels)
            => Matrix4x4.Invert(rest.Frames[bone] * model.Root, out var back)
                ? Vector3.TransformNormal(WorldScale.ToWorldPosition(pixels.X, pixels.Y, pixels.Z), back)
                : Vector3.Zero;

        public Vector3 PixelsOf(int bone, in Vector3 move) => WorldScale.ToPixelOffset(Vector3.TransformNormal(move, rest.Frames[bone] * model.Root));

        public Vector3 FrontOf(int bone, in Matrix4x4 global)
            => Matrix4x4.Invert(rest.Globals[bone], out var back) ? Vector3.TransformNormal(front, back * global) : front;

        public ModelIk? IkOnto(int target) => model.Iks.FirstOrDefault(chain => chain.Target == target);

        public Matrix4x4 AxesOf(int bone)
        {
            if (model.Bones[bone].TurnAxis is { } axis)
                return Aimed(Vector3.UnitZ, axis);

            if (model.Bones[bone].Axes is { } axes)
                return axes;

            var tail = tails[bone];

            if (tail.LengthSquared() < TinyAxis)
                return Matrix4x4.Identity;

            var along = Vector3.Normalize(tail);

            return Aimed(NearestAxis(along), along);
        }

        public bool IsUnder(int bone, int above) => Upward(bone).Contains(above);

        public IEnumerable<int> Under(int bone) => model.Children[bone].SelectMany(child => Under(child).Prepend(child));

        public string PlainOf(int bone)
        {
            var name = model.Bones[bone].Name;
            var letters = name[(name.LastIndexOf(':') + 1)..].Where(letter => letter is not ('_' or '.' or '-' or ' '));
            var plain = string.Concat(letters).ToLowerInvariant();

            return plain.StartsWith(Biped, StringComparison.Ordinal)
                ? plain[Biped.Length..].TrimStart('0', '1', '2', '3', '4', '5', '6', '7', '8', '9')
                : plain;
        }

        public IEnumerable<int> Upward(int bone)
        {
            for (var steps = 0; bone >= 0 && steps <= model.Bones.Length; steps++)
            {
                yield return bone;

                bone = model.Bones[bone].Parent;
            }
        }

        private static Vector3 NearestAxis(in Vector3 along)
        {
            var size = Vector3.Abs(along);

            if (size.Y >= size.X && size.Y >= size.Z)
                return Vector3.UnitY * MathF.Sign(along.Y);

            return size.X >= size.Z ? Vector3.UnitX * MathF.Sign(along.X) : Vector3.UnitZ * MathF.Sign(along.Z);
        }

        private static Matrix4x4 Aimed(in Vector3 from, in Vector3 onto)
        {
            var axis = Vector3.Cross(from, onto);
            var dot = Math.Clamp(Vector3.Dot(from, onto), -1f, 1f);

            if (axis.LengthSquared() < TinyAxis)
                return dot > 0f ? Matrix4x4.Identity : Matrix4x4.CreateRotationX(MathF.PI);

            return Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Acos(dot));
        }

        private ModelCarry[] FindCarries()
        {
            var goals = model.Iks.Select(chain => chain.Bone).ToHashSet();
            var found = new List<ModelCarry>();

            foreach (var chain in model.Iks)
            {
                if (Upward(model.Bones[chain.Bone].Parent).Any(goals.Contains))
                    continue;

                var links = chain.Links.Select(link => link.Bone).ToArray();
                var root = links.FirstOrDefault(link => !links.Any(other => other != link && IsUnder(link, other)), -1);

                if (root < 0)
                    continue;

                var top = model.Bones[root].Parent;
                var above = Upward(top).TakeWhile(bone => !IsUnder(chain.Bone, bone)).Where(bone => !linked.Contains(bone)).ToArray();

                if (above.Length > 0)
                    found.Add(new ModelCarry(chain.Bone, top, above));
            }

            return [.. found];
        }

        private HashSet<int> Movable()
        {
            var flagged = Enumerable.Range(0, model.Bones.Length).Where(bone => model.Bones[bone].CanMove).ToHashSet();

            if (flagged.Count > 0)
                return flagged;

            if (model.HumanBones.TryGetValue("hips", out var hips))
                return [hips];

            return [.. Enumerable.Range(0, model.Bones.Length).Where(bone => model.Bones[bone].Parent < 0)];
        }

        private HashSet<int> Main()
        {
            if (model.HumanBones.Count > 0)
                return [.. model.HumanBones.Values];

            var swinging = model.Springs.SelectMany(spring => spring.Joints).Select(joint => joint.Bone).ToHashSet();
            var shown = Enumerable.Range(0, model.Bones.Length).Where(bone => !model.Bones[bone].IsHidden).ToArray();
            var found = shown.Where(bone => !swinging.Contains(bone) && !IsCopy(bone)).ToHashSet();

            return found.Count > 0 ? found : [.. shown];
        }

        private bool IsCopy(int bone)
            => model.InheritOf.TryGetValue(bone, out var inherit)
            && inherit is { Rotation: true, Weight: >= WholeCopy }
            && !model.Bones[inherit.From].IsHidden
            && Vector3.Distance(HeadOf(bone), HeadOf(inherit.From)) <= Together * MathF.Max(Height(), 1f);

        private float Height()
        {
            var min = float.MaxValue;
            var max = float.MinValue;

            foreach (var place in rest.Globals)
            {
                min = MathF.Min(min, place.M42);
                max = MathF.Max(max, place.M42);
            }

            return max > min ? max - min : 0f;
        }

        private Vector3[] Tails()
        {
            var made = new Vector3[model.Bones.Length];
            var ready = new bool[made.Length];
            var height = Height();
            var same = height * Together;

            foreach (var chain in HumanChains)
            {
                var bones = chain.Where(model.HumanBones.ContainsKey).Select(name => model.HumanBones[name]).ToArray();

                for (var i = 0; i + 1 < bones.Length; i++)
                {
                    made[bones[i]] = HeadOf(bones[i + 1]) - HeadOf(bones[i]);
                    ready[bones[i]] = true;
                }
            }

            for (var bone = 0; bone < made.Length; bone++)
                Tail(bone);

            for (var bone = 0; bone < made.Length; bone++)
                made[bone] = Matrix4x4.Invert(rest.Globals[bone], out var back) ? Vector3.TransformNormal(made[bone], back) : Vector3.Zero;

            return made;

            Vector3 Tail(int bone)
            {
                if (ready[bone])
                    return made[bone];

                ready[bone] = true;

                if ((model.Bones[bone].Tail ?? model.Bones[bone].ShownTail) is { } own)
                    return made[bone] = Vector3.TransformNormal(own, rest.Globals[bone]);

                var reach = model.Children[bone]
                    .Select(child => HeadOf(child) - HeadOf(bone))
                    .Where(offset => offset.Length() > same)
                    .ToArray();

                if (reach.Length == 1)
                    return made[bone] = reach[0];

                var parent = model.Bones[bone].Parent;
                var step = parent >= 0 ? HeadOf(bone) - HeadOf(parent) : Vector3.Zero;
                var flow = step.Length() > same ? step : parent >= 0 ? Tail(parent) : Vector3.Zero;
                var length = reach.Length > 0 ? reach.Min(offset => offset.Length()) : step.Length() > same ? step.Length() : height * 0.05f;

                return made[bone] = (flow.Length() > same ? Vector3.Normalize(flow) : Vector3.UnitY) * (length * Stub);
            }
        }

        private Vector3 Front()
        {
            if (!Matrix4x4.Invert(model.Root, out var back))
                return Vector3.UnitZ;

            var up = Vector3.TransformNormal(Vector3.UnitY, back);

            foreach (var left in Limbs.Where(limb => limb.IsLeft))
            {
                foreach (var right in Limbs.Where(limb => !limb.IsLeft && limb.IsLeg == left.IsLeg))
                {
                    var found = Vector3.Cross(HeadOf(left.Upper) - HeadOf(right.Upper), up);

                    if (found.LengthSquared() > TinyAxis)
                        return Vector3.Normalize(found);
                }
            }

            return Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitZ, back));
        }

        private int FindHead()
        {
            if (model.HumanBones.TryGetValue("head", out var head))
                return head;

            return Enumerable.Range(0, model.Bones.Length).FirstOrDefault(bone => PlainOf(bone) is "head" or "頭", -1);
        }

        private ModelLimb[] FindLimbs()
        {
            var human = model.HumanBones;
            var found = new List<ModelLimb>();

            foreach (var side in (string[])["left", "right"])
            {
                Add(human.GetValueOrDefault(side + "UpperArm", -1), human.GetValueOrDefault(side + "LowerArm", -1), human.GetValueOrDefault(side + "Hand", -1), false, side == "left");
                Add(human.GetValueOrDefault(side + "UpperLeg", -1), human.GetValueOrDefault(side + "LowerLeg", -1), human.GetValueOrDefault(side + "Foot", -1), true, side == "left");
            }

            if (found.Count > 0)
                return [.. found];

            var plain = Enumerable.Range(0, model.Bones.Length).ToLookup(PlainOf);

            foreach (var (table, isLeg) in new[] { (ArmNames, false), (LegNames, true) })
            {
                for (var i = 0; i < table.Length; i++)
                {
                    if (table[i].All(plain.Contains))
                        Add(plain[table[i][0]].First(), plain[table[i][1]].First(), plain[table[i][2]].First(), isLeg, i % 2 == 0);
                }
            }

            return [.. found];

            void Add(int upper, int lower, int end, bool isLeg, bool isLeft)
            {
                if (upper < 0 || lower < 0 || end < 0 || upper == lower || lower == end || !IsUnder(lower, upper) || !IsUnder(end, lower))
                    return;

                found.Add(new ModelLimb(upper, lower, end, isLeg, isLeft));
            }
        }
    }
}
