using System.ComponentModel.DataAnnotations;
using System.Numerics;
using System.Windows.Media;
using YMM43D.Commons;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Controls;
using YukkuriMovieMaker.Exo;
using YukkuriMovieMaker.ItemEditor.CustomVisibilityAttributes;
using YukkuriMovieMaker.Project.Items;
using YukkuriMovieMaker.Settings;

namespace YMM43D.Project.Items
{
    public sealed class EnvironmentItem : BaseItem, ISceneEnvironment
    {
        private const string Ambient = "環境光";
        private const string Fog = "霧";
        private const string Shade = "影";
        private const string Look = "光の見え方";

        private const int AfterGeneral = 100;

        [Display(GroupName = Ambient, Name = "色", Description = "光の当たらない面にも回り込む光の色", Order = AfterGeneral)]
        [ColorPicker]
        public Color AmbientColor { get => ambientColor; set => Set(ref ambientColor, value); }
        private Color ambientColor = Colors.White;

        [Display(GroupName = Ambient, Name = "明るさ", Description = "光の当たらない面にも回り込む光の明るさ", Order = AfterGeneral)]
        [AnimationSlider("F0", "%", 0, 100)]
        public Animation AmbientBrightness { get; } = new(SceneLighting.DefaultAmbient * 100, 0, 10000);

        [Display(GroupName = Ambient, Name = "下からの光", Description = "上からと下からで、回り込む光の色を分けます", Order = AfterGeneral)]
        [ToggleSlider]
        public bool HasGround { get; set => Set(ref field, value); }

        [Display(GroupName = Ambient, Name = "下からの色", Description = "下向きの面に当たる光の色", Order = AfterGeneral)]
        [ColorPicker]
        [ShowPropertyEditorWhen(nameof(HasGround), true)]
        public Color GroundColor { get => groundColor; set => Set(ref groundColor, value); }
        private Color groundColor = Color.FromRgb(0x40, 0x3A, 0x34);

        [Display(GroupName = Ambient, Name = "下からの明るさ", Description = "下向きの面に当たる光の明るさ", Order = AfterGeneral)]
        [AnimationSlider("F0", "%", 0, 100)]
        [ShowPropertyEditorWhen(nameof(HasGround), true)]
        public Animation GroundBrightness { get; } = new(20, 0, 10000);

        [Display(GroupName = Ambient, Name = "すき間の暗さ", Description = "物が接しているところやくぼみの奥に、回り込む光を届きにくくします", Order = AfterGeneral)]
        [AnimationSlider("F0", "%", 0, 100)]
        public Animation Occlusion { get; } = new(0, 0, 100);

        [Display(GroupName = Ambient, Name = "すき間の広さ", Description = "どれだけ離れた物までをすき間として数えるか", Order = AfterGeneral)]
        [AnimationSlider("F1", "px", 10, 300)]
        public Animation OcclusionReach { get; } = new(60, 1, 10000);

        [Display(GroupName = Fog, Name = "霧をかける", Description = "遠くのものほど霧の色に溶かします", Order = AfterGeneral)]
        [ToggleSlider]
        public bool IsFogEnabled { get; set => Set(ref field, value, nameof(IsFogEnabled), nameof(ShowsFogHeight)); }

        [Display(GroupName = Fog, Name = "色", Description = "霧の色", Order = AfterGeneral)]
        [ColorPicker]
        [ShowPropertyEditorWhen(nameof(IsFogEnabled), true)]
        public Color FogColor { get => fogColor; set => Set(ref fogColor, value); }
        private Color fogColor = Color.FromRgb(0x20, 0x24, 0x2C);

        [Display(GroupName = Fog, Name = "濃さ", Description = "霧の奥でどれだけ霧の色になるか", Order = AfterGeneral)]
        [AnimationSlider("F0", "%", 0, 100)]
        [ShowPropertyEditorWhen(nameof(IsFogEnabled), true)]
        public Animation FogDensity { get; } = new(100, 0, 100);

        [Display(GroupName = Fog, Name = "始まる距離", Description = "カメラからこの距離までは霧がかかりません", Order = AfterGeneral)]
        [AnimationSlider("F1", "px", 0, 5000)]
        [ShowPropertyEditorWhen(nameof(IsFogEnabled), true)]
        public Animation FogStart { get; } = new(1000, 0, 1000000);

        [Display(GroupName = Fog, Name = "見通し距離", Description = "始まる距離からこれだけ進むと、ほぼ霧の色になります", Order = AfterGeneral)]
        [AnimationSlider("F1", "px", 100, 10000)]
        [ShowPropertyEditorWhen(nameof(IsFogEnabled), true)]
        public Animation FogEnd { get; } = new(4000, 1, 1000000);

        [Display(GroupName = Fog, Name = "高さで薄く", Description = "低いところほど濃く、高いところほど薄い霧にします", Order = AfterGeneral)]
        [ToggleSlider]
        [ShowPropertyEditorWhen(nameof(IsFogEnabled), true)]
        public bool HasFogHeight { get; set => Set(ref field, value, nameof(HasFogHeight), nameof(ShowsFogHeight)); }

        public bool ShowsFogHeight => IsFogEnabled && HasFogHeight;

        [Display(GroupName = Fog, Name = "霧の高さ", Description = "この高さで見通し距離どおりの濃さになり、下が正です", Order = AfterGeneral)]
        [AnimationSlider("F1", "px", -1000, 1000)]
        [ShowPropertyEditorWhen(nameof(ShowsFogHeight), true)]
        public Animation FogBase { get; } = new(0, -1000000, 1000000);

        [Display(GroupName = Fog, Name = "薄くなる幅", Description = "霧の高さからこれだけ上がると、濃さが約 3 分の 1 になります", Order = AfterGeneral)]
        [AnimationSlider("F1", "px", 10, 2000)]
        [ShowPropertyEditorWhen(nameof(ShowsFogHeight), true)]
        public Animation FogThickness { get; } = new(300, 1, 1000000);

        [Display(GroupName = Fog, Name = "光の散乱", Description = "光源のまわりや光のくる向きで、霧が光を受けて明るく見えます", Order = AfterGeneral)]
        [AnimationSlider("F0", "%", 0, 100)]
        [ShowPropertyEditorWhen(nameof(IsFogEnabled), true)]
        public Animation FogGlow { get; } = new(0, 0, 1000);

        [Display(GroupName = Shade, Name = "影の細かさ", Description = "影を描く板の解像度", Order = AfterGeneral)]
        [EnumComboBox]
        public ShadowQuality ShadowQuality { get; set => Set(ref field, value); } = ShadowQuality.Normal;

        int ISceneEnvironment.ShadowResolution => ShadowQuality.Resolution();

        [Display(GroupName = Look, Name = "明るさ", Description = "画面全体の明るさで、上げると強い光ほど白く飛びます", Order = AfterGeneral)]
        [AnimationSlider("F0", "%", 0, 400)]
        public Animation Exposure { get; } = new(100, 0, 10000);

        [Display(GroupName = Look, Name = "白飛びの抑え", Description = "明るすぎるところを真っ白に飛ばさず、なだらかに丸めます", Order = AfterGeneral)]
        [AnimationSlider("F0", "%", 0, 100)]
        public Animation Compress { get; } = new(0, 0, 100);

        [Display(GroupName = Look, Name = "ブルーム", Description = "とても明るいところ（発光の強さ 100% 超えなど）から光がにじみ出ます", Order = AfterGeneral)]
        [AnimationSlider("F0", "%", 0, 100)]
        public Animation Bloom { get; } = new(0, 0, 1000);

        [Display(GroupName = Look, Name = "ブルーム幅", Description = "にじみ出た光がどこまで広がるか", Order = AfterGeneral)]
        [AnimationSlider("F0", "%", 0, 100)]
        public Animation BloomSpread { get; } = new(50, 1, 100);

        public override string Label => "3D環境";

        public override Color ItemColor { get => itemColor; set => Set(ref itemColor, value); }
        private Color itemColor = Color.FromRgb(0x6C, 0xA8, 0xD8);

        public override TimeSpan OriginalContentLength => TimeSpan.Zero;

        public override TimeSpan ContentLength => TimeSpan.Zero;

        public Vector3 GetAmbient(in FrameContext itemTime) => AmbientColor.ToVector3() * (AmbientBrightness.GetFloat(itemTime) / 100f);

        public Vector3? GetGround(in FrameContext itemTime) => HasGround ? GroundColor.ToVector3() * (GroundBrightness.GetFloat(itemTime) / 100f) : null;

        public SceneTone GetTone(in FrameContext itemTime)
            => new(Exposure.GetFloat(itemTime) / 100f, Compress.GetFloat(itemTime) / 100f, Bloom.GetFloat(itemTime) / 100f, BloomSpread.GetFloat(itemTime) / 100f);

        public SceneOcclusion GetOcclusion(in FrameContext itemTime)
            => new(Occlusion.GetFloat(itemTime) / 100f, WorldScale.ToWorld(OcclusionReach.GetFloat(itemTime)));

        public SceneFog GetFog(in FrameContext itemTime)
        {
            if (!IsFogEnabled)
                return SceneFog.None;

            var start = WorldScale.ToWorld(FogStart.GetFloat(itemTime));
            var end = WorldScale.ToWorld(FogEnd.GetFloat(itemTime));

            return new SceneFog(
                FogColor.ToVector3(),
                FogDensity.GetFloat(itemTime) / 100f,
                start,
                MathF.Max(end, start + 1e-3f),
                -WorldScale.ToWorld(FogBase.GetFloat(itemTime)),
                HasFogHeight ? WorldScale.ToWorld(FogThickness.GetFloat(itemTime)) : 0f,
                FogGlow.GetFloat(itemTime) / 100f);
        }

        protected override IEnumerable<IAnimatable> GetAnimatables() => [AmbientBrightness, GroundBrightness, Occlusion, OcclusionReach, FogDensity, FogStart, FogEnd, FogBase, FogThickness, FogGlow, Exposure, Compress, Bloom, BloomSpread];

        public override IAsyncEnumerable<ExoItem> GetExoItemsAsync(ExoOutputDescription outputDescription) => AsyncEnumerable.Empty<ExoItem>();

        public override IEnumerable<string> GetFiles() => [];

        public override void ReplaceFile(string from, string to)
        {
        }
    }
}
