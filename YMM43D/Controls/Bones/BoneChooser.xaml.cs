using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace YMM43D.Controls.Bones
{
    public partial class BoneChooser : UserControl
    {
        public event EventHandler? Finished;

        public BoneChooser() => InitializeComponent();

        public void Start()
        {
            (DataContext as BoneChooserViewModel)?.Search = string.Empty;
            SearchBox.Focus();
        }

        private void SearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Return)
                Choose(ChoiceList.Items.OfType<BoneRow>().FirstOrDefault());
            else if (e.Key == Key.Down && ChoiceList.ItemContainerGenerator.ContainerFromIndex(0) is FrameworkElement first)
                first.Focus();
            else if (e.Key == Key.Escape)
                Finish();
            else
                return;

            e.Handled = true;
        }

        private void ChoiceList_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Return)
                Choose(ChoiceList.SelectedItem as BoneRow);
            else if (e.Key == Key.Escape)
                Finish();
            else if (e.Key == Key.Back)
                SearchBox.Focus();
            else
                return;

            e.Handled = true;
        }

        private void ChoiceList_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if ((e.OriginalSource as FrameworkElement)?.DataContext is BoneRow)
                Choose(ChoiceList.SelectedItem as BoneRow);
        }

        private void Choose(BoneRow? bone)
        {
            if (bone is null)
                return;

            (DataContext as BoneChooserViewModel)?.Choose(bone);
            Finish();
        }

        private void Finish() => Finished?.Invoke(this, EventArgs.Empty);
    }
}
