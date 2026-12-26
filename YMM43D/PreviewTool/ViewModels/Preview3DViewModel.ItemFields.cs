using YMM43D.Commons;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.PreviewTool.ViewModels
{
    public partial class Preview3DViewModel
    {
        private IReadOnlyList<IItem> ShownItems() => selectedMarker is { } marker ? [marker] : selection;

        private void ShowItem()
        {
            var items = ShownItems();

            if (timeline is null || items.Count == 0)
            {
                sidebar.Item.Clear();
                return;
            }

            var primary = items.FirstOrDefault(item => !item.IsLocked);
            var shown = primary ?? items[0];
            var name = items.Count > 1 ? $"{shown.Label} ほか{items.Count - 1}個" : shown.Label;

            sidebar.Item.Show(name, primary is not null, ItemValues.Of(shown), TimeOf(shown));
        }

        private void SetItem(string part, double value)
        {
            IItem[] items = [.. ShownItems().Where(item => !item.IsLocked)];

            if (timeline is null || items.Length == 0 || Find(items[0], part) is not { } first)
                return;

            var delta = value - first.Animation.GetValue(TimeOf(items[0]));

            foreach (var item in items)
            {
                if (Find(item, part) is { } target)
                    GetEditScope(item).Nudge(target.Animation, delta);
            }

            Refresh();
        }

        private FrameContext TimeOf(IItem item) => FrameContext.ForItem(item, timeline!.CurrentFrame, Math.Max(1, timeline.VideoInfo.FPS));

        private static ItemValue? Find(IItem item, string part)
        {
            foreach (var value in ItemValues.Of(item))
            {
                if (value.Name == part)
                    return value;
            }

            return null;
        }
    }
}
