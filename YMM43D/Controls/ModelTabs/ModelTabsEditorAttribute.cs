using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.ModelTabs
{
    public sealed class ModelTabsEditorAttribute : EditorAttribute<ModelTabsEditor>
    {
        protected override EditorViewModel CreateViewModel(ItemProperty[] properties) => new ModelTabsEditorViewModel(properties);
    }
}
