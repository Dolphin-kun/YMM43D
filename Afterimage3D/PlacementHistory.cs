using System.Numerics;

namespace Afterimage3D
{
    internal sealed class PlacementHistory
    {
        private const int Margin = 64;

        private readonly Dictionary<int, Matrix4x4> placed = [];
        private readonly Lock gate = new();

        public void Record(int frame, Matrix4x4 world, int reach)
        {
            lock (gate)
            {
                placed[frame] = world;

                var limit = reach * 4 + Margin;

                if (placed.Count <= limit)
                    return;

                foreach (var old in placed.Keys.OrderByDescending(key => Math.Abs(key - frame)).Take(placed.Count - limit).ToArray())
                    placed.Remove(old);
            }
        }

        public Dictionary<int, Matrix4x4> Snapshot()
        {
            lock (gate)
                return [with(placed)];
        }
    }
}
