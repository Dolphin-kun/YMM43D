using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.ModelBones
{
    public sealed class ModelBonesEditorAttribute : EditorAttribute<ModelBonesEditor>
    {
        protected override EditorViewModel CreateViewModel(ItemProperty[] properties) => new ModelBonesEditorViewModel(properties);
    }
}
