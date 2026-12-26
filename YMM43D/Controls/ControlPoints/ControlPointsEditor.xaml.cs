namespace YMM43D.Controls.ControlPoints
{
    public partial class ControlPointsEditor : EditorControl
    {
        public ControlPointsEditor() => InitializeComponent();

        public override void SetFocus() => PointList.Focus();
    }
}
