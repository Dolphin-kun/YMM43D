using System.Numerics;

namespace YMM43D.Graphics.Meshes
{
    internal sealed class PointTree
    {
        private readonly Vector3[] points;
        private readonly int[] order;

        public PointTree(IEnumerable<Vector3> points)
        {
            this.points = [.. points];
            order = [.. Enumerable.Range(0, this.points.Length)];
            Split(0, order.Length, 0);
        }

        public int Nearest(Vector3 point)
        {
            var best = -1;
            var distance = float.MaxValue;

            Search(point, 0, order.Length, 0, ref best, ref distance);

            return best;
        }

        private void Split(int from, int to, int axis)
        {
            if (to - from < 2)
                return;

            var middle = (from + to) / 2;

            order.AsSpan(from, to - from).Sort((a, b) => points[a][axis].CompareTo(points[b][axis]));
            Split(from, middle, (axis + 1) % 3);
            Split(middle + 1, to, (axis + 1) % 3);
        }

        private void Search(Vector3 point, int from, int to, int axis, ref int best, ref float distance)
        {
            if (from >= to)
                return;

            var middle = (from + to) / 2;
            var index = order[middle];
            var here = Vector3.DistanceSquared(points[index], point);

            if (here < distance || (here == distance && index < best))
                (best, distance) = (index, here);

            var gap = point[axis] - points[index][axis];
            var next = (axis + 1) % 3;
            var (near, far) = gap < 0f ? ((from, middle), (middle + 1, to)) : ((middle + 1, to), (from, middle));

            Search(point, near.Item1, near.Item2, next, ref best, ref distance);

            if (gap * gap <= distance)
                Search(point, far.Item1, far.Item2, next, ref best, ref distance);
        }
    }
}
