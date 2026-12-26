using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls
{
    public class EditorControl : UserControl, IPropertyEditorControl2
    {
        private static readonly DependencyProperty EditorInfoProperty = DependencyProperty.RegisterAttached(
            "EditorInfo", typeof(IEditorInfo), typeof(EditorControl), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits, OnEditorInfoChanged));

        public event EventHandler? BeginEdit;

        public event EventHandler? EndEdit;

        public EditorControl() => DataContextChanged += OnDataContextChanged;

        public virtual void SetFocus() => MoveFocus(new TraversalRequest(FocusNavigationDirection.First));

        public void SetEditorInfo(IEditorInfo? info) => SetValue(EditorInfoProperty, info);

        protected void Slider_BeginEdit(object? sender, EventArgs e) => BeginEdit?.Invoke(this, e);

        protected void Slider_EndEdit(object? sender, EventArgs e) => EndEdit?.Invoke(this, e);

        protected void Text_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => BeginEdit?.Invoke(this, EventArgs.Empty);

        protected void Text_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => EndEdit?.Invoke(this, EventArgs.Empty);

        protected void Choice_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (sender is Selector { SelectedItem: not null } choices)
                choices.GetBindingExpression(Selector.SelectedValueProperty).UpdateSource();
        }

        protected void List_PreviewMouseWheel(object sender, MouseWheelEventArgs e) => ListWheel.PassOn((ListBox)sender, e);

        private static void OnEditorInfoChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is IPropertyEditorControl2 inner and not EditorControl)
                inner.SetEditorInfo(e.NewValue as IEditorInfo);
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.OldValue is EditorViewModel before)
            {
                before.BeginEdit -= Slider_BeginEdit;
                before.EndEdit -= Slider_EndEdit;
            }

            if (e.NewValue is EditorViewModel after)
            {
                after.BeginEdit += Slider_BeginEdit;
                after.EndEdit += Slider_EndEdit;
            }
        }
    }
}
