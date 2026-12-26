using System.Numerics;

namespace YMM43D.Graphics.Models
{
    public readonly record struct ModelSpringJoint(int Bone, Vector3 Axis, float Length, float Stiffness, float Drag, Vector3 Gravity, float HitRadius = 0f)
    {
        public Vector3 Hang { get; init; }

        public Vector3[]? Touches { get; init; }

        public ModelSpringLimit? Limit { get; init; }

        internal Vector3 Across => Touches is { Length: > 1 } touches ? touches[^1] - touches[^2] : default;

        internal int TouchCount => Touches?.Length ?? 1;

        internal Vector3 Touch(int index) => Touches is { } touches ? touches[index] : Axis * Length;
    }
}
