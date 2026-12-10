using System.Runtime.CompilerServices;
using YukkuriMovieMaker.Player.Video;
using YukkuriMovieMaker.Plugin.Effects;
using YukkuriMovieMaker.Project;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.Player
{
    public static class TimelineLookup
    {
        private static readonly ConditionalWeakTable<Timeline, object> Seen = new();
        private static readonly object Known = new();

        public static Timeline? Find(TimelineSourceDescription description)
        {
            Timeline? found = null;

            foreach (var info in description.Scenes ?? [])
            {
                if (info is not Scene scene)
                    continue;

                Remember(scene.Timeline);

                if (scene.ID == description.SceneId)
                    found = scene.Timeline;
            }

            return found;
        }

        public static Timeline? Holding(IItem item)
        {
            foreach (var (timeline, _) in Seen)
            {
                if (timeline.Items.Contains(item))
                    return timeline;
            }

            return null;
        }

        public static IVideoItem? OwnerOf(IVideoEffect effect)
        {
            foreach (var (timeline, _) in Seen)
            {
                foreach (var item in timeline.Items)
                {
                    if (item is IVideoItem video && video.VideoEffects.Contains(effect))
                        return video;
                }
            }

            return null;
        }

        private static void Remember(Timeline timeline) => Seen.TryAdd(timeline, Known);
    }
}
