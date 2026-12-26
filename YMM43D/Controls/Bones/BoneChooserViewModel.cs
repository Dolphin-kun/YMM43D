using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.Bones
{
    public sealed class BoneChooserViewModel(bool offersWhole = false) : Bindable
    {
        private BoneTree tree = BoneTree.Empty;

        public event Action<string>? Chosen;

        public string Search { get; set => Set(ref field, value ?? string.Empty, nameof(Search), nameof(Choices)); } = string.Empty;

        public bool ShowsAll { get; set => Set(ref field, value, nameof(ShowsAll), nameof(Choices)); }

        public bool HasMore => tree.Names.Count > tree.MainNames.Count;

        public IReadOnlyList<BoneRow> Choices => Search.Length > 0
            ? [.. tree.Names.Where(name => LooseSearch.Has(name, Search)).Select(name => new BoneRow(name, 0))]
            : [.. offersWhole ? [new BoneRow(string.Empty, 0)] : Array.Empty<BoneRow>(), .. tree.Rows(ShowsAll ? tree.Names : tree.MainNames)];

        public void Show(BoneTree shown)
        {
            tree = shown;
            OnPropertyChanged(nameof(HasMore));
            OnPropertyChanged(nameof(Choices));
        }

        public void Choose(BoneRow bone) => Chosen?.Invoke(bone.Name);
    }
}
