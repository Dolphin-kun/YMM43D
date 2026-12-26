using System.Windows.Input;
using YMM43D.Controls.Bones;
using YMM43D.Graphics.Models;
using YMM43D.Project.Model;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.ModelBones
{
    public sealed class ModelBonesEditorViewModel : EditorViewModel
    {
        private readonly IBoneHost[] hosts;
        private ModelData? model;
        private BoneTree tree = BoneTree.Empty;
        private bool isShowing;

        public IReadOnlyList<BoneRow> Rows { get; private set => Set(ref field, value); } = [];

        public BoneRow? Selected
        {
            get;
            set
            {
                if (Set(ref field, value, nameof(Selected), nameof(HasSelection)) && !isShowing)
                    Choose(value?.Name ?? string.Empty);
            }
        }

        public bool HasSelection => Selected is not null;

        public bool HasBones => tree.Names.Count > 0;

        public BonePoseViewModel Fields { get; } = new();

        public BoneChooserViewModel Chooser { get; } = new();

        public ICommand RemoveCommand { get; }

        public ICommand ResetCommand { get; }

        public ICommand ResetAllCommand { get; }

        public ModelBonesEditorViewModel(ItemProperty[] properties)
            : base(properties)
        {
            hosts = [.. Owners<IBoneHost>()];
            RemoveCommand = Command(() => HasSelection, Remove);
            ResetCommand = Command(() => Chosen().Any(), () => Reset(Chosen()));
            ResetAllCommand = Command(() => hosts.Any(host => host.Poses.Count > 0), () => Reset(hosts.SelectMany(host => host.Poses)));
            Chooser.Chosen += Choose;

            foreach (var host in hosts)
                host.Posing.Changed += OnBoneChosen;

            Reload();
        }

        protected override void OnDisposing()
        {
            foreach (var host in hosts)
                host.Posing.Changed -= OnBoneChosen;
        }

        protected override void OnOwnerChanged(string? name) => Reload();

        private void OnBoneChosen(object? sender, EventArgs e) => Reload();

        private IEnumerable<ModelBonePose> Chosen() => Selected is { } row ? hosts.PosesOf(row.Name) : [];

        private void Choose(string name)
        {
            foreach (var host in hosts)
                host.Posing.Choose(name);
        }

        private void Reload()
        {
            var found = hosts.FirstOrDefault()?.Model;

            if (!ReferenceEquals(found, model))
            {
                model = found;
                tree = BoneTree.Of(found);
                Chooser.Show(tree);
                OnPropertyChanged(nameof(HasBones));
            }

            var chosen = hosts.FirstOrDefault()?.Posing.Chosen ?? string.Empty;
            var touched = hosts.SelectMany(host => host.Poses).Select(pose => pose.Name).ToHashSet();
            var rows = tree.Rows(chosen.Length > 0 ? touched.Append(chosen).Distinct() : touched, touched);

            isShowing = true;

            try
            {
                if (!rows.SequenceEqual(Rows))
                    Rows = rows;

                Selected = Rows.FirstOrDefault(row => row.Name == chosen);
            }
            finally
            {
                isShowing = false;
            }

            Fields.Show(hosts, chosen);
            RefreshCommands();
        }

        private void Remove()
        {
            var name = Selected?.Name;
            var at = Rows.TakeWhile(row => row.Name != name).Count();

            Editing(() =>
            {
                foreach (var host in hosts)
                    host.Poses = host.Poses.RemoveAll(pose => pose.Name == name);
            });

            var left = Rows.Where(row => row.Name != name).ToArray();

            Choose(left.Length > 0 ? left[Math.Min(at, left.Length - 1)].Name : string.Empty);
        }

        private void Reset(IEnumerable<ModelBonePose> poses) => Editing(() =>
        {
            foreach (var pose in poses.ToArray())
                pose.Reset();
        });
    }
}
