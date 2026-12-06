using System.ComponentModel.DataAnnotations;
using YMM43D.Commons;
using YMM43D.Plugin;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Controls;
using YukkuriMovieMaker.ItemEditor.CustomVisibilityAttributes;
using YukkuriMovieMaker.Exo;
using YukkuriMovieMaker.Player.Video;
using YukkuriMovieMaker.Plugin.Effects;

namespace Wave3D
{
    [VideoEffect("波打ち3D", [VideoEffect3DCategories.Preview3D], ["波", "うねり", "旗", "水面", "wave"])]
    public class Wave3DEffect : VideoEffect3DBase
    {
        private const string Group = "波打ち3D";

        public override string Label => "波打ち3D";

        [Display(GroupName = Group, Name = "高さ", Description = "波の山と谷の、手前と奥への振れ幅")]
        [AnimationSlider("F1", "px", 0, 200)]
        public Animation Height { get; } = new(30, 0, 100000);

        [Display(GroupName = Group, Name = "波の間隔", Description = "山から次の山までの長さ")]
        [AnimationSlider("F1", "px", 10, 2000)]
        public Animation Wavelength { get; } = new(300, 1, 100000);

        [Display(GroupName = Group, Name = "位相", Description = "波の位置")]
        [AnimationSlider("F1", "°", 0, 720)]
        public Animation Phase { get; } = new(0, -1000000, 1000000);

        [Display(GroupName = Group, Name = "軸の角度", Description = "波の進む向き")]
        [AnimationSlider("F1", "°", -360, 360)]
        public Animation AxisAngle { get; } = new(0, -100000, 100000);

        [Display(GroupName = Group, Name = "波紋", Description = "向きに沿わせず、中心から外へ広げます")]
        [ToggleSlider]
        public bool IsRipple { get; set => Set(ref field, value); }

        [Display(GroupName = Group, Name = "分割の細かさ", Description = "板を何枚の面で作るか")]
        [TextBoxSlider("F0", "", 8, 128)]
        [Range(DeformGrid.MinSegments, DeformGrid.MaxSegments)]
        public int Segments { get; set => Set(ref field, Math.Clamp(value, DeformGrid.MinSegments, DeformGrid.MaxSegments)); } = 64;

        [Display(GroupName = Group, Name = "陰影", Description = "光源にしたがって陰影をつけます")]
        [ToggleSlider]
        public bool IsLit { get => !IsUnlit; set => IsUnlit = !value; }

        public bool IsUnlit { get; set => Set(ref field, value, nameof(IsUnlit), nameof(IsLit)); }

        [Display(GroupName = Group, Name = "つや", Description = "光が映り込んだ明るい点の強さ")]
        [AnimationSlider("F0", "%", 0, 100)]
        [ShowPropertyEditorWhen(nameof(IsUnlit), false)]
        public Animation Gloss { get; } = new(0, 0, 1000);

        [Display(GroupName = Group, Name = "つやの鋭さ", Description = "映り込んだ明るい点の締まり具合")]
        [AnimationSlider("F0", "%", 0, 100)]
        [ShowPropertyEditorWhen(nameof(IsUnlit), false)]
        public Animation GlossSharpness { get; } = new(50, 0, 100);

        internal SurfaceGloss GetGloss(in FrameContext time) => IsUnlit ? SurfaceGloss.None : SurfaceGloss.FromPercent(Gloss.GetFloat(time), GlossSharpness.GetFloat(time));

        public override IVideoEffectProcessor CreateVideoEffect(IGraphicsDevicesAndContext devices) => AttachProcessor(new Wave3DProcessor(this, devices));

        protected override IEnumerable<IAnimatable> GetAnimatables() => [Height, Wavelength, Phase, AxisAngle, Gloss, GlossSharpness, CameraSyncAnimation];

        public override IEnumerable<string> CreateExoVideoFilters(int keyFrameIndex, ExoOutputDescription exoOutputDescription) => [];
    }
}
