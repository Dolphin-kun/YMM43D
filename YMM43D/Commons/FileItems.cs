using YukkuriMovieMaker.Project;

namespace YMM43D.Commons
{
    internal static class FileItems
    {
        public static IEnumerable<string> Listed(params IEnumerable<string> files) => files.Where(file => file.Length > 0).Distinct();

        public static string Moved(string file, string from, string to) => file == from ? to : file;

        public static IEnumerable<TimelineResource> ToResources(this IEnumerable<string> files, TimelineResourceType type)
        {
            foreach (var file in files)
            {
                if (TimelineResource.TryParseFromPath(file, type, out var resource) && resource is not null)
                    yield return resource;
            }
        }
    }
}