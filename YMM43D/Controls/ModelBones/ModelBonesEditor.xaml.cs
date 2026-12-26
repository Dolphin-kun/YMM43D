namespace YMM43D.Controls.ModelBones
{
    public partial class ModelBonesEditor : EditorControl
    {
        public ModelBonesEditor()
        {
            InitializeComponent();

            var closer = new PopupCloser(this, Picker, AddButton);

            Picker.Opened += (_, _) => Chooser.Start();
            Chooser.Finished += (_, _) => closer.Close();
        }

        public override void SetFocus() => BoneList.Focus();
    }
}
