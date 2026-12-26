using System.Collections.Immutable;
using System.Windows.Input;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls
{
    public abstract class ListEditorViewModel<T> : ListViewModel<T> where T : class
    {
        public ICommand AddCommand { get; }

        public ICommand RemoveCommand { get; }

        public ICommand MoveUpCommand { get; }

        public ICommand MoveDownCommand { get; }

        protected virtual int LeastCount => 0;

        protected ListEditorViewModel(ItemProperty[] properties)
            : base(properties)
        {
            AddCommand = Command(() => properties.Length > 0, Add);
            RemoveCommand = Command(() => HasSelection && Items.Count > LeastCount, Remove);
            MoveUpCommand = Command(() => SelectedIndex > 0, () => Move(-1));
            MoveDownCommand = Command(() => HasSelection && SelectedIndex < Items.Count - 1, () => Move(1));
        }

        protected abstract T Create();

        protected void Edit(Func<ImmutableList<T>, ImmutableList<T>> change, int select)
        {
            Editing(() =>
            {
                foreach (var property in Properties)
                {
                    var before = Read(property);
                    var after = change(before);

                    if (!ReferenceEquals(before, after))
                        property.SetValue(after);
                }
            });

            Reload(select);
        }

        protected virtual void Add() => Edit(list => list.Add(Create()), Items.Count);

        protected virtual void Remove()
        {
            var at = SelectedIndex;

            Edit(list => list.Count > LeastCount && at < list.Count ? list.RemoveAt(at) : list, at);
        }

        protected virtual void Move(int step)
        {
            var at = SelectedIndex;
            var to = at + step;

            Edit(list => at < 0 || to < 0 || at >= list.Count || to >= list.Count ? list : list.SetItem(at, list[to]).SetItem(to, list[at]), to);
        }
    }
}
