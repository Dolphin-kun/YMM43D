using System.ComponentModel;
using System.Windows.Input;
using YMM43D.Project.Model;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.ModelMaterials
{
    public sealed class ModelMaterialsEditorViewModel : ListViewModel<ModelMaterialSlot>
    {
        private ModelMaterialSlot? watched;

        public ICommand ResetCommand { get; }

        public ICommand ResetAllCommand { get; }

        public string Texture { get => Selected?.Texture ?? string.Empty; set => Write(slot => slot.Texture = value); }

        public ModelSlotBlend Blend { get => Selected?.Blend ?? ModelSlotBlend.Model; set => Write(slot => slot.Blend = value); }

        public double Cutoff { get => Selected?.Cutoff ?? ModelMaterialSlot.DefaultCutoff; set => Write(slot => slot.Cutoff = value); }

        public bool IsMask => Blend == ModelSlotBlend.Mask;

        public ModelMaterialsEditorViewModel(ItemProperty[] properties)
            : base(properties)
        {
            ResetCommand = Command(() => HasSelection, () => Editing(() => Write(slot => slot.Reset())));
            ResetAllCommand = Command(() => Items.Count > 0, () => Editing(ResetAll));
        }

        protected override void OnSelectionChanged()
        {
            watched?.PropertyChanged -= Watched_PropertyChanged;
            watched = Selected;
            watched?.PropertyChanged += Watched_PropertyChanged;

            base.OnSelectionChanged();
            RefreshValues();
        }

        protected override void OnDisposing() => watched?.PropertyChanged -= Watched_PropertyChanged;

        private void Watched_PropertyChanged(object? sender, PropertyChangedEventArgs e) => RefreshValues();

        private void RefreshValues()
        {
            OnPropertyChanged(nameof(Texture));
            OnPropertyChanged(nameof(Blend));
            OnPropertyChanged(nameof(Cutoff));
            OnPropertyChanged(nameof(IsMask));
        }

        private void ResetAll()
        {
            foreach (var slot in Properties.SelectMany(Read))
                slot.Reset();
        }

        private void Write(Action<ModelMaterialSlot> change)
        {
            foreach (var list in Properties.Select(Read))
            {
                if (SelectedIndex >= 0 && SelectedIndex < list.Count && list[SelectedIndex].Name == Selected?.Name)
                    change(list[SelectedIndex]);
            }
        }
    }
}
