using System.Numerics;
using YMM43D.Commons;
using YMM43D.Graphics;
using YMM43D.Graphics.Meshes;

namespace Scatter3D
{
    internal sealed class ScatterSpots(Vector3[] positions, Vector3[] normals, WorldBounds bounds)
    {
        public Vector3[] Positions { get; } = positions;

        public Vector3[] Normals { get; } = normals;

        public WorldBounds Bounds { get; } = bounds;

        public int Count => Positions.Length;

        public static ScatterSpots? Spread(SurfaceGeometry geometry, in Matrix4x4 world, int count, int seed)
        {
            var points = new Vector3[geometry.Vertices.Length];

            for (var i = 0; i < points.Length; i++)
                points[i] = Vector3.Transform(geometry.Vertices[i], world);

            var smooth = Matrix4x4.Invert(world, out var inverse) ? Matrix4x4.Transpose(inverse) : Matrix4x4.Identity;
            var mirrored = world.GetDeterminant() < 0f;
            var open = IsOpen(geometry);

            var triangles = new List<(int A, int B, int C)>();
            var totals = new List<float>();
            var total = 0f;

            foreach (var face in geometry.Faces)
            {
                var indices = face.Indices;

                for (var i = 1; i + 1 < indices.Length; i++)
                {
                    var area = Vector3.Cross(points[indices[i]] - points[indices[0]], points[indices[i + 1]] - points[indices[0]]).Length() / 2f;

                    if (area <= 0f)
                        continue;

                    total += area;
                    triangles.Add((indices[0], indices[i], indices[i + 1]));
                    totals.Add(total);
                }
            }

            if (total <= 0f)
                return null;

            var positions = new Vector3[count];
            var normals = new Vector3[count];
            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);

            for (var k = 0; k < count; k++)
            {
                var (a, b, c) = triangles[Pick(totals, ScatterRandom.Unit(seed, k, 0) * total)];
                var spread = MathF.Sqrt(ScatterRandom.Unit(seed, k, 1));
                var along = ScatterRandom.Unit(seed, k, 2);

                var wa = 1f - spread;
                var wb = spread * (1f - along);
                var wc = spread * along;

                var position = points[a] * wa + points[b] * wb + points[c] * wc;
                var normal = Facing(geometry, points, a, b, c, wa, wb, wc, smooth, mirrored);

                if (open && normal.Y < 0f)
                    normal = -normal;

                positions[k] = position;
                normals[k] = normal;
                min = Vector3.Min(min, position);
                max = Vector3.Max(max, position);
            }

            return new ScatterSpots(positions, normals, new WorldBounds(min, max));
        }

        private static Vector3 Facing(SurfaceGeometry geometry, Vector3[] points, int a, int b, int c, float wa, float wb, float wc, in Matrix4x4 smooth, bool mirrored)
        {
            var flat = -Vertex.GetNormal(points[a], points[b], points[c]);

            if (mirrored)
                flat = -flat;

            var normals = geometry.Normals;
            var blended = normals.Length == geometry.Vertices.Length
                ? Vector3.TransformNormal(normals[a] * wa + normals[b] * wb + normals[c] * wc, smooth)
                : Vector3.Zero;

            if (blended.LengthSquared() < 1e-12f)
                return flat;

            blended = Vector3.Normalize(blended);

            return Vector3.Dot(blended, flat) < 0f ? -blended : blended;
        }

        private static int Pick(List<float> totals, float at)
        {
            var low = 0;
            var high = totals.Count - 1;

            while (low < high)
            {
                var middle = (low + high) / 2;

                if (totals[middle] < at)
                    low = middle + 1;
                else
                    high = middle;
            }

            return low;
        }

        private static bool IsOpen(SurfaceGeometry geometry)
        {
            var welded = new Dictionary<Vector3, int>();
            var ids = new int[geometry.Vertices.Length];

            for (var i = 0; i < ids.Length; i++)
            {
                if (!welded.TryGetValue(geometry.Vertices[i], out ids[i]))
                    welded[geometry.Vertices[i]] = ids[i] = welded.Count;
            }

            var edges = new Dictionary<(int, int), int>();

            foreach (var face in geometry.Faces)
            {
                var indices = face.Indices;

                for (var i = 0; i < indices.Length; i++)
                {
                    var from = ids[indices[i]];
                    var to = ids[indices[(i + 1) % indices.Length]];
                    var edge = from < to ? (from, to) : (to, from);

                    edges[edge] = edges.GetValueOrDefault(edge) + 1;
                }
            }

            return edges.Values.Any(uses => uses == 1);
        }
    }
}
