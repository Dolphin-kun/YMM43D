using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.ShapeBones
{
    public sealed class ShapeBonesEditorAttribute : EditorAttribute<ShapeBonesEditor>
    {
        protected override EditorViewModel CreateViewModel(ItemProperty[] properties) => new ShapeBonesEditorViewModel(properties);
    }
}
