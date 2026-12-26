using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.MaterialSlots
{
    public sealed class MaterialSlotsEditorAttribute : EditorAttribute<MaterialSlotsEditor>
    {
        protected override EditorViewModel CreateViewModel(ItemProperty[] properties) => new MaterialSlotsEditorViewModel(properties);
    }
}
