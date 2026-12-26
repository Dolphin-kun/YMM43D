using YMM43D.Commons;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.ControlPoints
{
    public sealed class ControlPointsEditorViewModel : ListEditorViewModel<ControlPoint3D>
    {
        private const double AppendStep = 100;

        protected override int LeastCount => 2;

        public Animation[] SelectedX => Pick(point => point.X);

        public Animation[] SelectedY => Pick(point => point.Y);

        public Animation[] SelectedZ => Pick(point => point.Z);

        public ControlPointsEditorViewModel(ItemProperty[] properties)
            : base(properties)
        {
            Reload(Owners<IScenePointHandles>().Select(handles => handles.SelectedHandle).FirstOrDefault());
        }

        protected override ControlPoint3D Create() => new();

        protected override void Add()
        {
            var at = HasSelection ? SelectedIndex : Items.Count - 1;

            Edit(list =>
            {
                if (list.Count == 0)
                    return [Create()];

                var from = Math.Min(at, list.Count - 1);
                var made = from + 1 < list.Count ? ControlPoint3D.Between(list[from], list[from + 1]) : ControlPoint3D.After(list[from], AppendStep);

                return list.Insert(from + 1, made);
            }, at + 1);

            ShareSelection();
        }

        protected override void Remove()
        {
            base.Remove();
            ShareSelection();
        }

        protected override void Move(int step)
        {
            base.Move(step);
            ShareSelection();
        }

        protected override void OnSelectionChanged()
        {
            base.OnSelectionChanged();
            OnPropertyChanged(nameof(SelectedX));
            OnPropertyChanged(nameof(SelectedY));
            OnPropertyChanged(nameof(SelectedZ));

            if (!IsReloading)
                ShareSelection();
        }

        protected override void OnOwnerChanged(string? name)
        {
            base.OnOwnerChanged(name);

            if (name == nameof(IScenePointHandles.SelectedHandle) && Owners<IScenePointHandles>().FirstOrDefault() is { SelectedHandle: >= 0 } handles && handles.SelectedHandle < Items.Count)
                SelectedIndex = handles.SelectedHandle;
        }

        private Animation[] Pick(Func<ControlPoint3D, Animation> axis) => [.. Properties.Select(Read).Where(list => SelectedIndex >= 0 && SelectedIndex < list.Count).Select(list => axis(list[SelectedIndex]))];

        private void ShareSelection()
        {
            if (!HasSelection)
                return;

            foreach (var handles in Owners<IScenePointHandles>())
            {
                if (handles.SelectedHandle != SelectedIndex)
                    handles.SelectedHandle = SelectedIndex;
            }
        }
    }
}
