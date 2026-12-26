using YMM43D.Commons;
using YMM43D.Player;
using YMM43D.Project.Items;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.PreviewTool.ViewModels
{
    public partial class Preview3DViewModel
    {
        private const int DefaultItemLength = 300;

        private readonly FreeCameraController freeCamera = new();

        public void ResetToSceneCamera()
        {
            RequestRender();
            freeCamera.Reset();
            freeCamera.EnsureInitialized(ResolveCamera());
        }

        public void FocusSelected()
        {
            if (selection.Count > 0 && !FocusBone())
                Focus(selection);
        }

        public void ViewAll() => Focus(null);

        private void Focus(IReadOnlyCollection<IVideoItem>? items)
        {
            if (renderer.GetBounds(items) is not { } bounds)
                return;

            ApplyCameraMove(basis => freeCamera.Focus(bounds, basis));
        }

        public void LevelRoll() => ApplyCameraMove(basis => FreeCameraController.LevelRoll(basis));

        public void ViewFrom(string? name)
        {
            if (Enum.TryParse<ViewDirection>(name, out var direction))
                ViewFrom(direction);
        }

        internal void ViewFrom(ViewDirection direction)
        {
            var (yaw, pitch) = ViewDirections.GetAngles(direction);

            ApplyCameraMove(basis => freeCamera.ViewFrom(yaw, pitch, basis));
        }

        private void ApplyCameraMove(Func<CameraState, CameraMove> make)
        {
            if (timeline is null)
                return;

            var active = DrivesSceneCamera ? SceneCameraResolver.Find(timeline) : null;
            var basis = active is { } found ? found.Source.GetState(found.ItemTime) : freeCamera.State;

            freeCamera.EnsureInitialized(basis);

            if (active is { } aimed && aimed.Source.GetPivot(aimed.ItemTime) is { } pivot)
                freeCamera.AimAt(pivot, basis);

            var move = make(basis);
            if (move.IsZero)
                return;

            RequestRender();

            if (active is not { } target)
            {
                freeCamera.Apply(move);
                return;
            }

            target.Source.Move(move, target.ItemTime, GetEditScope(target.Item));
            refresher?.ForceRefresh(timeline);

            if (!freeCamera.IsDragging)
                SeparateHistory();
        }

        private EditScope GetEditScope(IItem item)
        {
            if (timeline is null)
                return EditScope.Whole;

            var time = FrameContext.ForItem(item, timeline.CurrentFrame, Math.Max(1, timeline.VideoInfo.FPS));

            return InsertsKeyFrame ? EditScope.AtFrame(time.Frame) : EditScope.InSegment(time);
        }

        private void EnsureSceneCamera()
        {
            if (timeline is null || SceneCameraResolver.Find(timeline) is not null)
                return;

            AddItem(() => new CameraItem());
        }

        public void AddItem(Func<BaseItem> create)
        {
            if (timeline is null)
                return;

            var frame = timeline.CurrentFrame;

            for (var layer = 0; layer <= timeline.MaxLayer + 1; layer++)
            {
                var item = create();

                item.Frame = frame;
                item.Length = DefaultItemLength;
                item.Layer = layer;

                if (timeline.TryAddItems([item], frame, layer, true))
                    return;
            }
        }
    }
}
