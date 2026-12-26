using System.Numerics;
using System.Windows.Input;
using YMM43D.Commons;
using YMM43D.Player;
using YMM43D.PreviewTool.Posing;
using YMM43D.PreviewTool.Views;
using YMM43D.Project.Model;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.PreviewTool.ViewModels
{
    public partial class Preview3DViewModel
    {
        private const float LeastBoneSpan = 0.05f;

        private readonly BoneDrag boneDrag = new();
        private readonly BoneModal boneModal = new();

        private GizmoMode unposedMode;
        private IBoneHost? watchedHost;
        private BonePress? bonePress;
        private Vector2? boneClick;
        private bool isPosing;
        private bool couldPose;

        public ICommand TogglePoseCommand { get; }
        public ICommand ResetBoneTurnCommand { get; }
        public ICommand ResetBoneMoveCommand { get; }
        public ICommand ResetBonesCommand { get; }
        public ICommand ParentBoneCommand { get; }
        public ICommand ChildBoneCommand { get; }
        public ICommand ToggleAllBonesCommand { get; }

        public bool IsPosing
        {
            get => isPosing;
            set => SetPosing(value);
        }

        public bool CanPose => PosableItem() is not null;

        public bool ShowsAllBones { get; set => Set(ref field, value); }

        private PreviewContext Context => isEditingMesh ? PreviewContext.Edit : isPosing ? PreviewContext.Pose : PreviewContext.Object;

        private string PoseHint => boneModal.IsActive ? boneModal.Status : SelectedBone() is null ? "ポーズモード：ボーンを選択" : "ポーズモード";

        private string SelectedBoneName => SelectedBone() is not { } bone
            ? string.Empty
            : bone.ParentName.Length > 0 ? $"{bone.Name}（親 {bone.ParentName}）" : bone.Name;

        private IVideoItem? PosableItem() => selection.Count == 1 && BoneSources.ModelOf(selection[0]) is { HasBones: true } ? selection[0] : null;

        private PreviewBone? SelectedBone() => isPosing ? renderer.ChosenBone : null;

        private void SetPosing(bool wanted)
        {
            if (wanted && !CanPose)
                wanted = false;

            if (isPosing == wanted)
                return;

            StopParenting();

            if (wanted)
            {
                SetEditMode(false);
                unposedMode = Mode;
                Mode = GizmoMode.Rotate;
            }
            else
            {
                FinishBoneModal(false);
                boneDrag.End();
                bonePress = null;
                Mode = unposedMode;
            }

            isPosing = wanted;
            OnPropertyChanged(nameof(IsPosing));
            RequestRender();
        }

        private void ToggleMode()
        {
            if (isPosing)
                SetPosing(false);
            else if (isEditingMesh || CanEditMesh)
                SetEditMode(!isEditingMesh);
            else
                SetPosing(true);
        }

        private void SyncPosing()
        {
            var item = PosableItem();

            if (boneModal.IsActive && !ReferenceEquals(boneModal.Item, item))
                FinishBoneModal(false);

            if (item is null)
                SetPosing(false);

            WatchPosing(item is null ? null : BoneRig.HostOf(item));

            if (couldPose == CanPose)
                return;

            couldPose = CanPose;
            OnPropertyChanged(nameof(CanPose));
        }

        private void WatchPosing(IBoneHost? host)
        {
            if (ReferenceEquals(watchedHost, host))
                return;

            watchedHost?.Posing.Changed -= OnBoneChosen;
            watchedHost = host;
            watchedHost?.Posing.Changed += OnBoneChosen;
        }

        private void OnBoneChosen(object? sender, EventArgs e) => RequestRender();

        private void ChooseBone(int index)
        {
            if (index >= 0 && index < renderer.Bones.Count)
                renderer.Bones[index].Host.Posing.Choose(renderer.Bones[index].Name, index);
        }

        private bool PressBone(Vector2 screen, ModifierKeys modifiers)
        {
            if ((modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) != 0)
                return false;

            if (renderer.Gizmo is { } gizmo && renderer.PickGizmo(screen) is var grabbed and not GizmoHandle.None)
            {
                bonePress = new BonePress(screen, grabbed, gizmo, false);
                return true;
            }

            var under = BonesAt(screen);

            if (under.Count == 0)
                return false;

            var chose = SelectedBone() is not { } known || !under.Contains(known.Index);

            if (chose)
                ChooseBone(under[0]);

            bonePress = new BonePress(screen, GizmoHandle.None, null, chose);

            return true;
        }

        private bool DragBone(Vector2 screen)
        {
            if (bonePress is not { } press)
                return false;

            if (!press.IsMoved)
            {
                if (Vector2.Distance(press.At, screen) <= ClickSlop)
                    return true;

                bonePress = press with { IsMoved = true };
                StartBoneDrag(press);
            }

            if (renderer.CreateRay(screen) is { } ray && boneDrag.Update(ray, CurrentSnap()))
                refresher?.ForceRefresh(timeline!);

            return true;
        }

        private void StartBoneDrag(in BonePress press)
        {
            if (SelectedBone() is not { Item.IsLocked: false } bone || renderer.CreateRay(press.At) is not { } ray)
                return;

            var scope = GetEditScope(bone.Item);

            if (press.Gizmo is not { } gizmo)
                boneDrag.BeginPull(bone, PointOn(bone, press.At), null, GizmoHandle.Free, ray, renderer.View.Forward, scope);
            else if (TransformGizmo.IsTurn(press.Handle))
                boneDrag.BeginTurn(bone, gizmo, press.Handle, ray, scope);
            else
                boneDrag.BeginPull(bone, null, gizmo, press.Handle, ray, renderer.View.Forward, scope);
        }

        private void ReleaseBone()
        {
            if (bonePress is { IsMoved: false } press)
            {
                if (!press.Chose)
                    ChooseClickedBone(press.At);

                boneClick = press.At;
            }

            boneDrag.End();
            bonePress = null;
        }

        private void ChooseClickedBone(Vector2 screen)
        {
            var under = renderer.PickBones(screen);

            if (under.Count == 0)
                return;

            var isAgain = boneClick is { } last && Vector2.Distance(last, screen) <= ClickSlop;

            ChooseBone(isAgain && SelectedBone() is { } chosen ? under[(under.IndexOf(chosen.Index) + 1) % under.Count] : under[0]);
        }

        private List<int> BonesAt(Vector2 screen)
        {
            if (renderer.PickBones(screen) is { Count: > 0 } reached)
                return reached;

            return TargetUnder(screen)?.Item is { } item && ReferenceEquals(item, PosableItem()) && renderer.NearestBone(screen, item) is >= 0 and var nearest
                ? [nearest]
                : [];
        }

        private Vector3 PointOn(in PreviewBone bone, Vector2 screen)
            => renderer.ToScreen(bone.Position) is { } head && renderer.ToScreen(bone.Tail) is { } tail
                ? Vector3.Lerp(bone.Position, bone.Tail, ScreenGeometry.AlongSegment(screen, head, tail))
                : bone.Tail;

        private void StepBone(int next)
        {
            if (next >= 0)
                ChooseBone(next);
        }

        private int ParentOf(int bone)
        {
            var parent = renderer.Bones[bone].Parent;

            while (parent >= 0 && !renderer.Bones[parent].IsShown)
                parent = renderer.Bones[parent].Parent;

            return parent;
        }

        private int ChildOf(PreviewBone bone) => renderer.Bones
            .Where(one => one.IsShown && ParentOf(one.Index) == bone.Index)
            .OrderBy(one => Vector3.Distance(one.Position, bone.Tail))
            .Select(one => one.Index)
            .FirstOrDefault(-1);

        private void ResetBone(Func<int, BoneChange> back)
        {
            if (SelectedBone() is not { Item.IsLocked: false } bone || bone.Host.PoseOf(bone.Name) is null)
                return;

            SeparateHistory();
            new BoneEdit(bone.Rig, GetEditScope(bone.Item)).Apply([back(bone.Index)]);
            bone.Host.DropBoneIfUntouched(bone.Name);
            Refresh();
            SeparateHistory();
        }

        private void SetBone(Vector3 turn, Vector3 move)
        {
            if (SelectedBone() is not { Item.IsLocked: false } bone)
                return;

            var edit = new BoneEdit(bone.Rig, GetEditScope(bone.Item));

            edit.Set(bone.Index, turn, move);
            edit.Close();
            Refresh();
        }

        private void ResetBones()
        {
            if (PosableItem() is not { IsLocked: false } item || BoneRig.HostOf(item) is not { Poses.Count: > 0 } host)
                return;

            SeparateHistory();

            foreach (var pose in host.Poses)
                pose.Reset();

            host.DropUntouched();
            Refresh();
            SeparateHistory();
        }

        private void StartBoneModal(TransformKind kind)
        {
            if (SelectedBone() is not { } bone)
            {
                Mode = kind is TransformKind.Move ? GizmoMode.Move : GizmoMode.Rotate;
                return;
            }

            if (bone.Item.IsLocked)
                return;

            SeparateHistory();
            boneModal.Begin(kind, bone, GetEditScope(bone.Item), lastMouse, renderer.View);
            UpdateBoneModal();
        }

        private void UpdateBoneModal()
        {
            boneModal.Update(lastMouse, renderer.View, CurrentSnap());
            Refresh();
        }

        private void FinishBoneModal(bool confirm)
        {
            if (!boneModal.IsActive)
                return;

            boneModal.Finish(confirm);
            Refresh();
            SeparateHistory();
        }

        private bool HandleBoneKey(Key key, ModifierKeys modifiers)
        {
            switch (boneModal.Press(key, modifiers))
            {
                case ModalResult.Confirmed:
                    FinishBoneModal(true);
                    break;

                case ModalResult.Cancelled:
                    FinishBoneModal(false);
                    break;

                case ModalResult.Restart:
                    boneModal.Restart(lastMouse, renderer.View);
                    UpdateBoneModal();
                    break;

                default:
                    UpdateBoneModal();
                    break;
            }

            return true;
        }

        private void HandleBoneMouse(D3D11Host.MouseEventKind kind)
        {
            switch (kind)
            {
                case D3D11Host.MouseEventKind.Move:
                    UpdateBoneModal();
                    break;

                case D3D11Host.MouseEventKind.Down:
                    FinishBoneModal(true);
                    break;

                case D3D11Host.MouseEventKind.RightDown:
                    FinishBoneModal(false);
                    break;
            }
        }

        private bool FocusBone()
        {
            if (SelectedBone() is not { } bone)
                return false;

            var middle = (bone.Position + bone.Tail) / 2f;
            var reach = new Vector3(MathF.Max(Vector3.Distance(bone.Position, bone.Tail), LeastBoneSpan));

            ApplyCameraMove(basis => freeCamera.Focus(new WorldBounds(middle - reach, middle + reach), basis));

            return true;
        }
    }
}
