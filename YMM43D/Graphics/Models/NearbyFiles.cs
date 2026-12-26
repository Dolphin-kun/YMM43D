using System.IO;
using YMM43D.Commons;

namespace YMM43D.Graphics.Models
{
    internal sealed class NearbyFiles
    {
        private const int MostListed = 20000;

        private static readonly EnumerationOptions Nearby = new() { RecurseSubdirectories = true, MaxRecursionDepth = 2, IgnoreInaccessible = true };

        private readonly Dictionary<string, Dictionary<string, string>> listed = [with(StringComparer.OrdinalIgnoreCase)];

        public string? Find(string reference, params string[] directories)
        {
            var cleaned = reference.Trim().Trim('"')
                .Replace('\\', Path.DirectorySeparatorChar)
                .Replace('/', Path.DirectorySeparatorChar);

            if (cleaned.Length == 0)
                return null;

            try
            {
                if (directories.Select(directory => Path.Combine(directory, cleaned)).FirstOrDefault(File.Exists) is { } direct)
                    return Path.GetFullPath(direct);

                var name = Path.GetFileName(cleaned);

                return directories.Select(directory => List(Path.GetFullPath(directory)).GetValueOrDefault(name)).FirstOrDefault(found => found is not null);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                FaultLog.Once($"{cleaned} を探せませんでした。", error);

                return null;
            }
        }

        private Dictionary<string, string> List(string directory)
        {
            if (listed.TryGetValue(directory, out var known))
                return known;

            var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            if (Directory.Exists(directory))
            {
                foreach (var file in Directory.EnumerateFiles(directory, "*", Nearby).Take(MostListed))
                    files.TryAdd(Path.GetFileName(file), file);
            }

            return listed[directory] = files;
        }
    }
}