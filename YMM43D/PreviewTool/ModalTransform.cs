using System.Numerics;
using System.Windows.Input;
using YMM43D.Commons;
using YMM43D.Graphics.Meshes;
using YMM43D.Project.Shape;

namespace YMM43D.PreviewTool
{
    internal sealed class ModalTransform
    {
        private const float RadiusStep = 1.15f;

        private readonly TypedNumber typed = new();
        private readonly AxisLock axis = new();
        private readonly TurnMeter meter = new();

        private Shape3DParameter? parameter;
        private MeshTopology? original;
        private MeshTransformer? transformer;
        private MeshSnapper? snapper;
        private MeshSelection? selection;
        private Matrix4x4 toWorld;
        private Vector2 startMouse;
        private Vector2 mouse;
        private SnapTargets snapped;

        public bool IsActive => parameter is not null;

        public TransformKind Kind { get; private set; }

        public TransformKind Requested { get; private set; }

        public Vector3 Pivot => transformer?.Pivot ?? Vector3.Zero;

        public Vector2 PivotScreen => meter.Center;

        public Vector2 Mouse => mouse;

        public string Status { get; private set; } = string.Empty;

        public ProportionalEdit? Proportional => transformer?.Proportional;

        public bool Begin(
            TransformKind kind,
            in MeshEditTarget edit,
            MeshSelection chosen,
            PivotPoint pivot,
            in Vector3 cursor,
            ProportionalEdit? proportional,
            MeshSnapper? snaps,
            in Vector2 at,
            in ViewSnapshot view)
        {
            if (chosen.IsEmpty || edit.Item.IsLocked)
                return false;

            var mesh = edit.Parameter.EnsureMesh();

            chosen.Bind(mesh);

            if (chosen.IsEmpty)
                return false;

            parameter = edit.Parameter;
            original = mesh;
            selection = chosen;
            snapper = snaps;
            toWorld = edit.ToWorld;
            axis.Begin(Facing(edit.ToWorld));
            transformer = new MeshTransformer(mesh, edit.ToWorld, chosen, pivot, cursor, proportional);
            Kind = kind;
            startMouse = mouse = at;
            meter.Begin(view.ToScreen(transformer.Pivot) ?? at, at);
            snapped = SnapTargets.None;
            typed.Clear();

            return true;
        }

        public void Update(in Vector2 at, in ViewSnapshot view, in SnapSettings snap)
        {
            if (transformer is null || original is null || parameter is null)
                return;

            mouse = at;
            snapped = SnapTargets.None;

            var points = Kind switch
            {
                TransformKind.Rotate => Rotate(view, snap),
                TransformKind.Scale => Scale(snap),
                _ => Move(view, snap),
            };

            parameter.StorePoints(original.WithPoints(points));
        }

        public ModalResult Press(Key key, ModifierKeys modifiers)
        {
            if (!IsActive)
                return ModalResult.Ignored;

            switch (key)
            {
                case Key.Escape:
                    Cancel();
                    return ModalResult.Cancelled;

                case Key.Enter:
                    Confirm();
                    return ModalResult.Confirmed;

                case Key.X or Key.Y or Key.Z:
                    axis.Press(key - Key.X, (modifiers & ModifierKeys.Shift) != 0);
                    return ModalResult.Handled;

                case Key.G or Key.R or Key.S:
                    Requested = key switch
                    {
                        Key.R => TransformKind.Rotate,
                        Key.S => TransformKind.Scale,
                        _ => TransformKind.Move,
                    };

                    return Requested == Kind ? ModalResult.Handled : ModalResult.Restart;

                case Key.O:
                    return ModalResult.ToggleProportional;

                case Key.PageUp:
                    Widen(RadiusStep);
                    return ModalResult.Handled;

                case Key.PageDown:
                    Widen(1f / RadiusStep);
                    return ModalResult.Handled;

                default:
                    typed.Take(key);
                    return ModalResult.Handled;
            }
        }

        public void LockTo(in Vector3 direction) => axis.Fix(direction, "法線の向き");

        public void Widen(float ratio)
        {
            if (transformer?.Proportional is { } shaped)
                transformer.Proportional = shaped with { Radius = MathF.Max(shaped.Radius * ratio, ProportionalEdit.LeastRadius) };
        }

        public void SetProportional(ProportionalEdit? proportional)
        {
            transformer?.Proportional = proportional;
        }

        public void Confirm() => End();

        public void Cancel()
        {
            if (parameter is not null && original is not null)
                parameter.StorePoints(original);

            End();
        }

        public IEnumerable<(Vector3 Direction, int Axis)> Guides() => IsActive ? axis.Guides(Kind is TransformKind.Rotate) : [];

        private void End()
        {
            parameter = null;
            original = null;
            transformer = null;
            snapper = null;
            selection = null;
            typed.Clear();
            Status = string.Empty;
        }

        private Vector3[] Move(in ViewSnapshot view, in SnapSettings snap)
        {
            var shift = Shift(view, snap);
            var pixels = WorldScale.ToPixelOffset(shift);

            Status = $"移動　X {pixels.X:F1}　Y {pixels.Y:F1}　Z {pixels.Z:F1} px{axis.Text(false)}{TypedText(" px")}{SnapText()}{RadiusText()}";

            return transformer!.Translate(shift);
        }

        private Vector3 Shift(in ViewSnapshot view, in SnapSettings snap)
        {
            var pivot = transformer!.Pivot;

            if (typed.HasValue)
                return axis.Typed(typed.Value);

            var shift = axis.Shift(view, startMouse, mouse, pivot);

            if (snap.SnapsToElements && snapper?.Find(mouse, view, snap.Targets) is { } hit)
            {
                snapped = hit.Kind;

                return axis.Constrain(hit.Point - BaseFor(snap.Base, hit.Point));
            }

            return snap.SnapsToIncrement ? axis.Constrain(snap.Grid.SnapShift(pivot, shift)) : shift;
        }

        private Vector3 BaseFor(SnapBase wanted, in Vector3 target)
        {
            var pivot = transformer!.Pivot;

            if (selection is null || original is null)
                return pivot;

            switch (wanted)
            {
                case SnapBase.Active:
                    return MeshPivot.ActiveCenter(original, toWorld, selection) ?? pivot;

                case SnapBase.Closest:
                    var nearest = float.MaxValue;
                    var found = pivot;

                    foreach (var vertex in selection.Vertices)
                    {
                        var placed = Vector3.Transform(original.Points[vertex], toWorld);
                        var distance = Vector3.DistanceSquared(placed, target);

                        if (distance >= nearest)
                            continue;

                        nearest = distance;
                        found = placed;
                    }

                    return found;

                default:
                    return pivot;
            }
        }

        private Vector3[] Rotate(in ViewSnapshot view, in SnapSettings snap)
        {
            meter.Follow(mouse);

            var toward = -view.Forward;
            var direction = axis.IsOn ? axis.Direction : toward;
            var degrees = typed.HasValue ? typed.Value : meter.Degrees(direction, toward);

            if (!typed.HasValue && snap.SnapsToIncrement && snap.Grid.AngleStep > 0f)
                degrees = MathF.Round(degrees / snap.Grid.AngleStep) * snap.Grid.AngleStep;

            Status = $"回転　{degrees:F1}°{axis.Text(true)}{TypedText("°")}{RadiusText()}";

            return transformer!.Rotate(direction, float.DegreesToRadians(degrees));
        }

        private Vector3[] Scale(in SnapSettings snap)
        {
            var start = MathF.Max(Vector2.Distance(startMouse, PivotScreen), 1f);
            var ratio = typed.HasValue ? typed.Value : Vector2.Distance(mouse, PivotScreen) / start;

            if (!typed.HasValue && snap.SnapsToIncrement)
                ratio = MathF.Round(ratio * 10f) / 10f;

            Status = $"拡大　{ratio:F3} 倍{axis.Text(false)}{TypedText(" 倍")}{RadiusText()}";

            return transformer!.Scale(axis.Stretched(ratio), axis.Space);
        }

        private string TypedText(string unit) => typed.HasValue ? $"　入力 {typed.Text}{unit}" : string.Empty;

        private string SnapText() => snapped switch
        {
            SnapTargets.Vertex => "　頂点にスナップ",
            SnapTargets.Edge => "　辺にスナップ",
            SnapTargets.Face => "　面にスナップ",
            _ => string.Empty,
        };

        private string RadiusText()
            => transformer?.Proportional is { } shaped ? $"　影響範囲 {WorldScale.ToPixels(shaped.Radius):F0} px" : string.Empty;

        private static Matrix4x4 Facing(in Matrix4x4 toWorld)
        {
            var x = Direction(new Vector3(toWorld.M11, toWorld.M12, toWorld.M13), Vector3.UnitX);
            var y = Direction(new Vector3(toWorld.M21, toWorld.M22, toWorld.M23), Vector3.UnitY);
            var z = Direction(new Vector3(toWorld.M31, toWorld.M32, toWorld.M33), Vector3.UnitZ);

            return new Matrix4x4(
                x.X, x.Y, x.Z, 0f,
                y.X, y.Y, y.Z, 0f,
                z.X, z.Y, z.Z, 0f,
                0f, 0f, 0f, 1f);
        }

        private static Vector3 Direction(in Vector3 axis, in Vector3 fallback) => axis.LengthSquared() > 1e-12f ? Vector3.Normalize(axis) : fallback;
    }
}
