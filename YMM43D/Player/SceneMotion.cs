using YMM43D.Commons;
using YMM43D.Project.Model;
using YMM43D.Project.Shape;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Player.Video;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.Player
{
    internal static class SceneMotion
    {
        public static void Advance(TimelineItemSourceDescription description, IGraphicsDevicesAndContext devices)
        {
            if (GroupEffectProbe.IsEvaluating || Provider3DRegistry.IsSuppressed || TimelineLookup.Find(description) is not { } timeline)
                return;

            var frame = description.TimelinePosition.Frame;
            var groups = GroupLookup.Build(timeline, frame, description.FPS);
            var shown = groups.Alive.Where(item => LayerVisibility.IsShown(timeline, item)).ToArray();

            Swing(shown, groups, new GroupFlattening(groups, devices, description, frame));

            foreach (var item in shown)
            {
                if (item is ShapeItem { ShapeParameter: Shape3DParameter shape })
                    shape.AimTargets(groups, item);
            }
        }

        private static void Swing(IReadOnlyList<IVideoItem> items, GroupLookup groups, GroupFlattening flattening)
        {
            var swinging = new List<(IVideoItem Item, IBoneSource Source)>();

            foreach (var item in items)
            {
                if (BoneSources.Of(item) is { IsSwinging: true } source)
                    swinging.Add((item, source));
            }

            foreach (var (item, source) in swinging.OrderBy(one => groups.DepthOf(one.Item)))
            {
                var time = groups.TimeOf(item);
                var placement = ItemPlacement.GetWorldMatrix(item, time);

                source.Swing(time, flattening.Flattens(item) ? placement : placement * groups.GetTransform(item));
            }
        }
    }
}
