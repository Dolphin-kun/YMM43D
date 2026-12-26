using System.Collections.Immutable;
using System.Windows.Input;
using YMM43D.Commons;
using YMM43D.Project.Model;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.ModelExpressions
{
    public sealed class ModelExpressionsEditorViewModel : EditorViewModel
    {
        private ImmutableList<ModelExpressionValue>[] lists = [];
        private IReadOnlyList<ExpressionRow> all = [];

        public IReadOnlyList<ExpressionRow> Rows { get; private set => Set(ref field, value); } = [];

        public ExpressionRow? Selected
        {
            get;
            set
            {
                if (Set(ref field, value, nameof(Selected), nameof(HasSelection)))
                    RefreshCommands();
            }
        }

        public bool HasSelection => Selected is not null;

        public string Search
        {
            get;
            set
            {
                if (Set(ref field, value ?? string.Empty))
                    Filter();
            }
        } = string.Empty;

        public bool ShowsUsedOnly
        {
            get;
            set
            {
                if (Set(ref field, value))
                    Filter();
            }
        }

        public ICommand ResetCommand { get; }

        public ICommand ResetAllCommand { get; }

        public ModelExpressionsEditorViewModel(ItemProperty[] properties)
            : base(properties)
        {
            ResetCommand = Command(() => HasSelection, () => Reset([Selected!]));
            ResetAllCommand = Command(() => all.Count > 0, () => Reset(all));
            Reload();
        }

        protected override void OnOwnerChanged(string? name) => Reload();

        private void Reload()
        {
            var read = Properties.Select(property => property.GetValue<ImmutableList<ModelExpressionValue>>() ?? []).ToArray();

            if (read.SequenceEqual(lists))
                return;

            lists = read;
            all = [.. lists.SelectMany(list => list).GroupBy(value => value.Name).Select(group => new ExpressionRow(group.Key, [.. group.Select(value => value.Weight)]))];
            Filter();
        }

        private void Filter()
        {
            var name = Selected?.Name;

            Rows = [.. all.Where(row => (Search.Length == 0 || LooseSearch.Has(row.Name, Search)) && (!ShowsUsedOnly || row.IsUsed))];
            Selected = Rows.FirstOrDefault(row => row.Name == name) ?? (Rows is [var first, ..] ? first : null);
            RefreshCommands();
        }

        private void Reset(IEnumerable<ExpressionRow> rows) => Editing(() =>
        {
            foreach (var weight in rows.SelectMany(row => row.Weights))
                weight.Reset();
        });
    }
}
