using System.Numerics;

namespace Afterimage3D
{
    internal readonly record struct Placement(Matrix4x4 Placed, Matrix4x4 Carried)
    {
        public Matrix4x4 World => Placed * Carried;

        public static Placement Lerp(in Placement from, in Placement to, float amount)
            => new(Matrix4x4.Lerp(from.Placed, to.Placed, amount), Matrix4x4.Lerp(from.Carried, to.Carried, amount));

        public Matrix4x4 Dressed(in Matrix4x4 move, in Vector3 offset) => move * Placed * Matrix4x4.CreateTranslation(offset) * Carried;
    }
}
