using System.ComponentModel.DataAnnotations;
using YMM43D.Commons;
using YMM43D.Plugin;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Controls;
using YukkuriMovieMaker.ItemEditor.CustomVisibilityAttributes;
using YukkuriMovieMaker.Json;
using YukkuriMovieMaker.Project;
using YukkuriMovieMaker.Settings;

namespace YMM43D.Project.Sky
{
    public sealed class SkyboxParameter(SharedDataStore? store) : ShapeParameter3DBase(store), ISceneSky, IFileItem
    {
        private const string Sky = "";

        [Display(GroupName = Sky, Name = "画像", Description = "まわりの景色を左右 360 度・上下 180 度に引き伸ばした横長の画像で、空と 3D の映り込みに使います")]
        [FileSelector(FileGroupType.None, CustomFilterName = "風景の画像", CustomFilterValue = "*.hdr;*.png;*.jpg;*.jpeg;*.bmp;*.webp;*.tif;*.tiff")]
        public string Image { get; set => Set(ref field, value ?? string.Empty); } = string.Empty;

        [Display(GroupName = Sky, Name = "背景表示", Description = "空を背景に描き、タイムラインのいちばん上のレイヤーに置くとほかの 3D アイテムとの境目がきれいになります")]
        [ToggleSlider]
        public bool IsShown { get; set => Set(ref field, value); } = true;

        [Display(GroupName = Sky, Name = "明るさ", Description = "空と映り込みの明るさ")]
        [AnimationSlider("F0", "%", 0, 400)]
        public Animation Brightness { get; } = new(100, 0, 100000);

        [Display(GroupName = Sky, Name = "向き", Description = "景色を左右に回します")]
        [AnimationSlider("F1", "°", -180, 180)]
        public Animation Turn { get; } = new(0, -100000, 100000);

        [Display(GroupName = Sky, Name = "ぼかし", Description = "背景の空だけをぼかします")]
        [AnimationSlider("F0", "%", 0, 100)]
        [ShowPropertyEditorWhen(nameof(IsShown), true)]
        public Animation Blur { get; } = new(0, 0, 100);

        [Display(GroupName = Sky, Name = "環境光", Description = "景色の色を、光の当たらないところの明るさにも混ぜます")]
        [AnimationSlider("F0", "%", 0, 100)]
        public Animation Ambient { get; } = new(0, 0, 100);

        public override bool IsPlaceable => false;

        public SkyboxParameter() : this(null)
        {
        }

        public SceneMirror GetSky(in FrameContext itemTime)
            => Image.Length == 0 ? SceneMirror.None : new SceneMirror(Image, Ambient.GetFloat(itemTime) / 100f, Turn.GetFloat(itemTime) / 360f, Brightness.GetFloat(itemTime) / 100f);

        protected override Shape3DSourceBase Create3DSource(IGraphicsDevicesAndContext devices) => new SkyboxSource(devices, this);

        protected override IEnumerable<IAnimatable> GetAnimatables() => [.. base.GetAnimatables(), Brightness, Turn, Blur, Ambient];

        public IEnumerable<string> GetFiles() => FileItems.Listed(Image);

        public void ReplaceFile(string from, string to) => Image = FileItems.Moved(Image, from, to);

        public IEnumerable<TimelineResource> GetResources() => GetFiles().ToResources(TimelineResourceType.Image);

        protected override void SaveSharedData(SharedDataStore store)
        {
            base.SaveSharedData(store);
            store.Save(Json.GetClone(this)!);
        }

        protected override void LoadSharedData(SharedDataStore store)
        {
            if (store.Load<SkyboxParameter>() is { } saved)
                CopyFrom(saved);

            base.LoadSharedData(store);
        }

        private void CopyFrom(SkyboxParameter saved)
        {
            CopyAnimationsFrom(saved);

            Image = saved.Image;
            IsShown = saved.IsShown;
        }
    }
}