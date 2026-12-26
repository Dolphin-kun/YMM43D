using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.SolidPicker
{
    public sealed class SolidPickerAttribute : EditorAttribute<ChoicePicker.ChoicePicker>
    {
        protected override EditorViewModel CreateViewModel(ItemProperty[] properties) => new SolidPickerViewModel(properties);
    }
}
