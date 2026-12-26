using System.Numerics;
using System.Windows;
using System.Windows.Input;
using YMM43D.Commons;
using YMM43D.Player;
using YMM43D.Plugin;
using YukkuriMovieMaker.Project;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.PreviewTool.ViewModels
{
    public partial class Preview3DViewModel
    {
        private ShapeItem[] joining = [];
        private HashSet<IVideoItem>? parentChoices;
        private int hoveredParent = -1;

        public ICommand ChooseParentCommand { get; }
        public ICommand ClearParentCommand { get; }
        public ICommand MoveToParentCommand { get; }

        private bool HasParented => selection.Any(IsParented);

        private string ParentHint => !renderer.VisibleItems.Any(item => parentChoices!.Contains(item))
            ? "親にできる3Dのアイテムがありません（Esc でやめる）"
            : hoveredParent >= 0 && hoveredParent < renderer.Bones.Count
            ? $"親にするボーン：{renderer.Bones[hoveredParent].Name}"
            : "親にするアイテムかボーンをクリック（Esc でやめる）";

        private static bool IsParented(IItem item) => item is ShapeItem { IsLocked: false, ShapeParameter: ShapeParameter3DBase { HasParent: true } };

        private ShapeItem[] Joinable() => [.. selection.OfType<ShapeItem>().Where(item => item is { IsLocked: false, ShapeParameter: ShapeParameter3DBase { IsPlaceable: true } })];

        private void StartParenting()
        {
            if (timeline is null || Joinable() is not { Length: > 0 } children)
                return;

            SetEditMode(false);
            SetPosing(false);
            joining = children;
            parentChoices = [.. Parenting.Choices(timeline, children)];
            RequestRender();
        }

        private void StopParenting()
        {
            if (parentChoices is null)
                return;

            joining = [];
            parentChoices = null;
            hoveredParent = -1;
            RequestRender();
        }

        private void HoverParent(Vector2 screen)
        {
            var under = renderer.PickBones(screen).FirstOrDefault(-1);

            if (hoveredParent == under)
                return;

            hoveredParent = under;
            RequestRender();
        }

        private bool ClickParent(Vector2 screen)
        {
            var under = renderer.PickBones(screen).FirstOrDefault(-1);

            if ((under >= 0 ? renderer.Bones[under].Item : TargetUnder(screen)?.Item) is not { } parent)
                return false;

            var bone = under >= 0 ? under : renderer.NearestBone(screen, parent);
            var name = bone >= 0 ? renderer.Bones[bone].Name : string.Empty;

            ChangeParents(joining, (timeline, child) => Parenting.Attach(timeline, child, parent, name));
            StopParenting();

            return true;
        }

        private bool HandleParentKey(Key key, ModifierKeys modifiers)
        {
            if (key is Key.Escape)
                StopParenting();
            else
                RunView(key, modifiers);

            return true;
        }

        private void ChangeParents(IEnumerable<ShapeItem> children, Action<Timeline, ShapeItem> work)
        {
            if (timeline is null)
                return;

            SeparateHistory();

            foreach (var child in children)
                work(timeline, child);

            Refresh();
            SeparateHistory();
        }

        private void ClearParents() => ChangeParents(Joinable().Where(IsParented), (timeline, child) => Parenting.Attach(timeline, child, null, string.Empty));

        private void MoveToParents() => ChangeParents(Joinable().Where(IsParented), Parenting.MoveToParent);

        private List<(Vector3 From, Vector3 To)> ParentLinks(Timeline timeline, in FrameContext time)
        {
            if (Context is not PreviewContext.Object || !selection.Any(item => item is ShapeItem { ShapeParameter: ShapeParameter3DBase { HasParent: true } }))
                return [];

            var links = new List<(Vector3 From, Vector3 To)>();
            var groups = GroupLookup.Build(timeline, time.Frame, time.Fps);

            foreach (var item in selection)
            {
                if (Parenting.LinkOf(timeline, groups, item, time.Frame, time.Fps) is { } link)
                    links.Add(link);
            }

            return links;
        }

        private void StartParentingFromEditor()
        {
            d3dHost?.TakeKeys();
            StartParenting();
        }

        private void OnHostVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.NewValue is true)
                ParentBridge.Attach(StartParentingFromEditor);
            else
                ParentBridge.Detach(StartParentingFromEditor);
        }
    }
}
