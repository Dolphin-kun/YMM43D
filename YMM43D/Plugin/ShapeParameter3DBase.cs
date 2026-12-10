using System.ComponentModel.DataAnnotations;
using System.Numerics;
using YMM43D.Commons;
using YMM43D.Controls.ItemPicker;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Controls;
using YukkuriMovieMaker.ItemEditor.CustomVisibilityAttributes;
using YukkuriMovieMaker.Player.Video;
using YukkuriMovieMaker.Plugin.Shape;
using YukkuriMovieMaker.Project;

namespace YMM43D.Plugin
{
    public abstract class ShapeParameter3DBase : ShapeParameterBase, ICameraSync
    {
        private const string Rotation = "3D回転";

        private readonly CameraSync cameraSync = new();

        protected ShapeParameter3DBase(SharedDataStore? sharedData) : base(sharedData)
        {
            cameraSync.Changed += () => OnPropertyChanged(nameof(CameraSyncAnimation));
        }

        [Display(GroupName = Rotation, Name = "中心X", Description = "回すときの中心を横にずらす量")]
        [AnimationSlider("F1", "px", -500, 500)]
        [ShowPropertyEditorWhen(nameof(IsPlaceable), true)]
        public Animation PivotX { get; } = new(0, -1000000, 1000000);

        [Display(GroupName = Rotation, Name = "中心Y", Description = "回すときの中心を縦にずらす量で、下が正です")]
        [AnimationSlider("F1", "px", -500, 500)]
        [ShowPropertyEditorWhen(nameof(IsPlaceable), true)]
        public Animation PivotY { get; } = new(0, -1000000, 1000000);

        [Display(GroupName = Rotation, Name = "中心Z", Description = "回すときの中心を奥行き方向にずらす量で、手前が正です")]
        [AnimationSlider("F1", "px", -500, 500)]
        [ShowPropertyEditorWhen(nameof(IsPlaceable), true)]
        public Animation PivotZ { get; } = new(0, -1000000, 1000000);

        public string ItemId { get; set => Set(ref field, value ?? string.Empty); } = Guid.NewGuid().ToString("N");

        [Display(GroupName = Rotation, Name = "親", Description = "ほかの 3D のアイテムを親にしてその移動と回転についていき、X・Y・Z は親からのずれになります")]
        [ItemPicker(ExcludesDescendants = true)]
        [ShowPropertyEditorWhen(nameof(IsPlaceable), true)]
        public string ParentId { get; set => Set(ref field, value ?? string.Empty, nameof(ParentId), nameof(HasParent)); } = string.Empty;

        public bool HasParent => ParentId.Length > 0;

        public virtual bool IsPlaceable => true;

        [Display(GroupName = Rotation, Name = "親の骨", Description = "親の 3D アイテムの骨の名前を入れるとその骨の動きに、空なら親全体についていきます")]
        [TextEditor(AcceptsReturn = false)]
        [ShowPropertyEditorWhen(nameof(HasParent), true)]
        public string ParentBone { get; set => Set(ref field, value ?? string.Empty); } = string.Empty;

        public Animation CameraSyncAnimation => cameraSync.Value;

        protected IEnumerable<IAnimatable> PivotAnimatables => [PivotX, PivotY, PivotZ];

        public void TouchCameraSync() => cameraSync.TouchCameraSync();

        public Vector3 GetPivot(in FrameContext itemTime)
            => WorldScale.ToWorldPosition(PivotX.GetFloat(itemTime), PivotY.GetFloat(itemTime), PivotZ.GetFloat(itemTime));

        public Matrix4x4 GetTurn(in FrameContext itemTime)
        {
            if (this is not ISceneRotation3D rotation)
                return Pivot3D.Around(Matrix4x4.Identity, GetPivot(itemTime));

            var turn = rotation.ToOrientation(rotation.RotationX.GetFloat(itemTime), rotation.RotationY.GetFloat(itemTime), rotation.RotationZ.GetFloat(itemTime));

            return Pivot3D.Around(turn, GetPivot(itemTime));
        }

        public Matrix4x4 GetTurn(in FrameContext itemTime, in Matrix4x4 orientation) => Pivot3D.Around(orientation, GetPivot(itemTime));

        protected abstract Shape3DSourceBase Create3DSource(IGraphicsDevicesAndContext devices);

        public sealed override IShapeSource CreateShapeSource(IGraphicsDevicesAndContext devices)
        {
            var source = Create3DSource(devices);
            Provider3DRegistry.Register(this, source, devices);
            source.Disposed = () => Provider3DRegistry.Unregister(this, source);
            return source;
        }
    }
}
