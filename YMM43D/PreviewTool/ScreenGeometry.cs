using System.Numerics;

namespace YMM43D.PreviewTool
{
    internal static class ScreenGeometry
    {
        public static float AlongSegment(in Vector2 point, in Vector2 from, in Vector2 to)
        {
            var span = to - from;
            var length = span.LengthSquared();

            return length < 1e-6f ? 0f : Math.Clamp(Vector2.Dot(point - from, span) / length, 0f, 1f);
        }

        public static float DistanceToSegment(in Vector2 point, in Vector2 from, in Vector2 to)
            => Vector2.Distance(point, Vector2.Lerp(from, to, AlongSegment(point, from, to)));

        public static bool IsInsideTriangle(in Vector2 point, in Vector2 a, in Vector2 b, in Vector2 c)
        {
            var first = Side(a, b, point);
            var second = Side(b, c, point);
            var third = Side(c, a, point);

            return (first >= 0f && second >= 0f && third >= 0f) || (first <= 0f && second <= 0f && third <= 0f);
        }

        public static float Side(in Vector2 from, in Vector2 to, in Vector2 point) => (to.X - from.X) * (point.Y - from.Y) - (to.Y - from.Y) * (point.X - from.X);
    }
}
