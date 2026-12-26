using Vortice.Mathematics;
using YMM43D.Commons;
using YMM43D.PreviewTool.Views;

namespace YMM43D.PreviewTool.ViewModels
{
    public partial class Preview3DViewModel
    {
        private static readonly Color4 HintColor = new(1f, 0.718f, 0.302f, 1f);
        private static readonly Color4 BoneColor = new(1f, 0.835f, 0.31f, 1f);

        private bool barPressed;
        private ModeBarAction? barHover;
        private SidebarPage? tabHover;

        private List<PreviewLabel> Labels()
        {
            var labels = new List<PreviewLabel>();

            if ((parentChoices is not null ? ParentHint : isPosing ? PoseHint : EditHint) is { Length: > 0 } hint)
                labels.Add(new PreviewLabel(hint, HintColor));

            if (SelectedBoneName is { Length: > 0 } bone)
                labels.Add(new PreviewLabel(bone, BoneColor));

            if (FadingStatus() is { } status)
                labels.Add(status);

            return labels;
        }

        private static readonly Color4 StatusColor = new(0.85f, 0.85f, 0.85f, 1f);

        private const long StatusHoldMs = 1200;
        private const long StatusFadeMs = 600;

        private string shownStatus = string.Empty;
        private long? statusClearedAt;

        private PreviewLabel? FadingStatus()
        {
            var status = StatusLine;
            var now = Environment.TickCount64;

            if (status.Length > 0)
            {
                shownStatus = status;
                statusClearedAt = null;

                return new PreviewLabel(status, StatusColor, true);
            }

            if (shownStatus.Length == 0)
                return null;

            statusClearedAt ??= now;

            var waited = now - statusClearedAt.Value;
            var alpha = waited < StatusHoldMs ? 1f : 1f - (float)(waited - StatusHoldMs) / StatusFadeMs;

            if (alpha <= 0f)
            {
                shownStatus = string.Empty;
                statusClearedAt = null;

                return null;
            }

            RequestRender();

            return new PreviewLabel(shownStatus, new Color4(StatusColor.R, StatusColor.G, StatusColor.B, alpha), true);
        }

        private string StatusLine
        {
            get
            {
                var parts = new List<string>();

                if (isEditingMesh && pivot is not PivotPoint.Median)
                {
                    parts.Add(pivot switch
                    {
                        PivotPoint.Bounds => "回転の中心：選んだ範囲の中心",
                        PivotPoint.Cursor => "回転の中心：3Dカーソル",
                        PivotPoint.Individual => "回転の中心：それぞれのまとまりの中心",
                        _ => "回転の中心：最後に選んだところ",
                    });
                }

                if (isEditingMesh && IsProportional)
                    parts.Add($"プロポーショナル：{FalloffName}/{WorldScale.ToPixels(proportionalRadius):0}px{(ConnectsProportional ? "/接続部分のみ" : string.Empty)}");

                if (SnapsToGrid)
                    parts.Add($"スナップ：{(isEditingMesh ? string.Join("/", SnapNames()) : $"{snapStep:0}px")}");

                return string.Join("　　", parts);
            }
        }

        private IEnumerable<string> SnapNames()
        {
            if ((snapTargets & SnapTargets.Increment) != 0)
                yield return $"{snapStep:0}px";

            if ((snapTargets & SnapTargets.Vertex) != 0)
                yield return "頂点";

            if ((snapTargets & SnapTargets.Edge) != 0)
                yield return "辺";

            if ((snapTargets & SnapTargets.Face) != 0)
                yield return "面";
        }

        private string FalloffName => falloff switch
        {
            ProportionalFalloff.Sphere => "球",
            ProportionalFalloff.Root => "ルート",
            ProportionalFalloff.InverseSquare => "逆二乗",
            ProportionalFalloff.Sharp => "シャープ",
            ProportionalFalloff.Linear => "直線",
            ProportionalFalloff.Constant => "一定",
            ProportionalFalloff.Random => "ランダム",
            _ => "なめらか",
        };

        private ModeBarState BarState() => new(Mode, Context, CanEditMesh, CanPose, ShowsAllBones, meshSelection.Part, barHover);

        private bool UsesModeBar(D3D11Host.MouseEventKind kind)
        {
            var layout = ModeBar.Layout(BarState());
            var hover = layout.Hit(lastMouse)?.Action;

            if (kind is D3D11Host.MouseEventKind.Move && hover != barHover)
            {
                barHover = hover;
                RequestRender();
            }

            if (barPressed)
            {
                if (kind is D3D11Host.MouseEventKind.Up)
                    barPressed = false;

                return kind is D3D11Host.MouseEventKind.Move or D3D11Host.MouseEventKind.Up;
            }

            if (kind is not D3D11Host.MouseEventKind.Down || !layout.Covers(lastMouse))
                return false;

            barPressed = true;

            if (layout.Hit(lastMouse) is { IsEnabled: true } button)
                Press(button.Action);

            return true;
        }

        private void Press(ModeBarAction action)
        {
            StopParenting();

            switch (action)
            {
                case ModeBarAction.Select:
                    Mode = GizmoMode.Select;
                    break;
                case ModeBarAction.Move:
                    Mode = GizmoMode.Move;
                    break;
                case ModeBarAction.Rotate:
                    Mode = GizmoMode.Rotate;
                    break;
                case ModeBarAction.Scale:
                    Mode = GizmoMode.Scale;
                    break;
                case ModeBarAction.Edit:
                    IsEditingMesh = !isEditingMesh;
                    break;
                case ModeBarAction.Pose:
                    IsPosing = !isPosing;
                    break;
                case ModeBarAction.AllBones:
                    ShowsAllBones = !ShowsAllBones;
                    break;
                case ModeBarAction.Vertices:
                    EditsVertices = true;
                    break;
                case ModeBarAction.Edges:
                    EditsEdges = true;
                    break;
                case ModeBarAction.Faces:
                    EditsFaces = true;
                    break;
                case ModeBarAction.LoopCut:
                    ToggleTool(GizmoMode.LoopCut);
                    break;
                case ModeBarAction.Inflate:
                    ToggleTool(GizmoMode.Inflate);
                    break;
            }
        }

        private SidebarTabsState TabsState() => new(sidebar.Pages, IsSidebarOpen ? sidebar.Page : null, tabHover);

        private bool UsesSidebarTabs(D3D11Host.MouseEventKind kind)
        {
            var hover = SidebarTabs.Layout(TabsState(), renderer.View.Width).FirstOrDefault(tab => tab.Contains(lastMouse))?.Page;

            if (kind is D3D11Host.MouseEventKind.Move && hover != tabHover)
            {
                tabHover = hover;
                RequestRender();
            }

            if (kind is not D3D11Host.MouseEventKind.Down || hover is not { } page)
                return false;

            var closes = IsSidebarOpen && page == sidebar.Page;

            sidebar.Choose(page);
            IsSidebarOpen = !closes;

            return true;
        }
    }
}
