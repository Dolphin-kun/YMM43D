using System.Runtime.CompilerServices;
using YMM43D.Commons;
using YMM43D.Project.Shape;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.PreviewTool.ViewModels
{
    public partial class Preview3DViewModel
    {
        private readonly ConditionalWeakTable<Shape3DParameter, MeshSelection> selections = [];

        private GizmoMode baseMode = GizmoMode.Move;
        private bool isEditingMesh;
        private bool couldEditMesh;
        private bool slidesMesh;
        private MeshSelection meshSelection = new();
        private Shape3DParameter? hiddenOn;
        private long shownHidden = -1;
        private long meshRevision;

        public GizmoMode Mode
        {
            get;
            set
            {
                var changed = Set(
                    ref field,
                    value,
                    nameof(Mode));

                if (changed)
                    cutEdge = -1;
            }
        }

        private void ToggleTool(GizmoMode tool)
        {
            if (Mode == tool)
            {
                Mode = baseMode;
                return;
            }

            if (Mode is not (GizmoMode.LoopCut or GizmoMode.Inflate))
                baseMode = Mode;

            Mode = tool;
        }

        public bool IsEditingMesh
        {
            get => isEditingMesh;
            set => SetEditMode(value);
        }

        public bool CanEditMesh => EditableShape() is not null;

        public bool SlidesMesh
        {
            get => slidesMesh;
            set
            {
                if (slidesMesh == value)
                    return;

                slidesMesh = value && isEditingMesh;
                meshSlide.End();

                OnPropertyChanged(nameof(SlidesMesh));
                RequestRender();
            }
        }

        private string EditHint
        {
            get
            {
                if (!isEditingMesh)
                    return string.Empty;

                if (modal.IsActive)
                    return modal.Status;

                if (amount.IsActive)
                    return amount.Status;

                if (uvEditor.IsOn)
                    return uvEditor.Status;

                if (CuttingHint is { } cutting)
                    return cutting;

                var part = meshSelection.Part switch
                {
                    MeshPart.Edges => "辺",
                    MeshPart.Faces => "面",
                    _ => "頂点",
                };

                if (EditsBones)
                    return "編集モード：ボーンの付け根・先・線をドラッグして動かす";

                if (boxOnce)
                    return "編集モード：範囲選択";

                if (slidesMesh)
                    return "編集モード：スライド";

                if (Mode is GizmoMode.Select)
                {
                    var shape = selectShape switch
                    {
                        SelectShape.Lasso => "投げ縄",
                        SelectShape.Circle => "円",
                        _ => "四角",
                    };

                    return $"編集モード：{part}を選択（{shape}）";
                }

                return $"編集モード：{part}を選択";
            }
        }

        public bool EditsVertices
        {
            get => meshSelection.Part is MeshPart.Vertices;
            set => ChoosePart(value, MeshPart.Vertices);
        }

        public bool EditsEdges
        {
            get => meshSelection.Part is MeshPart.Edges;
            set => ChoosePart(value, MeshPart.Edges);
        }

        public bool EditsFaces
        {
            get => meshSelection.Part is MeshPart.Faces;
            set => ChoosePart(value, MeshPart.Faces);
        }

        private void ChoosePart(bool chosen, MeshPart wanted)
        {
            if (!chosen || meshSelection.Part == wanted)
                return;

            meshSelection.SetPart(wanted);
            meshRevision++;
            RequestRender();

            OnPropertyChanged(nameof(EditsVertices));
            OnPropertyChanged(nameof(EditsEdges));
            OnPropertyChanged(nameof(EditsFaces));

            RequestRender();
        }

        private Shape3DParameter? EditableShape()
            => selection.Count == 1
                && selection[0] is ShapeItem { ShapeParameter: Shape3DParameter found }
                ? found
                : null;

        private void SetEditMode(bool wanted)
        {
            if (wanted && EditableShape() is null)
                wanted = false;

            if (isEditingMesh == wanted)
                return;

            SetPosing(false);
            StopParenting();
            FinishModal(false);
            knife.End();
            bisectKind = null;
            bisectStart = null;
            SetRedo(null);

            isEditingMesh = wanted;
            meshRevision++;

            if (!wanted)
                ShowUv(false);

            meshDrag.End();
            meshSlide.End();
            cutEdge = -1;
            EndRegion();

            if (wanted && EditableShape() is { } shape)
            {
                meshSelection = selections.GetValue(shape, _ => new MeshSelection());
            }
            else
            {
                ReleaseHidden();
                slidesMesh = false;

                if (Mode is GizmoMode.LoopCut or GizmoMode.Inflate)
                    Mode = baseMode;
            }

            if (!wanted)
                EditsBones = false;

            OnPropertyChanged(nameof(IsEditingMesh));
            OnPropertyChanged(nameof(SlidesMesh));
            OnPropertyChanged(nameof(EditsVertices));
            OnPropertyChanged(nameof(EditsEdges));
            OnPropertyChanged(nameof(EditsFaces));
            RequestRender();
        }

        private MeshEditTarget? UnlockedMesh => isEditingMesh && renderer.MeshEdit is { Item.IsLocked: false } edit ? edit : null;

        private void ReleaseHidden()
        {
            if (hiddenOn is { } shape)
            {
                shape.PreviewHidden = null;
                shape.IsEditing = false;
            }

            hiddenOn = null;
            shownHidden = -1;
            WeightBridge.Detach(sidebar);
        }

        private void InvertMesh()
        {
            if (!isEditingMesh)
                return;

            meshSelection.Invert();

            RequestRender();
        }

        private void SelectAllMesh()
        {
            meshSelection.SelectAll();

            RequestRender();
        }

        private void HideMesh(bool others)
        {
            if (!isEditingMesh)
                return;

            meshSelection.Hide(others);

            RequestRender();
        }

        private void RevealMesh()
        {
            if (!isEditingMesh)
                return;

            meshSelection.Reveal();

            RequestRender();
        }

        public void SelectAll()
        {
            if (isEditingMesh)
            {
                SelectAllMesh();

                return;
            }

            if (!isPosing)
                Select(renderer.VisibleItems);
        }

        public void ClearSelection()
        {
            if (isEditingMesh)
            {
                meshSelection.Clear();
                RequestRender();

                return;
            }

            if (isPosing)
            {
                watchedHost?.Posing.Choose(string.Empty);

                return;
            }

            selection = [];
            selectedMarker = null;

            if (timeline?.SelectedItems is { Count: > 0 })
                timeline.SelectedItems = [];
        }
    }
}
