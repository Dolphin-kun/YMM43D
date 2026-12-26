using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace YMM43D.Controls
{
    public sealed class PopupCloser
    {
        private readonly FrameworkElement owner;
        private readonly Popup popup;
        private readonly ToggleButton button;

        private Window? host;

        public PopupCloser(FrameworkElement owner, Popup popup, ToggleButton button)
        {
            this.owner = owner;
            this.popup = popup;
            this.button = button;

            popup.Opened += Popup_Opened;
            popup.Closed += Popup_Closed;
        }

        public void Close() => button.IsChecked = false;

        private void Popup_Opened(object? sender, EventArgs e)
        {
            host = Window.GetWindow(owner);

            host?.PreviewMouseDown += Host_PreviewMouseDown;
            host?.Deactivated += Host_Deactivated;
        }

        private void Popup_Closed(object? sender, EventArgs e)
        {
            host?.PreviewMouseDown -= Host_PreviewMouseDown;
            host?.Deactivated -= Host_Deactivated;
            host = null;

            Close();
        }

        private void Host_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (Contains(e.OriginalSource))
                return;

            e.Handled = true;
            Close();
        }

        private void Host_Deactivated(object? sender, EventArgs e) => Close();

        private bool Contains(object source)
        {
            for (var at = source as DependencyObject; at is not null; at = at is Visual ? VisualTreeHelper.GetParent(at) : LogicalTreeHelper.GetParent(at))
            {
                if (ReferenceEquals(at, popup.Child))
                    return true;
            }

            return false;
        }
    }
}
