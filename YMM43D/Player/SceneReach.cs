using YMM43D.Commons;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Player.Video;
using YukkuriMovieMaker.Plugin.Effects;
using YukkuriMovieMaker.Project;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.Player
{
    internal static class SceneReach
    {
        public static bool IsLast(TimelineItemSourceDescription description, Timeline timeline, in GroupLookup groups, IVideoItem owner, object self)
        {
            var last = LastActive(owner);

            foreach (var group in groups.GetGroups(owner))
                last = LastActive(group) ?? last;

            return (last is null || ReferenceEquals(last, self))
                && !IsRearranged(timeline, owner, description.TimelinePosition.Frame)
                && !IsShrunkElsewhere(description, timeline);
        }

        private static IVideoEffect? LastActive(IVideoItem item) => item.VideoEffects?.LastOrDefault(SceneDepthCollector.IsActive);

        private static bool IsRearranged(Timeline timeline, IVideoItem owner, int frame)
        {
            foreach (var item in timeline.Items)
            {
                if (item is IVideoItem video
                    && FrameContext.IsAlive(video, frame)
                    && LayerVisibility.IsShown(timeline, video)
                    && (video is TransitionItem || SceneDepthCollector.Composes(video, owner)))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsShrunkElsewhere(TimelineItemSourceDescription description, Timeline timeline)
        {
            foreach (var info in description.Scenes ?? [])
            {
                if (info is not Scene { Timeline: { } outer })
                    continue;

                foreach (var item in outer.Items)
                {
                    if (item is SceneItem nested && nested.SceneId == description.SceneId && !FillsScreen(nested, outer, timeline))
                        return true;
                }
            }

            return false;
        }

        private static bool FillsScreen(SceneItem nested, Timeline outer, Timeline inner)
            => outer.VideoInfo.Width == inner.VideoInfo.Width
                && outer.VideoInfo.Height == inner.VideoInfo.Height
                && Stays(nested.X, 0)
                && Stays(nested.Y, 0)
                && Stays(nested.Z, 0)
                && Stays(nested.Rotation, 0)
                && Stays(nested.Zoom, 100)
                && LastActive(nested) is null
                && !outer.Items.Any(item => IsCarrying(item, nested));

        private static bool IsCarrying(IItem item, SceneItem nested)
            => item.Frame < nested.Frame + nested.Length
                && nested.Frame < item.Frame + item.Length
                && item switch
                {
                    GroupItem group => group.Layer < nested.Layer && nested.Layer <= group.Layer + group.GroupRange,
                    EffectItem or FrameBufferItem => nested.Layer < item.Layer,
                    TransitionItem => true,
                    _ => false,
                };

        private static bool Stays(Animation animation, double value) => animation.ActiveValues.All(point => point.Value == value);
    }
}
