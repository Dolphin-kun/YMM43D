using System.Collections.Immutable;
using System.ComponentModel;
using System.Numerics;
using System.ComponentModel.DataAnnotations;
using System.Windows.Media;
using YMM43D.Graphics.Meshes;
using YMM43D.Commons;
using YMM43D.Controls.MaterialSlots;
using YMM43D.Controls.ModifierStack;
using YMM43D.Controls.ShapeBones;
using YMM43D.Controls.ShapeKeys;
using YMM43D.Controls.SolidPicker;
using YMM43D.Graphics.Models;
using YMM43D.Player;
using YMM43D.Plugin;
using YMM43D.Project.Model;
using YMM43D.Project.Shape.Modifiers;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Controls;
using YukkuriMovieMaker.ItemEditor.CustomVisibilityAttributes;
using YukkuriMovieMaker.Json;
using YukkuriMovieMaker.Project;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.Project.Shape
{
    internal sealed class Shape3DParameter(SharedDataStore? sharedData) : ShapeParameter3DBase(sharedData), ISceneRotation3D, IBoneHost, IBoneSource, IFileItem
    {
        private const string Body = "";
        private const string Rotation = "3D回転";
        private const string Paint = "色";
        private const string Modify = "モディファイア";
        private const string Keys = "シェイプキー";
        private const string Rig = "ボーン";
        private const int AppliedFps = 60;
        private const float Softness = 1f;
        private const float Sway = 2f;

        [Display(GroupName = Body, Name = "形", Description = "描く立体の種類")]
        [SolidPicker]
        public SolidKind Solid
        {
            get;
            set
            {
                Set(ref field, value, nameof(Solid), nameof(GroupCount), nameof(IsCurved), nameof(IsTorus));
                plain = null;
            }
        } = SolidKind.Cube;

        [Display(GroupName = Body, Name = "サイズ", Description = "いちばん長い差し渡しの長さで、立方体では一辺の長さ")]
        [AnimationSlider("F1", "px", 0, 500)]
        public Animation Size { get; } = new(100, 0, 100000);

        [Display(GroupName = Body, Name = "分割数", Description = "丸い形を作る面の細かさで、細かくするほど重くなります")]
        [TextBoxSlider("F0", "", Primitives.MinSegments, 64)]
        [ShowPropertyEditorWhen(nameof(IsCurved), true)]
        public int Segments
        {
            get;
            set
            {
                Set(ref field, Math.Clamp(value, Primitives.MinSegments, Primitives.MaxSegments));
                plain = null;
            }
        } = Solids.DefaultSegments;

        [Display(GroupName = Body, Name = "太さ", Description = "輪の太さで、100% で穴が無くなります")]
        [TextBoxSlider("F0", "%", 5, 100)]
        [ShowPropertyEditorWhen(nameof(IsTorus), true)]
        public int Thickness
        {
            get;
            set
            {
                Set(ref field, Math.Clamp(value, 1, 100));
                plain = null;
            }
        } = Solids.DefaultThickness;

        public ImmutableArray<float> MeshPoints
        {
            get;
            set { Set(ref field, value.IsDefault ? [] : value, nameof(MeshPoints), nameof(HasMesh)); Forget(); }
        } = [];

        public ImmutableArray<int> MeshFaces
        {
            get;
            set { Set(ref field, value.IsDefault ? [] : value, nameof(MeshFaces), nameof(HasMesh)); Forget(); }
        } = [];

        public ImmutableArray<int> MeshSides
        {
            get;
            set { Set(ref field, value.IsDefault ? [] : value, nameof(MeshSides), nameof(HasMesh)); Forget(); }
        } = [];

        public ImmutableArray<int> MeshGroups
        {
            get;
            set { Set(ref field, value.IsDefault ? [] : value, nameof(MeshGroups), nameof(HasMesh)); Forget(); }
        } = [];

        public ImmutableArray<int> MeshSmooth
        {
            get;
            set { Set(ref field, value.IsDefault ? [] : value, nameof(MeshSmooth), nameof(HasMesh)); Forget(); }
        } = [];

        public ImmutableArray<int> MeshLoose
        {
            get;
            set { Set(ref field, value.IsDefault ? [] : value, nameof(MeshLoose), nameof(HasMesh)); Forget(); }
        } = [];

        public ImmutableArray<float> MeshMarks
        {
            get;
            set { Set(ref field, value.IsDefault ? [] : value, nameof(MeshMarks), nameof(HasMesh)); Forget(); }
        } = [];

        public ImmutableArray<float> MeshUvs
        {
            get;
            set { Set(ref field, value.IsDefault ? [] : value, nameof(MeshUvs), nameof(HasMesh)); Forget(); }
        } = [];

        public ImmutableArray<float> MeshKeys
        {
            get;
            set { Set(ref field, value.IsDefault ? [] : value); Forget(); }
        } = [];

        public ImmutableArray<float> MeshWeights
        {
            get;
            set { Set(ref field, value.IsDefault ? [] : value); Forget(); }
        } = [];

        public bool HasMesh => MeshPoints.Length >= 3;

        private MeshTopology? edited;
        private MeshTopology? shown;
        private Writing? writing;
        private int meshVersion;
        private (MeshTopology Basis, float[] Weights, MeshTopology Mixed)? mixed;
        private MeshTopology? plain;

        private readonly ShapeEvaluator baked = new();
        private readonly ShapeEvaluator trimmed = new();
        private readonly ShapeEvaluator bare = new();
        private readonly ShapeEvaluator exported = new();

        private readonly PoseCache poses = new();
        private readonly BonePosing posing = new();
        private readonly ModelSwing springs = new();
        private readonly Lock armatureGate = new();
        private Armed? armed;
        private int boneVersion;

        [Display(GroupName = Rotation, Name = "X")]
        [AnimationSlider("F1", "°", -360, 360)]
        public Animation RotationX { get; } = new(0, -100000, 100000);

        [Display(GroupName = Rotation, Name = "Y")]
        [AnimationSlider("F1", "°", -360, 360)]
        public Animation RotationY { get; } = new(0, -100000, 100000);

        [Display(GroupName = Rotation, Name = "Z")]
        [AnimationSlider("F1", "°", -360, 360)]
        public Animation RotationZ { get; } = new(0, -100000, 100000);

        [Display(GroupName = Paint, Name = "塗り", Description = "全体を1色で塗るか、面ごとに色を変えるか")]
        [EnumComboBox]
        public CubeFill Fill { get; set => Set(ref field, value, nameof(Fill), nameof(IsSolidColor), nameof(UsesMaterials), nameof(ShowsGloss)); } = CubeFill.Solid;

        [Display(GroupName = Paint, Name = "陰影", Description = "光源にしたがって陰影をつけます")]
        [ToggleSlider]
        public bool IsLit { get => !IsUnlit; set => IsUnlit = !value; }

        public bool IsUnlit { get; set => Set(ref field, value, nameof(IsUnlit), nameof(IsLit), nameof(ShowsGloss)); }

        [Display(GroupName = Paint, Name = "自動スムーズ", Description = "なめらかに見せる面のうち、決めた角度よりきつく折れた辺だけを硬い角として残します")]
        [ToggleSlider]
        public bool AutoSmooth { get; set => Set(ref field, value, nameof(AutoSmooth)); }

        [Display(GroupName = Paint, Name = "スムーズ角度", Description = "これより緩く折れた辺はなめらかに、きつく折れた辺は硬く見せます")]
        [TextBoxSlider("F0", "°", 0, 180)]
        [ShowPropertyEditorWhen(nameof(AutoSmooth), true)]
        public double SmoothAngle { get; set => Set(ref field, Math.Clamp(value, 0, 180)); } = 30;

        [Display(GroupName = Modify, Name = "")]
        [ModifierStackEditor]
        public ImmutableList<ShapeModifier> Modifiers { get; set => Set(ref field, value); } = [];

        [Display(GroupName = Keys, Name = "")]
        [ShapeKeysEditor]
        public ImmutableList<ShapeKey> ShapeKeys { get; set => Set(ref field, value); } = [];

        public int ActiveShapeKey
        {
            get;
            set
            {
                SetWithoutUndoRedo(ref field, value);
                shown = null;
            }
        } = -1;

        [Display(GroupName = Rig, Name = "")]
        [ShapeBonesEditor]
        public ImmutableList<ShapeBone> Bones
        {
            get;
            set
            {
                foreach (var bone in field)
                {
                    bone.PropertyChanged -= OnBoneChanged;
                    bone.Renamed -= OnBoneRenamed;
                }

                Set(ref field, value, nameof(Bones), nameof(HasBones));
                TouchBones();

                foreach (var bone in field)
                {
                    bone.PropertyChanged += OnBoneChanged;
                    bone.Renamed += OnBoneRenamed;
                }
            }
        } = [];

        public ImmutableList<ModelBonePose> BonePoses { get; set => Set(ref field, value); } = [];

        public bool HasBones => Bones.Count > 0;

        private void OnBoneChanged(object? sender, PropertyChangedEventArgs e) => TouchBones();

        private void TouchBones()
        {
            boneVersion++;
            OnPropertyChanged(nameof(IModelHost.Model));
        }

        private void OnBoneRenamed(ShapeBone bone, string before)
        {
            if (before.Length == 0)
                return;

            foreach (var other in Bones)
            {
                if (!ReferenceEquals(other, bone) && other.Parent == before)
                    other.Parent = bone.Name;
            }

            if (BonePoses.FirstOrDefault(pose => pose.Name == before) is { } kept)
                BonePoses = BonePoses.Replace(kept, kept.Copied(bone.Name));
        }

        private ModelData? Armature
        {
            get
            {
                lock (armatureGate)
                {
                    if (armed is not { } known || known.Version != boneVersion)
                        armed = known = new Armed(boneVersion, ShapeArmature.Build(Bones));

                    return known.Model;
                }
            }
        }

        ModelData? IModelHost.Model => Armature;

        ImmutableList<ModelBonePose> IBoneHost.Poses { get => BonePoses; set => BonePoses = value; }

        BonePosing IBoneHost.Posing => posing;

        bool IBoneSource.IsSwinging => HasBones && BonePoses.Any(pose => pose.Swings);

        internal Matrix4x4[]? GetPose(ModelData model, in FrameContext time, Matrix4x4? world = null)
            => springs.Apply(model, BonePoses, poses.Get(model, null, 0f, posing.Draft ?? BonePoses, time), time, world, Softness, Sway);

        void IBoneSource.Swing(in FrameContext time, in Matrix4x4 world)
        {
            if (Armature is { } model)
                GetPose(model, time, GetLocalMatrix(time) * world);
        }

        private Matrix4x4[]? SkinAt(in FrameContext time) => Armature is { } model ? ModelPose.Skin(model, GetPose(model, time)) : null;

        IReadOnlyList<Matrix4x4>? IBoneSource.GetPose(in FrameContext time) => !IsEditing && Armature is { } model ? GetPose(model, time) : null;

        public override void Repoint(string from, string to)
        {
            base.Repoint(from, to);

            foreach (var modifier in Modifiers.OfType<BooleanModifier>().Where(modifier => modifier.TargetId == from))
                modifier.TargetId = to;
        }

        internal void AddBone(ShapeBone bone)
        {
            if (HoldsWeights(out var count))
                MeshWeights = MeshWeights.AddRange(new float[count]);

            Bones = Bones.Add(bone);
        }

        internal void RemoveBone(int index)
        {
            if (index < 0 || index >= Bones.Count)
                return;

            if (HoldsWeights(out var count))
                MeshWeights = MeshWeights.RemoveRange(index * count, count);

            var removed = Bones[index];

            Bones = Bones.RemoveAt(index);

            if (Bones.Any(bone => bone.Name == removed.Name))
                return;

            foreach (var child in Bones.Where(bone => bone.Parent == removed.Name))
                child.Parent = removed.Parent;

            BonePoses = BonePoses.RemoveAll(pose => pose.Name == removed.Name);
        }

        internal void MoveBone(int from, int to)
        {
            if (from < 0 || to < 0 || from >= Bones.Count || to >= Bones.Count || from == to)
                return;

            if (HoldsWeights(out var count))
                MeshWeights = MeshLists.SwapBlocks(MeshWeights, from, to, count);

            Bones = Bones.SetItem(from, Bones[to]).SetItem(to, Bones[from]);
        }

        private bool HoldsWeights(out int pointCount)
        {
            pointCount = MeshPoints.Length / 3;

            return HasMesh && Bones.Count > 0 && MeshWeights.Length == Bones.Count * pointCount;
        }

        internal void AutoWeights()
        {
            if (Bones.Count == 0)
                return;

            MeshWeights = MeshLists.FromWeights(ShapeArmature.AutoWeights(Basis(), Bones));
        }

        internal void SetWeights(IReadOnlyCollection<int> vertices, int bone, float weight)
        {
            if (bone < 0 || bone >= Bones.Count)
                return;

            var basis = Basis();
            var weights = basis.Weights is { } known && known.Length == Bones.Count ? known.Select(one => (float[])one.Clone()).ToArray() : [.. Bones.Select(_ => new float[basis.Points.Length])];

            foreach (var vertex in vertices)
            {
                if (vertex >= 0 && vertex < basis.Points.Length)
                    weights[bone][vertex] = weight;
            }

            MeshWeights = MeshLists.FromWeights(weights);
        }

        internal bool IsEditing { get; set; }

        internal bool UsesEditedGeometry => HasMesh || AutoSmooth || Modifiers.Any(modifier => modifier.IsEnabled);

        internal Func<string, int, BooleanTarget?>? Targets { get; set; }

        internal void AimTargets(in GroupLookup groups, IVideoItem owner)
            => Targets = Modifiers.Any(modifier => modifier is BooleanModifier { IsEnabled: true }) ? BooleanTargets.Resolve(groups, owner, this) : null;

        [Display(GroupName = Paint, Name = "つや", Description = "光が映り込んだ明るい点の強さ")]
        [AnimationSlider("F0", "%", 0, 100)]
        [ShowPropertyEditorWhen(nameof(ShowsGloss), true)]
        public Animation Gloss { get; } = new(0, 0, 1000);

        [Display(GroupName = Paint, Name = "つやの鋭さ", Description = "映り込んだ明るい点の締まり具合")]
        [AnimationSlider("F0", "%", 0, 100)]
        [ShowPropertyEditorWhen(nameof(ShowsGloss), true)]
        public Animation GlossSharpness { get; } = new(50, 0, 100);

        public bool ShowsGloss => !IsUnlit && !UsesMaterials;

        [Display(GroupName = Paint, Name = "色", Description = "立体の色")]
        [ColorPicker]
        [ShowPropertyEditorWhen(nameof(IsSolidColor), true)]
        public Color Color { get => color; set => Set(ref color, value); }
        private Color color = Colors.White;

        [Display(AutoGenerateField = true)]
        public ImmutableList<FaceColor> FaceColors { get; set => Set(ref field, value); } = [];

        public ImmutableList<Color> StoredFaceColors { get; set => Set(ref field, value); } = [];

        public bool IsSolidColor => Fill == CubeFill.Solid;

        [Display(GroupName = Paint, Name = "")]
        [MaterialSlotsEditor]
        [ShowPropertyEditorWhen(nameof(UsesMaterials), true)]
        public ImmutableList<ShapeMaterial> Materials { get; set => Set(ref field, value); } = [];

        public bool UsesMaterials => Fill == CubeFill.Material;

        internal IReadOnlyList<ShapeMaterial> ShownMaterials => UsesMaterials && Materials.Count > 0 ? Materials : [];

        public bool IsCurved => Solids.IsCurved(Solid);

        public bool IsTorus => Solid == SolidKind.Torus;

        internal int GroupCount => Solids.GroupCountOf(Solid);

        internal IReadOnlyList<Color> ResolvedColors => Fill == CubeFill.Solid ? [Color] : FaceColors.Count > 0 ? [.. FaceColors.Select(f => f.Color)] : StoredFaceColors;

        public Shape3DParameter() : this(null)
        {
        }

        public override async ValueTask EndEditAsync()
        {
            await base.EndEditAsync();

            SyncFaceColors();
            SyncMaterials();
        }

        internal SurfaceGloss GetGloss(in FrameContext time) => IsUnlit ? SurfaceGloss.None : SurfaceGloss.FromPercent(Gloss.GetFloat(time), GlossSharpness.GetFloat(time));

        internal Matrix4x4 GetLocalMatrix(in FrameContext time) => GetFit(time) * GetTurn(time);

        public Matrix4x4 GetFit(in FrameContext time) => Matrix4x4.CreateScale(WorldScale.ToWorld(Size.GetFloat(time)));

        internal MeshTopology ShownMesh()
        {
            if (writing is { } busy)
                return busy.Display;

            if (!HasMesh)
                return plain ??= MeshTopology.FromGeometry(Solids.Get(Solid, Segments, Thickness));

            if (shown is { } known)
                return known;

            var version = meshVersion;
            var basis = StoredBasis();
            var display = ActiveKeyOf(basis) is { } key ? basis.WithPoints(Shifted(basis.Points, key, 1f)) : basis;

            if (version == meshVersion)
                shown = display;

            return display;
        }

        private MeshTopology StoredBasis()
        {
            if (writing is { } busy)
                return busy.Basis;

            if (edited is { } known)
                return known;

            var version = meshVersion;
            var read = ReadMesh();

            if (version == meshVersion)
                edited = read;

            return read;
        }

        private void Write(MeshTopology basis, MeshTopology display, Action store)
        {
            writing = new Writing(basis, display);

            try
            {
                store();
            }
            finally
            {
                edited = basis;
                shown = display;
                writing = null;
            }
        }

        private sealed record Writing(MeshTopology Basis, MeshTopology Display);

        private sealed record Armed(int Version, ModelData? Model);

        private Vector3[]? ActiveKeyOf(MeshTopology mesh)
            => mesh.Keys is { } keys && ActiveShapeKey >= 0 && ActiveShapeKey < keys.Length ? keys[ActiveShapeKey] : null;

        private static Vector3[] Shifted(Vector3[] points, Vector3[] offsets, float amount)
        {
            var moved = (Vector3[])points.Clone();

            for (var i = 0; i < moved.Length; i++)
                moved[i] += offsets[i] * amount;

            return moved;
        }

        private MeshTopology Mixed(in FrameContext time)
        {
            if (IsEditing || !HasMesh)
                return ShownMesh();

            var basis = StoredBasis();

            if (basis.Keys is not { } keys)
                return basis;

            var weights = new float[keys.Length];

            for (var k = 0; k < keys.Length && k < ShapeKeys.Count; k++)
                weights[k] = ShapeKeys[k].Value.GetFloat(time) / 100f;

            if (weights.All(weight => weight == 0f))
                return basis;

            if (mixed is { } known && ReferenceEquals(known.Basis, basis) && known.Weights.SequenceEqual(weights))
                return known.Mixed;

            var points = basis.Points;

            for (var k = 0; k < keys.Length; k++)
            {
                if (weights[k] != 0f)
                    points = Shifted(points, keys[k], weights[k]);
            }

            var made = basis.WithPoints(points);

            mixed = (basis, weights, made);

            return made;
        }

        internal void AddShapeKey()
        {
            var basis = Basis();

            MeshKeys = MeshKeys.AddRange(new float[basis.Points.Length * 3]);
            ShapeKeys = ShapeKeys.Add(new ShapeKey { Name = $"キー {ShapeKeys.Count + 1}" });
        }

        internal void RemoveShapeKey(int index)
        {
            if (index < 0 || index >= ShapeKeys.Count)
                return;

            var size = Basis().Points.Length * 3;

            if (MeshKeys.Length >= (index + 1) * size)
                MeshKeys = MeshKeys.RemoveRange(index * size, size);

            ShapeKeys = ShapeKeys.RemoveAt(index);
            ActiveShapeKey = ActiveShapeKey == index ? -1 : ActiveShapeKey > index ? ActiveShapeKey - 1 : ActiveShapeKey;
        }

        internal void MoveShapeKey(int from, int to)
        {
            if (from < 0 || to < 0 || from >= ShapeKeys.Count || to >= ShapeKeys.Count || from == to)
                return;

            var size = Basis().Points.Length * 3;

            if (MeshKeys.Length == ShapeKeys.Count * size)
                MeshKeys = MeshLists.SwapBlocks(MeshKeys, from, to, size);

            ShapeKeys = ShapeKeys.SetItem(from, ShapeKeys[to]).SetItem(to, ShapeKeys[from]);
            ActiveShapeKey = ActiveShapeKey == from ? to : ActiveShapeKey == to ? from : ActiveShapeKey;
        }

        private MeshTopology Basis()
        {
            EnsureMesh();

            return StoredBasis();
        }

        internal SurfaceGeometry EditedGeometry(in FrameContext time) => baked.Evaluate(Request(null, time, true), !OnScreenThread).Geometry;

        private static bool OnScreenThread => System.Windows.Application.Current?.Dispatcher.CheckAccess() == true;

        internal MeshTopology BareMesh(in FrameContext time) => bare.Evaluate(Request(null, time, false), true).Mesh;

        internal SurfaceGeometry ExportGeometry(in FrameContext time)
        {
            if (!UsesEditedGeometry)
                return Solids.Get(Solid, Segments, Thickness);

            var editing = IsEditing;

            IsEditing = false;

            try
            {
                return exported.Evaluate(Request(null, time, true), true).Geometry;
            }
            finally
            {
                IsEditing = editing;
            }
        }

        internal IReadOnlyList<ShapeSlot> ExportSlots(in FrameContext time)
        {
            if (ShownMaterials is { Count: > 0 } materials)
            {
                var at = time;

                return [.. materials.Select(material => ShapeSlot.Of(material, at))];
            }

            return [.. ResolvedColors.Select((shade, i) => ShapeSlot.Plain($"色 {i + 1}", shade))];
        }

        internal void TakeMaterials(IReadOnlyList<ShapeMaterial> added)
        {
            if (added.Count == 0)
                return;

            if (!UsesMaterials || Materials.Count == 0)
            {
                Materials = [new ShapeMaterial { Name = "材質 1", Color = Color }];
                Fill = CubeFill.Material;
            }

            Materials = Materials.AddRange(added);
        }

        internal bool ApplyModifier(ShapeModifier modifier)
        {
            var index = Modifiers.IndexOf(modifier);

            if (index < 0)
                return false;

            var mesh = EnsureMesh();

            if (modifier.Step(Context(new FrameContext(0, 1, AppliedFps), true)) is { } step)
            {
                var basis = Basis();
                var made = step.Apply(basis.WithKeys(null));

                if (basis.Keys is { } keys)
                {
                    var moved = new Vector3[keys.Length][];

                    for (var k = 0; k < keys.Length; k++)
                    {
                        var shaped = step.Apply(basis.WithKeys(null).WithPoints(Shifted(basis.Points, keys[k], 1f)));

                        if (shaped.Points.Length != made.Points.Length)
                            return false;

                        moved[k] = [.. shaped.Points.Select((point, i) => point - made.Points[i])];
                    }

                    made = made.Carry(basis.WithKeys(null)).WithKeys(moved);
                }
                else
                {
                    made = made.Carry(basis);
                }

                var active = ActiveShapeKey;

                ActiveShapeKey = -1;
                StoreMesh(made);
                ActiveShapeKey = active;
            }

            Modifiers = Modifiers.RemoveAt(index);

            return true;
        }

        private ModifierContext Context(in FrameContext time, bool targets)
        {
            var size = Size.GetFloat(time);

            return new ModifierContext(time, size > 0f ? 1f / size : 0f, targets ? Targets : null, IsEditing ? null : SkinAt(time));
        }

        private ShapeRequest Request(IReadOnlySet<int>? hidden, in FrameContext time, bool targets)
        {
            var cage = Mixed(time);
            var context = Context(time, targets);

            return new ShapeRequest(cage, hidden, SmoothingAngle, [.. Modifiers.Where(modifier => modifier.IsEnabled).Select(modifier => modifier.Step(context)).OfType<ModifierStep>()]);
        }

        private float? SmoothingAngle => AutoSmooth ? float.DegreesToRadians((float)SmoothAngle) : null;

        internal IReadOnlySet<int>? PreviewHidden { get; set; }

        internal SurfaceGeometry? PreviewGeometry(in FrameContext time)
            => PreviewHidden is { Count: > 0 } hidden ? trimmed.Evaluate(Request(hidden, time, true), !OnScreenThread).Geometry : null;

        internal MeshTopology StoreMesh(MeshTopology built)
        {
            if (ShapeKeys.Count > 0 && built.Keys is null && HasMesh)
                built = built.WithKeys(MeshUv.CarriedKeys(built, ShownMesh()));

            if (Bones.Count > 0 && built.Weights is null && HasMesh)
                built = built.WithWeights(MeshUv.CarriedWeights(built, ShownMesh()));

            var display = built;

            if (ActiveKeyOf(built) is { } key)
                built = built.WithPoints(Shifted(built.Points, key, -1f));

            Write(built, display, () =>
            {
                MeshPoints = MeshLists.FromPoints(built.Points);
                MeshFaces = [.. built.Faces.SelectMany(face => face)];
                MeshSides = [.. built.Faces.Select(face => face.Length)];
                MeshGroups = [.. built.Groups];
                MeshSmooth = [.. built.Smooth.Select(one => one ? 1 : 0)];
                MeshLoose = MeshLists.FromEdges(built.LooseEdges);
                MeshMarks = MeshLists.FromMarks(built.Marks);
                MeshUvs = built.Uvs is { } uvs ? MeshLists.FromUvs(uvs) : [];
                MeshKeys = built.Keys is { } keys && ShapeKeys.Count == keys.Length ? MeshLists.FromKeys(keys) : [];
                MeshWeights = built.Weights is { } weights && Bones.Count == weights.Length ? MeshLists.FromWeights(weights) : [];
            });

            return display;
        }

        internal MeshTopology StorePoints(MeshTopology built)
        {
            if (HasMesh && StoredBasis() is { } basis && ActiveKeyOf(basis) is not null && basis.Keys is { } keys && built.Points.Length == basis.Points.Length)
            {
                var changed = (Vector3[][])keys.Clone();

                changed[ActiveShapeKey] = [.. built.Points.Select((point, i) => point - basis.Points[i])];

                var stored = basis.WithKeys(changed);
                var display = stored.WithPoints(built.Points);

                Write(stored, display, () => MeshKeys = MeshLists.FromKeys(changed));

                return display;
            }

            Write(built, built, () => MeshPoints = MeshLists.FromPoints(built.Points));

            return built;
        }

        internal MeshTopology EnsureMesh() => HasMesh ? ShownMesh() : StoreMesh(ShownMesh());

        internal void DropMesh()
        {
            plain = null;

            if (!HasMesh)
                return;

            MeshPoints = [];
            MeshFaces = [];
            MeshSides = [];
            MeshGroups = [];
            MeshSmooth = [];
            MeshLoose = [];
            MeshMarks = [];
            MeshUvs = [];
            MeshKeys = [];
            MeshWeights = [];
            ShapeKeys = [];
            ActiveShapeKey = -1;
        }

        private void Forget()
        {
            meshVersion++;
            edited = null;
            shown = null;
        }

        private MeshTopology ReadMesh()
        {
            var (groups, smooth) = (MeshGroups, MeshSmooth);
            var points = MeshLists.ToPoints(MeshPoints);
            var faces = MeshLists.ToFaces(MeshSides, MeshFaces, points.Length);

            return new MeshTopology(
                points,
                faces,
                [.. faces.Select((_, face) => face < groups.Length ? groups[face] : 0)],
                [.. faces.Select((_, face) => face < smooth.Length && smooth[face] != 0)],
                GroupCount,
                MeshLists.ToEdges(MeshLoose),
                MeshLists.ToMarks(MeshMarks),
                MeshLists.ToUvs(MeshUvs, faces),
                MeshLists.ToKeys(MeshKeys, ShapeKeys.Count, points.Length),
                MeshLists.ToWeights(MeshWeights, Bones.Count, points.Length));
        }

        private void SyncMaterials()
        {
            if (UsesMaterials && Materials.Count == 0)
                Materials = [new ShapeMaterial { Name = "材質 1", Color = Color }];
        }

        private void SyncFaceColors()
        {
            if (Fill != CubeFill.PerFace)
            {
                if (FaceColors.Count == 0)
                    return;

                StoredFaceColors = [.. FaceColors.Select(f => f.Color)];
                FaceColors = [];
                return;
            }

            var current = FaceColors.Count > 0 ? [.. FaceColors.Select(f => f.Color)] : StoredFaceColors;
            var wanted = FaceColor.Fitted(current, GroupCount);

            if (!wanted.SequenceEqual(FaceColors.Select(f => f.Color)))
                FaceColors = [.. wanted.Select(c => new FaceColor { Color = c })];

            if (!wanted.SequenceEqual(StoredFaceColors))
                StoredFaceColors = wanted;
        }

        protected override Shape3DSourceBase Create3DSource(IGraphicsDevicesAndContext devices) => new Shape3DSource(devices, this);

        protected override IEnumerable<IAnimatable> GetAnimatables() => [.. base.GetAnimatables(), Size, RotationX, RotationY, RotationZ, Gloss, GlossSharpness, .. Modifiers, .. Materials, .. ShapeKeys, .. Bones, .. BonePoses];

        public IEnumerable<string> GetFiles() => FileItems.Listed(Materials.SelectMany(material => new[] { material.Image, material.NormalImage }));

        public void ReplaceFile(string from, string to)
        {
            foreach (var material in Materials)
            {
                material.Image = FileItems.Moved(material.Image, from, to);
                material.NormalImage = FileItems.Moved(material.NormalImage, from, to);
            }
        }

        public IEnumerable<TimelineResource> GetResources() => GetFiles().ToResources(TimelineResourceType.Image);

        protected override void SaveSharedData(SharedDataStore store)
        {
            base.SaveSharedData(store);
            store.Save(Json.GetClone(this)!);
        }

        protected override void LoadSharedData(SharedDataStore store)
        {
            if (store.Load<Shape3DParameter>() is { } saved)
                CopyFrom(saved);

            base.LoadSharedData(store);
        }

        private void CopyFrom(Shape3DParameter saved)
        {
            CopyAnimationsFrom(saved);

            Solid = saved.Solid;
            Segments = saved.Segments;
            Thickness = saved.Thickness;
            Fill = saved.Fill;
            IsUnlit = saved.IsUnlit;
            AutoSmooth = saved.AutoSmooth;
            SmoothAngle = saved.SmoothAngle;
            Color = saved.Color;
            FaceColors = saved.FaceColors;
            StoredFaceColors = saved.StoredFaceColors;
            Materials = saved.Materials;
            ShapeKeys = saved.ShapeKeys;
            Bones = saved.Bones;
            BonePoses = saved.BonePoses;
            MeshPoints = saved.MeshPoints;
            MeshFaces = saved.MeshFaces;
            MeshSides = saved.MeshSides;
            MeshGroups = saved.MeshGroups;
            MeshSmooth = saved.MeshSmooth;
            MeshLoose = saved.MeshLoose;
            MeshMarks = saved.MeshMarks;
            MeshUvs = saved.MeshUvs;
            MeshKeys = saved.MeshKeys;
            MeshWeights = saved.MeshWeights;
            Modifiers = saved.Modifiers;
        }
    }
}