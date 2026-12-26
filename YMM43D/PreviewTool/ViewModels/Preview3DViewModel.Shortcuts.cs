using System.Windows.Input;
using YMM43D.Commons;
using YMM43D.Graphics.Meshes;
using YukkuriMovieMaker.Settings;

namespace YMM43D.PreviewTool.ViewModels
{
    public partial class Preview3DViewModel
    {
        private static readonly HashSet<PreviewAction> ViewActions =
        [
            PreviewAction.ViewFront,
            PreviewAction.ViewBack,
            PreviewAction.ViewRight,
            PreviewAction.ViewLeft,
            PreviewAction.ViewTop,
            PreviewAction.ViewBottom,
            PreviewAction.ToggleOrthographic,
            PreviewAction.ViewCamera,
            PreviewAction.DriveSceneCamera,
            PreviewAction.FocusSelected,
            PreviewAction.ViewAll,
            PreviewAction.LevelRoll,
        ];

        private Dictionary<PreviewAction, Action> Actions => field ??= new()
        {
            [PreviewAction.ViewFront] = () => ViewFrom(ViewDirection.Front),
            [PreviewAction.ViewBack] = () => ViewFrom(ViewDirection.Back),
            [PreviewAction.ViewRight] = () => ViewFrom(ViewDirection.Right),
            [PreviewAction.ViewLeft] = () => ViewFrom(ViewDirection.Left),
            [PreviewAction.ViewTop] = () => ViewFrom(ViewDirection.Top),
            [PreviewAction.ViewBottom] = () => ViewFrom(ViewDirection.Bottom),
            [PreviewAction.ToggleOrthographic] = () => IsOrthographic = !IsOrthographic,
            [PreviewAction.ViewCamera] = ResetToSceneCamera,
            [PreviewAction.DriveSceneCamera] = () => DrivesSceneCamera = !DrivesSceneCamera,
            [PreviewAction.FocusSelected] = FocusSelected,
            [PreviewAction.ViewAll] = ViewAll,
            [PreviewAction.LevelRoll] = LevelRoll,
            [PreviewAction.SelectAll] = SelectAll,
            [PreviewAction.ClearSelection] = ClearSelection,
            [PreviewAction.ToggleWireframe] = () => ShowsMesh = !ShowsMesh,
            [PreviewAction.ToggleGrid] = () => ShowsGrid = !ShowsGrid,
            [PreviewAction.ToggleSnap] = () => SnapsToGrid = !SnapsToGrid,
            [PreviewAction.ToggleLocalSpace] = () => UsesLocalSpace = !UsesLocalSpace,
            [PreviewAction.ModeSelect] = () => Mode = GizmoMode.Select,
            [PreviewAction.ModeLoopCut] = () => ToggleTool(GizmoMode.LoopCut),
            [PreviewAction.ModeInflate] = () => ToggleTool(GizmoMode.Inflate),
            [PreviewAction.ModeMove] = () => Mode = GizmoMode.Move,
            [PreviewAction.ModeRotate] = () => Mode = GizmoMode.Rotate,
            [PreviewAction.ModeScale] = () => Mode = GizmoMode.Scale,
            [PreviewAction.ToggleAutoKeyFrame] = () => InsertsKeyFrame = !InsertsKeyFrame,
            [PreviewAction.ToggleEditMode] = ToggleMode,
            [PreviewAction.TogglePoseMode] = () => IsPosing = !IsPosing,
            [PreviewAction.ResetBoneTurn] = () => ResetBoneTurnCommand.Execute(null),
            [PreviewAction.ResetBoneMove] = () => ResetBoneMoveCommand.Execute(null),
            [PreviewAction.ParentBone] = () => ParentBoneCommand.Execute(null),
            [PreviewAction.ChildBone] = () => ChildBoneCommand.Execute(null),
            [PreviewAction.ToggleAllBones] = () => ShowsAllBones = !ShowsAllBones,
            [PreviewAction.ChooseParent] = () => ChooseParentCommand.Execute(null),
            [PreviewAction.ClearParent] = () => ClearParentCommand.Execute(null),
            [PreviewAction.EditVertices] = () => EditsVertices = true,
            [PreviewAction.EditEdges] = () => EditsEdges = true,
            [PreviewAction.EditFaces] = () => EditsFaces = true,
            [PreviewAction.CutLoop] = CutLoop,
            [PreviewAction.Extrude] = () => RunMesh(MeshOperation.ExtrudeRegion),
            [PreviewAction.DeleteMenu] = () => OpenMenu(MeshMenu.Delete),
            [PreviewAction.MergeMenu] = () => OpenMenu(MeshMenu.Merge),
            [PreviewAction.ExtrudeMenu] = () => OpenMenu(MeshMenu.Extrude),
            [PreviewAction.VertexMenu] = () => OpenMenu(MeshMenu.Vertex),
            [PreviewAction.EdgeMenu] = () => OpenMenu(MeshMenu.Edge),
            [PreviewAction.FaceMenu] = () => OpenMenu(MeshMenu.Face),
            [PreviewAction.NormalMenu] = () => OpenMenu(MeshMenu.Normal),
            [PreviewAction.UvMenu] = () => OpenMenu(MeshMenu.Uv),
            [PreviewAction.ToggleUvView] = () => ShowUv(!uvEditor.IsOn),
            [PreviewAction.AddMenu] = () => OpenMenu(MeshMenu.Add),
            [PreviewAction.Fill] = () => RunMesh(MeshOperation.Fill),
            [PreviewAction.Knife] = () => RunMesh(MeshOperation.Knife),
            [PreviewAction.Duplicate] = () => RunMesh(MeshOperation.Duplicate),
            [PreviewAction.Separate] = () => RunMesh(MeshOperation.Separate),
            [PreviewAction.Connect] = () => RunMesh(MeshOperation.Connect),
            [PreviewAction.Triangulate] = () => RunMesh(MeshOperation.Triangulate),
            [PreviewAction.TrianglesToQuads] = () => RunMesh(MeshOperation.TrianglesToQuads),
            [PreviewAction.NormalsOutside] = () => RunMesh(MeshOperation.NormalsOutside),
            [PreviewAction.NormalsInside] = () => RunMesh(MeshOperation.NormalsInside),
            [PreviewAction.Join] = Join,
            [PreviewAction.Crease] = () => RunMesh(MeshOperation.Crease),
            [PreviewAction.ToggleSidebar] = () => IsSidebarOpen = !IsSidebarOpen,
            [PreviewAction.ToggleSlide] = () => SlidesMesh = !SlidesMesh,
            [PreviewAction.SelectLinked] = () => Reselect(mesh => mesh.LinkedTo(meshSelection.Vertices)),
            [PreviewAction.InvertSelection] = InvertMesh,
            [PreviewAction.GrowSelection] = () => Reselect(mesh => mesh.Grown(meshSelection.Vertices)),
            [PreviewAction.ShrinkSelection] = () => Reselect(mesh => mesh.Shrunk(meshSelection.Vertices)),
            [PreviewAction.TransformMove] = () => StartTransform(TransformKind.Move),
            [PreviewAction.TransformRotate] = () => StartTransform(TransformKind.Rotate),
            [PreviewAction.TransformScale] = () => StartTransform(TransformKind.Scale),
            [PreviewAction.Inset] = () => RunMesh(MeshOperation.Inset),
            [PreviewAction.Bevel] = () => RunMesh(MeshOperation.Bevel),
            [PreviewAction.BoxSelect] = StartBoxOnce,
            [PreviewAction.CycleSelectShape] = CycleSelectShape,
            [PreviewAction.ToggleXRay] = () => IsXRay = !IsXRay,
            [PreviewAction.HideSelected] = () => HideMesh(false),
            [PreviewAction.HideOthers] = () => HideMesh(true),
            [PreviewAction.RevealHidden] = RevealMesh,
            [PreviewAction.ToggleProportional] = () => IsProportional = !IsProportional,
            [PreviewAction.ToggleConnected] = () => ConnectsProportional = !ConnectsProportional,
            [PreviewAction.CycleFalloff] = CycleFalloff,
            [PreviewAction.CyclePivot] = CyclePivot,
            [PreviewAction.CursorToSelected] = CursorToSelected,
            [PreviewAction.CursorToOrigin] = CursorToOrigin,
            [PreviewAction.ResetMesh] = ResetMesh,
            [PreviewAction.AddKeyFrame] = () => AddKeyFrameCommand.Execute(null),
        };

        public bool HandleKey(Key key, ModifierKeys modifiers)
        {
            RequestRender();

            if (isEditingMesh && (modal.IsActive || amount.IsActive))
                return HandleModalKey(key, modifiers);

            if (boneModal.IsActive)
                return HandleBoneKey(key, modifiers);

            if (parentChoices is not null)
                return HandleParentKey(key, modifiers);

            if (isEditingMesh && IsCutting)
                return HandleCuttingKey(key, modifiers);

            if (UsesUvMouse && renderer.MeshEdit is { } uvTarget && uvEditor.Press(key, modifiers, uvTarget.Mesh, meshSelection))
                return true;

            if (regionStart is not null && key == Key.Escape)
            {
                EndRegion();
                return true;
            }

            return PreviewShortcuts.Find(key, modifiers, Context) is { } action
                ? Run(action)
                : TryHostKey(key, modifiers);
        }

        private bool Run(PreviewAction action)
        {
            if (!Actions.TryGetValue(action, out var work))
                return false;

            work();

            return true;
        }

        private void RunView(Key key, ModifierKeys modifiers)
        {
            if (PreviewShortcuts.Find(key, modifiers, Context) is { } action && ViewActions.Contains(action))
                Run(action);
        }

        private bool TryHostKey(Key key, ModifierKeys modifiers)
        {
            if (HostCommands.Matches(CommandType.Undo, key, modifiers))
                return TryUndoRedo(redo: false);

            if (HostCommands.Matches(CommandType.Redo, key, modifiers))
                return TryUndoRedo(redo: true);

            return false;
        }

        private bool TryUndoRedo(bool redo)
        {
            if (toolInfo?.UndoRedoManager is not { } manager)
                return false;

            if (redo ? manager.IsRedoable : manager.IsUndoable)
                _ = redo ? manager.RedoAsync() : manager.UndoAsync();

            return true;
        }
    }
}
