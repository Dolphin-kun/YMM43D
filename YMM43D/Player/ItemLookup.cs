using YMM43D.Commons;
using YMM43D.Plugin;
using YMM43D.Project.Tachie;
using YukkuriMovieMaker.Project;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.Player
{
    public static class ItemLookup
    {
        public static string NewId() => Guid.NewGuid().ToString("N");

        public static string IdOf(IItem item) => item switch
        {
            ShapeItem { ShapeParameter: ShapeParameter3DBase shape } => shape.ItemId,
            TachieItem { TachieItemParameter: Model3DItemParameter standing } => standing.ItemId,
            _ => string.Empty,
        };

        public static IEnumerable<IVideoItem> Alive(IEnumerable<IItem> items, int frame) => items.OfType<IVideoItem>().Where(item => FrameContext.IsAlive(item, frame));

        public static IVideoItem? Find(IEnumerable<IItem> items, string id, IItem self) => id.Length == 0
            ? null
            : items.OfType<IVideoItem>().Where(item => !ReferenceEquals(item, self) && IdOf(item) == id).MinBy(item => Math.Abs(item.Layer - self.Layer));

        public static IVideoItem? Find(Timeline timeline, string id, IItem self) => Find(Alive(timeline.Items, timeline.CurrentFrame), id, self) ?? Find(timeline.Items, id, self);

        public static bool IsShared(IEnumerable<IItem> items, IItem item) => Rivals(items, item).Any(other => !ReferenceEquals(other, item) && IdOf(other) == IdOf(item));

        public static void Rename(IEnumerable<IItem> items, IItem item, string id)
        {
            var before = IdOf(item);
            var rivals = Rivals(items, item).ToArray();
            var pointing = rivals.Where(other => ReferenceEquals(Find(rivals, before, other), item)).SelectMany(ReferencesOf).ToArray();

            if (item is ShapeItem { ShapeParameter: ShapeParameter3DBase shape })
                shape.ItemId = id;
            else if (item is TachieItem { TachieItemParameter: Model3DItemParameter standing })
                standing.ItemId = id;

            foreach (var reference in pointing)
                reference.Repoint(before, id);
        }

        private static IEnumerable<IItem> Rivals(IEnumerable<IItem> items, IItem item) => items.Where(other => other.Frame < item.Frame + item.Length && item.Frame < other.Frame + other.Length);

        private static IEnumerable<IItemReference> ReferencesOf(IItem item)
        {
            if (item is ShapeItem { ShapeParameter: IItemReference shape })
                yield return shape;

            if (item is not IVideoItem video)
                yield break;

            foreach (var effect in video.VideoEffects.OfType<IItemReference>())
                yield return effect;
        }
    }
}
