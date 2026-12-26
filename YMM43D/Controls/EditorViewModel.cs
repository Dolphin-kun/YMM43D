using System.ComponentModel;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls
{
    public abstract class EditorViewModel : Bindable, IDisposable
    {
        private readonly INotifyPropertyChanged[] owners;
        private readonly List<ActionCommand> commands = [];

        public event EventHandler? BeginEdit;

        public event EventHandler? EndEdit;

        protected ItemProperty[] Properties { get; }

        protected EditorViewModel(ItemProperty[] properties)
        {
            Properties = properties;
            owners = [.. Owners<INotifyPropertyChanged>()];

            foreach (var owner in owners)
                owner.PropertyChanged += Owner_PropertyChanged;
        }

        public void Dispose()
        {
            foreach (var owner in owners)
                owner.PropertyChanged -= Owner_PropertyChanged;

            OnDisposing();

            GC.SuppressFinalize(this);
        }

        protected abstract void OnOwnerChanged(string? name);

        protected virtual void OnDisposing()
        {
        }

        protected IEnumerable<T> Owners<T>() => Properties.Select(property => property.PropertyOwner).OfType<T>().Distinct();

        protected ActionCommand Command(Func<bool> can, Action run)
        {
            var command = new ActionCommand(_ => can(), _ => run());

            commands.Add(command);

            return command;
        }

        protected void RefreshCommands()
        {
            foreach (var command in commands)
                command.RaiseCanExecuteChanged();
        }

        protected void Editing(Action work)
        {
            BeginEditing();

            try
            {
                work();
            }
            finally
            {
                EndEditing();
            }
        }

        protected void BeginEditing() => BeginEdit?.Invoke(this, EventArgs.Empty);

        protected void EndEditing() => EndEdit?.Invoke(this, EventArgs.Empty);

        private void Owner_PropertyChanged(object? sender, PropertyChangedEventArgs e) => OnOwnerChanged(e.PropertyName);
    }
}
