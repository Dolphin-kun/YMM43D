using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using YMM43D.Controls.ItemPicker;

namespace YMM43D.Controls.ModifierStack
{
    public partial class ModifierStackEditor : EditorControl
    {
        private readonly PopupCloser closer;

        public ModifierStackEditor()
        {
            InitializeComponent();

            closer = new PopupCloser(this, Picker, AddButton);
            DataContextChanged += (_, _) => ViewModel?.AdoptLayerTargets();
        }

        private ModifierStackEditorViewModel? ViewModel => DataContext as ModifierStackEditorViewModel;

        public override void SetFocus() => ModifierList.Focus();

        private void Targets_DropDownOpened(object? sender, EventArgs e) => ViewModel?.RefreshTargets();

        private void Value_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (e.AddedItems.Count == 0 || e.RemovedItems.Count == 0)
                return;

            Slider_BeginEdit(sender, e);
            (e.AddedItems[0] as ItemChoice)?.Claim();
            Choice_SelectionChanged(sender, e);
            Slider_EndEdit(sender, e);
        }

        private void AddButton_Checked(object sender, RoutedEventArgs e) => ViewModel?.OpenPicker();

        private void Picker_Opened(object? sender, EventArgs e) => SearchBox.Focus();

        private void Picker_Closed(object? sender, EventArgs e) => ViewModel?.ClosePicker();

        private void SearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if ((e.Key == Key.Return || (e.Key == Key.Right && SearchBox.CaretIndex == SearchBox.Text.Length)) && ChoiceList.Items.Count > 0)
                FocusChoices();
            else if (e.Key == Key.Down)
                FocusItem(CategoryList);
            else if (e.Key == Key.Escape)
                closer.Close();
            else
                return;

            e.Handled = true;
        }

        private void CategoryList_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key is Key.Tab or Key.Return or Key.Right)
                FocusChoices();
            else if (e.Key is Key.Back or Key.Escape || (e.Key == Key.Up && CategoryList.SelectedIndex == 0))
                SearchBox.Focus();
            else
                return;

            e.Handled = true;
        }

        private void ChoiceList_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Return)
            {
                closer.Close();
            }
            else if (e.Key is Key.Back or Key.Escape or Key.Left)
            {
                SearchBox.Focus();
            }
            else if (e.Key == Key.Delete)
            {
                ChoiceList.SelectedIndex = -1;
                closer.Close();
            }
            else
            {
                return;
            }

            e.Handled = true;
        }

        private void ChoiceList_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is not ScrollViewer && ChoiceList.SelectedItem is not null)
                closer.Close();
        }

        private void FocusChoices()
        {
            if (ChoiceList.SelectedIndex < 0)
                ChoiceList.SelectedIndex = 0;

            FocusItem(ChoiceList);
        }

        private static void FocusItem(ListBox list)
        {
            list.ScrollIntoView(list.SelectedItem);

            if (list.ItemContainerGenerator.ContainerFromIndex(Math.Max(list.SelectedIndex, 0)) is FrameworkElement item)
                item.Focus();
        }
    }
}
