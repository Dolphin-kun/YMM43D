namespace Afterimage3D
{
    internal sealed class PlacementHistory
    {
        private const int Margin = 64;
        private const int Bridge = 15;

        private readonly Dictionary<int, Placement> placed = [];
        private readonly Lock gate = new();

        public void Record(int frame, Placement placement, int reach)
        {
            lock (gate)
            {
                placed[frame] = placement;

                var limit = reach * 4 + Margin;

                if (placed.Count <= limit)
                    return;

                foreach (var old in placed.Keys.Where(key => Math.Abs(key - frame) > limit / 2).ToArray())
                    placed.Remove(old);
            }
        }

        public bool TryFind(int frame, out Placement placement)
        {
            lock (gate)
                return placed.TryGetValue(frame, out placement);
        }

        public bool TryRecall(int frame, int latest, out Placement placement)
        {
            lock (gate)
            {
                if (placed.TryGetValue(frame, out placement))
                    return true;

                var before = placed.Keys.Where(key => key < frame).DefaultIfEmpty(int.MinValue).Max();
                var after = placed.Keys.Where(key => key > frame && key <= latest).DefaultIfEmpty(int.MaxValue).Min();

                if (before == int.MinValue || after == int.MaxValue || after - before > Bridge)
                    return false;

                placement = Placement.Lerp(placed[before], placed[after], (float)(frame - before) / (after - before));
                return true;
            }
        }
    }
}
