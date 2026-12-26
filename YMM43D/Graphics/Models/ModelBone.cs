using System.Numerics;

namespace YMM43D.Graphics.Models
{
    public readonly record struct ModelBone(string Name, int Parent, Matrix4x4 Local, Matrix4x4 InverseBind)
    {
        public Vector3? Tail { get; init; }

        public Vector3? ShownTail { get; init; }

        public Vector3? TurnAxis { get; init; }

        public Matrix4x4? Axes { get; init; }

        public bool IsHidden { get; init; }

        public bool CanMove { get; init; }
    }
}
