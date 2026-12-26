using System.Numerics;
using YMM43D.Commons;
using YMM43D.Graphics.Meshes;
using YMM43D.Graphics.Models;
using YMM43D.PreviewTool.Rendering;
using YukkuriMovieMaker.Commons;

namespace YMM43D.PreviewTool.ViewModels
{
    public partial class Preview3DViewModel
    {
        private const float WeightFloor = 0.001f;

        private readonly EditSidebar sidebar = new();
        private readonly UvEditor uvEditor = new();

        private AmountRedo? redo;

        public event Action<IReadOnlyList<MeshMenuEntry>>? MenuRequested;

        public Bindable Sidebar => sidebar;

        public bool IsSidebarOpen { get; set => Set(ref field, value); }

        public double SidebarWidth { get; set => Set(ref field, Math.Clamp(value, MinSidebar, MaxSidebar)); } = 280;

        private const double MinSidebar = 200;
        private const double MaxSidebar = 640;

        public bool IsUvView
        {
            get => uvEditor.IsOn;
            set => ShowUv(value);
        }

        private string HiddenText()
        {
            var parts = new List<string>();

            if (meshSelection.HiddenVertices.Count > 0)
                parts.Add($"頂点 {meshSelection.HiddenVertices.Count}");

            if (meshSelection.HiddenEdges.Count > 0)
                parts.Add($"辺 {meshSelection.HiddenEdges.Count}");

            if (meshSelection.HiddenFaces.Count > 0)
                parts.Add($"面 {meshSelection.HiddenFaces.Count}");

            return string.Join("/", parts);
        }

        private bool HoldsMouse => boneModal.IsActive || (isEditingMesh && (modal.IsActive || amount.IsActive || uvEditor.IsMoving));

        private bool UsesUvMouse => isEditingMesh && uvEditor.IsOn && !modal.IsActive && !amount.IsActive && !IsCutting;

        private void ShowUv(bool on)
        {
            if (on && !isEditingMesh)
                on = false;

            if (on == uvEditor.IsOn)
                return;

            FinishModal(false);
            uvEditor.Toggle(on);
            OnPropertyChanged(nameof(IsUvView));
            RequestRender();
        }

        private UvSheet? UvSheet(int width, int height)
        {
            if (!isEditingMesh || !uvEditor.IsOn || renderer.MeshEdit is not { } edit)
                return null;

            var materials = edit.Parameter.ShownMaterials;
            var image = materials.Count > 0 ? ModelLibrary.FindImage(materials[Math.Clamp(sidebar.MaterialIndex, 0, materials.Count - 1)].Image) : null;

            return uvEditor.Sheet(edit.Mesh, meshSelection, new Vector2(width, height), image);
        }

        private void StoreUvs(Vector2[][] uvs)
        {
            if (UnlockedMesh is not { } edit)
                return;

            SeparateHistory();

            var mesh = edit.Parameter.ShownMesh();

            meshSelection.Bind(mesh);
            meshSelection.Bind(edit.Parameter.StoreMesh(mesh.WithUvs(uvs)));
            Refresh();
            SeparateHistory();
        }

        private void MoveUvsTo(Vector2 target)
        {
            if (UnlockedMesh is not { } edit)
                return;

            var mesh = edit.Parameter.ShownMesh();

            meshSelection.Bind(mesh);

            if (UvEditor.MovedTo(mesh, meshSelection, target) is not { } uvs)
                return;

            meshSelection.Bind(edit.Parameter.StoreMesh(mesh.WithUvs(uvs)));
            Refresh();
        }

        private void KeepRedo()
        {
            if (amount.TakeFinished() is { } finished)
                SetRedo(finished);
        }

        private void SetRedo(AmountRedo? next)
        {
            if (ReferenceEquals(redo, next))
                return;

            redo?.Applied -= OnRedoApplied;
            redo = next;
            redo?.Applied += OnRedoApplied;

            sidebar.Redo = next;
        }

        private void OnRedoApplied() => Refresh();

        public void SeparateSidebarEdit() => SeparateHistory();

        private void WireSidebar()
        {
            sidebar.CenterMoved += pixels => MoveSelectionTo(WorldScale.ToWorldPosition(pixels.X, pixels.Y, pixels.Z));
            sidebar.CursorMoved += pixels => MoveCursor(WorldScale.ToWorldPosition(pixels.X, pixels.Y, pixels.Z));
            sidebar.RadiusChanged += pixels =>
            {
                proportionalRadius = WorldScale.ToWorld(pixels);
                RequestRender();
            };
            sidebar.MaterialAssigned += slot =>
            {
                var faces = meshSelection.Faces;

                Change(mesh => mesh.Assigned(faces, slot));
            };
            sidebar.MaterialChosen += ChooseMaterial;
            sidebar.WeightAssigned += AssignWeight;
            sidebar.WeightChosen += ChooseWeighted;
            sidebar.WeightsRebuilt += RebuildWeights;
            sidebar.BoneChosen += ChooseBone;
            sidebar.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is nameof(EditSidebar.BoneIndex) or nameof(EditSidebar.ShowsWeights))
                    RequestRender();
            };
            sidebar.KeyChosen += ChooseShapeKey;
            sidebar.UvMoved += MoveUvsTo;
            sidebar.Bone.Changed += SetBone;
            sidebar.Item.Changed += SetItem;
            uvEditor.Committed += StoreUvs;
        }

        private void AssignWeight(int bone, float weight)
        {
            if (UnlockedMesh is not { } edit)
                return;

            var vertices = meshSelection.Vertices;

            SeparateHistory();
            edit.Parameter.SetWeights(vertices, bone, weight);
            Refresh();
            SeparateHistory();
        }

        private void RebuildWeights()
        {
            if (UnlockedMesh is not { } edit)
                return;

            SeparateHistory();
            edit.Parameter.AutoWeights();
            Refresh();
            SeparateHistory();
        }

        private void ChooseWeighted(int bone)
        {
            if (!isEditingMesh || renderer.MeshEdit is not { } edit || edit.Parameter.ShownMesh().Weights is not { } weights || bone < 0 || bone >= weights.Length)
                return;

            var mesh = edit.Parameter.ShownMesh();
            var vertices = Enumerable.Range(0, mesh.Points.Length).Where(vertex => weights[bone][vertex] > WeightFloor);
            IEnumerable<int> parts = meshSelection.Part switch
            {
                MeshPart.Faces => Enumerable.Range(0, mesh.Faces.Length).Where(face => mesh.Faces[face].All(vertex => weights[bone][vertex] > WeightFloor)),
                MeshPart.Edges => Enumerable.Range(0, mesh.Edges.Length).Where(edge => weights[bone][mesh.Edges[edge].A] > WeightFloor && weights[bone][mesh.Edges[edge].B] > WeightFloor),
                _ => vertices,
            };

            meshSelection.Apply(parts, SelectOp.Add);
            RequestRender();
        }

        private void ChooseShapeKey(int key)
        {
            if (!isEditingMesh || renderer.MeshEdit is not { } edit || edit.Parameter.ActiveShapeKey == key)
                return;

            FinishModal(false);
            edit.Parameter.ActiveShapeKey = key;
            Refresh();
        }

        private void ChooseMaterial(int slot, bool add)
        {
            if (!isEditingMesh || renderer.MeshEdit is not { } edit)
                return;

            var mesh = edit.Mesh;
            var faces = mesh.FacesOf(slot);
            IEnumerable<int> parts = meshSelection.Part switch
            {
                MeshPart.Faces => faces,
                MeshPart.Edges => faces.SelectMany(face => mesh.FaceEdges[face]).Distinct(),
                _ => faces.SelectMany(face => mesh.Faces[face]).Distinct(),
            };

            meshSelection.Apply(parts, add ? SelectOp.Add : SelectOp.Subtract);
            RequestRender();
        }

        private void ShowSidebar()
        {
            Vector3? center = isEditingMesh && renderer.MeshEdit is { } edit && !meshSelection.IsEmpty
                ? WorldScale.ToPixelOffset(MeshPivot.Median(edit.Mesh, edit.ToWorld, meshSelection.Vertices))
                : null;
            float? reach = isEditingMesh && IsProportional ? WorldScale.ToPixels(proportionalRadius) : null;

            var shape = isEditingMesh ? renderer.MeshEdit?.Parameter : null;
            IReadOnlyList<string> materials = shape is null ? [] : [.. shape.ShownMaterials.Select(material => material.Name)];
            IReadOnlyList<string> keys = shape is { ShapeKeys.Count: > 0 } ? ["基準", .. shape.ShapeKeys.Select(key => key.Name)] : [];

            var uvAt = isEditingMesh && uvEditor.IsOn && renderer.MeshEdit is { } uvTarget ? UvEditor.Center(uvTarget.Mesh, meshSelection) : null;

            IReadOnlyList<string> bones = shape is null ? [] : [.. shape.Bones.Select(bone => bone.Name)];

            sidebar.Show(isEditingMesh, center, WorldScale.ToPixelOffset(cursor), reach, materials, keys, shape?.ActiveShapeKey ?? -1, isEditingMesh && uvEditor.IsOn, uvAt, bones, renderer.ChosenBone?.Index ?? -1);
            sidebar.ShowHidden(isEditingMesh ? HiddenText() : string.Empty);
            ShowItem();
            sidebar.ShowBone(isPosing, SelectedBone());
        }

        private void OpenMenu(MeshMenu menu)
        {
            if (isEditingMesh)
                MenuRequested?.Invoke(MeshMenus.Entries(menu));
        }
    }
}
