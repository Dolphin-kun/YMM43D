using YMM43D.Commons;
using YMM43D.Plugin;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Player.Video;

namespace YMM43D.Player
{
    internal static class SceneWaitlist
    {
        private static readonly Lock gate = new();
        private static readonly List<Entry> entries = [];

        public static void Wait(Output3DRenderer renderer, IGraphicsDevicesAndContext devices, TimelineItemSourceDescription description, IReadOnlyList<Func<bool>> awaited, Action repaint)
        {
            Leave(renderer);

            if (awaited.Count == 0)
                return;

            lock (gate)
                entries.Add(new Entry(renderer, Place.Of(devices, description), new Queue<Func<bool>>(awaited), repaint));

            Arrive(devices, description);
        }

        public static IReadOnlyList<Func<bool>> Repaints(IGraphicsDevicesAndContext devices, TimelineItemSourceDescription description)
        {
            var place = Place.Of(devices, description);

            lock (gate)
                return [.. entries.Where(entry => entry.Place == place).Select(entry => (Func<bool>)(() => entry.IsDone))];
        }

        public static void Arrive(IGraphicsDevicesAndContext devices, TimelineItemSourceDescription description)
        {
            var place = Place.Of(devices, description);

            while (Take(place) is { } entry)
            {
                try
                {
                    entry.Repaint();
                }
                finally
                {
                    Leave(entry.Renderer);
                }
            }
        }

        public static void Leave(Output3DRenderer renderer)
        {
            lock (gate)
            {
                foreach (var entry in entries)
                    entry.IsDone |= ReferenceEquals(entry.Renderer, renderer);

                entries.RemoveAll(entry => entry.IsDone);
            }
        }

        private static Entry? Take(Place place)
        {
            lock (gate)
            {
                foreach (var entry in entries)
                {
                    if (entry.IsTaken || !entry.Place.SharesFrame(place) || !entry.IsComplete())
                        continue;

                    entry.IsTaken = true;

                    return entry;
                }

                return null;
            }
        }

        private readonly record struct Place(object? Source, int Frame, int Layer, int Input)
        {
            public static Place Of(IGraphicsDevicesAndContext devices, TimelineItemSourceDescription description)
                => new(SourceKey.Of(devices), description.TimelinePosition.Frame, description.Layer, description is EffectDescription effect ? effect.InputIndex : 0);

            public bool SharesFrame(in Place other) => ReferenceEquals(Source, other.Source) && Frame == other.Frame;
        }

        private sealed class Entry(Output3DRenderer renderer, Place place, Queue<Func<bool>> awaited, Action repaint)
        {
            public Output3DRenderer Renderer { get; } = renderer;

            public Place Place { get; } = place;

            public Action Repaint { get; } = repaint;

            public bool IsTaken { get; set; }

            public bool IsDone { get; set; }

            public bool IsComplete()
            {
                while (awaited.TryPeek(out var hasArrived) && hasArrived())
                    awaited.Dequeue();

                return awaited.Count == 0;
            }
        }
    }
}
