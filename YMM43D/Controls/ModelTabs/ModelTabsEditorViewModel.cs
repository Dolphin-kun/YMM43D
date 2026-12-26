using System.Windows.Input;
using YMM43D.Project.Model;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.ModelTabs
{
    public sealed class ModelTabsEditorViewModel : EditorViewModel
    {
        private readonly Model3DParameter? parameter;

        public bool HasBones => parameter is { HasBones: true };

        public bool HasFaces => parameter is { HasFaces: true };

        public bool ShowsMaterials => parameter is { ShowsMaterials: true };

        public bool ShowsBones => parameter is { ShowsBones: true };

        public bool ShowsFaces => parameter is { ShowsFaces: true };

        public ICommand ChooseCommand { get; }

        public ModelTabsEditorViewModel(ItemProperty[] properties)
            : base(properties)
        {
            parameter = Owners<Model3DParameter>().FirstOrDefault();
            ChooseCommand = new ActionCommand(_ => true, tab => Choose((ModelTab)tab!));
        }

        protected override void OnOwnerChanged(string? name) => Refresh();

        private void Choose(ModelTab tab)
        {
            foreach (var owner in Owners<Model3DParameter>())
                owner.Tab = tab;

            Refresh();
        }

        private void Refresh()
        {
            OnPropertyChanged(nameof(HasBones));
            OnPropertyChanged(nameof(HasFaces));
            OnPropertyChanged(nameof(ShowsMaterials));
            OnPropertyChanged(nameof(ShowsBones));
            OnPropertyChanged(nameof(ShowsFaces));
        }
    }
}
