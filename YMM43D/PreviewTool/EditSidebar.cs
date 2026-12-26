using System.Numerics;
using YMM43D.PreviewTool.Posing;
using YukkuriMovieMaker.Commons;

namespace YMM43D.PreviewTool
{
    internal sealed class EditSidebar : Bindable
    {
        private Vector3 center;
        private Vector3 cursor;
        private double radius;
        private readonly Dictionary<PreviewContext, SidebarPage> chosen = new()
        {
            [PreviewContext.Object] = SidebarPage.Item,
            [PreviewContext.Pose] = SidebarPage.Bone,
            [PreviewContext.Edit] = SidebarPage.Mesh,
        };

        public event Action<Vector3>? CenterMoved;

        public event Action<Vector3>? CursorMoved;

        public event Action<float>? RadiusChanged;

        public event Action<int>? MaterialAssigned;

        public event Action<int, bool>? MaterialChosen;

        public event Action<int>? KeyChosen;

        public event Action<int, float>? WeightAssigned;

        public event Action<int>? WeightChosen;

        public event Action? WeightsRebuilt;

        public event Action<int>? BoneChosen;

        public EditSidebar()
        {
            AssignMaterialCommand = new ActionCommand(_ => HasSelection && MaterialIndex >= 0, _ => MaterialAssigned?.Invoke(MaterialIndex));
            SelectMaterialCommand = new ActionCommand(_ => MaterialIndex >= 0, _ => MaterialChosen?.Invoke(MaterialIndex, true));
            DeselectMaterialCommand = new ActionCommand(_ => MaterialIndex >= 0, _ => MaterialChosen?.Invoke(MaterialIndex, false));
            AssignWeightCommand = new ActionCommand(_ => HasSelection && BoneIndex >= 0, _ => WeightAssigned?.Invoke(BoneIndex, (float)(Weight / 100)));
            RemoveWeightCommand = new ActionCommand(_ => HasSelection && BoneIndex >= 0, _ => WeightAssigned?.Invoke(BoneIndex, 0f));
            SelectWeightCommand = new ActionCommand(_ => BoneIndex >= 0, _ => WeightChosen?.Invoke(BoneIndex));
            AutoWeightCommand = new ActionCommand(_ => HasBones, _ => WeightsRebuilt?.Invoke());
        }

        public ActionCommand AutoWeightCommand { get; }

        public IReadOnlyList<string> Bones { get; private set => Set(ref field, value, nameof(Bones), nameof(HasBones)); } = [];

        public bool HasBones => Bones.Count > 0;

        public int BoneIndex
        {
            get;
            set
            {
                if (!Set(ref field, value))
                    return;

                RefreshCommands();

                if (value >= 0 && !showing)
                    BoneChosen?.Invoke(value);
            }
        } = -1;

        public double Weight { get; set => Set(ref field, Math.Clamp(value, 0, 100)); } = 100;

        public bool ShowsWeights { get; set => Set(ref field, value); }

        public ActionCommand AssignWeightCommand { get; }

        public ActionCommand RemoveWeightCommand { get; }

        public ActionCommand SelectWeightCommand { get; }

        public IReadOnlyList<string> Materials { get; private set => Set(ref field, value, nameof(Materials), nameof(HasMaterials)); } = [];

        public bool HasMaterials => Materials.Count > 0;

        public int MaterialIndex
        {
            get;
            set
            {
                if (Set(ref field, value))
                    RefreshCommands();
            }
        } = -1;

        public IReadOnlyList<string> ShapeKeys { get; private set => Set(ref field, value, nameof(ShapeKeys), nameof(HasShapeKeys)); } = [];

        public bool HasShapeKeys => ShapeKeys.Count > 1;

        public int ShapeKeyIndex
        {
            get;
            set
            {
                if (Set(ref field, value) && value >= 0 && !showing)
                    KeyChosen?.Invoke(value - 1);
            }
        }

        private bool showing;

        public ActionCommand AssignMaterialCommand { get; }

        public ActionCommand SelectMaterialCommand { get; }

        public ActionCommand DeselectMaterialCommand { get; }

        public BoneFields Bone { get; } = new();

        public ItemFields Item { get; } = new();

        public IReadOnlyList<SidebarPage> Pages { get; private set; } = [SidebarPage.Item];

        public SidebarPage Page { get; private set; }

        public bool ShowsItem => Page is SidebarPage.Item && Item.HasItem;

        public bool ShowsBone => Page is SidebarPage.Bone && Bone.HasBone;

        public bool ShowsMesh => Page is SidebarPage.Mesh;

        public bool ShowsPaint => Page is SidebarPage.Paint;

        public bool ShowsDeform => Page is SidebarPage.Deform;

        public bool IsIdle => (Page is SidebarPage.Item && !Item.HasItem) || (Page is SidebarPage.Bone && !Bone.HasBone);

        public string IdleText => Page is SidebarPage.Bone ? "ボーンを選ぶとパラメーターが表示されます" : "アイテムを選ぶとパラメーターが表示されます";

        public void Choose(SidebarPage page)
        {
            chosen[Context] = page;
            AnnouncePages();
        }

        private PreviewContext Context => IsEditing ? PreviewContext.Edit : IsPosing ? PreviewContext.Pose : PreviewContext.Object;

        private IEnumerable<SidebarPage> Usable()
        {
            yield return SidebarPage.Item;

            if (IsPosing)
                yield return SidebarPage.Bone;

            if (!IsEditing)
                yield break;

            yield return SidebarPage.Mesh;

            if (HasMaterials || IsUv)
                yield return SidebarPage.Paint;

            if (HasShapeKeys || HasBones)
                yield return SidebarPage.Deform;
        }

        private void AnnouncePages()
        {
            var wanted = chosen[Context];

            Pages = [.. Usable()];
            Page = Pages.Contains(wanted) ? wanted : IsEditing ? SidebarPage.Mesh : SidebarPage.Item;
            Announce(nameof(ShowsItem), nameof(ShowsBone), nameof(ShowsMesh), nameof(ShowsPaint), nameof(ShowsDeform), nameof(IsIdle), nameof(IdleText));
        }

        public bool IsEditing { get; private set => Set(ref field, value); }

        public bool IsPosing { get; private set => Set(ref field, value); }

        public AmountRedo? Redo { get; set => Set(ref field, value, nameof(Redo), nameof(HasRedo)); }

        public bool HasRedo => Redo is not null;

        public bool HasSelection { get; private set => Set(ref field, value); }

        public event Action<Vector2>? UvMoved;

        public double CenterX
        {
            get => Math.Round(center.X, 2);
            set => MoveCenter(center with { X = (float)value });
        }

        public double CenterY
        {
            get => Math.Round(center.Y, 2);
            set => MoveCenter(center with { Y = (float)value });
        }

        public double CenterZ
        {
            get => Math.Round(center.Z, 2);
            set => MoveCenter(center with { Z = (float)value });
        }

        public double CursorX
        {
            get => Math.Round(cursor.X, 2);
            set => MoveCursor(cursor with { X = (float)value });
        }

        public double CursorY
        {
            get => Math.Round(cursor.Y, 2);
            set => MoveCursor(cursor with { Y = (float)value });
        }

        public double CursorZ
        {
            get => Math.Round(cursor.Z, 2);
            set => MoveCursor(cursor with { Z = (float)value });
        }

        public string HiddenText { get; private set => Set(ref field, value, nameof(HiddenText), nameof(HasHidden)); } = string.Empty;

        public bool HasHidden => HiddenText.Length > 0;

        public void ShowHidden(string text)
        {
            if (text != HiddenText)
                HiddenText = text;
        }

        public bool IsUv { get; private set => Set(ref field, value); }

        public bool HasUvSelection { get; private set => Set(ref field, value); }

        public double UvU
        {
            get => Math.Round(uvCenter.X, 4);
            set => MoveUv(uvCenter with { X = (float)value });
        }

        public double UvV
        {
            get => Math.Round(uvCenter.Y, 4);
            set => MoveUv(uvCenter with { Y = (float)value });
        }

        private Vector2 uvCenter;

        private void MoveCenter(Vector3 to)
        {
            center = to;
            Announce(nameof(CenterX), nameof(CenterY), nameof(CenterZ));
            CenterMoved?.Invoke(to);
        }

        private void MoveCursor(Vector3 to)
        {
            cursor = to;
            Announce(nameof(CursorX), nameof(CursorY), nameof(CursorZ));
            CursorMoved?.Invoke(to);
        }

        private void MoveUv(Vector2 to)
        {
            uvCenter = to;
            Announce(nameof(UvU), nameof(UvV));
            UvMoved?.Invoke(to);
        }

        private void Announce(params string[] names)
        {
            foreach (var name in names)
                OnPropertyChanged(name);
        }

        public bool IsProportional { get; private set => Set(ref field, value); }

        public double Radius
        {
            get => radius;
            set
            {
                if (value <= 0)
                    return;

                radius = value;
                OnPropertyChanged(nameof(Radius));
                RadiusChanged?.Invoke((float)value);
            }
        }

        public void Show(bool editing, Vector3? chosenCenter, Vector3 cursorAt, float? reach, IReadOnlyList<string> materials, IReadOnlyList<string> keys, int activeKey, bool uv, Vector2? uvAt, IReadOnlyList<string> bones, int chosenBone)
        {
            if (uv && !IsUv)
                chosen[PreviewContext.Edit] = SidebarPage.Paint;

            IsEditing = editing;
            IsUv = uv;
            HasUvSelection = uvAt is not null;

            if (uvAt is { } placedUv && placedUv != uvCenter)
            {
                uvCenter = placedUv;
                Announce(nameof(UvU), nameof(UvV));
            }

            showing = true;

            if (!bones.SequenceEqual(Bones))
                Bones = bones;

            BoneIndex = bones.Count == 0 ? -1 : Math.Clamp(chosenBone, 0, bones.Count - 1);

            if (!keys.SequenceEqual(ShapeKeys))
                ShapeKeys = keys;

            ShapeKeyIndex = keys.Count == 0 ? -1 : Math.Clamp(activeKey + 1, 0, keys.Count - 1);
            showing = false;

            if (HasSelection != chosenCenter is not null)
            {
                HasSelection = chosenCenter is not null;
                RefreshCommands();
            }

            if (!materials.SequenceEqual(Materials))
            {
                var keep = MaterialIndex;

                Materials = materials;
                MaterialIndex = materials.Count == 0 ? -1 : Math.Clamp(keep, 0, materials.Count - 1);
            }

            if (chosenCenter is { } placed && placed != center)
            {
                center = placed;
                OnPropertyChanged(nameof(CenterX));
                OnPropertyChanged(nameof(CenterY));
                OnPropertyChanged(nameof(CenterZ));
            }

            if (cursorAt != cursor)
            {
                cursor = cursorAt;
                OnPropertyChanged(nameof(CursorX));
                OnPropertyChanged(nameof(CursorY));
                OnPropertyChanged(nameof(CursorZ));
            }

            IsProportional = reach is not null;

            if (reach is { } shown && Math.Abs(Math.Round(shown, 1) - radius) > 1e-6)
            {
                radius = Math.Round(shown, 1);
                OnPropertyChanged(nameof(Radius));
            }
        }

        public void ShowBone(bool posing, PreviewBone? bone)
        {
            IsPosing = posing;
            Bone.Show(bone);
            AnnouncePages();
        }

        private void RefreshCommands()
        {
            AssignMaterialCommand.RaiseCanExecuteChanged();
            SelectMaterialCommand.RaiseCanExecuteChanged();
            DeselectMaterialCommand.RaiseCanExecuteChanged();
            AssignWeightCommand.RaiseCanExecuteChanged();
            RemoveWeightCommand.RaiseCanExecuteChanged();
            SelectWeightCommand.RaiseCanExecuteChanged();
            AutoWeightCommand.RaiseCanExecuteChanged();
            WeightBridge.Refresh(this);
        }
    }
}
