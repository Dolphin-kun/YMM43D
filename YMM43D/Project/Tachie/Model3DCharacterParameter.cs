using System.ComponentModel.DataAnnotations;
using System.Windows.Media;
using YMM43D.Commons;
using YMM43D.Controls.ExpressionPicker;
using YukkuriMovieMaker.Controls;
using YukkuriMovieMaker.ItemEditor.CustomVisibilityAttributes;
using YukkuriMovieMaker.Plugin.Tachie;
using YukkuriMovieMaker.Project;
using YukkuriMovieMaker.Settings;

namespace YMM43D.Project.Tachie
{
    public class Model3DCharacterParameter : TachieCharacterParameterBase, IFileItem
    {
        private const string Body = "3Dモデル";
        private const string Rotation = "3D回転";
        private const string Paint = "色";
        private const string Feel = "質感";
        private const string Talk = "口パク";
        private const string Blink = "まばたき";

        internal const float FeatherSpan = 400f;

        [Display(GroupName = Body, Name = "ファイル", Description = "obj / gltf / glb / vrm / fbx / pmx のモデル")]
        [FileSelector(FileGroupType.None, CustomFilterName = "3Dモデル", CustomFilterValue = "*.obj;*.gltf;*.glb;*.vrm;*.fbx;*.pmx")]
        public string File { get; set => Set(ref field, value ?? string.Empty, nameof(File), nameof(HasFile), nameof(ShowsSwing), nameof(TakesLight), nameof(IsShaded)); } = string.Empty;

        public bool HasFile => File.Length > 0;

        [Display(GroupName = Body, Name = "サイズ", Description = "いちばん長い差し渡しが何 px になるか")]
        [TextBoxSlider("F0", "px", 100, 2000)]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public double Size { get; set => Set(ref field, Math.Clamp(value, 1, 100000)); } = 1000;

        [Display(GroupName = Rotation, Name = "X")]
        [TextBoxSlider("F1", "°", -180, 180)]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public double RotationX { get; set => Set(ref field, value); }

        [Display(GroupName = Rotation, Name = "Y")]
        [TextBoxSlider("F1", "°", -180, 180)]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public double RotationY { get; set => Set(ref field, value); }

        [Display(GroupName = Rotation, Name = "Z")]
        [TextBoxSlider("F1", "°", -180, 180)]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public double RotationZ { get; set => Set(ref field, value); }

        [Display(GroupName = Body, Name = "揺れ", Description = "揺れもの（髪やスカートなど）と、ボーンの「揺れ」を効かせます")]
        [ToggleSlider]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public bool Swings { get; set => Set(ref field, value, nameof(Swings), nameof(ShowsSwing)); } = true;

        public bool ShowsSwing => HasFile && Swings;

        [Display(GroupName = Body, Name = "やわらかさ", Description = "揺れものの揺れやすさ")]
        [TextBoxSlider("F0", "%", 0, 300)]
        [ShowPropertyEditorWhen(nameof(ShowsSwing), true)]
        public double Softness { get; set => Set(ref field, Math.Clamp(value, 0, 100000)); } = 100;

        [Display(GroupName = Body, Name = "揺れの長さ", Description = "揺れが続く長さ")]
        [TextBoxSlider("F0", "%", 0, 300)]
        [ShowPropertyEditorWhen(nameof(ShowsSwing), true)]
        public double Sway { get; set => Set(ref field, Math.Clamp(value, 0, 100000)); } = 200;

        [Display(GroupName = Body, Name = "上下の位置", Description = "立ち絵の中でモデルを上下にずらします")]
        [TextBoxSlider("F0", "px", -1000, 1000)]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public double OffsetY { get; set => Set(ref field, value); }

        [Display(GroupName = Paint, Name = "色", Description = "モデルの色に掛け合わせる色")]
        [ColorPicker]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public Color Tint { get => tint; set => Set(ref tint, value); }
        private Color tint = Colors.White;

        [Display(GroupName = Paint, Name = "陰影", Description = "光源にしたがって陰影をつけます")]
        [ToggleSlider]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public bool IsLit { get => !IsUnlit; set => IsUnlit = !value; }

        public bool IsUnlit { get; set => Set(ref field, value, nameof(IsUnlit), nameof(IsLit), nameof(TakesLight), nameof(IsShaded)); }

        public bool IsToon { get; set => Set(ref field, value, nameof(IsToon), nameof(IsShaded), nameof(ToonSteps)); } = true;

        public int ToonLevels { get; set => Set(ref field, Math.Clamp(value, 2, 8), nameof(ToonLevels), nameof(ToonSteps)); } = 2;

        public bool TakesLight => HasFile && !IsUnlit;

        public bool IsShaded => TakesLight && ToonSteps >= 2;

        [Display(GroupName = Paint, Name = "段数", Description = "明るさを何段に分けて塗るかで、1 なら段に分けずなめらかに塗ります")]
        [TextBoxSlider("F0", "段", 1, 5)]
        [ShowPropertyEditorWhen(nameof(TakesLight), true)]
        public int ToonSteps
        {
            get => IsToon ? ToonLevels : 1;
            set
            {
                var steps = Math.Clamp(value, 1, 8);

                if (steps >= 2)
                    ToonLevels = steps;

                IsToon = steps >= 2;
            }
        }

        [Display(GroupName = Paint, Name = "影の境目", Description = "影のできる境目をずらす量")]
        [TextBoxSlider("F0", "%", -50, 50)]
        [ShowPropertyEditorWhen(nameof(TakesLight), true)]
        public double ToonShift { get; set => Set(ref field, Math.Clamp(value, -100, 100)); }

        [Display(GroupName = Paint, Name = "境目のぼかし", Description = "段の境目をどれだけぼかすか")]
        [TextBoxSlider("F0", "%", 0, 100)]
        [ShowPropertyEditorWhen(nameof(IsShaded), true)]
        public double ToonFeather { get; set => Set(ref field, Math.Clamp(value, 0, 100)); } = ModelPaint.DefaultFeather * FeatherSpan;

        [Display(GroupName = Paint, Name = "影の色", Description = "光の当たらないところの色に掛け合わせる色")]
        [ColorPicker]
        [ShowPropertyEditorWhen(nameof(TakesLight), true)]
        public Color ShadeColor { get => shadeColor; set => Set(ref shadeColor, value); }
        private Color shadeColor = Colors.White;

        [Display(GroupName = Feel, Name = "凹凸", Description = "モデルに入っている法線マップのでこぼこの強さ")]
        [TextBoxSlider("F0", "%", 0, 200)]
        [ShowPropertyEditorWhen(nameof(TakesLight), true)]
        public double Bump { get; set => Set(ref field, Math.Clamp(value, 0, 1000)); } = 100;

        [Display(GroupName = Feel, Name = "発光", Description = "モデルに書かれている光り方の強さで、陰影を切っていても光ります")]
        [TextBoxSlider("F0", "%", 0, 300)]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public double Glow { get; set => Set(ref field, Math.Clamp(value, 0, 10000)); } = 100;

        [Display(GroupName = Feel, Name = "金属", Description = "金属らしさ")]
        [TextBoxSlider("F0", "%", 0, 100)]
        [ShowPropertyEditorWhen(nameof(TakesLight), true)]
        public double Metallic { get; set => Set(ref field, Math.Clamp(value, 0, 100)); }

        [Display(GroupName = Feel, Name = "なめらかさ", Description = "上げるほど、映り込みや光のつやがはっきりします")]
        [TextBoxSlider("F0", "%", 0, 100)]
        [ShowPropertyEditorWhen(nameof(TakesLight), true)]
        public double Smoothness { get; set => Set(ref field, Math.Clamp(value, 0, 100)); }

        [Display(GroupName = Feel, Name = "映り込み", Description = "「スカイボックス3D」で選んだ風景の画像を映します")]
        [TextBoxSlider("F0", "%", 0, 100)]
        [ShowPropertyEditorWhen(nameof(TakesLight), true)]
        public double Mirror { get; set => Set(ref field, Math.Clamp(value, 0, 100)); }

        [Display(GroupName = Talk, Name = "口の表情", Description = "セリフに合わせて動かす「あ」の口で、い・う・え・お は自動で使います")]
        [ExpressionPicker]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public string MouthExpression { get; set => Set(ref field, value ?? string.Empty); } = "A";

        [Display(GroupName = Talk, Name = "口の開き", Description = "いちばん開いたときの強さ")]
        [TextBoxSlider("F0", "%", 0, 100)]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public double MouthOpen { get; set => Set(ref field, Math.Clamp(value, 0, 100)); } = 100;

        [Display(GroupName = Talk, Name = "なめらかさ", Description = "次の口の形へ移るのにかける時間")]
        [TextBoxSlider("F0", "ms", 0, 150)]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public double MouthSmooth { get; set => Set(ref field, Math.Clamp(value, 0, 1000)); } = 45;

        [Display(GroupName = Blink, Name = "まばたき", Description = "まばたきに使う表情")]
        [ExpressionPicker]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public string BlinkExpression { get; set => Set(ref field, value ?? string.Empty); } = "Blink";

        [Display(GroupName = Blink, Name = "間隔", Description = "何秒ごとにまばたきするか")]
        [TextBoxSlider("F1", "秒", 1, 15)]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public double BlinkInterval { get; set => Set(ref field, Math.Clamp(value, 0.2, 60)); } = 4;

        [Display(GroupName = Blink, Name = "閉じる長さ", Description = "まばたきで目を閉じている長さ")]
        [TextBoxSlider("F2", "秒", 0.05, 0.5)]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public double BlinkLength { get; set => Set(ref field, Math.Clamp(value, 0.02, 2)); } = 0.15;

        public IEnumerable<string> GetFiles() => FileItems.Listed(File);

        public void ReplaceFile(string from, string to) => File = FileItems.Moved(File, from, to);

        public IEnumerable<TimelineResource> GetResources() => GetFiles().ToResources(TimelineResourceType.Tachie);
    }
}
