using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.MotionPicker
{
    public sealed class MotionPickerAttribute : EditorAttribute<ChoicePicker.ChoicePicker>
    {
        protected override EditorViewModel CreateViewModel(ItemProperty[] properties) => new MotionPickerViewModel(properties);
    }
}
