using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Numerics;
using System.Windows.Media;
using YMM43D.Commons;
using YMM43D.Controls.ModelBones;
using YMM43D.Controls.ModelExpressions;
using YMM43D.Controls.ModelMaterials;
using YMM43D.Controls.ModelTabs;
using YMM43D.Controls.MotionPicker;
using YMM43D.Graphics.Models;
using YMM43D.Plugin;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Controls;
using YukkuriMovieMaker.ItemEditor.CustomVisibilityAttributes;
using YukkuriMovieMaker.Json;
using YukkuriMovieMaker.Project;
using YukkuriMovieMaker.Settings;

namespace YMM43D.Project.Model
{
    internal sealed class Model3DParameter(SharedDataStore? sharedData) : ShapeParameter3DBase(sharedData), IModelLook, ISceneRotation3D, ISceneScale3D, IBoneHost, IBoneSource, IMotionHost, IFileItem
    {
        private const string Body = "";
        private const string Rotation = "3D回転";
        private const string Stretch = "軸ごとの拡大";
        private const string Move = "動き";
        private const string Paint = "色";
        private const string Feel = "質感";
        private const string Pattern = "模様";
        private const string Parts = "モデルの中身";

        private const float FeatherSpan = 400f;
        private const float DefaultFeather = ModelPaint.DefaultFeather * FeatherSpan;

        private readonly ModelSwing springs = new();
        private readonly PoseCache poses = new();
        private readonly BonePosing posing = new();
        private (string File, string Motion)? before;

        [Display(GroupName = Body, Name = "ファイル", Description = "obj / gltf / glb / vrm / fbx / pmx のファイル")]
        [FileSelector(FileGroupType.None, CustomFilterName = "3Dモデル", CustomFilterValue = "*.obj;*.gltf;*.glb;*.vrm;*.fbx;*.pmx")]
        public string File
        {
            get;
            set
            {
                Set(ref field, value ?? string.Empty, nameof(File), nameof(HasFile), nameof(IsPlaceable), nameof(ShowsSize), nameof(ShowsScale), nameof(TakesLight), nameof(IsShaded));
                TouchModel();
            }
        } = string.Empty;

        public bool HasFile => File.Length > 0;

        public override bool IsPlaceable => HasFile;

        [Display(GroupName = Body, Name = "原寸", Description = "作られたときの大きさのまま出します（1 m が 100 px）")]
        [ToggleSlider]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public bool IsActualSize { get; set => Set(ref field, value, nameof(IsActualSize), nameof(ShowsSize), nameof(ShowsScale)); } = true;

        public bool ShowsSize => HasFile && !IsActualSize;

        public bool ShowsScale => HasFile && IsActualSize;

        [Display(GroupName = Body, Name = "サイズ", Description = "いちばん長い差し渡し")]
        [AnimationSlider("F1", "px", 0, 1000)]
        [ShowPropertyEditorWhen(nameof(ShowsSize), true)]
        public Animation Size { get; } = new(300, 0, 100000);

        [Display(GroupName = Body, Name = "倍率", Description = "モデルの大きさに掛ける割合")]
        [AnimationSlider("F1", "%", 0, 400)]
        [ShowPropertyEditorWhen(nameof(ShowsScale), true)]
        public Animation Scale { get; } = new(100, 0, 100000);

        [Display(GroupName = Rotation, Name = "X")]
        [AnimationSlider("F1", "°", -360, 360)]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public Animation RotationX { get; } = new(0, -100000, 100000);

        [Display(GroupName = Rotation, Name = "Y")]
        [AnimationSlider("F1", "°", -360, 360)]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public Animation RotationY { get; } = new(0, -100000, 100000);

        [Display(GroupName = Rotation, Name = "Z")]
        [AnimationSlider("F1", "°", -360, 360)]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public Animation RotationZ { get; } = new(0, -100000, 100000);

        [Display(GroupName = Stretch, Name = "X", Description = "横に引き伸ばす割合")]
        [AnimationSlider("F1", "%", 0, 400)]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public Animation ScaleX { get; } = new(100, 0, 100000);

        [Display(GroupName = Stretch, Name = "Y", Description = "縦に引き伸ばす割合")]
        [AnimationSlider("F1", "%", 0, 400)]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public Animation ScaleY { get; } = new(100, 0, 100000);

        [Display(GroupName = Stretch, Name = "Z", Description = "奥行きに引き伸ばす割合")]
        [AnimationSlider("F1", "%", 0, 400)]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public Animation ScaleZ { get; } = new(100, 0, 100000);

        public bool HasMotion => Model is { } model && ModelMotions.Names(model, MotionFile).Count > 0;

        public bool IsMoving => HasMotion && Motion.Length > 0;

        public bool HasBones => Model is { HasBones: true };

        public bool HasFaces => Model is { HasMorphs: true };

        public bool HasParts => HasBones || HasFaces;

        public bool ShowsSwing => HasBones && Swings;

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

        [Display(GroupName = Move, Name = "揺れ", Description = "モデルに書かれている揺れもの（髪やスカートなど）を揺らします")]
        [ToggleSlider]
        [ShowPropertyEditorWhen(nameof(HasBones), true)]
        public bool Swings
        {
            get;
            set
            {
                Set(ref field, value, nameof(Swings), nameof(ShowsSwing));
                springs.Forget();
            }
        } = true;

        [Display(GroupName = Move, Name = "やわらかさ", Description = "揺れものの揺れやすさ")]
        [AnimationSlider("F0", "%", 0, 300)]
        [ShowPropertyEditorWhen(nameof(ShowsSwing), true)]
        public Animation Softness { get; } = new(100, 0, 100000);

        [Display(GroupName = Move, Name = "揺れの長さ", Description = "揺れが続く長さ")]
        [AnimationSlider("F0", "%", 0, 300)]
        [ShowPropertyEditorWhen(nameof(ShowsSwing), true)]
        public Animation Sway { get; } = new(200, 0, 100000);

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

        public bool IsToon { get; set => Set(ref field, value, nameof(IsToon), nameof(IsShaded), nameof(ToonSteps)); }

        public int ToonLevels { get; set => Set(ref field, Math.Clamp(value, 2, 8), nameof(ToonLevels), nameof(ToonSteps)); } = 2;

        public bool TakesLight => HasFile && !IsUnlit;

        public bool IsShaded => TakesLight && ToonSteps >= 2;

        [Display(GroupName = Paint, Name = "段数", Description = "明るさを何段に分けて塗るか")]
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
        [AnimationSlider("F0", "%", -50, 50)]
        [ShowPropertyEditorWhen(nameof(TakesLight), true)]
        public Animation ToonShift { get; } = new(0, -100, 100);

        [Display(GroupName = Paint, Name = "境目のぼかし", Description = "段の境目をどれだけぼかすか")]
        [AnimationSlider("F0", "%", 0, 100)]
        [ShowPropertyEditorWhen(nameof(IsShaded), true)]
        public Animation ToonFeather { get; } = new(DefaultFeather, 0, 100);

        [Display(GroupName = Paint, Name = "影の色", Description = "光の当たらないところの色に掛け合わせる色")]
        [ColorPicker]
        [ShowPropertyEditorWhen(nameof(TakesLight), true)]
        public Color ShadeColor { get => shadeColor; set => Set(ref shadeColor, value); }
        private Color shadeColor = Colors.White;

        [Display(GroupName = Feel, Name = "凹凸", Description = "モデルに入っている法線マップのでこぼこの強さ")]
        [AnimationSlider("F0", "%", 0, 200)]
        [ShowPropertyEditorWhen(nameof(TakesLight), true)]
        public Animation Bump { get; } = new(100, 0, 10000);

        [Display(GroupName = Feel, Name = "発光", Description = "モデルに書かれている光り方の強さで、陰影を切っていても光ります")]
        [AnimationSlider("F0", "%", 0, 300)]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public Animation Glow { get; } = new(100, 0, 10000);

        [Display(GroupName = Feel, Name = "金属", Description = "金属らしさ")]
        [AnimationSlider("F0", "%", 0, 100)]
        [ShowPropertyEditorWhen(nameof(TakesLight), true)]
        public Animation Metallic { get; } = new(0, 0, 100);

        [Display(GroupName = Feel, Name = "なめらかさ", Description = "上げるほど、映り込みや光のつやがはっきりします")]
        [AnimationSlider("F0", "%", 0, 100)]
        [ShowPropertyEditorWhen(nameof(TakesLight), true)]
        public Animation Smoothness { get; } = new(0, 0, 100);

        [Display(GroupName = Feel, Name = "映り込み", Description = "「スカイボックス3D」で選んだ風景の画像を映します")]
        [AnimationSlider("F0", "%", 0, 100)]
        [ShowPropertyEditorWhen(nameof(TakesLight), true)]
        public Animation Mirror { get; } = new(0, 0, 100);

        [Display(GroupName = Pattern, Name = "繰り返し", Description = "模様をくり返す細かさ")]
        [AnimationSlider("F0", "%", 10, 400)]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public Animation PatternScale { get; } = new(100, 1, 100000);

        [Display(GroupName = Pattern, Name = "横のずらし", Description = "模様を横にずらす量")]
        [AnimationSlider("F1", "%", -100, 100)]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public Animation PatternX { get; } = new(0, -100000, 100000);

        [Display(GroupName = Pattern, Name = "縦のずらし", Description = "模様を縦にずらす量")]
        [AnimationSlider("F1", "%", -100, 100)]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public Animation PatternY { get; } = new(0, -100000, 100000);

        [Display(GroupName = Pattern, Name = "回転", Description = "模様を回します")]
        [AnimationSlider("F1", "°", -180, 180)]
        [ShowPropertyEditorWhen(nameof(HasFile), true)]
        public Animation PatternSpin { get; } = new(0, -100000, 100000);

        [Display(GroupName = Parts, Name = "")]
        [ModelTabsEditor]
        [ShowPropertyEditorWhen(nameof(HasParts), true)]
        public ModelTab TabRow => Tab;

        public ModelTab Tab { get; set => SetWithoutUndoRedo(ref field, value, nameof(Tab), nameof(ShowsMaterials), nameof(ShowsBones), nameof(ShowsFaces)); } = ModelTab.Materials;

        private ModelTab ShownTab => Tab switch
        {
            ModelTab.Bones when !HasBones => ModelTab.Materials,
            ModelTab.Faces when !HasFaces => ModelTab.Materials,
            _ => Tab,
        };

        public bool ShowsMaterials => HasFile && ShownTab == ModelTab.Materials;

        public bool ShowsBones => ShownTab == ModelTab.Bones;

        public bool ShowsFaces => ShownTab == ModelTab.Faces;

        [Display(GroupName = Parts, Name = "")]
        [ModelMaterialsEditor]
        [ShowPropertyEditorWhen(nameof(ShowsMaterials), true)]
        public ImmutableList<ModelMaterialSlot> Materials { get; set => Set(ref field, value); } = [];

        [Display(GroupName = Parts, Name = "")]
        [ModelExpressionsEditor]
        [ShowPropertyEditorWhen(nameof(ShowsFaces), true)]
        public ImmutableList<ModelExpressionValue> Expressions { get; set => Set(ref field, value); } = [];

        [Display(GroupName = Parts, Name = "")]
        [ModelBonesEditor]
        [ShowPropertyEditorWhen(nameof(ShowsBones), true)]
        public ImmutableList<ModelBonePose> Bones { get; set => Set(ref field, value); } = [];

        public Model3DParameter() : this(null)
        {
        }

        ModelData? IModelHost.Model => Model;

        ModelData? IModelLook.Model => Model;

        ImmutableList<ModelBonePose> IBoneHost.Poses { get => Bones; set => Bones = value; }

        BonePosing IBoneHost.Posing => posing;

        internal ModelData? Model => ModelLibrary.Find(File);

        public Vector4 Tone => Tint.ToVector4();

        private void TouchModel()
        {
            OnPropertyChanged(nameof(HasMotion));
            OnPropertyChanged(nameof(IsMoving));
            OnPropertyChanged(nameof(HasBones));
            OnPropertyChanged(nameof(HasFaces));
            OnPropertyChanged(nameof(HasParts));
            OnPropertyChanged(nameof(ShowsSwing));
            OnPropertyChanged(nameof(ShowsMaterials));
            OnPropertyChanged(nameof(ShowsBones));
            OnPropertyChanged(nameof(ShowsFaces));
        }

        public override void BeginEdit()
        {
            base.BeginEdit();
            before = (File, MotionFile);
        }

        public override async ValueTask EndEditAsync()
        {
            await base.EndEditAsync();

            if (before is { } last)
            {
                var replaced = last.File != File ? Model : null;

                if (replaced is not null)
                    IsUnlit = replaced.PrefersUnlit;

                if (last.Motion != MotionFile || replaced is not null && FindMotion(replaced) is null)
                    Motion = ModelMotion.Choose(Model, MotionFile, Motion);

                before = null;
            }

            SyncMaterials();
            SyncExpressions();
            TouchModel();
        }

        private void SyncExpressions()
        {
            if (Model is not { } model)
                return;

            if (Expressions.Select(one => one.Name).SequenceEqual(model.Expressions.Select(one => one.Name)))
                return;

            var remaining = Expressions.ToList();

            Expressions =
            [
                .. model.Expressions.Select(one =>
                {
                    var kept = remaining.FirstOrDefault(value => value.Name == one.Name);

                    if (kept is null)
                        return new ModelExpressionValue(one.Name);

                    remaining.Remove(kept);

                    return kept;
                }),
            ];
        }

        private void SyncMaterials()
        {
            if (Model is not { } model)
                return;

            if (Materials.Select(slot => slot.Name).SequenceEqual(model.Materials))
                return;

            var remaining = Materials.ToList();

            Materials =
            [
                .. model.Materials.Select(name =>
                {
                    if (remaining.FirstOrDefault(slot => slot.Name == name) is not { } kept)
                        return new ModelMaterialSlot(name);

                    remaining.Remove(kept);

                    return kept;
                }),
            ];
        }

        public IReadOnlyList<float>? GetMorphWeights(ModelData model, in FrameContext time)
        {
            if (!model.HasMorphs)
                return null;

            float[]? played = null;

            if (FindMotion(model) is { } motion)
            {
                played = new float[model.Morphs.Length];
                ModelAnimationSampler.Sample(motion, SecondsOf(motion, time), [], played);
            }

            if (Expressions.Count == 0)
                return played;

            var at = time;
            var weights = Expressions
                .Where(value => value.Name.Length > 0 && !value.IsStill(at))
                .Select(value => (value.Name, value.Weight.GetFloat(at) / 100f));
            var chosen = ModelExpressionWeights.Of(model, weights);

            if (played is null || chosen is null)
                return chosen ?? played;

            for (var i = 0; i < played.Length && i < chosen.Length; i++)
                played[i] = Math.Clamp(played[i] + chosen[i], 0f, 1f);

            return played;
        }

        private ModelAnimation? FindMotion(ModelData model) => ModelMotion.Find(model, MotionFile, Motion);

        private float SecondsOf(ModelAnimation motion, in FrameContext time) => ModelMotion.SecondsOf(motion, time, MotionSpeed.GetFloat(time), MotionStart.GetFloat(time), MotionLoops);

        bool IBoneSource.IsSwinging => Swings && Model is { } model && ModelSwing.Moves(model, Bones);

        Matrix4x4 IBoneSource.GetFit(in FrameContext time) => Model is { } model ? GetFit(model, time) : Matrix4x4.Identity;

        IReadOnlyList<Matrix4x4>? IBoneSource.GetPose(in FrameContext time) => Model is { } model ? GetPose(model, time) : null;

        void IBoneSource.Swing(in FrameContext time, in Matrix4x4 world)
        {
            if (Model is { } model)
                GetPose(model, time, GetLocalMatrix(model, time) * world);
        }

        public IReadOnlyList<Matrix4x4>? GetPose(ModelData model, in FrameContext time) => GetPose(model, time, null);

        private Matrix4x4[]? GetPose(ModelData model, in FrameContext time, Matrix4x4? world)
        {
            if (!model.HasBones)
                return null;

            var motion = FindMotion(model);
            var pose = poses.Get(model, motion, motion is null ? 0f : SecondsOf(motion, time), posing.Draft ?? Bones, time);

            return Swings ? springs.Apply(model, Bones, pose, time, world, Softness.GetFloat(time) / 100f, Sway.GetFloat(time) / 100f) : pose;
        }

        public IReadOnlyList<ModelImage?> GetReplacements(ModelData model)
        {
            var replacements = new ModelImage?[model.Materials.Length];

            for (var i = 0; i < replacements.Length; i++)
            {
                if (FindSlot(model, i) is { Texture.Length: > 0 } slot)
                    replacements[i] = ModelLibrary.FindImage(slot.Texture);
            }

            return replacements;
        }

        public IReadOnlyList<(ModelBlend Blend, float Cutoff)?> GetBlends(ModelData model)
        {
            var chosen = new (ModelBlend Blend, float Cutoff)?[model.Materials.Length];

            for (var i = 0; i < chosen.Length; i++)
                chosen[i] = FindSlot(model, i)?.Override;

            return chosen;
        }

        private ModelMaterialSlot? FindSlot(ModelData model, int material)
        {
            var slots = Materials;
            var name = model.Materials[material];

            if (material < slots.Count && slots[material].Name == name)
                return slots[material];

            return slots.FirstOrDefault(candidate => candidate.Name == name);
        }

        public ModelPaint GetPaint(in FrameContext time)
        {
            var paint = ModelPaint.Default with
            {
                Glow = Glow.GetFloat(time) / 100f,
                UvScale = new Vector2(MathF.Max(PatternScale.GetFloat(time) / 100f, 1e-4f)),
                UvOffset = new Vector2(PatternX.GetFloat(time) / 100f, PatternY.GetFloat(time) / 100f),
                UvRotation = float.DegreesToRadians(PatternSpin.GetFloat(time)),
            };

            if (IsUnlit)
                return paint;

            return paint with
            {
                ToonSteps = ToonSteps,
                ToonShift = ToonShift.GetFloat(time) / 100f,
                ToonFeather = ToonFeather.GetFloat(time) / FeatherSpan,
                Shade = ShadeColor.ToVector3(),
                Bump = Bump.GetFloat(time) / 100f,
                Metallic = Metallic.GetFloat(time) / 100f,
                Smoothness = Smoothness.GetFloat(time) / 100f,
                Mirror = Mirror.GetFloat(time) / 100f,
            };
        }

        public Matrix4x4 GetLocalMatrix(ModelData model, in FrameContext time) => GetFit(model, time) * GetTurn(time);

        private Matrix4x4 GetFit(ModelData model, in FrameContext time)
        {
            var bounds = model.Bounds;
            var extent = bounds.Max - bounds.Min;
            var longest = MathF.Max(extent.X, MathF.Max(extent.Y, extent.Z));
            var fitted = longest > 1e-9f ? WorldScale.ToWorld(Size.GetFloat(time)) / longest : 1f;
            var scale = IsActualSize ? Scale.GetFloat(time) / 100f : fitted;
            var stretch = Stretch3D.Matrix(scale, ScaleX.GetFloat(time), ScaleY.GetFloat(time), ScaleZ.GetFloat(time));

            return Matrix4x4.CreateTranslation(-bounds.Center) * stretch;
        }

        protected override Shape3DSourceBase Create3DSource(IGraphicsDevicesAndContext devices) => new Model3DSource(devices, this);

        protected override IEnumerable<IAnimatable> GetAnimatables()
            => [.. base.GetAnimatables(), Size, Scale, RotationX, RotationY, RotationZ, ScaleX, ScaleY, ScaleZ, MotionSpeed, MotionStart, Softness, Sway, ToonShift, ToonFeather, Bump, Glow, Metallic, Smoothness, Mirror, PatternScale, PatternX, PatternY, PatternSpin, .. Bones, .. Expressions];

        public IEnumerable<string> GetFiles() => FileItems.Listed([File, MotionFile, .. Materials.Select(slot => slot.Texture)]);

        public void ReplaceFile(string from, string to)
        {
            File = FileItems.Moved(File, from, to);
            MotionFile = FileItems.Moved(MotionFile, from, to);

            foreach (var slot in Materials)
                slot.Texture = FileItems.Moved(slot.Texture, from, to);
        }

        public IEnumerable<TimelineResource> GetResources()
            => [.. FileItems.Listed(File, MotionFile).ToResources(TimelineResourceType.Other), .. FileItems.Listed(Materials.Select(slot => slot.Texture)).ToResources(TimelineResourceType.Image)];

        protected override void SaveSharedData(SharedDataStore store)
        {
            base.SaveSharedData(store);
            store.Save(Json.GetClone(this)!);
        }

        protected override void LoadSharedData(SharedDataStore store)
        {
            if (store.Load<Model3DParameter>() is { } saved)
                CopyFrom(saved);

            base.LoadSharedData(store);
        }

        private void CopyFrom(Model3DParameter saved)
        {
            CopyAnimationsFrom(saved);

            File = saved.File;
            IsActualSize = saved.IsActualSize;
            MotionFile = saved.MotionFile;
            Motion = saved.Motion;
            MotionLoops = saved.MotionLoops;
            Swings = saved.Swings;
            Tint = saved.Tint;
            IsUnlit = saved.IsUnlit;
            IsToon = saved.IsToon;
            ToonLevels = saved.ToonLevels;
            ShadeColor = saved.ShadeColor;
            Tab = saved.Tab;
            Materials = saved.Materials;
            Expressions = saved.Expressions;
            Bones = saved.Bones;
        }
    }
}