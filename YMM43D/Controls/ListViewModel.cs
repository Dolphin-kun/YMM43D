using System.Collections.Immutable;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls
{
    public abstract class ListViewModel<T> : EditorViewModel where T : class
    {
        public ImmutableList<T> Items { get; private set => Set(ref field, value); } = [];

        public int SelectedIndex
        {
            get;
            set
            {
                if (Set(ref field, value) && !IsReloading)
                    OnSelectionChanged();
            }
        } = -1;

        public T? Selected => SelectedIndex >= 0 && SelectedIndex < Items.Count ? Items[SelectedIndex] : null;

        public bool HasSelection => Selected is not null;

        protected bool IsReloading { get; private set; }

        protected ListViewModel(ItemProperty[] properties)
            : base(properties)
        {
            Reload(0);
        }

        protected static ImmutableList<T> Read(ItemProperty property) => property.GetValue<ImmutableList<T>>() ?? [];

        protected void Reload(int select)
        {
            IsReloading = true;

            try
            {
                Items = Properties.Length > 0 ? Read(Properties[0]) : [];
                SelectedIndex = Items.Count == 0 ? -1 : Math.Clamp(select, 0, Items.Count - 1);
                OnSelectionChanged();
            }
            finally
            {
                IsReloading = false;
            }
        }

        protected virtual void OnSelectionChanged()
        {
            OnPropertyChanged(nameof(Selected));
            OnPropertyChanged(nameof(HasSelection));
            RefreshCommands();
        }

        protected override void OnOwnerChanged(string? name)
        {
            if (Properties.Length > 0 && !ReferenceEquals(Read(Properties[0]), Items))
                Reload(SelectedIndex);
        }
    }
}
