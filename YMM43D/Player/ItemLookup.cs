using YMM43D.Commons;
using YMM43D.Plugin;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.Player
{
    public static class ItemLookup
    {
        public static ShapeItem? Find(IEnumerable<IItem> items, string id, IItem self, int frame)
        {
            if (id.Length == 0)
                return null;

            ShapeItem? found = null;

            foreach (var item in items)
            {
                if (item is not ShapeItem { ShapeParameter: ShapeParameter3DBase shape } candidate
                    || shape.ItemId != id
                    || ReferenceEquals(candidate, self)
                    || !FrameContext.IsAlive(candidate, frame))
                {
                    continue;
                }

                if (found is null || Math.Abs(candidate.Layer - self.Layer) < Math.Abs(found.Layer - self.Layer))
                    found = candidate;
            }

            return found;
        }
    }
}
