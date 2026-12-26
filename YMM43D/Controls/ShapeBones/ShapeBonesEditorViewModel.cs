using System.Numerics;
using System.Windows.Input;
using YMM43D.Controls.Bones;
using YMM43D.PreviewTool;
using YMM43D.Project.Model;
using YMM43D.Project.Shape;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.ShapeBones
{
    public sealed class ShapeBonesEditorViewModel : ListEditorViewModel<ShapeBone>
    {
        private const double FirstLength = 100;

        private readonly IBoneHost[] hosts = [];
        private bool isChoosing;

        public ICommand ResetCommand { get; }

        public ICommand ResetAllCommand { get; }

        public ICommand AutoWeightsCommand { get; }

        public ICommand AssignWeightCommand { get; }

        public ICommand SelectWeightCommand { get; }

        public ICommand RemoveWeightCommand { get; }

        public BonePoseViewModel Fields { get; } = new();

        public IReadOnlyList<NamedChoice<string>> ParentChoices { get; private set => Set(ref field, value); } = [];

        public string? ParentName
        {
            get => Selected?.Parent;
            set
            {
                if (Selected is { } bone && value is not null && value != bone.Parent)
                    Editing(() => bone.Parent = value);
            }
        }

        public ShapeBonesEditorViewModel(ItemProperty[] properties)
            : base(properties)
        {
            hosts = [.. Owners<IBoneHost>()];
            ResetCommand = Command(() => Chosen().Any(), () => Reset(Chosen()));
            ResetAllCommand = Command(() => hosts.Any(host => host.Poses.Count > 0), () => Reset(hosts.SelectMany(host => host.Poses)));
            AutoWeightsCommand = Command(() => Items.Count > 0, () => Change(parameter => parameter.AutoWeights(), SelectedIndex));
            AssignWeightCommand = Command(() => CanWeigh(sidebar => sidebar.HasSelection), () => Weigh(sidebar => sidebar.AssignWeightCommand));
            SelectWeightCommand = Command(() => CanWeigh(_ => true), () => Weigh(sidebar => sidebar.SelectWeightCommand));
            RemoveWeightCommand = Command(() => CanWeigh(sidebar => sidebar.HasSelection), () => Weigh(sidebar => sidebar.RemoveWeightCommand));
            WeightBridge.Changed += RefreshCommands;

            foreach (var host in hosts)
                host.Posing.Changed += OnBoneChosen;

            if (ChosenIndex() is >= 0 and var chosen)
                SelectedIndex = chosen;

            ShowBone();
        }

        protected override ShapeBone Create() => new();

        protected override void OnDisposing()
        {
            WeightBridge.Changed -= RefreshCommands;

            foreach (var host in hosts)
                host.Posing.Changed -= OnBoneChosen;
        }

        protected override void OnSelectionChanged()
        {
            base.OnSelectionChanged();
            ShowBone();
        }

        protected override void OnOwnerChanged(string? name)
        {
            base.OnOwnerChanged(name);
            ShowBone();
            RefreshCommands();
        }

        protected override void Add()
        {
            var bone = Grown();

            Change(parameter => parameter.AddBone(bone), Items.Count);
        }

        protected override void Remove()
        {
            var at = SelectedIndex;

            Change(parameter => parameter.RemoveBone(at), at);
        }

        protected override void Move(int step)
        {
            var at = SelectedIndex;

            Change(parameter => parameter.MoveBone(at, at + step), at + step);
        }

        private void OnBoneChosen(object? sender, EventArgs e)
        {
            if (!isChoosing)
                SelectedIndex = ChosenIndex();
        }

        private int ChosenIndex() => hosts is [{ Model: { } model } first, ..] ? first.Posing.IndexIn(model) : -1;

        private void ShowBone()
        {
            var name = Selected?.Name ?? string.Empty;

            isChoosing = true;

            foreach (var host in hosts)
                host.Posing.Choose(name, SelectedIndex);

            isChoosing = false;
            Fields.Show(hosts, name);

            NamedChoice<string>[] choices = [new(string.Empty, "なし"), .. Items.Where((_, bone) => !IsUnder(bone, SelectedIndex)).Select(bone => new NamedChoice<string>(bone.Name, bone.Name))];

            if (!choices.SequenceEqual(ParentChoices))
                ParentChoices = choices;

            OnPropertyChanged(nameof(ParentName));
        }

        private bool IsUnder(int bone, int above)
        {
            for (var steps = 0; bone >= 0 && steps <= Items.Count; steps++)
            {
                if (bone == above)
                    return true;

                bone = ShapeArmature.ParentOf(Items, bone);
            }

            return false;
        }

        private IEnumerable<ModelBonePose> Chosen() => Selected is { } bone ? hosts.PosesOf(bone.Name) : [];

        private void Reset(IEnumerable<ModelBonePose> poses) => Editing(() =>
        {
            foreach (var pose in poses.ToArray())
                pose.Reset();

            foreach (var host in hosts)
                host.DropUntouched();
        });

        private EditSidebar? Weighing() => WeightBridge.Find(Properties.Select(property => property.PropertyOwner));

        private bool CanWeigh(Func<EditSidebar, bool> ready) => HasSelection && Weighing() is { } sidebar && ready(sidebar);

        private void Weigh(Func<EditSidebar, ActionCommand> pick)
        {
            if (Weighing() is not { } sidebar)
                return;

            sidebar.BoneIndex = SelectedIndex;

            var command = pick(sidebar);

            if (command.CanExecute(null))
                command.Execute(null);
        }

        private ShapeBone Grown()
        {
            var name = Enumerable.Range(Items.Count + 1, Items.Count + 2).Select(number => $"ボーン {number}").First(candidate => Items.All(bone => bone.Name != candidate));

            if (Selected is not { } from)
                return new ShapeBone { Name = name, TailY = -FirstLength };

            var head = new Vector3((float)from.TailX, (float)from.TailY, (float)from.TailZ);
            var span = head - new Vector3((float)from.HeadX, (float)from.HeadY, (float)from.HeadZ);
            var tail = head + (span.LengthSquared() > 1e-6f ? span : new Vector3(0f, -(float)FirstLength, 0f));

            return new ShapeBone
            {
                Name = name,
                Parent = from.Name,
                HeadX = head.X,
                HeadY = head.Y,
                HeadZ = head.Z,
                TailX = tail.X,
                TailY = tail.Y,
                TailZ = tail.Z,
            };
        }

        private void Change(Action<Shape3DParameter> work, int select)
        {
            Editing(() =>
            {
                foreach (var property in Properties)
                {
                    if (property.PropertyOwner is Shape3DParameter parameter)
                        work(parameter);
                }
            });

            Reload(select);
        }
    }
}
