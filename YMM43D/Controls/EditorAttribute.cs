using System.Windows;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls
{
    [AttributeUsage(AttributeTargets.Property)]
    public abstract class EditorAttribute<TControl> : PropertyEditorAttribute2 where TControl : EditorControl, new()
    {
        protected EditorAttribute() => PropertyEditorSize = PropertyEditorSize.FullWidth;

        protected abstract EditorViewModel CreateViewModel(ItemProperty[] properties);

        public override FrameworkElement Create() => new TControl();

        public override void SetBindings(FrameworkElement control, ItemProperty[] properties)
        {
            if (control is TControl editor)
                editor.DataContext = CreateViewModel(properties);
        }

        public override void ClearBindings(FrameworkElement control)
        {
            if (control is not TControl editor)
                return;

            (editor.DataContext as IDisposable)?.Dispose();
            editor.DataContext = null;
        }
    }
}
