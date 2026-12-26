using System.Numerics;

namespace YMM43D.Graphics.Models
{
    internal static class ModelFace
    {
        private const float Reach = 0.6f;
        private const float Edge = 3f;
        private const int MostSamples = 10000;

        public static void Smooth(List<Vertex> vertices, List<uint> indices, List<ModelPart> parts, HashSet<uint> moved, HashSet<uint> eyes, HashSet<uint> mouth)
        {
            if (eyes.Count == 0 || mouth.Count == 0)
                return;

            var eye = Middle(vertices, eyes);
            var gap = Vector3.Distance(eye, Middle(vertices, mouth));
            var front = eyes.Concat(mouth).Aggregate(Vector3.Zero, (sum, index) => sum + vertices[(int)index].Normal);

            if (gap < 1e-6f || front.LengthSquared() < 1e-12f)
                return;

            var radius = gap * Reach;
            var center = eye - Vector3.Normalize(front) * radius;
            var areas = Areas(vertices, indices, parts.Where(part => part.Surface.IsCel), moved);
            int[] near = [.. Enumerable.Range(0, areas.Length).Where(index => areas[index] > 0f && Vector3.Distance(vertices[index].Position, center) < gap * Edge)];
            var step = 1 + near.Length / MostSamples;
            (Vector3 Place, Vector3 Facing)[] samples = [.. near.Where((_, at) => at % step == 0).Select(index => (vertices[index].Position, vertices[index].Normal * MathF.Sqrt(areas[index])))];
            var normals = new Vector3[near.Length];

            Parallel.For(0, near.Length, at =>
            {
                var vertex = vertices[near[at]];
                var outward = vertex.Position - center;
                var sum = Vector3.Zero;

                foreach (var (place, facing) in samples)
                {
                    var close = 1f - Vector3.DistanceSquared(vertex.Position, place) / (radius * radius);

                    if (close > 0f)
                        sum += facing * (close * close * MathF.Max(Vector3.Dot(outward, facing), 0f));
                }

                normals[at] = sum == Vector3.Zero
                    ? vertex.Normal
                    : Vector3.Lerp(vertex.Normal, Vector3.Normalize(sum), Math.Clamp(Edge - outward.Length() / gap, 0f, 1f));
            });

            for (var at = 0; at < near.Length; at++)
                vertices[near[at]] = vertices[near[at]] with { Normal = normals[at] };
        }

        private static Vector3 Middle(List<Vertex> vertices, HashSet<uint> chosen)
            => chosen.Aggregate(Vector3.Zero, (sum, index) => sum + vertices[(int)index].Position) / chosen.Count;

        private static float[] Areas(List<Vertex> vertices, List<uint> indices, IEnumerable<ModelPart> parts, HashSet<uint> moved)
        {
            var areas = new float[vertices.Count];

            foreach (var part in parts)
            {
                var corners = indices.GetRange(part.IndexStart, part.IndexCount);

                if (!corners.Any(moved.Contains))
                    continue;

                for (var i = 0; i + 2 < corners.Count; i += 3)
                {
                    var (a, b, c) = ((int)corners[i], (int)corners[i + 1], (int)corners[i + 2]);
                    var area = Vector3.Cross(vertices[b].Position - vertices[a].Position, vertices[c].Position - vertices[a].Position).Length();

                    areas[a] += area;
                    areas[b] += area;
                    areas[c] += area;
                }
            }

            return areas;
        }
    }
}
