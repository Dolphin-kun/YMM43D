using System.Numerics;
using System.Windows.Input;
using YMM43D.Commons;
using YMM43D.Graphics.Meshes;
using YMM43D.PreviewTool.Rendering;
using YMM43D.PreviewTool.Views;

namespace YMM43D.PreviewTool.ViewModels
{
    public partial class Preview3DViewModel
    {
        private const float DefaultBrushRadius = 25f;
        private const float LeastBrushRadius = 4f;
        private const float BrushStep = 1.15f;

        private readonly List<Vector2> lassoPoints = [];

        private Vector2? regionStart;
        private bool regionDragging;
        private bool regionAdds;
        private bool regionRemoves;
        private bool boxOnce;
        private float brushRadius = DefaultBrushRadius;
        private int cutEdge = -1;

        private void HoverCut(Vector2 screen)
        {
            var edge = renderer.MeshPick?.Edge(screen, IsXRay) ?? -1;

            if (edge == cutEdge)
                return;

            cutEdge = edge;
            RequestRender();
        }

        private bool GrabMesh(in MeshEditTarget edit, Vector2 screen, ModifierKeys modifiers)
        {
            if (EditsBones)
                return GrabJoint(edit, screen);

            var twice = clicks.Twice(Environment.TickCount64, screen);
            var pick = renderer.MeshPick;

            if (Mode is GizmoMode.Inflate
                && renderer.InflateHandle is { } grip
                && renderer.PickInflate(screen)
                && renderer.CreateRay(screen) is { } swell
                && meshDrag.BeginInflate(edit, meshSelection, grip, swell, Proportional()))
            {
                return true;
            }

            if (Mode is GizmoMode.LoopCut)
            {
                var wanted = pick?.Edge(screen, IsXRay) ?? -1;

                if (wanted < 0)
                    return false;

                CutLoopAt(wanted);

                return true;
            }

            if ((modifiers & ModifierKeys.Alt) != 0 || twice)
            {
                var loop = pick?.Edge(screen, IsXRay) ?? -1;

                if (loop < 0)
                    return false;

                ChooseMesh(edit.LoopOf(meshSelection.Part, loop), (modifiers & ModifierKeys.Shift) != 0 ? SelectOp.Add : SelectOp.Set);

                return true;
            }

            if (slidesMesh
                && !meshSelection.IsEmpty
                && (modifiers & (ModifierKeys.Alt | ModifierKeys.Control)) == 0
                && renderer.CreateRay(screen) is { } sliding
                && meshSlide.Begin(edit, meshSelection.Vertices, sliding, freeCamera.State.Forward))
            {
                return true;
            }

            if (!meshSelection.IsEmpty
                && renderer.PickGizmo(screen) is var grabbed and not GizmoHandle.None
                && renderer.Gizmo is { } gizmo
                && renderer.CreateRay(screen) is { } ray
                && meshDrag.Begin(edit, meshSelection, gizmo, grabbed, ray, freeCamera.State.Forward, pivot, cursor, Proportional(), Snapper(edit)))
            {
                return true;
            }

            if (boxOnce || Mode is GizmoMode.Select)
            {
                StartRegion(screen, modifiers);

                return true;
            }

            if ((modifiers & ModifierKeys.Control) != 0)
                return false;

            var picked = PickElement(screen);

            if (picked < 0)
                return false;

            ChooseMesh([picked], (modifiers & ModifierKeys.Shift) != 0 ? SelectOp.Toggle : SelectOp.Set, picked);

            return true;
        }

        private int PickElement(Vector2 screen) => renderer.MeshPick is not { } pick
            ? -1
            : meshSelection.Part switch
            {
                MeshPart.Edges => pick.Edge(screen, IsXRay),
                MeshPart.Faces => pick.Face(screen, IsXRay),
                _ => pick.Vertex(screen, IsXRay),
            };

        private void ChooseMesh(IEnumerable<int> elements, SelectOp op, int active = -1)
        {
            meshSelection.Apply(elements, op, active);

            RequestRender();
        }

        private void Reselect(Func<MeshTopology, IEnumerable<int>> work)
        {
            if (!isEditingMesh || renderer.MeshEdit is not { } edit)
                return;

            meshSelection.Bind(edit.Mesh);
            meshSelection.SelectVertices(work(edit.Mesh));

            RequestRender();
        }

        private bool HandleEditMouse(D3D11Host.MouseEventKind kind, int delta)
        {
            if (IsCutting)
                return HandleCuttingMouse(kind);

            if (modal.IsActive || amount.IsActive)
            {
                switch (kind)
                {
                    case D3D11Host.MouseEventKind.Move:
                        UpdateModal();
                        break;

                    case D3D11Host.MouseEventKind.Down:
                        FinishModal(true);
                        break;

                    case D3D11Host.MouseEventKind.RightDown:
                        FinishModal(false);
                        break;

                    case D3D11Host.MouseEventKind.Wheel when modal.IsActive:
                        modal.Widen(delta > 0 ? RadiusStep : 1f / RadiusStep);
                        KeepRadius(modal.Proportional);
                        UpdateModal();
                        break;

                    case D3D11Host.MouseEventKind.Wheel:
                        amount.Step(delta > 0 ? 1 : -1, (Keyboard.Modifiers & ModifierKeys.Control) != 0);
                        UpdateModal();
                        break;
                }

                return true;
            }

            if (meshDrag.IsDragging && kind is D3D11Host.MouseEventKind.Wheel)
            {
                meshDrag.Widen(delta > 0 ? RadiusStep : 1f / RadiusStep);
                KeepRadius(meshDrag.Proportional);

                return true;
            }

            if (regionStart is { } start)
            {
                switch (kind)
                {
                    case D3D11Host.MouseEventKind.Move:
                        if (!regionDragging && Vector2.Distance(start, lastMouse) > ClickSlop)
                            regionDragging = true;

                        if (regionDragging && selectShape is SelectShape.Lasso)
                            lassoPoints.Add(lastMouse);

                        if (regionDragging && selectShape is SelectShape.Circle)
                            Paint();

                        break;

                    case D3D11Host.MouseEventKind.Up:
                        FinishRegion();
                        break;

                    case D3D11Host.MouseEventKind.Wheel when selectShape is SelectShape.Circle:
                        brushRadius = MathF.Max(brushRadius * (delta > 0 ? BrushStep : 1f / BrushStep), LeastBrushRadius);
                        break;

                    case D3D11Host.MouseEventKind.RightDown:
                        EndRegion();
                        break;
                }

                return true;
            }

            if (kind is D3D11Host.MouseEventKind.RightDown && (Keyboard.Modifiers & ModifierKeys.Shift) != 0)
            {
                PlaceCursor(lastMouse);

                return true;
            }

            if (kind is D3D11Host.MouseEventKind.Move && UsesBrush)
                RequestRender();

            return false;
        }

        private bool UsesBrush => isEditingMesh && Mode is GizmoMode.Select && selectShape is SelectShape.Circle;

        private void StartRegion(Vector2 screen, ModifierKeys modifiers)
        {
            regionStart = screen;
            regionDragging = selectShape is SelectShape.Circle && !boxOnce;
            regionAdds = (modifiers & ModifierKeys.Shift) != 0;
            regionRemoves = (modifiers & ModifierKeys.Control) != 0;
            lassoPoints.Clear();
            lassoPoints.Add(screen);

            if (regionDragging)
                Paint();
        }

        private SelectShape RegionShape => boxOnce ? SelectShape.Box : selectShape;

        private ScreenRegion? CurrentRegion()
        {
            if (regionStart is not { } start)
                return null;

            return RegionShape switch
            {
                SelectShape.Lasso => ScreenRegion.Lasso(lassoPoints),
                SelectShape.Circle => ScreenRegion.Circle(lastMouse, brushRadius),
                _ => ScreenRegion.Box(start, lastMouse),
            };
        }

        private void Paint()
        {
            if (renderer.MeshPick is not { } pick)
                return;

            var found = pick.Region(meshSelection.Part, ScreenRegion.Circle(lastMouse, brushRadius), IsXRay);

            if (found.Length > 0)
                ChooseMesh(found, regionRemoves ? SelectOp.Subtract : SelectOp.Add);
        }

        private void FinishRegion()
        {
            if (regionStart is not { } start)
                return;

            if (RegionShape is not SelectShape.Circle)
            {
                if (!regionDragging)
                {
                    var picked = PickElement(start);

                    if (picked >= 0)
                        ChooseMesh([picked], regionAdds ? SelectOp.Toggle : regionRemoves ? SelectOp.Subtract : SelectOp.Set, picked);
                    else if (!regionAdds && !regionRemoves)
                        ChooseMesh([], SelectOp.Set);
                }
                else if (CurrentRegion() is { IsUsable: true } region && renderer.MeshPick is { } pick)
                {
                    ChooseMesh(pick.Region(meshSelection.Part, region, IsXRay), regionAdds ? SelectOp.Add : regionRemoves ? SelectOp.Subtract : SelectOp.Set);
                }
            }

            EndRegion();
        }

        private void EndRegion()
        {
            regionStart = null;
            regionDragging = false;
            boxOnce = false;
            lassoPoints.Clear();
            RequestRender();
        }

        private void StartBoxOnce()
        {
            if (!isEditingMesh)
                return;

            boxOnce = true;
            RequestRender();
        }

        private ScreenOverlay? BuildPoseOverlay()
        {
            if (!boneModal.IsActive)
                return null;

            var turns = boneModal.Kind is TransformKind.Rotate;

            return new ScreenOverlay
            {
                GuideFrom = turns ? boneModal.PivotScreen : null,
                GuideTo = turns ? boneModal.Mouse : null,
                AxisOrigin = boneModal.Pivot,
                Axes = [.. boneModal.Guides()],
            };
        }

        private ScreenOverlay BuildOverlay()
        {
            ScreenRegion? region = null;

            if (regionDragging || (regionStart is not null && RegionShape is SelectShape.Circle))
                region = CurrentRegion();
            else if (UsesBrush && !modal.IsActive && !amount.IsActive)
                region = ScreenRegion.Circle(lastMouse, brushRadius);

            var guided = modal.IsActive && modal.Kind is not TransformKind.Move;
            var (lines, marks) = CuttingOverlay();

            return new ScreenOverlay
            {
                Region = region,
                GuideFrom = guided ? modal.PivotScreen : amount.ShowsGuide ? amount.PivotScreen : null,
                GuideTo = guided ? modal.Mouse : amount.ShowsGuide ? amount.Mouse : null,
                AxisOrigin = modal.Pivot,
                Axes = modal.IsActive ? [.. modal.Guides()] : [],
                Cursor = cursor,
                Lines = lines,
                Marks = marks,
            };
        }
    }
}
