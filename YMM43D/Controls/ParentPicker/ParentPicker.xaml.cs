namespace YMM43D.Controls.ParentPicker
{
    public partial class ParentPicker : EditorControl
    {
        public ParentPicker()
        {
            InitializeComponent();

            var closer = new PopupCloser(this, Picker, BoneButton);

            DataContextChanged += (_, _) => Refresh();
            Picker.Opened += (_, _) => Chooser.Start();
            Chooser.Finished += (_, _) => closer.Close();
        }

        public override void SetFocus() => Choices.Focus();

        private void Choices_DropDownOpened(object? sender, EventArgs e) => Refresh();

        private void Refresh() => (DataContext as ParentPickerViewModel)?.Refresh();
    }
}
