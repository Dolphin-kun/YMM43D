using System.Windows;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.ItemPicker
{
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class ItemPickerAttribute : PropertyEditorAttribute2
    {
        public bool ExcludesDescendants { get; set; }

        public override FrameworkElement Create() => new ItemPicker();

        public override void SetBindings(FrameworkElement control, ItemProperty[] properties)
        {
            if (control is ItemPicker picker)
                picker.DataContext = new ItemPickerViewModel(properties, ExcludesDescendants);
        }

        public override void ClearBindings(FrameworkElement control)
        {
            if (control is ItemPicker picker)
                picker.DataContext = null;
        }
    }
}
