using System.ComponentModel;
using System.Numerics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Vortice.Direct3D11;
using YMM43D.Commons;
using YMM43D.Graphics.Meshes;
using YMM43D.Player;
using YMM43D.PreviewTool.Posing;
using YMM43D.PreviewTool.Views;
using YMM43D.Project.Items;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.ItemEditor;
using YukkuriMovieMaker.Plugin;
using YukkuriMovieMaker.Project;
using YukkuriMovieMaker.Project.Items;
using YukkuriMovieMaker.Settings;

namespace YMM43D.PreviewTool.ViewModels
{
    public partial class Preview3DViewModel : Bindable, ITimelineToolViewModel, IDisposable
    {
        private const long SettleMs = 500;
        private const long SettleIntervalMs = 33;
        private const long IdleIntervalMs = 1000;

        private readonly DisposeCollector disposer = new();
        private readonly Preview3DRenderer renderer = new();
        private readonly PreviewSceneBuilder sceneBuilder;
        private readonly List<ActionCommand> commands = [];

        private TimelineRefresher? refresher;
        private Timeline? timeline;
        private TimelineToolInfo? toolInfo;
        private D3D11Host? d3dHost;
        private Scene? scene;
        private TimelineSourceAndDevices? sourceAndDevices;
        private IReadOnlyList<IVideoItem> selection = [];
        private IItem? selectedMarker;
        private bool hadSelectedItem;
        private (Timeline?, bool, IVideoItem?, int, bool?, PreviewContext, long, long, int?, bool) commandState;
        private bool isDisposed;
        private bool renderRequested = true;
        private long settleUntil;
        private long lastRenderAt;
        private long lastRevision = -1;
        private Size lastHostSize;

        public D3D11Host? D3DHost
        {
            get => d3dHost;
            private set => Set(ref d3dHost, value);
        }

        public PreviewKeyText Keys { get; } = new();

        public bool CanAddItem => timeline is not null;

        public bool HasSelectedItem => timeline?.SelectedItems is { IsEmpty: false };

        public ICommand ResetToSceneCameraCommand { get; }
        public ICommand AddCameraCommand { get; }
        public ICommand AddLightCommand { get; }
        public ICommand AddEnvironmentCommand { get; }
        public ICommand FocusSelectedCommand { get; }
        public ICommand ViewAllCommand { get; }
        public ICommand LevelRollCommand { get; }
        public ICommand ViewFromCommand { get; }
        public ICommand SelectAllCommand { get; }
        public ICommand ClearSelectionCommand { get; }
        public ICommand AddKeyFrameCommand { get; }
        public ICommand ResetMeshCommand { get; }
        public ICommand MeshCommand { get; }
        public MeshMenuItems MeshMenus { get; }
        public ICommand JoinCommand { get; }
        public ICommand MirrorCommand { get; }
        public ICommand SelectLinkedCommand { get; }
        public ICommand InvertSelectionCommand { get; }
        public ICommand GrowSelectionCommand { get; }
        public ICommand ShrinkSelectionCommand { get; }
        public ICommand BoxSelectCommand { get; }
        public ICommand HideCommand { get; }
        public ICommand HideOthersCommand { get; }
        public ICommand RevealCommand { get; }
        public ICommand CursorToSelectedCommand { get; }
        public ICommand CursorToOriginCommand { get; }
        public ICommand SelectionToCursorCommand { get; }
        public ICommand ExportObjCommand { get; }
        public ICommand ExportGlbCommand { get; }

        public Preview3DViewModel()
        {
            disposer.Collect(renderer);
            sceneBuilder = new PreviewSceneBuilder(renderer.DefaultProvider);
            PropertyChanged += (_, _) => RequestRender();
            UpdateChecker.Instance.EnsureChecked();

            ResetToSceneCameraCommand = Command(Always, ResetToSceneCamera);
            AddCameraCommand = Command(() => CanAddItem, () => AddItem(() => new CameraItem()));
            AddLightCommand = Command(() => CanAddItem, () => AddItem(() => new LightItem()));
            AddEnvironmentCommand = Command(() => CanAddItem, () => AddItem(() => new EnvironmentItem()));
            MeshCommand = Command(CanRunMesh, RunMesh);
            MeshMenus = new MeshMenuItems(MeshCommand);
            WireSidebar();
            TogglePoseCommand = Command(() => CanPose, () => IsPosing = !isPosing);
            ResetBoneTurnCommand = Command(() => SelectedBone() is not null, () => ResetBone(bone => BoneChange.Turning(bone, Matrix4x4.Identity)));
            ResetBoneMoveCommand = Command(() => SelectedBone() is not null, () => ResetBone(bone => BoneChange.Moving(bone, Vector3.Zero)));
            ResetBonesCommand = Command(() => isPosing, ResetBones);
            ParentBoneCommand = Command(() => SelectedBone() is { } bone && ParentOf(bone.Index) >= 0, () => StepBone(SelectedBone() is { } bone ? ParentOf(bone.Index) : -1));
            ChildBoneCommand = Command(() => SelectedBone() is { } bone && ChildOf(bone) >= 0, () => StepBone(SelectedBone() is { } bone ? ChildOf(bone) : -1));
            ToggleAllBonesCommand = Command(() => isPosing, () => ShowsAllBones = !ShowsAllBones);
            ChooseParentCommand = Command(() => Context is PreviewContext.Object && Joinable().Length > 0, StartParenting);
            ClearParentCommand = Command(() => Context is PreviewContext.Object && HasParented, ClearParents);
            MoveToParentCommand = Command(() => Context is PreviewContext.Object && HasParented, MoveToParents);
            JoinCommand = Command(() => Context is PreviewContext.Object && selection.Count > 1, Join);
            MirrorCommand = Command(Always, MirrorMesh);
            SelectLinkedCommand = Command(HasMeshSelection, () => Reselect(mesh => mesh.LinkedTo(meshSelection.Vertices)));
            InvertSelectionCommand = Command(Always, InvertMesh);
            GrowSelectionCommand = Command(HasMeshSelection, () => Reselect(mesh => mesh.Grown(meshSelection.Vertices)));
            ShrinkSelectionCommand = Command(HasMeshSelection, () => Reselect(mesh => mesh.Shrunk(meshSelection.Vertices)));
            BoxSelectCommand = Command(Always, StartBoxOnce);
            HideCommand = Command(HasMeshSelection, () => HideMesh(false));
            HideOthersCommand = Command(HasMeshSelection, () => HideMesh(true));
            RevealCommand = Command(() => meshSelection.HasHidden, RevealMesh);
            CursorToSelectedCommand = Command(HasMeshSelection, CursorToSelected);
            CursorToOriginCommand = Command(Always, CursorToOrigin);
            SelectionToCursorCommand = Command(HasMeshSelection, SelectionToCursor);
            ResetMeshCommand = Command(() => EditableShape() is { HasMesh: true }, ResetMesh);
            FocusSelectedCommand = Command(() => selection.Count > 0, FocusSelected);
            ViewAllCommand = Command(Always, ViewAll);
            LevelRollCommand = Command(Always, LevelRoll);
            ViewFromCommand = new ActionCommand(_ => true, p => ViewFrom(p as string));
            SelectAllCommand = Command(Always, SelectAll);
            ClearSelectionCommand = Command(Always, ClearSelection);
            ExportObjCommand = Command(CanExport, () => ExportShape(false));
            ExportGlbCommand = Command(CanExport, () => ExportShape(true));
            AddKeyFrameCommand = Command(() => HasSelectedItem, () => HostCommands.Execute(CommandType.AddKeyFrameAtCurrentFrame, d3dHost));
        }

        private ActionCommand Command(Func<bool> canRun, Action run) => Command(_ => canRun(), _ => run());

        private ActionCommand Command(Func<object?, bool> canRun, Action<object?> run)
        {
            var command = new ActionCommand(canRun, run);

            commands.Add(command);

            return command;
        }

        private void RefreshCommands()
        {
            var state = (timeline, HasSelectedItem, selection.Count > 0 ? selection[0] : null, selection.Count, EditableShape()?.HasMesh, Context, meshSelection.Revision, meshSelection.HiddenRevision, SelectedBone()?.Index, HasParented);

            if (state == commandState)
                return;

            commandState = state;

            foreach (var command in commands)
                command.RaiseCanExecuteChanged();
        }

        public void SetTimelineToolInfo(TimelineToolInfo info)
        {
            disposer.RemoveAndDisposeAction(this);
            disposer.RemoveAndDisposeAction(timeline);
            disposer.RemoveAndDisposeAction(toolInfo?.UndoRedoManager);
            disposer.RemoveAndDisposeAction(d3dHost);
            disposer.RemoveAndDispose(ref d3dHost);
            disposer.RemoveAndDispose(ref sourceAndDevices);
            D3DHost = null;
            ReleaseHidden();
            SetPosing(false);
            StopParenting();

            toolInfo = info;
            timeline = info.Timeline;
            renderer.ResetItemCaches();
            sceneBuilder.Clear();
            OnPropertyChanged(nameof(CanAddItem));
            RefreshCommands();

            if (timeline is null)
                return;

            scene = info.Scenes?.AllScenes.FirstOrDefault(s => s.Timeline == timeline);
            refresher = TimelineRefresher.For(timeline);
            UpdateSourceDescription();

            if (scene is not null)
            {
                try
                {
                    sourceAndDevices = disposer.CollectEx(new TimelineSourceAndDevices(scene));
                }
                catch (Exception error)
                {
                    FaultLog.Once("プレビューの元の画像を用意できませんでした。", error);
                    sourceAndDevices = null;
                }
            }

            timeline.PropertyChanged += OnTimelinePropertyChanged;
            timeline.UndoRedoCommandCreated += OnTimelineEdited;
            disposer.CollectAction(timeline, () =>
            {
                timeline.PropertyChanged -= OnTimelinePropertyChanged;
                timeline.UndoRedoCommandCreated -= OnTimelineEdited;
            });

            if (info.UndoRedoManager is { } manager)
            {
                manager.Undoed += OnHistoryApplied;
                manager.Redoed += OnHistoryApplied;
                disposer.CollectAction(manager, () =>
                {
                    manager.Undoed -= OnHistoryApplied;
                    manager.Redoed -= OnHistoryApplied;
                });
            }

            var host = new D3D11Host();
            D3DHost = host;
            disposer.Collect(host);

            host.Preparing += OnPreparing;
            host.Render += OnRender;
            host.MouseAction += OnMouseAction;
            host.IsVisibleChanged += OnHostVisibleChanged;
            host.KeyHandler = HandleKey;
            disposer.CollectAction(host, () =>
            {
                host.Preparing -= OnPreparing;
                host.Render -= OnRender;
                host.MouseAction -= OnMouseAction;
                host.IsVisibleChanged -= OnHostVisibleChanged;
                host.KeyHandler = null;
                ParentBridge.Detach(StartParentingFromEditor);
            });

            CompositionTarget.Rendering += OnCompositionRendering;
            disposer.CollectAction(this, () => CompositionTarget.Rendering -= OnCompositionRendering);

            RequestRender();
        }

        private CameraState ResolveCamera() => timeline is null ? CameraState.Default : SceneCameraResolver.Resolve(timeline);

        private void OnTimelinePropertyChanged(object? sender, PropertyChangedEventArgs e) => RequestRender();

        private void OnTimelineEdited(object? sender, EventArgs e) => RequestRender();

        private void OnHistoryApplied(object? sender, EventArgs e) => RequestRender();

        private void RequestRender()
        {
            renderRequested = true;
            settleUntil = Environment.TickCount64 + SettleMs;
        }

        private bool ShouldRender(D3D11Host host)
        {
            var revision = SceneRevision.Current;

            if (revision != lastRevision)
            {
                lastRevision = revision;
                RequestRender();
            }

            var size = new Size(host.ActualWidth, host.ActualHeight);

            if (size != lastHostSize)
            {
                lastHostSize = size;
                RequestRender();
            }

            if (renderRequested)
                return true;

            var now = Environment.TickCount64;
            var interval = now < settleUntil ? SettleIntervalMs : IdleIntervalMs;

            return now - lastRenderAt >= interval;
        }

        private void OnCompositionRendering(object? sender, EventArgs e)
        {
            if (d3dHost is not null && HoldsMouse)
                d3dHost.PollMouse();

            if (d3dHost is null || timeline is null || d3dHost.IsDrawing || !ShouldRender(d3dHost))
                return;

            renderRequested = false;
            lastRenderAt = Environment.TickCount64;

            using (SceneRevision.Mute())
            {
                if (DrivesSceneCamera && SceneCameraResolver.Find(timeline) is not null)
                    freeCamera.Invalidate();

                refresher?.RefreshIfCameraChanged(timeline);

                SyncSelectionState();
                UpdateSourceDescription();
                UpdatePreviewItems();
                d3dHost.RenderFrameInBackground();
            }
        }

        private void OnPreparing(ID3D11Device device)
        {
            renderer.ClearFrame();

            var prepared = CreatePreviewScene(device);

            if (prepared is not null)
                renderer.Prepare(prepared);

            if (d3dHost is not { RenderTargetView: not null, DepthStencilView: not null } host || prepared is null)
                return;

            var width = (int)host.ActualWidth;
            var height = (int)host.ActualHeight;

            if (width <= 0 || height <= 0)
                return;

            renderer.Compose(width, height, host.PixelScale, prepared);

            host.UvSheet = UvSheet(width, height);

            host.Labels = Labels();
            host.Bar = BarState();

            RefreshCommands();
            ShowSidebar();
            host.Tabs = TabsState();

            if (redo is { IsCurrent: false })
                SetRedo(null);
        }

        private void OnRender(ID3D11Device device, ID3D11DeviceContext context, bool resolvesPick)
        {
            if (d3dHost?.RenderTargetView is not { } renderTarget || d3dHost.DepthStencilView is not { } depthStencil)
                return;

            renderer.Draw(device, context, renderTarget, depthStencil, d3dHost.DepthView, resolvesPick);
        }

        private PreviewScene? CreatePreviewScene(ID3D11Device device)
        {
            if (timeline is null || sourceAndDevices is null)
                return null;

            SyncMeshEdit();

            var time = TimelineRefresher.GetTime(timeline);
            var camera = ResolveCamera();
            freeCamera.EnsureInitialized(camera);

            return new PreviewScene
            {
                ViewPose = freeCamera.GetPose(),
                SceneCamera = camera,
                Lighting = SceneLightingResolver.Resolve(timeline),
                Time = time,
                Environment = new PreviewEnvironment(device, sourceAndDevices.Devices, scene, sceneBuilder.SourceDescription),
                Items = sceneBuilder.Items,
                Selection = selection,
                Markers = SceneMarkerResolver.Resolve(timeline),
                SelectedMarker = selectedMarker,
                IsPosing = isPosing,
                ShowsAllBones = ShowsAllBones,
                ParentChoices = parentChoices,
                HoveredParent = hoveredParent,
                ParentLinks = ParentLinks(timeline, time),
                ShowsGrid = ShowsGrid,
                ShowsMesh = ShowsMesh,
                IsOrthographic = IsOrthographic,
                ViewDistance = freeCamera.PivotDistance,
                Space = UsesLocalSpace ? GizmoSpace.Local : GizmoSpace.World,
                IsEditingMesh = isEditingMesh,
                MeshSelection = meshSelection,
                XRay = IsXRay,
                Pivot = pivot,
                Cursor = cursor,
                Overlay = isEditingMesh ? BuildOverlay() : BuildPoseOverlay(),
                MeshRevision = meshRevision,
                WeightBone = isEditingMesh && sidebar.ShowsWeights ? sidebar.BoneIndex : -1,
                CutEdge = isEditingMesh && Mode is GizmoMode.LoopCut ? cutEdge : -1,
                ShowsInflateHandle = isEditingMesh && Mode is GizmoMode.Inflate,
                Mode = Mode,
                ActiveHandle = meshDrag.IsDragging
                    ? meshDrag.Handle
                    : boneDrag.IsDragging ? boneDrag.Handle : itemDrag.Handle,
            };
        }

        private void SeparateHistory() => toolInfo?.UndoRedoManager?.Record();

        private void SyncMeshEdit()
        {
            if (!isEditingMesh || EditableShape() is not { } shape)
                return;

            shape.IsEditing = true;
            WeightBridge.Attach(sidebar, shape);
            meshSelection.Bind(shape.ShownMesh());

            if (ReferenceEquals(shape, hiddenOn) && shownHidden == meshSelection.HiddenRevision)
                return;

            if (hiddenOn is { } before && !ReferenceEquals(before, shape))
            {
                before.PreviewHidden = null;
                before.IsEditing = false;
            }

            hiddenOn = shape;
            shownHidden = meshSelection.HiddenRevision;
            shape.PreviewHidden = meshSelection.HiddenFaces.Count > 0 ? new HashSet<int>(meshSelection.HiddenFaces) : null;
        }

        private void Select(IReadOnlyList<IItem> items)
        {
            if (timeline is null)
                return;

            timeline.SelectedItems = [.. items];
            SyncSelectionState();
        }

        private void SyncSelectionState()
        {
            selectedMarker = timeline?.SelectedItems?.FirstOrDefault(item => item is ISceneMarkerSource);
            selection = timeline?.SelectedItems is { } items ? [.. items.OfType<IVideoItem>()] : [];

            if (isEditingMesh && EditableShape() is null)
                SetEditMode(false);

            SyncPosing();

            if (parentChoices is not null && !joining.SequenceEqual(Joinable()))
                StopParenting();

            var canEdit = CanEditMesh;

            if (canEdit != couldEditMesh)
            {
                couldEditMesh = canEdit;
                OnPropertyChanged(nameof(CanEditMesh));
            }

            var has = HasSelectedItem;

            if (has == hadSelectedItem)
                return;

            hadSelectedItem = has;
            OnPropertyChanged(nameof(HasSelectedItem));
        }

        private void UpdateSourceDescription()
        {
            if (timeline is not null && toolInfo is not null)
                sceneBuilder.UpdateSource(timeline, toolInfo);
        }

        private void UpdatePreviewItems()
        {
            if (timeline is null)
                return;

            sceneBuilder.UpdateItems(timeline, sourceAndDevices?.Devices);
        }

        public void Dispose()
        {
            if (isDisposed)
                return;

            isDisposed = true;
            ReleaseHidden();
            SetPosing(false);
            WatchPosing(null);
            disposer.RemoveAndDisposeAction(d3dHost);
            disposer.RemoveAndDispose(ref d3dHost);
            disposer.Dispose();
            timeline = null;
            toolInfo = null;
            sourceAndDevices = null;
            sceneBuilder.Clear();

            GC.SuppressFinalize(this);
        }
    }
}