using YMM43D.Player;
using YMM43D.Plugin;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.Controls.ItemPicker
{
    public static class ItemChoices
    {
        private const string Missing = "見つからないアイテム";

        public static IReadOnlyList<NamedChoice<string>> Build(IReadOnlyCollection<IItem> selves, IEnumerable<string> kept, Func<ShapeParameter3DBase, bool> accepts)
        {
            List<NamedChoice<string>> made = [new(string.Empty, "なし")];

            if (selves.FirstOrDefault() is { } first && TimelineLookup.Holding(first) is { } timeline)
            {
                foreach (var item in timeline.Items.OfType<ShapeItem>().OrderBy(item => item.Layer).ThenBy(item => item.Frame))
                {
                    if (item.ShapeParameter is not ShapeParameter3DBase shape || selves.Contains(item) || !accepts(shape))
                        continue;

                    made.Add(new NamedChoice<string>(shape.ItemId, $"レイヤー {item.Layer}：{(item.Remark.Length > 0 ? item.Remark : item.Label)}"));
                }
            }

            foreach (var id in kept.Distinct())
            {
                if (id.Length > 0 && made.All(choice => choice.Value != id))
                    made.Add(new NamedChoice<string>(id, Missing));
            }

            return made;
        }
    }
}
