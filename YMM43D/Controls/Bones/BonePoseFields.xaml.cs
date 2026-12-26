namespace YMM43D.Controls.Bones
{
    public partial class BonePoseFields : EditorControl
    {
        public BonePoseFields() => InitializeComponent();

        private void Pose_BeginEdit(object? sender, EventArgs e)
        {
            Slider_BeginEdit(sender, e);
            (DataContext as BonePoseViewModel)?.Take();
        }

        private void Pose_EndEdit(object? sender, EventArgs e)
        {
            (DataContext as BonePoseViewModel)?.Release();
            Slider_EndEdit(sender, e);
        }
    }
}
