using System.Numerics;

namespace YMM43D.Graphics.Models
{
    public sealed record ModelSpring(ModelSpringJoint[] Joints)
    {
        public ModelSpringCollider[] Colliders { get; init; } = [];

        internal (float Slack, bool IsBeside)[] Rests { get; private init; } = [];

        public const float DefaultStiffness = 1f;
        public const float DefaultDrag = 0.4f;
        public const float DefaultHitRadius = 0.02f;

        private const float DefaultLength = 0.07f;

        public static ModelSpring? From(
            IReadOnlyList<ModelBone> bones,
            int root,
            float stiffness = DefaultStiffness,
            float drag = DefaultDrag,
            Vector3 gravity = default,
            float hitRadius = 0f,
            ModelSpringCollider[]? colliders = null,
            float unit = 1f,
            IReadOnlySet<int>? except = null)
        {
            var joints = new List<ModelSpringJoint>();
            var waiting = new Queue<int>([root]);
            var seen = new HashSet<int> { root };

            while (waiting.TryDequeue(out var bone))
            {
                if (except?.Contains(bone) != true && Reach(bones, bone, unit) is { } reach)
                    joints.Add(new ModelSpringJoint(bone, reach.Axis, reach.Length, stiffness, drag, gravity, hitRadius / unit));

                for (var i = 0; i < bones.Count; i++)
                {
                    if (bones[i].Parent == bone && seen.Add(i))
                        waiting.Enqueue(i);
                }
            }

            if (joints.Count == 0)
                return null;

            return Allowing(new ModelSpring([.. joints]) { Colliders = colliders ?? [] }, bones);
        }

        public static ModelSpring Allowing(ModelSpring spring, IReadOnlyList<ModelBone> bones)
            => spring.Colliders.Length > 0 ? Allowing(spring, ModelPose.Compute(bones).Globals) : spring;

        internal static ModelSpring Allowing(ModelSpring spring, Matrix4x4[] globals)
        {
            var rests = new (float, bool)[spring.Joints.Sum(joint => joint.TouchCount) * spring.Colliders.Length];
            var at = 0;

            foreach (var joint in spring.Joints)
            {
                var place = joint.Bone >= 0 && joint.Bone < globals.Length ? globals[joint.Bone] : Matrix4x4.Identity;

                foreach (var collider in spring.Colliders)
                {
                    for (var i = 0; i < joint.TouchCount; i++, at++)
                    {
                        if (collider.Bone < 0 || collider.Bone >= globals.Length)
                            continue;

                        var point = Vector3.Transform(joint.Touch(i), place);
                        var span = Vector3.Distance(collider.Nearest(globals[collider.Bone], point), point);
                        var keep = collider.Radius + joint.HitRadius;

                        rests[at] = (MathF.Max(keep - span, 0f), span < keep + collider.Radius);
                    }
                }
            }

            return spring with { Rests = rests };
        }

        public static (Vector3 Axis, float Length)? Reach(IReadOnlyList<ModelBone> bones, int bone, float unit = 1f)
        {
            var child = -1;

            for (var i = 0; i < bones.Count; i++)
            {
                if (bones[i].Parent != bone)
                    continue;

                child = i;
                break;
            }

            var tail = child >= 0 ? bones[child].Local.Translation : bones[bone].Tail;
            var offset = tail ?? bones[bone].Local.Translation;
            var length = offset.Length();

            if (length < 1e-6f)
                return null;

            return (offset / length, tail is null ? DefaultLength / unit : length);
        }
    }
}
