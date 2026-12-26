using System.Numerics;

namespace YMM43D.Commons
{
    public readonly record struct TurnGrip(Vector3 Anchor, Vector3 Normal, Vector3 Pull, float Radius)
    {
        private const float LeastPull = 0.2f;
        private const float NearPreference = 0.02f;

        public static TurnGrip? Grab(in TransformGizmo gizmo, in Vector3 axis, in PickRay ray)
        {
            var radius = TransformGizmo.RingRadius * gizmo.Scale;
            var (right, up) = TransformGizmo.PlaneBasis(axis);

            var nearest = float.MaxValue;
            TurnGrip? found = null;

            for (var i = 0; i < TransformGizmo.RingSegments; i++)
            {
                var (sin, cos) = MathF.SinCos(MathF.Tau * i / TransformGizmo.RingSegments);
                var outward = right * cos + up * sin;
                var point = gizmo.Origin + outward * radius;

                var tangent = Vector3.Cross(axis, outward);
                var pull = tangent - ray.Direction * Vector3.Dot(tangent, ray.Direction);

                if (pull.Length() < LeastPull)
                    continue;

                var depth = Vector3.Dot(point - ray.Origin, ray.Direction);
                var distance = Vector3.Distance(point, ray.Origin + ray.Direction * depth) + depth * NearPreference;

                if (distance >= nearest || ray.IntersectPlane(point, ray.Direction) is not { } anchor)
                    continue;

                nearest = distance;
                found = new TurnGrip(anchor, ray.Direction, Vector3.Normalize(pull), radius);
            }

            return found;
        }

        public float? Degrees(in PickRay ray)
            => ray.IntersectPlane(Anchor, Normal) is { } hit ? float.RadiansToDegrees(Vector3.Dot(hit - Anchor, Pull) / Radius) : null;
    }
}
