using System.IO;

namespace YMM43D.Graphics.Models
{
    internal sealed class FileCache<T>(int limit, Func<string, T?> load) where T : class
    {
        private const int CheckIntervalMs = 1000;
        private const int KeepsInUseMs = 10000;

        private readonly Lock gate = new();
        private readonly Dictionary<string, Entry> entries = [with(StringComparer.OrdinalIgnoreCase)];

        public T? Find(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return null;

            var entry = Recent(path);

            if (entry is null && StampOf(path) is { } stamp)
                entry = Renewed(path, stamp);

            return entry?.Value.Value;
        }

        private Entry? Recent(string path)
        {
            var now = Environment.TickCount64;

            lock (gate)
            {
                if (!entries.TryGetValue(path, out var known) || now - known.CheckedAt >= CheckIntervalMs)
                    return null;

                known.UsedAt = now;

                return known;
            }
        }

        private Entry Renewed(string path, (long WrittenAt, long Length) stamp)
        {
            lock (gate)
            {
                if (!entries.TryGetValue(path, out var entry) || entry.Stamp != stamp)
                    entries[path] = entry = new Entry(stamp, new Lazy<T?>(() => load(path)));

                entry.CheckedAt = entry.UsedAt = Environment.TickCount64;
                Trim();

                return entry;
            }
        }

        private void Trim()
        {
            var before = Environment.TickCount64 - KeepsInUseMs;

            while (entries.Count > limit)
            {
                var (path, oldest) = entries.MinBy(pair => pair.Value.UsedAt);

                if (oldest.UsedAt > before)
                    return;

                entries.Remove(path);
            }
        }

        private static (long WrittenAt, long Length)? StampOf(string path)
        {
            try
            {
                var info = new FileInfo(path);

                return info.Exists ? (info.LastWriteTimeUtc.Ticks, info.Length) : null;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                return null;
            }
        }

        private sealed record Entry((long WrittenAt, long Length) Stamp, Lazy<T?> Value)
        {
            public long CheckedAt { get; set; }

            public long UsedAt { get; set; }
        }
    }
}