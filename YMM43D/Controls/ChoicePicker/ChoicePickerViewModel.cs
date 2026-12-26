using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.ChoicePicker
{
    public abstract class ChoicePickerViewModel(ItemProperty[] properties) : EditorViewModel(properties)
    {
        public abstract void Refresh();
    }

    public abstract class ChoicePickerViewModel<T>(ItemProperty[] properties) : ChoicePickerViewModel(properties) where T : notnull
    {
        public IReadOnlyList<NamedChoice<T>> Choices { get; private set => Set(ref field, value); } = [];

        public T? Selected
        {
            get => Properties.Length > 0 ? Properties[0].GetValue<T>() : default;
            set
            {
                if (value is null || IsSame(value, Selected))
                    return;

                Editing(() => Write(value));
                OnPropertyChanged(nameof(Selected));
            }
        }

        public override void Refresh()
        {
            Choices = Build();
            OnPropertyChanged(nameof(Selected));
        }

        protected abstract IReadOnlyList<NamedChoice<T>> Build();

        protected virtual void Write(T value)
        {
            foreach (var property in Properties)
                property.SetValue(value);
        }

        protected override void OnOwnerChanged(string? name)
        {
            if (Choices.Any(choice => IsSame(choice.Value, Selected)))
                OnPropertyChanged(nameof(Selected));
            else
                Refresh();
        }

        private static bool IsSame(T? a, T? b) => EqualityComparer<T>.Default.Equals(a, b);
    }
}
