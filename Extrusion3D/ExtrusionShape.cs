using System.Numerics;
using YMM43D.Graphics.Meshes;
using YMM43D.Graphics.Models;

namespace Extrusion3D
{
    internal static class ExtrusionShape
    {
        private const int MaxCells = 160;
        private const float Threshold = 0.5f;
        private const float EdgeInset = 1.5f;

        public static SurfaceGeometry Build(ModelImage image, float depth, bool paintsSides)
        {
            var step = MathF.Max(1f, MathF.Max(image.Width, image.Height) / (float)MaxCells);
            var columns = Math.Max(1, (int)MathF.Ceiling(image.Width / step));
            var rows = Math.Max(1, (int)MathF.Ceiling(image.Height / step));
            var field = new Field(image, columns, rows);
            var shape = new Shape();

            for (var j = 0; j < rows; j++)
            {
                for (var i = 0; i < columns; i++)
                    AddCell(shape, field, i, j, depth, paintsSides);
            }

            return new SurfaceGeometry([.. shape.Vertices], [.. shape.Normals], [.. shape.Faces], 2);
        }

        private static void AddCell(Shape shape, Field field, int i, int j, float depth, bool paintsSides)
        {
            ReadOnlySpan<Vector2> corners = [new(i, j), new(i + 1, j), new(i + 1, j + 1), new(i, j + 1)];
            var polygon = new List<(Vector2 Point, bool Crossing)>(8);

            for (var k = 0; k < 4; k++)
            {
                var here = corners[k];
                var next = corners[(k + 1) % 4];
                var a = field.At(here);
                var b = field.At(next);

                if (a >= Threshold)
                    polygon.Add((here, false));

                if (a >= Threshold != b >= Threshold)
                    polygon.Add((Vector2.Lerp(here, next, (Threshold - a) / (b - a)), true));
            }

            if (polygon.Count < 3)
                return;

            var points = polygon.Select(corner => corner.Point).ToArray();

            shape.AddFace([.. points.Select(point => field.ToLocal(point, 0f))], -Vector3.UnitZ, [.. points.Select(field.ToUv)], 0);
            shape.AddFace([.. points.Reverse().Select(point => field.ToLocal(point, depth))], Vector3.UnitZ, [.. points.Reverse().Select(field.ToUv)], 0);

            for (var m = 0; m < polygon.Count; m++)
            {
                var (from, crossesFrom) = polygon[m];
                var (to, crossesTo) = polygon[(m + 1) % polygon.Count];

                if (!crossesFrom || !crossesTo || Vector2.DistanceSquared(from, to) < 1e-10f)
                    continue;

                AddSide(shape, field, from, to, depth, paintsSides);
            }
        }

        private static void AddSide(Shape shape, Field field, Vector2 from, Vector2 to, float depth, bool paintsSides)
        {
            var start = field.ToLocal(from, 0f);
            var end = field.ToLocal(to, 0f);
            var along = end - start;
            var normal = Vector3.Normalize(new Vector3(along.Y, -along.X, 0f));
            var middle = (from + to) / 2f;
            var probe = new Vector2(normal.X, -normal.Y) * 0.5f;

            if (field.At(middle + probe) > field.At(middle - probe))
                normal = -normal;

            Vector3[] quad = [start, end, field.ToLocal(to, depth), field.ToLocal(from, depth)];
            Vector2[]? uvs = null;

            if (paintsSides)
            {
                var inward = new Vector2(-normal.X, normal.Y) * EdgeInset;
                var first = field.ToUv(from) + field.PixelToUv(inward);
                var second = field.ToUv(to) + field.PixelToUv(inward);

                uvs = [first, second, second, first];
            }

            shape.AddFace(quad, normal, uvs, 1);
        }

        private sealed class Shape
        {
            public List<Vector3> Vertices { get; } = [];

            public List<Vector3> Normals { get; } = [];

            public List<SurfaceFace> Faces { get; } = [];

            public void AddFace(Vector3[] points, Vector3 normal, Vector2[]? uvs, int group)
            {
                var indices = new int[points.Length];

                for (var k = 0; k < points.Length; k++)
                {
                    indices[k] = Vertices.Count;
                    Vertices.Add(points[k]);
                    Normals.Add(normal);
                }

                Faces.Add(new SurfaceFace(indices, group, true, uvs));
            }
        }

        private sealed class Field
        {
            private readonly float[] alpha;
            private readonly int columns;
            private readonly int rows;
            private readonly int width;
            private readonly int height;

            public Field(ModelImage image, int columns, int rows)
            {
                this.columns = columns;
                this.rows = rows;
                width = image.Width;
                height = image.Height;
                alpha = new float[(columns + 1) * (rows + 1)];

                var reachX = Math.Max(0, (int)MathF.Ceiling(width / (float)columns / 2f) - 1);
                var reachY = Math.Max(0, (int)MathF.Ceiling(height / (float)rows / 2f) - 1);

                for (var j = 0; j <= rows; j++)
                {
                    for (var i = 0; i <= columns; i++)
                        alpha[j * (columns + 1) + i] = Strongest(image, i * (float)width / columns - 0.5f, j * (float)height / rows - 0.5f, reachX, reachY);
                }
            }

            public float At(Vector2 point)
            {
                var x = Math.Clamp(point.X, 0f, columns);
                var y = Math.Clamp(point.Y, 0f, rows);
                var i = Math.Min((int)x, columns - 1);
                var j = Math.Min((int)y, rows - 1);
                var fx = x - i;
                var fy = y - j;

                float Corner(int ci, int cj) => alpha[cj * (columns + 1) + ci];

                var top = Corner(i, j) + (Corner(i + 1, j) - Corner(i, j)) * fx;
                var bottom = Corner(i, j + 1) + (Corner(i + 1, j + 1) - Corner(i, j + 1)) * fx;

                return top + (bottom - top) * fy;
            }

            public Vector3 ToLocal(Vector2 point, float z) => new(point.X / columns - 0.5f, 0.5f - point.Y / rows, z);

            public Vector2 ToUv(Vector2 point) => new(point.X / columns, point.Y / rows);

            public Vector2 PixelToUv(Vector2 pixels) => new(pixels.X / width, pixels.Y / height);

            private static float Strongest(ModelImage image, float x, float y, int reachX, int reachY)
            {
                var strongest = Pixel(image, x, y);

                for (var dy = -reachY; dy <= reachY && strongest < 1f; dy++)
                {
                    for (var dx = -reachX; dx <= reachX; dx++)
                        strongest = MathF.Max(strongest, Pixel(image, x + dx, y + dy));
                }

                return strongest;
            }

            private static float Pixel(ModelImage image, float x, float y)
            {
                var x0 = (int)MathF.Floor(x);
                var y0 = (int)MathF.Floor(y);
                var fx = x - x0;
                var fy = y - y0;

                float Read(int px, int py) => px < 0 || py < 0 || px >= image.Width || py >= image.Height ? 0f : image.Pixels[(py * image.Width + px) * 4 + 3] / 255f;

                var top = Read(x0, y0) + (Read(x0 + 1, y0) - Read(x0, y0)) * fx;
                var bottom = Read(x0, y0 + 1) + (Read(x0 + 1, y0 + 1) - Read(x0, y0 + 1)) * fx;

                return top + (bottom - top) * fy;
            }
        }
    }
}
