namespace YMM43D.Controls.ShapeKeys
{
    public partial class ShapeKeysEditor : EditorControl
    {
        public ShapeKeysEditor() => InitializeComponent();

        public override void SetFocus() => KeyList.Focus();
    }
}
