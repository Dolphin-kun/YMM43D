using YMM43D.Player;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.Controls.ItemPicker
{
    public sealed record ItemChoice(string Value, string Name, IVideoItem? Item = null) : NamedChoice<string>(Value, Name)
    {
        public void Claim()
        {
            if (Item is not null && ItemLookup.IdOf(Item) != Value && TimelineLookup.Holding(Item) is { } timeline)
                ItemLookup.Rename(timeline.Items, Item, Value);
        }
    }
}
