using YMM43D.Controls.ChoicePicker;
using YMM43D.Player;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Plugin.Effects;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.Controls.ItemPicker
{
    public sealed class ItemPickerViewModel(ItemProperty[] properties) : ChoicePickerViewModel<string>(properties)
    {
        protected override IReadOnlyList<NamedChoice<string>> Build()
        {
            var selves = Properties.Select(property => property.PropertyOwner is IVideoEffect effect ? TimelineLookup.OwnerOf(effect) : property.Item).OfType<IItem>().ToArray();

            return ItemChoices.Build(selves.FirstOrDefault(), [Selected ?? string.Empty], item => item is ShapeItem && !selves.Contains(item));
        }

        protected override void Write(string value)
        {
            Choices.OfType<ItemChoice>().First(choice => choice.Value == value).Claim();
            base.Write(value);
        }
    }
}
