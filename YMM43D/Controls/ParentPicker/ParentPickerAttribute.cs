using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.ParentPicker
{
    public sealed class ParentPickerAttribute : EditorAttribute<ParentPicker>
    {
        protected override EditorViewModel CreateViewModel(ItemProperty[] properties) => new ParentPickerViewModel(properties);
    }
}
