using System.ComponentModel.DataAnnotations;
using YMM43D.Commons;
using YMM43D.Controls.ItemPicker;
using YMM43D.Plugin;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Controls;
using YukkuriMovieMaker.Player.Video;
using YukkuriMovieMaker.Plugin.Effects;

namespace Scatter3D
{
    [VideoEffect("散布3D", [VideoEffect3DCategories.Preview3D], ["散布", "ばらまく", "敷き詰める", "植える", "草", "芝生", "草原", "石", "小石", "森", "表面", "複製", "scatter", "instance", "grass"])]
    public sealed class Scatter3DEffect : VideoEffect3DBase, I3DIgnoresSourceImage, IItemReference
    {
        public const int MaxCount = 100000;

        private const string Placement = "散布3D";

        public override string Label => "散布3D";

        bool I3DIgnoresSourceImage.IgnoresImageOf(I3DProvider solid) => true;

        [Display(GroupName = Placement, Name = "配置面", Description = "このアイテムをばらまく先の面になる 3D のアイテム")]
        [ItemPicker]
        public string SurfaceId { get; set => Set(ref field, value ?? string.Empty); } = string.Empty;

        [Display(GroupName = Placement, Name = "配置数", Description = "ばらまく数")]
        [TextBoxSlider("F0", "個", 1, 10000)]
        [Range(1, MaxCount)]
        public int Count { get; set => Set(ref field, Math.Clamp(value, 1, MaxCount)); } = 1000;

        [Display(GroupName = Placement, Name = "面への整列", Description = "0% でまっすぐ上に、100% で面の向きにそろえて立てます")]
        [AnimationSlider("F0", "%", 0, 100)]
        public Animation Follow { get; } = new(0, 0, 100);

        [Display(GroupName = Placement, Name = "大きさのばらつき", Description = "大きさをばらつかせる割合")]
        [AnimationSlider("F0", "%", 0, 100)]
        public Animation SizeVariation { get; } = new(30, 0, 100);

        [Display(GroupName = Placement, Name = "回転のばらつき", Description = "立てた向きを軸に回す角度の幅")]
        [AnimationSlider("F0", "°", 0, 180)]
        public Animation SpinVariation { get; } = new(180, 0, 180);

        [Display(GroupName = Placement, Name = "方向のばらつき", Description = "立てた向きから傾ける角度の幅")]
        [AnimationSlider("F0", "°", 0, 90)]
        public Animation TiltVariation { get; } = new(0, 0, 90);

        [Display(GroupName = Placement, Name = "カメラに向ける", Description = "立てた向きを軸に回して、どれも常にカメラの方を向くようにします")]
        [ToggleSlider]
        public bool FacesCamera { get; set => Set(ref field, value); }

        [Display(GroupName = Placement, Name = "シード", Description = "配置のされ方を変える番号")]
        [TextBoxSlider("F0", "", 0, 1000)]
        [Range(0, int.MaxValue)]
        public int Seed { get; set => Set(ref field, Math.Max(0, value)); }

        [Display(GroupName = Placement, Name = "陰影", Description = "画像をばらまくときに、光源にしたがって陰影をつけます")]
        [ToggleSlider]
        public bool IsLit { get => !IsUnlit; set => IsUnlit = !value; }

        public bool IsUnlit { get; set => Set(ref field, value, nameof(IsUnlit), nameof(IsLit)); }

        public void Repoint(string from, string to)
        {
            if (SurfaceId == from)
                SurfaceId = to;
        }

        public override IVideoEffectProcessor CreateVideoEffect(IGraphicsDevicesAndContext devices) => AttachProcessor(new Scatter3DProcessor(this, devices));

        protected override IEnumerable<IAnimatable> GetAnimatables() => [.. base.GetAnimatables(), Follow, SizeVariation, SpinVariation, TiltVariation];
    }
}
