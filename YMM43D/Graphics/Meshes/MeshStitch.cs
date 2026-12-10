using System.Numerics;

namespace YMM43D.Graphics.Meshes
{
    public static class MeshStitch
    {
        private const float Reach = 1e-4f;

        public readonly record struct Corner(int Point, int From, float Along);

        public static Corner[][] Stitched(IReadOnlyList<Vector3> points, IReadOnlyList<int[]> faces)
        {
            var uses = new Dictionary<(int, int), int>();

            foreach (var face in faces)
            {
                for (var i = 0; i < face.Length; i++)
                {
                    var key = Key(face[i], face[(i + 1) % face.Length]);
                    uses[key] = uses.GetValueOrDefault(key) + 1;
                }
            }

            var loose = new HashSet<int>();

            foreach (var ((a, b), count) in uses)
            {
                if (count != 1)
                    continue;

                loose.Add(a);
                loose.Add(b);
            }

            var candidates = loose.ToArray();
            var result = new Corner[faces.Count][];

            for (var f = 0; f < faces.Count; f++)
            {
                var face = faces[f];
                var corners = new List<Corner>(face.Length);

                for (var i = 0; i < face.Length; i++)
                {
                    var (from, to) = (face[i], face[(i + 1) % face.Length]);

                    corners.Add(new Corner(from, i, 0f));

                    if (uses[Key(from, to)] == 1)
                        corners.AddRange(Between(points, candidates, from, to).Select(found => new Corner(found.Point, i, found.Along)));
                }

                result[f] = [.. corners];
            }

            return result;
        }

        private static List<(int Point, float Along)> Between(IReadOnlyList<Vector3> points, int[] candidates, int from, int to)
        {
            var start = points[from];
            var span = points[to] - start;
            var length = span.LengthSquared();

            if (length < Reach * Reach)
                return [];

            var low = Vector3.Min(start, points[to]) - new Vector3(Reach);
            var high = Vector3.Max(start, points[to]) + new Vector3(Reach);
            var found = new List<(int Point, float Along)>();

            foreach (var candidate in candidates)
            {
                if (candidate == from || candidate == to)
                    continue;

                var point = points[candidate];

                if (point.X < low.X || point.Y < low.Y || point.Z < low.Z || point.X > high.X || point.Y > high.Y || point.Z > high.Z)
                    continue;

                var along = Vector3.Dot(point - start, span) / length;

                if (along <= 0f || along >= 1f || Vector3.DistanceSquared(start + span * along, point) > Reach * Reach)
                    continue;

                found.Add((candidate, along));
            }

            found.Sort((left, right) => left.Along.CompareTo(right.Along));

            return found;
        }

        private static (int, int) Key(int a, int b) => a < b ? (a, b) : (b, a);
    }
}
