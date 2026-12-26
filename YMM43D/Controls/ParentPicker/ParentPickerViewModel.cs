using System.Windows.Input;
using YMM43D.Controls.Bones;
using YMM43D.Controls.ChoicePicker;
using YMM43D.Controls.ItemPicker;
using YMM43D.Player;
using YMM43D.Plugin;
using YMM43D.PreviewTool;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Project;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.Controls.ParentPicker
{
    public sealed class ParentPickerViewModel : ChoicePickerViewModel<string>
    {
        private readonly ShapeItem[] children;
        private IVideoItem? parent;

        public BoneChooserViewModel Bones { get; } = new(offersWhole: true);

        public bool HasBones { get; private set => Set(ref field, value); }

        public string BoneName { get; private set => Set(ref field, value); } = string.Empty;

        public ICommand PickCommand { get; }

        public ICommand MoveCommand { get; }

        public ParentPickerViewModel(ItemProperty[] properties)
            : base(properties)
        {
            children = [.. properties.Select(property => property.Item).OfType<ShapeItem>()];
            PickCommand = Command(() => ParentBridge.IsReady, ParentBridge.Start);
            MoveCommand = Command(() => parent is not null, () => Change(Parenting.MoveToParent));

            Bones.Chosen += bone => Change((timeline, child) => Parenting.Attach(timeline, child, parent, bone));
            ParentBridge.Changed += RefreshCommands;
        }

        public override void Refresh()
        {
            parent = Timeline is { } timeline ? Parenting.ParentOf(timeline, children[0]) : null;

            base.Refresh();
            ShowBone();
            RefreshCommands();
        }

        protected override IReadOnlyList<NamedChoice<string>> Build()
        {
            var offered = Timeline is { } timeline ? Parenting.Choices(timeline, children) : [];

            return ItemChoices.Build(children.FirstOrDefault(), [Selected ?? string.Empty], offered.Contains);
        }

        protected override void Write(string value)
        {
            if (Timeline is not { } timeline)
                return;

            var picked = Choices.OfType<ItemChoice>().First(choice => choice.Value == value).Item;

            foreach (var child in children)
                Parenting.Attach(timeline, child, picked, string.Empty);
        }

        protected override void OnOwnerChanged(string? name)
        {
            if (name is nameof(ShapeParameter3DBase.ParentId) or nameof(ShapeParameter3DBase.ParentBone))
                Refresh();
        }

        protected override void OnDisposing() => ParentBridge.Changed -= RefreshCommands;

        private Timeline? Timeline => children is [var first, ..] ? TimelineLookup.Holding(first) : null;

        private void Change(Action<Timeline, ShapeItem> work)
        {
            if (Timeline is not { } timeline)
                return;

            Editing(() =>
            {
                foreach (var child in children)
                    work(timeline, child);
            });
        }

        private void ShowBone()
        {
            var model = parent is null ? null : BoneSources.ModelOf(parent);
            var bone = Owners<ShapeParameter3DBase>().First().ParentBone;

            Bones.Show(BoneTree.Of(model));
            HasBones = model is { HasBones: true } || bone.Length > 0;
            BoneName = bone.Length > 0 && model?.Rig.Find(bone) is not >= 0 ? $"{bone}（見つかりません）" : new BoneRow(bone, 0).Label;
        }
    }
}
