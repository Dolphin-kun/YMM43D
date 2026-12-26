namespace YMM43D.Controls.ModelMaterials
{
    public partial class ModelMaterialsEditor : EditorControl
    {
        public ModelMaterialsEditor() => InitializeComponent();

        public override void SetFocus() => MaterialList.Focus();
    }
}
