namespace YMM43D.Controls.ChoicePicker
{
    public partial class ChoicePicker : EditorControl
    {
        public ChoicePicker()
        {
            InitializeComponent();

            DataContextChanged += (_, _) => Refresh();
        }

        public override void SetFocus() => Choices.Focus();

        private void Choices_DropDownOpened(object? sender, EventArgs e) => Refresh();

        private void Refresh() => (DataContext as ChoicePickerViewModel)?.Refresh();
    }
}
