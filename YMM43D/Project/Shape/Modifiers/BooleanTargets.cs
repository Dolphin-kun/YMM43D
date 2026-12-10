using System.Numerics;
using YMM43D.Commons;
using YMM43D.Player;
using YukkuriMovieMaker.Player.Video;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.Project.Shape.Modifiers
{
    internal static class BooleanTargets
    {
        public static Func<string, int, BooleanTarget?>? Resolve(TimelineItemSourceDescription description, Shape3DParameter self)
        {
            if (TimelineLookup.Find(description) is not { Items: { } items } timeline || SceneDepthCollector.FindOwner(description) is not { } owner)
                return null;

            var frame = description.TimelinePosition.Frame;
            var fps = description.FPS;
            var groups = GroupLookup.Build(timeline, frame, fps);
            var ownerTime = FrameContext.ForItem(owner, frame, fps);
            var selfWorld = self.GetLocalMatrix(ownerTime) * ItemPlacement.GetWorldMatrix(owner, ownerTime) * groups.GetTransform(owner);

            if (!Matrix4x4.Invert(selfWorld, out var back))
                return null;

            var found = new Dictionary<(string, int), BooleanTarget?>();

            return (id, layer) =>
            {
                if (found.TryGetValue((id, layer), out var known))
                    return known;

                BooleanTarget? target = null;
                var picked = id.Length > 0
                    ? ItemLookup.Find(items, id, owner, frame)
                    : items.OfType<IVideoItem>().FirstOrDefault(item => layer > 0 && item.Layer == layer && FrameContext.IsAlive(item, frame));

                if (picked is ShapeItem { ShapeParameter: Shape3DParameter other } item && !ReferenceEquals(other, self))
                {
                    var time = FrameContext.ForItem(item, frame, fps);
                    var world = other.GetLocalMatrix(time) * ItemPlacement.GetWorldMatrix(item, time) * groups.GetTransform(item);

                    target = new BooleanTarget(other.BareMesh(time), world * back);
                }

                found[(id, layer)] = target;

                return target;
            };
        }
    }
}
