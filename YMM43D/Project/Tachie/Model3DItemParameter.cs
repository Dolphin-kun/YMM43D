using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Numerics;
using YMM43D.Commons;
using YMM43D.Controls.ModelBones;
using YMM43D.Controls.MotionPicker;
using YMM43D.Graphics.Models;
using YMM43D.Player;
using YMM43D.Project.Model;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Controls;
using YukkuriMovieMaker.ItemEditor.CustomVisibilityAttributes;
using YukkuriMovieMaker.Plugin.Tachie;
using YukkuriMovieMaker.Project;
using YukkuriMovieMaker.Settings;

namespace YMM43D.Project.Tachie
{
    public class Model3DItemParameter : TachieItemParameterBase, IBoneHost, IMotionHost, IFileItem
    {
        private const string Move = "動き";
        private const string Rotation = "3D回転";
        private const string Parts = "ボーン";

        private readonly PoseCache poses = new();
        private readonly BonePosing posing = new();
        private string? before;

        [Display(GroupName = Move, Name = "モーション", Description = "モデルとは別のファイルに入っている動きを使います")]
        [FileSelector(FileGroupType.None, CustomFilterName = "動き", CustomFilterValue = "*.fbx;*.gltf;*.glb;*.vrm;*.vrma;*.vmd;*.pmx")]
        [ShowPropertyEditorWhen(nameof(HasBones), true)]
        public string MotionFile { get; set => Set(ref field, value ?? string.Empty, nameof(MotionFile), nameof(HasMotion), nameof(IsMoving)); } = string.Empty;

        [Display(GroupName = Move, Name = "動き", Description = "プリセットや、ファイルに入っている動きから選びます")]
        [MotionPicker]
        [ShowPropertyEditorWhen(nameof(HasMotion), true)]
        public string Motion { get; set => Set(ref field, value ?? string.Empty, nameof(Motion), nameof(IsMoving)); } = string.Empty;

        [Display(GroupName = Move, Name = "速さ", Description = "動きを再生する速さ")]
        [AnimationSlider("F1", "%", 0, 400)]
        [ShowPropertyEditorWhen(nameof(IsMoving), true)]
        public Animation MotionSpeed { get; } = new(100, -100000, 100000);

        [Display(GroupName = Move, Name = "開始", Description = "動きの何秒目から始めるか")]
        [AnimationSlider("F2", "秒", 0, 60)]
        [ShowPropertyEditorWhen(nameof(IsMoving), true)]
        public Animation MotionStart { get; } = new(0, -100000, 100000);

        [Display(GroupName = Move, Name = "ループ再生", Description = "終わりまで行ったら、はじめに戻ります")]
        [ToggleSlider]
        [ShowPropertyEditorWhen(nameof(IsMoving), true)]
        public bool MotionLoops { get; set => Set(ref field, value); } = true;

        [Display(GroupName = Rotation, Name = "X", Description = "キャラクター設定の「3D回転」に足します")]
        [AnimationSlider("F1", "°", -180, 180)]
        public Animation RotationX { get; } = new(0, -100000, 100000);

        [Display(GroupName = Rotation, Name = "Y", Description = "キャラクター設定の「3D回転」に足します")]
        [AnimationSlider("F1", "°", -180, 180)]
        public Animation RotationY { get; } = new(0, -100000, 100000);

        [Display(GroupName = Rotation, Name = "Z", Description = "キャラクター設定の「3D回転」に足します")]
        [AnimationSlider("F1", "°", -180, 180)]
        public Animation RotationZ { get; } = new(0, -100000, 100000);

        [Display(GroupName = Parts, Name = "")]
        [ModelBonesEditor]
        [ShowPropertyEditorWhen(nameof(HasBones), true)]
        public ImmutableList<ModelBonePose> Bones { get; set => Set(ref field, value); } = [];

        public string ItemId { get; set => Set(ref field, value ?? string.Empty); } = ItemLookup.NewId();

        internal string ModelFile
        {
            get;
            set
            {
                if (field == value)
                    return;

                field = value ?? string.Empty;
                OnPropertyChanged(nameof(ModelFile));
                OnPropertyChanged(nameof(HasMotion));
                OnPropertyChanged(nameof(IsMoving));
                OnPropertyChanged(nameof(HasBones));
            }
        } = string.Empty;

        internal ModelSwing Springs { get; } = new();

        internal ModelData? Model => ModelLibrary.Find(ModelFile);

        ModelData? IModelHost.Model => Model;

        ImmutableList<ModelBonePose> IBoneHost.Poses { get => Bones; set => Bones = value; }

        BonePosing IBoneHost.Posing => posing;

        public bool HasMotion => Model is { } model && ModelMotions.Names(model, MotionFile).Count > 0;

        public bool IsMoving => HasMotion && Motion.Length > 0;

        public bool HasBones => Model is { HasBones: true };

        internal Matrix4x4[]? GetPose(ModelData model, in FrameContext time)
        {
            var motion = ModelMotion.Find(model, MotionFile, Motion);
            var seconds = motion is null ? 0f : ModelMotion.SecondsOf(motion, time, MotionSpeed.GetFloat(time), MotionStart.GetFloat(time), MotionLoops);

            return poses.Get(model, motion, seconds, posing.Draft ?? Bones, time);
        }

        public override void BeginEdit()
        {
            base.BeginEdit();
            before = MotionFile;
        }

        public override async ValueTask EndEditAsync()
        {
            await base.EndEditAsync();

            if (before is { } last && last != MotionFile)
                Motion = ModelMotion.Choose(Model, MotionFile, Motion);

            before = null;
        }

        public IEnumerable<string> GetFiles() => FileItems.Listed(MotionFile);

        public void ReplaceFile(string from, string to) => MotionFile = FileItems.Moved(MotionFile, from, to);

        public IEnumerable<TimelineResource> GetResources() => GetFiles().ToResources(TimelineResourceType.Other);

        protected override IEnumerable<IAnimatable> GetAnimatables() => [RotationX, RotationY, RotationZ, MotionSpeed, MotionStart, .. Bones];
    }
}
