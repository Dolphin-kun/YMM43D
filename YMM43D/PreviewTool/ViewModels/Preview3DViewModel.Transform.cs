using System.Numerics;
using System.Windows.Input;
using YMM43D.Commons;
using YMM43D.Graphics.Meshes;
using YMM43D.Project.Shape;

namespace YMM43D.PreviewTool.ViewModels
{
    public partial class Preview3DViewModel
    {
        private const float DefaultProportionalRadius = 1f;
        private const float RadiusStep = 1.15f;

        private readonly ModalTransform modal = new();
        private readonly ModalAmount amount = new();

        private float proportionalRadius = DefaultProportionalRadius;

        private ProportionalEdit? Proportional() => IsProportional ? new ProportionalEdit(proportionalRadius, falloff, ConnectsProportional) : null;

        private void KeepRadius(ProportionalEdit? shaped)
        {
            if (shaped is { } known)
                proportionalRadius = known.Radius;

            RequestRender();
        }

        private MeshSnapper? Snapper(in MeshEditTarget edit)
            => (snapTargets & (SnapTargets.Vertex | SnapTargets.Edge | SnapTargets.Face)) != 0
                ? new MeshSnapper(edit, meshSelection, renderer.OtherSurfaces(edit.Item))
                : null;

        private SnapSettings CurrentSnapSettings()
            => new(SnapsToGrid != ((Keyboard.Modifiers & ModifierKeys.Shift) != 0), snapTargets, snapBase, new SnapGrid(true, snapStep, SnapGrid.DefaultAngleStep));

        private void StartTransform(TransformKind kind)
        {
            if (isPosing)
            {
                StartBoneModal(kind);
                return;
            }

            SeparateHistory();
            BeginTransform(kind);
        }

        private void BeginTransform(TransformKind kind, Vector3? along = null)
        {
            if (!isEditingMesh || renderer.ResolveMeshShape() is not { } edit || meshSelection.IsEmpty)
                return;

            if (!modal.Begin(kind, edit, meshSelection, pivot, cursor, Proportional(), Snapper(edit), lastMouse, renderer.View))
                return;

            if (along is { } direction)
                modal.LockTo(direction);

            UpdateModal();
        }

        private void UpdateModal()
        {
            if (modal.IsActive)
                modal.Update(lastMouse, renderer.View, CurrentSnapSettings());
            else if (amount.IsActive)
                amount.Update(lastMouse, CurrentSnapSettings());
            else
                return;

            Refresh();
        }

        private void FinishModal(bool confirm)
        {
            if (!modal.IsActive && !amount.IsActive)
                return;

            if (modal.IsActive)
            {
                if (confirm)
                    modal.Confirm();
                else
                    modal.Cancel();
            }

            if (amount.IsActive)
            {
                if (confirm)
                    amount.Confirm();
                else
                    amount.Cancel();
            }

            Refresh();
            SeparateHistory();
            KeepRedo();
        }

        private void Refresh()
        {
            meshRevision++;

            if (timeline is not null)
                refresher?.ForceRefresh(timeline);

            RequestRender();
        }

        private bool HandleModalKey(Key key, ModifierKeys modifiers)
        {
            var result = modal.IsActive ? modal.Press(key, modifiers) : amount.Press(key);

            switch (result)
            {
                case ModalResult.Confirmed or ModalResult.Cancelled:
                    Refresh();
                    SeparateHistory();
                    KeepRedo();
                    break;

                case ModalResult.ToggleProportional:
                    IsProportional = !IsProportional;
                    modal.SetProportional(Proportional());
                    UpdateModal();
                    break;

                case ModalResult.Restart:
                    var next = modal.Requested;

                    modal.Cancel();
                    BeginTransform(next);
                    break;

                default:
                    UpdateModal();
                    break;
            }

            return true;
        }

        private void Change(Func<MeshTopology, (MeshTopology Mesh, int[] Chosen)?> work, Action<Shape3DParameter>? also = null)
        {
            SeparateHistory();
            Apply(work, also);
            SeparateHistory();
        }

        private bool Apply(Func<MeshTopology, (MeshTopology Mesh, int[] Chosen)?> work, Action<Shape3DParameter>? also = null)
        {
            if (UnlockedMesh is not { } edit)
                return false;

            var mesh = edit.Parameter.ShownMesh();

            meshSelection.Bind(mesh);

            if (work(mesh) is not { } made)
                return false;

            meshSelection.Replace(edit.Parameter.StoreMesh(made.Mesh.Carry(mesh)), made.Chosen);
            also?.Invoke(edit.Parameter);
            Refresh();

            return true;
        }

        private static float Step(MeshTopology mesh)
        {
            if (mesh.Edges.Length == 0)
                return 0f;

            var shortest = float.MaxValue;

            foreach (var edge in mesh.Edges)
            {
                var span = (mesh.Points[edge.A] - mesh.Points[edge.B]).Length();

                if (span > 1e-5f)
                    shortest = MathF.Min(shortest, span);
            }

            return shortest < float.MaxValue ? shortest : 0f;
        }

        private Vector3 Normal(in MeshEditTarget edit)
        {
            var sum = Vector3.Zero;

            foreach (var face in meshSelection.Faces)
            {
                if (face < edit.Mesh.Faces.Length)
                    sum += Vector3.TransformNormal(edit.Mesh.NormalOf(face), edit.ToWorld);
            }

            return sum;
        }
    }
}
