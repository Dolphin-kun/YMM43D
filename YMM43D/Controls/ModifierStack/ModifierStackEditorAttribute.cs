using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.ModifierStack
{
    public sealed class ModifierStackEditorAttribute : EditorAttribute<ModifierStackEditor>
    {
        protected override EditorViewModel CreateViewModel(ItemProperty[] properties) => new ModifierStackEditorViewModel(properties);
    }
}
