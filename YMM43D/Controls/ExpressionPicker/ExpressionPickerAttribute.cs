using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.ExpressionPicker
{
    public sealed class ExpressionPickerAttribute : EditorAttribute<ChoicePicker.ChoicePicker>
    {
        protected override EditorViewModel CreateViewModel(ItemProperty[] properties) => new ExpressionPickerViewModel(properties);
    }
}
