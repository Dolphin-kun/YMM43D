using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.ModelExpressions
{
    public sealed class ModelExpressionsEditorAttribute : EditorAttribute<ModelExpressionsEditor>
    {
        protected override EditorViewModel CreateViewModel(ItemProperty[] properties) => new ModelExpressionsEditorViewModel(properties);
    }
}
