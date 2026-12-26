namespace YMM43D.Controls.MaterialSlots
{
    public partial class MaterialSlotsEditor : EditorControl
    {
        public MaterialSlotsEditor() => InitializeComponent();

        public override void SetFocus() => MaterialList.Focus();
    }
}
