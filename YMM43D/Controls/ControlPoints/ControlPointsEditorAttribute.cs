using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.ControlPoints
{
    public sealed class ControlPointsEditorAttribute : EditorAttribute<ControlPointsEditor>
    {
        protected override EditorViewModel CreateViewModel(ItemProperty[] properties) => new ControlPointsEditorViewModel(properties);
    }
}
