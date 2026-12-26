namespace YMM43D.Controls.ShapeBones
{
    public partial class ShapeBonesEditor : EditorControl
    {
        public ShapeBonesEditor() => InitializeComponent();

        public override void SetFocus() => BoneList.Focus();
    }
}
