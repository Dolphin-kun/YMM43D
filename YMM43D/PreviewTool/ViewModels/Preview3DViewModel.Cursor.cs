using System.Numerics;

namespace YMM43D.PreviewTool.ViewModels
{
    public partial class Preview3DViewModel
    {
        private Vector3 cursor;

        private void PlaceCursor(Vector2 screen)
        {
            if (renderer.MeshPick?.Surface(screen) is { } hit)
            {
                JumpCursor(hit);
            }
            else if (renderer.CreateRay(screen) is { } ray
                && ray.IntersectPlane(cursor, -renderer.View.Forward) is { } across)
            {
                JumpCursor(across);
            }
        }

        private void CursorToSelected()
        {
            if (!isEditingMesh || renderer.MeshEdit is not { } edit || meshSelection.IsEmpty)
                return;

            JumpCursor(MeshPivot.Median(edit.Mesh, edit.ToWorld, meshSelection.Vertices));
        }

        private void CursorToOrigin() => JumpCursor(Vector3.Zero);

        private void JumpCursor(Vector3 to)
        {
            SeparateHistory();
            MoveCursor(to);
            SeparateHistory();
        }

        private void MoveCursor(Vector3 to)
        {
            if (to == cursor)
                return;

            toolInfo?.UndoRedoManager?.AddCommand(new CursorCommand(cursor, to, SetCursor));
            SetCursor(to);
        }

        private void SetCursor(Vector3 to)
        {
            cursor = to;
            RequestRender();
        }

        private void SelectionToCursor()
        {
            if (UnlockedMesh is null || meshSelection.IsEmpty)
                return;

            SeparateHistory();
            MoveSelectionTo(cursor);
            SeparateHistory();
        }

        private void MoveSelectionTo(Vector3 target)
        {
            if (UnlockedMesh is not { } edit || meshSelection.IsEmpty)
                return;

            var mesh = edit.Parameter.EnsureMesh();

            meshSelection.Bind(mesh);

            var mover = new MeshTransformer(mesh, edit.ToWorld, meshSelection, PivotPoint.Median, cursor, null);

            edit.Parameter.StorePoints(mesh.WithPoints(mover.Translate(target - mover.Pivot)));
            Refresh();
        }
    }
}
