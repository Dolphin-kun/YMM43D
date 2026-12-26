using System.Numerics;

namespace YMM43D.Graphics.Models
{
    public readonly record struct ModelSpringCollider(int Bone, Vector3 Offset, float Radius, Vector3 Tail, bool IsCapsule)
    {
        internal Vector3 Nearest(in Matrix4x4 place, in Vector3 point)
        {
            var from = Vector3.Transform(Offset, place);

            return IsCapsule ? Nearest(from, Vector3.Transform(Tail, place), point) : from;
        }

        internal static Vector3 Nearest(in Vector3 from, in Vector3 to, in Vector3 point)
        {
            var span = to - from;
            var length = span.LengthSquared();

            return length < 1e-12f ? from : from + span * Math.Clamp(Vector3.Dot(point - from, span) / length, 0f, 1f);
        }
    }
}
