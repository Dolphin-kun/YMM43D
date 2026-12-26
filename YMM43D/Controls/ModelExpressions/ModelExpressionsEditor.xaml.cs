namespace YMM43D.Controls.ModelExpressions
{
    public partial class ModelExpressionsEditor : EditorControl
    {
        public ModelExpressionsEditor() => InitializeComponent();

        public override void SetFocus() => SearchBox.Focus();
    }
}
