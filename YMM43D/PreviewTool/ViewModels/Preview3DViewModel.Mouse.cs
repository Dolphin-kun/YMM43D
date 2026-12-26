using System.Collections.Immutable;
using System.Numerics;
using System.Windows;
using System.Windows.Input;
using YMM43D.Commons;
using YMM43D.Player;
using YMM43D.PreviewTool.Views;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.PreviewTool.ViewModels
{
    public partial class Preview3DViewModel
    {
        private const double ClickSlop = 4;

        private readonly ItemDragController itemDrag = new();
        private readonly MeshDragController meshDrag = new();
        private readonly MeshSlideController meshSlide = new();

        private Vector2 lastMouse;
        private Point? toggleClickAt;
        private DoubleClick clicks;

        private void OnMouseAction(Point position, D3D11Host.MouseEventKind kind, int delta)
        {
            if (timeline is null)
                return;

            if (kind is not D3D11Host.MouseEventKind.Wheel)
                lastMouse = ToVector(position);

            if (UsesModeBar(kind) || UsesSidebarTabs(kind))
            {
                RequestRender();
                return;
            }

            if (UsesUvMouse && renderer.MeshEdit is { } uvTarget)
            {
                uvEditor.Mouse(kind, lastMouse, delta, Keyboard.Modifiers, uvTarget.Mesh, meshSelection);
                RequestRender();
                return;
            }

            if (isEditingMesh && HandleEditMouse(kind, delta))
            {
                RequestRender();
                return;
            }

            if (boneModal.IsActive)
            {
                HandleBoneMouse(kind);
                RequestRender();
                return;
            }

            var boundary = kind is not D3D11Host.MouseEventKind.Move;

            if (boundary)
            {
                RequestRender();
                SeparateHistory();
            }

            if (kind == D3D11Host.MouseEventKind.Down
                && !itemDrag.IsDragging
                && renderer.PickAxisIndicator(ToVector(position)) is { } direction)
            {
                ViewFrom(direction);
                SeparateHistory();
                return;
            }

            TrackContextClick(position, kind);

            if (!HandleItemDrag(position, kind) && !HoldsToggleClick(position, kind))
            {
                var modifiers = Keyboard.Modifiers;

                ApplyCameraMove(basis =>
                    freeCamera.HandleMouse(position, kind, delta, modifiers, basis) ?? CameraMove.None);
            }

            if (boundary)
                SeparateHistory();
        }

        private bool HandleItemDrag(Point position, D3D11Host.MouseEventKind kind)
        {
            switch (kind)
            {
                case D3D11Host.MouseEventKind.Down when parentChoices is not null:
                    return ClickParent(ToVector(position));

                case D3D11Host.MouseEventKind.Move when parentChoices is not null:
                    HoverParent(ToVector(position));
                    return false;

                case D3D11Host.MouseEventKind.Down:
                    var modifiers = Keyboard.Modifiers;

                    if (isEditingMesh && renderer.MeshEdit is { } edit)
                        return GrabMesh(edit, ToVector(position), modifiers);

                    if (isPosing)
                        return PressBone(ToVector(position), modifiers);

                    if ((modifiers & ModifierKeys.Control) != 0)
                    {
                        toggleClickAt = position;
                        return false;
                    }

                    if ((modifiers & ModifierKeys.Alt) != 0)
                        return false;

                    return TryGrab(position);

                case D3D11Host.MouseEventKind.Move when meshSlide.IsDragging:
                    if (renderer.CreateRay(ToVector(position)) is { } slideRay && meshSlide.Update(slideRay))
                    {
                        meshRevision++;
                        refresher?.ForceRefresh(timeline!);
                    }

                    return true;

                case D3D11Host.MouseEventKind.Up when meshSlide.IsDragging:
                    meshSlide.End();
                    return true;

                case D3D11Host.MouseEventKind.Move when jointDrag is not null:
                    return DragJoint(ToVector(position));

                case D3D11Host.MouseEventKind.Up when jointDrag is not null:
                    EndJoint();
                    return true;

                case D3D11Host.MouseEventKind.Move when meshDrag.IsDragging:
                    if (renderer.CreateRay(ToVector(position)) is { } meshRay
                        && meshDrag.Update(meshRay, ToVector(position), renderer.View, CurrentSnapSettings()))
                    {
                        meshRevision++;
                        refresher?.ForceRefresh(timeline!);
                    }

                    return true;

                case D3D11Host.MouseEventKind.Up when meshDrag.IsDragging:
                    meshDrag.End();
                    return true;

                case D3D11Host.MouseEventKind.Move when bonePress is not null:
                    return DragBone(ToVector(position));

                case D3D11Host.MouseEventKind.Up when bonePress is not null:
                    ReleaseBone();
                    return true;

                case D3D11Host.MouseEventKind.Move when itemDrag.IsDragging:
                    if (renderer.CreateRay(ToVector(position)) is { } ray && itemDrag.Update(ray, CurrentSnap()))
                        refresher?.ForceRefresh(timeline!);

                    return true;

                case D3D11Host.MouseEventKind.Up when itemDrag.IsDragging:
                    itemDrag.End();
                    return true;

                case D3D11Host.MouseEventKind.Move when isEditingMesh && Mode is GizmoMode.LoopCut:
                    HoverCut(ToVector(position));
                    return false;

                default:
                    return false;
            }
        }

        private bool HoldsToggleClick(Point position, D3D11Host.MouseEventKind kind)
        {
            if (toggleClickAt is not { } pressedAt)
                return false;

            switch (kind)
            {
                case D3D11Host.MouseEventKind.Move:
                    if ((position - pressedAt).Length <= ClickSlop)
                        return true;

                    toggleClickAt = null;
                    return false;

                case D3D11Host.MouseEventKind.Up:
                    toggleClickAt = null;
                    ToggleAt(position);
                    return false;

                case D3D11Host.MouseEventKind.Down:
                    return false;

                default:
                    toggleClickAt = null;
                    return false;
            }
        }

        private void ToggleAt(Point position)
        {
            if (TargetUnder(ToVector(position)) is not { } picked)
                return;

            Select(selection.Contains(picked.Item)
                ? [.. selection.Where(item => item != picked.Item)]
                : [.. selection, picked.Item]);
        }

        private bool TryGrab(Point position)
        {
            var screen = ToVector(position);

            if (renderer.PickGizmo(screen) is var grabbed and not GizmoHandle.None
                && renderer.Gizmo is { } gizmo
                && renderer.CreateRay(screen) is { } gizmoRay)
            {
                if (renderer.Handles is { } grabbedHandles && !grabbedHandles.Item.IsLocked)
                {
                    return itemDrag.BeginMarker(
                        new HandleMarker(grabbedHandles),
                        grabbedHandles.Time,
                        gizmo,
                        grabbed,
                        gizmoRay,
                        freeCamera.State.Forward,
                        GetEditScope(grabbedHandles.Item));
                }

                if (renderer.GizmoMarker is { } held && CanGrab(held))
                {
                    return itemDrag.BeginMarker(
                        held.Source, held.ItemTime, gizmo, grabbed, gizmoRay,
                        freeCamera.State.Forward, GetEditScope(held.Item));
                }

                if (MovableSelection() is { Count: > 0 } movable)
                {
                    if (movable.Count == 1
                        && TransformGizmo.IsScale(grabbed)
                        && renderer.ResolveMeshShape() is { } stretched
                        && ReferenceEquals(stretched.Item, movable[0])
                        && meshDrag.BeginWhole(
                               stretched, gizmo, grabbed, gizmoRay, freeCamera.State.Forward))
                    {
                        return true;
                    }

                    return BeginItems(movable, movable[0], gizmo, grabbed, gizmoRay);
                }
            }

            if (renderer.Handles is { } pickedHandles && renderer.PickHandle(screen) is var pickedPointIndex and >= 0)
            {
                pickedHandles.Source.SelectedHandle = pickedPointIndex;
                RequestRender();

                return true;
            }

            if (renderer.PickMarker(screen) is { } placed
                && CanGrab(placed)
                && renderer.CreateRay(screen) is { } markerRay)
            {
                Select([placed.Item]);

                return itemDrag.BeginMarker(
                    placed.Source,
                    placed.ItemTime,
                    TransformGizmo.Create(placed.Marker.Position, freeCamera.State.Position),
                    GizmoHandle.Free,
                    markerRay,
                    freeCamera.State.Forward,
                    GetEditScope(placed.Item));
            }

            if (TargetUnder(screen) is not { } picked || renderer.CreateRay(screen) is not { } ray)
                return false;

            if (!selection.Contains(picked.Item))
                Select([picked.Item]);

            return MovableSelection() is { Count: > 0 } targets
                && BeginItems(targets, picked.Item, TransformGizmo.Create(picked.Origin, freeCamera.State.Position), GizmoHandle.Free, ray);
        }

        private Preview3DRenderer.PickTarget? TargetUnder(Vector2 screen)
        {
            renderer.RequestPick(screen);
            d3dHost?.RenderFrame();

            return renderer.TakePickResult();
        }

        private IReadOnlyList<IVideoItem> MovableSelection() => [.. selection.Where(item => !item.IsLocked)];

        private bool BeginItems(IReadOnlyList<IVideoItem> items, IVideoItem primary, in TransformGizmo gizmo, GizmoHandle grabbed, PickRay ray)
        {
            if (timeline is null)
                return false;

            var fps = Math.Max(1, timeline.VideoInfo.FPS);
            var groups = GroupLookup.Build(timeline, timeline.CurrentFrame, fps);

            return itemDrag.Begin(
                [.. items.Select(item => new DragTarget(
                    item, GetEditScope(item), FrameContext.ForItem(item, timeline.CurrentFrame, fps), FromWorld(groups.GetTransform(item))))],
                primary,
                FrameContext.ForItem(primary, timeline.CurrentFrame, fps),
                gizmo,
                grabbed,
                ray,
                freeCamera.State.Forward,
                UsesLocalSpace ? GizmoSpace.Local : GizmoSpace.World);
        }

        private static Matrix4x4 FromWorld(in Matrix4x4 transform) => Matrix4x4.Invert(transform, out var back) ? back : Matrix4x4.Identity;

        private SnapGrid CurrentSnap()
            => new SnapGrid(SnapsToGrid, snapStep, SnapGrid.DefaultAngleStep)
                .Inverted((Keyboard.Modifiers & ModifierKeys.Shift) != 0);

        private bool CanGrab(in SceneMarkerResolver.PlacedMarker marker) => !DrivesSceneCamera || marker.Marker.Kind != MarkerKind.Camera;

        private static Vector2 ToVector(Point position) => new((float)position.X, (float)position.Y);
    }
}
