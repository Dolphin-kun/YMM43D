using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.ShapeKeys
{
    public sealed class ShapeKeysEditorAttribute : EditorAttribute<ShapeKeysEditor>
    {
        protected override EditorViewModel CreateViewModel(ItemProperty[] properties) => new ShapeKeysEditorViewModel(properties);
    }
}
