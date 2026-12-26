using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using YMM43D.Commons;
using YMM43D.Plugin;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Controls;
using YukkuriMovieMaker.Player.Video;
using YukkuriMovieMaker.Plugin.Effects;
using YukkuriMovieMaker.Project;

namespace Afterimage3D
{
    [VideoEffect("残像3D", [VideoEffect3DCategories.Preview3D], ["残像", "モーションブラー", "afterimage", "trail", "motionblur"])]
    public class Afterimage3DEffect : VideoEffect3DBase, I3DIgnoresSourceImage
    {
        public const int MaxCount = 1000;

        private const string Group = "残像3D";

        private const string ChildGroup = "残像のエフェクト";

        private readonly ConcurrentDictionary<(int Layer, int Input), PlacementHistory> histories = [];

        public override string Label => "残像3D";

        [Display(GroupName = Group, Name = "強度", Description = "いちばん新しい残像の不透明度")]
        [AnimationSlider("F1", "%", 0, 100)]
        public Animation Strength { get; } = new(50, 0, 100);

        [Display(GroupName = Group, Name = "残像位置", Description = "残像を本体のどちら側に重ねるか")]
        [EnumComboBox]
        public AfterimagePosition Position { get; set => Set(ref field, value); }

        [Display(GroupName = Group, Name = "数", Description = "残す残像の数")]
        [TextBoxSlider("F0", "", 1, 50)]
        [Range(1, MaxCount)]
        public int Count { get; set => Set(ref field, Math.Clamp(value, 1, MaxCount)); } = 5;

        [Display(GroupName = Group, Name = "間隔", Description = "残像どうしが何フレーム離れているか")]
        [AnimationSlider("F0", "F", 1, 30)]
        public Animation Interval { get; } = new(3, 1, 10000);

        [Display(GroupName = Group, Name = "減衰率", Description = "残像が 1 つ古くなるごとに薄くなる割合")]
        [AnimationSlider("F1", "%", 0, 100)]
        public Animation Decay { get; } = new(30, 0, 100);

        [Display(GroupName = Group, Name = "加算", Description = "残像を光のように明るく重ねます")]
        [ToggleSlider]
        public bool IsAdditive { get; set => Set(ref field, value); }

        [Display(GroupName = ChildGroup, Name = "", Description = "")]
        [VideoEffectSelector(PropertyEditorSize = PropertyEditorSize.FullWidth)]
        public ImmutableList<IVideoEffect> Effects { get; set => Set(ref field, value); } = [];

        [Display(GroupName = ChildGroup, Name = "アニメーション", Description = "残像のエフェクトのアニメーションを何に合わせて進めるか")]
        [EnumComboBox]
        public AfterimageTiming Timing { get; set => Set(ref field, value); }

        internal PlacementHistory HistoryOf(EffectDescription description) => histories.GetOrAdd((description.Layer, description.InputIndex), _ => new PlacementHistory());

        public override IVideoEffectProcessor CreateVideoEffect(IGraphicsDevicesAndContext devices) => AttachProcessor(new Afterimage3DProcessor(this, devices));

        protected override IEnumerable<IAnimatable> GetAnimatables() => [.. base.GetAnimatables(), Strength, Interval, Decay, .. Effects];

        public override IEnumerable<TimelineResource> GetResources() => [.. base.GetResources(), .. Effects.SelectMany(effect => effect.GetResources())];

        public override IEnumerable<string> GetFiles() => [.. base.GetFiles(), .. Effects.SelectMany(effect => effect.GetFiles())];

        public override void ReplaceFile(string from, string to)
        {
            base.ReplaceFile(from, to);

            foreach (var effect in Effects)
                effect.ReplaceFile(from, to);
        }
    }
}
