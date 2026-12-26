using YMM43D.Player;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.Controls.ItemPicker
{
    public static class ItemChoices
    {
        private const string Missing = "見つからないアイテム";

        public static IReadOnlyList<ItemChoice> Build(IItem? self, IEnumerable<string> kept, Func<IVideoItem, bool> accepts)
        {
            var ids = kept.Where(id => id.Length > 0).Distinct().ToArray();
            List<ItemChoice> made = [new(string.Empty, "なし")];

            if (self is not null && TimelineLookup.Holding(self) is { } timeline)
            {
                var chosen = ids.Select(id => ItemLookup.Find(timeline, id, self)).ToArray();

                foreach (var item in timeline.Items.OfType<IVideoItem>().Where(item => ItemLookup.IdOf(item).Length > 0 && accepts(item)).OrderBy(item => item.Layer).ThenBy(item => item.Frame))
                {
                    var value = chosen.Contains(item) || !ItemLookup.IsShared(timeline.Items, item) ? ItemLookup.IdOf(item) : ItemLookup.NewId();

                    if (made.All(choice => choice.Value != value))
                        made.Add(new ItemChoice(value, $"レイヤー {item.Layer}：{(item.Remark.Length > 0 ? item.Remark : item.Label)}", item));
                }
            }

            return [.. made, .. ids.Where(id => made.All(choice => choice.Value != id)).Select(id => new ItemChoice(id, Missing))];
        }
    }
}
