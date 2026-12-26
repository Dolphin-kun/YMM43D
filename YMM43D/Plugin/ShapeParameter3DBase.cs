using System.ComponentModel.DataAnnotations;
using System.Numerics;
using YMM43D.Commons;
using YMM43D.Controls.ParentPicker;
using YMM43D.Player;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Controls;
using YukkuriMovieMaker.Exo;
using YukkuriMovieMaker.ItemEditor.CustomVisibilityAttributes;
using YukkuriMovieMaker.Player.Video;
using YukkuriMovieMaker.Plugin.Shape;
using YukkuriMovieMaker.Project;
using YukkuriMovieMaker.UndoRedo;

namespace YMM43D.Plugin
{
    public abstract class ShapeParameter3DBase(SharedDataStore? sharedData) : ShapeParameterBase(sharedData), ICameraSync, IItemReference
    {
        private const string Rotation = "3D回転";
        private const string Parent = "親";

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

        public string ItemId { get; set => Set(ref field, value ?? string.Empty); } = ItemLookup.NewId();

        [Display(GroupName = Parent, Name = "")]
        [ParentPicker]
        [ShowPropertyEditorWhen(nameof(IsPlaceable), true)]
        public string ParentId { get; set => Set(ref field, value ?? string.Empty, nameof(ParentId), nameof(HasParent)); } = string.Empty;

        public bool HasParent => ParentId.Length > 0;

        public virtual bool IsPlaceable => true;

        public string ParentBone { get; set => Set(ref field, value ?? string.Empty); } = string.Empty;

        protected IEnumerable<IAnimatable> PivotAnimatables => Pivots;

        private Animation[] Pivots => [PivotX, PivotY, PivotZ];

        public virtual void Repoint(string from, string to)
        {
            if (ParentId == from)
                ParentId = to;
        }

        public void TouchCameraSync() => InvokeUndoRedoCommandCreatedEvent(new UndoRedoEventArgs(RedrawRequest.Instance));

        protected override IEnumerable<IAnimatable> GetAnimatables() => PivotAnimatables;

        public override IEnumerable<string> CreateMaskExoFilter(int keyFrameIndex, ExoOutputDescription desc, ShapeMaskExoOutputDescription shapeMaskDesc) => [];

        public override IEnumerable<string> CreateShapeItemExoFilter(int keyFrameIndex, ExoOutputDescription desc) => [];

        protected override void SaveSharedData(SharedDataStore store) => store.Save(new SharedPlacement(this));

        protected override void LoadSharedData(SharedDataStore store) => store.Load<SharedPlacement>()?.CopyTo(this);

        protected void CopyAnimationsFrom(ShapeParameter3DBase source)
        {
            foreach (var (mine, saved) in GetAnimatables().OfType<Animation>().Zip(source.GetAnimatables().OfType<Animation>()))
                mine.CopyFrom(saved);
        }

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

        private sealed class SharedPlacement(ShapeParameter3DBase source)
        {
            private readonly string itemId = source.ItemId;
            private readonly string parentId = source.ParentId;
            private readonly string parentBone = source.ParentBone;
            private readonly Animation[] pivot = [.. source.Pivots.Select(Copied)];

            public void CopyTo(ShapeParameter3DBase parameter)
            {
                parameter.ItemId = itemId;
                parameter.ParentId = parentId;
                parameter.ParentBone = parentBone;

                foreach (var (mine, saved) in parameter.Pivots.Zip(pivot))
                    mine.CopyFrom(saved);
            }

            private static Animation Copied(Animation source)
            {
                var copy = new Animation(source.DefaultValue, source.MinValue, source.MaxValue);

                copy.CopyFrom(source);

                return copy;
            }
        }
    }
}
