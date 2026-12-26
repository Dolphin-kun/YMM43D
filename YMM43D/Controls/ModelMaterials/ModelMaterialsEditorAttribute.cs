using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.ModelMaterials
{
    public sealed class ModelMaterialsEditorAttribute : EditorAttribute<ModelMaterialsEditor>
    {
        protected override EditorViewModel CreateViewModel(ItemProperty[] properties) => new ModelMaterialsEditorViewModel(properties);
    }
}
