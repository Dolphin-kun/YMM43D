using System.ComponentModel.DataAnnotations;
using System.Numerics;
using System.Windows.Media;
using YMM43D.Commons;
using YMM43D.Plugin;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Controls;
using YukkuriMovieMaker.Json;
using YukkuriMovieMaker.Project;

namespace Backlight3D
{
    public sealed class Backlight3DParameter(SharedDataStore? store) : ShapeParameter3DBase(store), ISceneRotation3D
    {
        public const int LeastSlices = 8;
        public const int MostSlices = 192;

        private const string Air = "";
        private const string Rotation = "3D回転";

        [Display(GroupName = Air, Name = "濃さ", Description = "空気の埃っぽさ")]
        [AnimationSlider("F0", "%", 0, 200)]
        public Animation Density { get; } = new(60, 0, 10000);

        [Display(GroupName = Air, Name = "色", Description = "光の色に掛け合わせる色")]
        [ColorPicker]
        public Color Tint { get; set => Set(ref field, value); } = Colors.White;

        [Display(GroupName = Air, Name = "幅", Description = "空気がある範囲の横の長さ")]
        [AnimationSlider("F0", "px", 100, 4000)]
        public Animation Width { get; } = new(1600, 1, 1000000);

        [Display(GroupName = Air, Name = "高さ", Description = "空気がある範囲の縦の長さ")]
        [AnimationSlider("F0", "px", 100, 4000)]
        public Animation Height { get; } = new(1200, 1, 1000000);

        [Display(GroupName = Air, Name = "奥行き", Description = "空気がある範囲の奥行き")]
        [AnimationSlider("F0", "px", 100, 4000)]
        public Animation Depth { get; } = new(1600, 1, 1000000);

        [Display(GroupName = Air, Name = "ふちのぼかし", Description = "範囲のふちをなだらかに薄くします")]
        [AnimationSlider("F0", "%", 0, 100)]
        public Animation EdgeBlur { get; } = new(40, 0, 100);

        [Display(GroupName = Air, Name = "指向性", Description = "光源の方を向いたときだけ強く光らせる割合")]
        [AnimationSlider("F0", "%", 0, 100)]
        public Animation Forward { get; } = new(70, 0, 100);

        [Display(GroupName = Air, Name = "にじみ", Description = "光源のまわりのぼうっとした明るさ")]
        [AnimationSlider("F0", "%", 0, 200)]
        public Animation Bloom { get; } = new(80, 0, 10000);

        [Display(GroupName = Air, Name = "描画解像度", Description = "縮めて描いてから広げて軽くします")]
        [EnumComboBox]
        public BacklightDetail Detail { get; set => Set(ref field, value); } = BacklightDetail.Half;

        [Display(GroupName = Air, Name = "サンプル数", Description = "空気を何枚に切って描くか")]
        [TextBoxSlider("F0", "", LeastSlices, 128)]
        [Range(LeastSlices, MostSlices)]
        public int Slices { get; set => Set(ref field, Math.Clamp(value, LeastSlices, MostSlices)); } = 40;

        [Display(GroupName = Rotation, Name = "X")]
        [AnimationSlider("F1", "°", -180, 180)]
        public Animation RotationX { get; } = new(0, -100000, 100000);

        [Display(GroupName = Rotation, Name = "Y")]
        [AnimationSlider("F1", "°", -180, 180)]
        public Animation RotationY { get; } = new(0, -100000, 100000);

        [Display(GroupName = Rotation, Name = "Z")]
        [AnimationSlider("F1", "°", -180, 180)]
        public Animation RotationZ { get; } = new(0, -100000, 100000);

        public Backlight3DParameter() : this(null)
        {
        }

        internal Vector3 GetSize(in FrameContext itemTime)
            => new Vector3(Width.GetFloat(itemTime), Height.GetFloat(itemTime), Depth.GetFloat(itemTime)) * WorldScale.ToWorld(1f);

        internal Matrix4x4 GetLocalMatrix(in FrameContext itemTime) => Matrix4x4.CreateScale(GetSize(itemTime)) * GetTurn(itemTime);

        protected override Shape3DSourceBase Create3DSource(IGraphicsDevicesAndContext devices) => new Backlight3DSource(devices, this);

        protected override IEnumerable<IAnimatable> GetAnimatables()
            => [.. base.GetAnimatables(), Density, Width, Height, Depth, EdgeBlur, Forward, Bloom, RotationX, RotationY, RotationZ];

        protected override void SaveSharedData(SharedDataStore store)
        {
            base.SaveSharedData(store);
            store.Save(Json.GetClone(this)!);
        }

        protected override void LoadSharedData(SharedDataStore store)
        {
            if (store.Load<Backlight3DParameter>() is { } saved)
                CopyFrom(saved);

            base.LoadSharedData(store);
        }

        private void CopyFrom(Backlight3DParameter saved)
        {
            CopyAnimationsFrom(saved);

            Tint = saved.Tint;
            Slices = saved.Slices;
            Detail = saved.Detail;
        }
    }
}