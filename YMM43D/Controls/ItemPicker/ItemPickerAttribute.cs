using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.ItemPicker
{
    public sealed class ItemPickerAttribute : EditorAttribute<ChoicePicker.ChoicePicker>
    {
        protected override EditorViewModel CreateViewModel(ItemProperty[] properties) => new ItemPickerViewModel(properties);
    }
}
