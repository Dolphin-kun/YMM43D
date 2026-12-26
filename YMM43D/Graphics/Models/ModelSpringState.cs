using System.Numerics;

namespace YMM43D.Graphics.Models
{
    public sealed class ModelSpringState
    {
        private const int MaxCatchUp = 30;
        private const int MaxSubSteps = 8;
        private const float StepSeconds = 1f / 60f;
        private const float JumpReach = 8f;
        private const float PullReach = 0.04f;
        private const float MaxPull = 0.25f;
        private const float PassingPush = 0.15f;

        private ModelData? source;
        private IReadOnlyList<ModelSpring>? held;
        private float[] pulls = [];
        private float[] depths = [];
        private ModelSpringCollider[] colliders = [];
        private bool[] sways = [];
        private int[][] hits = [];
        private Solid[] solids = [];
        private Vector3[]? tails;
        private Vector3[]? previous;
        private Vector3[]? calm;
        private int lastFrame = int.MinValue;
        private Matrix4x4[]? result;
        private Matrix4x4[]? lastPose;
        private Matrix4x4[]? passing;
        private Matrix4x4[]? settled;
        private Matrix4x4 lastWorld = Matrix4x4.Identity;

        public Matrix4x4[]? Apply(
            ModelData model,
            IReadOnlyList<ModelSpring> springs,
            Matrix4x4[]? pose,
            int frame,
            float seconds,
            in Matrix4x4 world,
            float softness = 1f,
            float sway = 1f)
        {
            if (springs.Count == 0 || seconds <= 0f)
                return pose;

            if (!ReferenceEquals(source, model) || !ReferenceEquals(held, springs) || tails is null)
            {
                source = model;
                held = springs;
                pulls = PullsOf(model, springs);
                Gather(model, springs);
                depths = new float[springs.Sum(spring => spring.Joints.Sum(joint => joint.TouchCount) * spring.Colliders.Length)];

                var count = pulls.Length;

                tails = new Vector3[count];
                previous = new Vector3[count];
                calm = new Vector3[count];
                lastFrame = int.MinValue;
            }

            if (frame == lastFrame && result is not null)
            {
                if (Same(pose, lastPose))
                    return result;

                lastFrame = int.MinValue;
            }

            var steps = frame - lastFrame;

            if (Jumped(model, springs, world, steps))
                steps = 0;

            if (steps is < 1 or > MaxCatchUp)
            {
                Settle(model, springs, pose, seconds, world, softness, sway, rest: true);

                calm.AsSpan().CopyTo(tails);
                calm.AsSpan().CopyTo(previous);

                return Remember(pose, frame, world);
            }

            var parts = Math.Clamp((int)MathF.Ceiling(seconds / StepSeconds), 1, MaxSubSteps);
            var total = steps * parts;

            for (var part = 1; part <= total; part++)
            {
                var share = (float)part / total;
                var place = Matrix4x4.Lerp(lastWorld, world, share);
                var stance = part < total ? Between(lastPose, pose, share) : pose;

                Settle(model, springs, stance, seconds / parts, place, softness, sway, rest: true);
                Settle(model, springs, stance, seconds / parts, place, softness, sway, rest: false);
            }

            return Remember(pose, frame, world);
        }

        public void Forget()
        {
            lastFrame = int.MinValue;
            lastPose = null;
        }

        public Matrix4x4[]? Last(ModelData model, IReadOnlyList<ModelSpring> springs, Matrix4x4[]? pose)
        {
            if (!ReferenceEquals(source, model) || result is not { } last)
                return null;

            if (Same(pose, lastPose))
                return last;

            var made = new Matrix4x4[last.Length];

            for (var i = 0; i < made.Length; i++)
                made[i] = pose is not null && i < pose.Length ? pose[i] : Matrix4x4.Identity;

            foreach (var spring in springs)
            {
                foreach (var joint in spring.Joints)
                    made[joint.Bone] = last[joint.Bone];
            }

            return made;
        }

        private Matrix4x4[]? Between(Matrix4x4[]? from, Matrix4x4[]? to, float share)
        {
            if (from is null || to is null || from.Length != to.Length)
                return to;

            if (passing is null || passing.Length != to.Length)
                passing = new Matrix4x4[to.Length];

            for (var i = 0; i < to.Length; i++)
                passing[i] = from[i] == to[i] ? to[i] : Between(from[i], to[i], share);

            return passing;
        }

        private static Matrix4x4 Between(in Matrix4x4 from, in Matrix4x4 to, float share)
        {
            if (!Matrix4x4.Decompose(from, out var scale, out var turn, out var shift) || !Matrix4x4.Decompose(to, out var nextScale, out var nextTurn, out var nextShift))
                return to;

            return Matrix4x4.CreateScale(Vector3.Lerp(scale, nextScale, share))
                * Matrix4x4.CreateFromQuaternion(Quaternion.Slerp(turn, nextTurn, share))
                * Matrix4x4.CreateTranslation(Vector3.Lerp(shift, nextShift, share));
        }

        private Matrix4x4[]? Remember(Matrix4x4[]? pose, int frame, in Matrix4x4 world)
        {
            (result, settled) = (settled, result);
            lastFrame = frame;
            lastWorld = world;

            if (pose is null)
            {
                lastPose = null;

                return result;
            }

            if (lastPose is null || lastPose.Length != pose.Length)
                lastPose = new Matrix4x4[pose.Length];

            pose.AsSpan().CopyTo(lastPose);

            return result;
        }

        private static bool Same(Matrix4x4[]? one, Matrix4x4[]? other)
        {
            if (one is null || other is null)
                return one is null && other is null;

            if (one.Length != other.Length)
                return false;

            for (var i = 0; i < one.Length; i++)
            {
                if (one[i] != other[i])
                    return false;
            }

            return true;
        }

        private static float[] PullsOf(ModelData model, IReadOnlyList<ModelSpring> springs)
        {
            var unit = ScaleOf(model.Root);
            var spans = new Dictionary<int, float>();
            var made = new List<float>();

            foreach (var joint in springs.SelectMany(spring => spring.Joints))
            {
                var span = spans.GetValueOrDefault(model.Bones[joint.Bone].Parent) + joint.Length * unit;

                spans[joint.Bone] = span;
                made.Add(MathF.Min(PullReach / MathF.Max(span, 1e-6f), MaxPull));
            }

            return [.. made];
        }

        private void Gather(ModelData model, IReadOnlyList<ModelSpring> springs)
        {
            var numbers = new Dictionary<ModelSpringCollider, int>();
            var bones = springs.SelectMany(spring => spring.Joints).Select(joint => joint.Bone).ToHashSet();

            hits = [.. springs.Select(spring => spring.Colliders.Select(NumberOf).ToArray())];
            colliders = [.. numbers.Keys];
            sways = [.. colliders.Select(collider => IsSwung(collider.Bone))];
            solids = new Solid[colliders.Length];

            int NumberOf(ModelSpringCollider collider)
            {
                if (collider.Bone < 0 || collider.Bone >= model.Bones.Length || collider.Radius <= 0f)
                    return -1;

                numbers.TryAdd(collider, numbers.Count);

                return numbers[collider];
            }

            bool IsSwung(int bone)
            {
                while (bone >= 0 && !bones.Contains(bone))
                    bone = model.Bones[bone].Parent;

                return bone >= 0;
            }
        }

        private bool Jumped(ModelData model, IReadOnlyList<ModelSpring> springs, in Matrix4x4 world, int steps)
        {
            if (lastFrame == int.MinValue)
                return false;

            var moved = Vector3.Distance(world.Translation, lastWorld.Translation) / Math.Max(steps, 1);

            if (moved < 1e-6f)
                return false;

            var longest = 0f;

            foreach (var spring in springs)
            {
                foreach (var joint in spring.Joints)
                    longest = MathF.Max(longest, joint.Length);
            }

            if (longest <= 1e-6f)
                return false;

            var scale = ScaleOf(model.Root * world);

            return moved > longest * MathF.Max(scale, 1e-3f) * JumpReach;
        }

        private static float ScaleOf(in Matrix4x4 place) => new Vector3(place.M11, place.M12, place.M13).Length();

        private void Settle(
            ModelData model,
            IReadOnlyList<ModelSpring> springs,
            Matrix4x4[]? pose,
            float seconds,
            in Matrix4x4 world,
            float softness,
            float sway,
            bool rest)
        {
            if (settled is null || settled.Length != model.Bones.Length)
                settled = new Matrix4x4[model.Bones.Length];

            var made = settled;

            for (var i = 0; i < made.Length; i++)
                made[i] = pose is not null && i < pose.Length ? pose[i] : Matrix4x4.Identity;

            var globals = ModelPose.Compute(model.Bones, made).Globals;
            var at = 0;
            var contact = 0;

            var stage = model.Root * world;

            if (!Matrix4x4.Invert(stage, out var back))
                return;

            var unit = MathF.Max(ScaleOf(model.Root), 1e-6f);

            for (var i = 0; i < solids.Length; i++)
                solids[i] = Span(colliders[i], globals, stage);

            for (var number = 0; number < springs.Count; number++)
            {
                var spring = springs[number];
                var touch = 0;

                for (var i = 0; i < spring.Joints.Length; i++, at++)
                {
                    var joint = spring.Joints[i];
                    var place = globals[joint.Bone] * stage;
                    var head = place.Translation;
                    var reach = Vector3.TransformNormal(joint.Axis * joint.Length, place);

                    if (reach.LengthSquared() < 1e-12f)
                    {
                        touch += joint.TouchCount * spring.Colliders.Length;
                        contact += joint.TouchCount * spring.Colliders.Length;

                        continue;
                    }

                    var length = reach.Length();
                    var axis = reach / length;
                    var scale = length / joint.Length;
                    var hang = joint.Hang.Length() * -Vector3.UnitY - Vector3.TransformNormal(joint.Hang, place) / scale;
                    var aim = (axis * joint.Stiffness + hang) / MathF.Max(softness, 0.01f) + joint.Gravity;
                    var aside = aim;

                    if (!rest)
                    {
                        var pull = 1f - MathF.Pow(1f - Math.Clamp(pulls[at] / MathF.Max(softness, 0.01f), 0f, 1f), seconds * 60f);
                        var drag = Math.Clamp(joint.Drag / MathF.Max(sway, 0.01f), 0f, 1f);
                        var moving = (tails![at] - previous![at]) * MathF.Pow(1f - drag, seconds * 60f);

                        aside = tails[at] + moving + (calm![at] - tails[at]) * pull + aim * (seconds * scale / unit) - head;
                    }

                    aside = aside.LengthSquared() > 1e-12f ? Vector3.Normalize(aside) : axis;

                    var held = PushOut(spring, hits[number], i, touch, contact, globals, stage, place, axis, aside, rest);

                    if (rest && joint.Limit is { } limit)
                        held = Hold(limit, joint.Axis, held, place);

                    if (rest)
                        Measure(spring, hits[number], i, contact, place, TurnBetween(axis, held));

                    var next = head + held * length;

                    touch += joint.TouchCount * spring.Colliders.Length;
                    contact += joint.TouchCount * spring.Colliders.Length;

                    if (rest)
                    {
                        calm![at] = next;
                    }
                    else
                    {
                        var speed = next - tails![at];
                        var most = Vector3.Distance(head + aside * length, tails[at]);

                        previous![at] = next - speed * MathF.Min(most / MathF.Max(speed.Length(), 1e-9f), 1f);
                        tails[at] = next;
                    }

                    var turn = TurnBetween(axis, Vector3.Normalize(next - head));

                    if (turn.IsIdentity)
                        continue;

                    var moved = place
                        * Matrix4x4.CreateTranslation(-head) * turn * Matrix4x4.CreateTranslation(head);

                    var global = moved * back;

                    if (Matrix4x4.Invert(model.Bones[joint.Bone].Local * ParentOf(model, globals, joint.Bone), out var undo))
                    {
                        made[joint.Bone] = global * undo;
                    }

                    globals[joint.Bone] = global;

                    Spread(model, globals, made, joint.Bone);
                }
            }
        }

        private static Vector3 Hold(ModelSpringLimit limit, in Vector3 axis, in Vector3 aim, in Matrix4x4 place)
        {
            var local = new Vector3(
                Vector3.Dot(aim, place.X.AsVector3()),
                Vector3.Dot(aim, place.Y.AsVector3()),
                Vector3.Dot(aim, place.Z.AsVector3()));

            return Vector3.Normalize(Vector3.TransformNormal(limit.Hold(axis, Vector3.Normalize(local)), place));
        }

        private void Measure(
            ModelSpring spring,
            int[] numbers,
            int index,
            int contact,
            in Matrix4x4 place,
            in Matrix4x4 turn)
        {
            var joint = spring.Joints[index];

            foreach (var number in numbers)
            {
                for (var i = 0; i < joint.TouchCount; i++, contact++)
                {
                    if (float.IsPositiveInfinity(depths[contact]))
                        continue;

                    var point = place.Translation + Vector3.TransformNormal(Vector3.TransformNormal(joint.Touch(i), place), turn);

                    depths[contact] = Vector3.Distance(solids[number].Nearest(point), point);
                }
            }
        }

        private Vector3 PushOut(
            ModelSpring spring,
            int[] numbers,
            int index,
            int touch,
            int contact,
            Matrix4x4[] globals,
            in Matrix4x4 stage,
            in Matrix4x4 place,
            in Vector3 axis,
            Vector3 aim,
            bool rest)
        {
            if (numbers.Length == 0)
                return aim;

            var joint = spring.Joints[index];
            var count = joint.TouchCount;
            var length = Vector3.TransformNormal(joint.Axis * joint.Length, place).Length();
            var across = Vector3.TransformNormal(joint.Across, place);
            var turn = TurnBetween(axis, aim);
            var reach = 0f;

            for (var i = 0; i < count; i++)
                reach = MathF.Max(reach, Vector3.TransformNormal(joint.Touch(i), place).Length());

            foreach (var number in numbers)
            {
                var first = touch;
                var known = contact;

                touch += count;
                contact += count;

                if (rest)
                    Array.Fill(depths, float.PositiveInfinity, known, count);

                if (number < 0)
                    continue;

                if (sways[number])
                    solids[number] = Span(colliders[number], globals, stage);

                var collider = colliders[number];
                var solid = solids[number];
                var widest = (collider.Radius + joint.HitRadius) * solid.Scale + reach;

                if (Vector3.DistanceSquared(solid.Nearest(place.Translation), place.Translation) > widest * widest)
                    continue;

                for (var i = 0; i < count; i++)
                {
                    var (slack, isBeside) = first + i < spring.Rests.Length ? spring.Rests[first + i] : default;
                    var keep = (collider.Radius + joint.HitRadius - slack) * solid.Scale;

                    if (rest)
                        depths[known + i] = keep;
                    else
                        keep = MathF.Min(keep, depths[known + i]);

                    var arm = Vector3.TransformNormal(Vector3.TransformNormal(joint.Touch(i), place), turn);
                    var point = place.Translation + arm;
                    var near = solid.Nearest(point);
                    var apart = point - near;
                    var span = apart.Length();

                    if (span >= keep)
                        continue;

                    if (span < 1e-6f)
                        apart = arm;

                    if (apart.LengthSquared() < 1e-12f)
                        continue;

                    var push = near + Vector3.Normalize(apart) * keep - point;

                    if (across != Vector3.Zero)
                    {
                        var wide = Vector3.Normalize(Vector3.TransformNormal(across, turn));

                        push -= wide * Vector3.Dot(push, wide);
                    }

                    var pushed = aim * MathF.Max(length, arm.Length()) + push * (rest || isBeside ? 1f : PassingPush);

                    if (pushed.LengthSquared() < 1e-12f)
                        continue;

                    aim = Vector3.Normalize(pushed);
                    turn = TurnBetween(axis, aim);
                }
            }

            return aim;
        }

        private static Solid Span(in ModelSpringCollider collider, Matrix4x4[] globals, in Matrix4x4 stage)
        {
            var place = globals[collider.Bone];
            var from = Vector3.Transform(Vector3.Transform(collider.Offset, place), stage);
            var to = collider.IsCapsule ? Vector3.Transform(Vector3.Transform(collider.Tail, place), stage) : from;
            var side = Vector3.TransformNormal(new Vector3(place.M11, place.M12, place.M13), stage);

            return new Solid(from, to, side.Length());
        }

        private readonly record struct Solid(Vector3 From, Vector3 To, float Scale)
        {
            public Vector3 Nearest(in Vector3 point) => ModelSpringCollider.Nearest(From, To, point);
        }

        private static Matrix4x4 ParentOf(ModelData model, Matrix4x4[] globals, int bone)
        {
            var parent = model.Bones[bone].Parent;

            return parent >= 0 && parent < globals.Length ? globals[parent] : Matrix4x4.Identity;
        }

        private static void Spread(ModelData model, Matrix4x4[] globals, Matrix4x4[] pose, int bone)
        {
            foreach (var child in model.Children[bone])
            {
                globals[child] = pose[child] * model.Bones[child].Local * globals[bone];

                Spread(model, globals, pose, child);
            }
        }

        private static Matrix4x4 TurnBetween(in Vector3 a, in Vector3 b)
        {
            var axis = Vector3.Cross(a, b);
            var dot = Math.Clamp(Vector3.Dot(a, b), -1f, 1f);

            if (axis.LengthSquared() < 1e-12f)
            {
                if (dot > 0f)
                    return Matrix4x4.Identity;

                var side = MathF.Abs(a.Y) > 0.9f ? Vector3.UnitZ : Vector3.UnitY;

                axis = Vector3.Cross(a, side);
            }

            return Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Acos(dot));
        }
    }
}
