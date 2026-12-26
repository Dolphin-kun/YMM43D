using System.Numerics;
using System.Windows.Input;
using YMM43D.Commons;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.PreviewTool.Posing
{
    internal sealed class BoneModal
    {
        private readonly TypedNumber typed = new();
        private readonly AxisLock axis = new();
        private readonly TurnMeter meter = new();

        private PreviewBone? held;
        private EditScope scope;
        private BonePull? pull;
        private Vector2 start;
        private IReadOnlyList<BoneChange> changes = [];

        public bool IsActive => held is not null;

        public IVideoItem? Item => held?.Item;

        public TransformKind Kind { get; private set; }

        public TransformKind Requested { get; private set; }

        public Vector3 Pivot { get; private set; }

        public Vector2 PivotScreen => meter.Center;

        public Vector2 Mouse { get; private set; }

        public string Status { get; private set; } = string.Empty;

        private bool Twists => Kind is TransformKind.Rotate && held is { } bone && bone.Rig.Model.Rig.IsTwist(bone.Index);

        public void Begin(TransformKind kind, in PreviewBone bone, in EditScope edit, in Vector2 at, in ViewSnapshot view)
        {
            var axes = bone.Rig.AxesOf(bone.Index);

            held = bone;
            scope = edit;
            Kind = kind;
            pull = kind is TransformKind.Move ? BonePull.Of(bone.Rig, bone.Index) : null;
            Pivot = pull?.Grip ?? bone.Position;
            start = Mouse = at;
            changes = [];
            typed.Clear();
            axis.Begin(axes);
            meter.Begin(view.ToScreen(Pivot) ?? at, at);

            if (Twists)
                axis.Fix(Vector3.TransformNormal(Vector3.UnitZ, axes), "ひねりの軸");
        }

        public void Restart(in Vector2 at, in ViewSnapshot view)
        {
            if (held is { } bone)
                Begin(Requested, bone, scope, at, view);
        }

        public void Update(in Vector2 at, in ViewSnapshot view, in SnapGrid snap)
        {
            if (held is not { } bone)
                return;

            Mouse = at;
            changes = pull is null ? Turn(bone, view, snap) : Pull(pull, view, snap);
            bone.Host.Posing.Draft = BoneEdit.Drafted(bone.Rig, changes);
        }

        public ModalResult Press(Key key, ModifierKeys modifiers)
        {
            switch (key)
            {
                case Key.Escape:
                    return ModalResult.Cancelled;

                case Key.Enter:
                    return ModalResult.Confirmed;

                case Key.X or Key.Y or Key.Z:
                    if (!Twists)
                        axis.Press(key - Key.X, (modifiers & ModifierKeys.Shift) != 0);

                    return ModalResult.Handled;

                case Key.G or Key.R:
                    Requested = key is Key.R ? TransformKind.Rotate : TransformKind.Move;

                    return Requested == Kind ? ModalResult.Handled : ModalResult.Restart;

                default:
                    typed.Take(key);
                    return ModalResult.Handled;
            }
        }

        public void Finish(bool confirm)
        {
            if (held is not { } bone)
                return;

            bone.Host.Posing.Draft = null;

            if (confirm)
            {
                var edit = new BoneEdit(bone.Rig, scope);

                edit.Apply(changes);
                edit.Close();
            }

            held = null;
            pull = null;
            changes = [];
            Status = string.Empty;
        }

        public IEnumerable<(Vector3 Direction, int Axis)> Guides() => IsActive ? axis.Guides(Kind is TransformKind.Rotate) : [];

        private IReadOnlyList<BoneChange> Turn(in PreviewBone bone, in ViewSnapshot view, in SnapGrid snap)
        {
            meter.Follow(Mouse);

            var toward = -view.Forward;
            var direction = axis.IsOn ? axis.Direction : toward;
            var degrees = typed.HasValue ? typed.Value : snap.SnapTurn(0f, meter.Degrees(direction, toward));

            Status = $"回転　{degrees:F1}°{axis.Text(true)}{TypedText("°")}";

            return [BoneChange.Turning(bone.Index, bone.Rig.Turned(bone.Index, direction, float.DegreesToRadians(degrees)))];
        }

        private IReadOnlyList<BoneChange> Pull(BonePull pulled, in ViewSnapshot view, in SnapGrid snap)
        {
            var shift = typed.HasValue ? axis.Typed(typed.Value) : axis.Constrain(snap.SnapShift(Pivot, axis.Shift(view, start, Mouse, Pivot)));
            var pixels = WorldScale.ToPixelOffset(shift);

            Status = $"移動　X {pixels.X:F1}　Y {pixels.Y:F1}　Z {pixels.Z:F1} px{axis.Text(false)}{TypedText(" px")}";

            return pulled.By(shift);
        }

        private string TypedText(string unit) => typed.HasValue ? $"　入力 {typed.Text}{unit}" : string.Empty;
    }
}
