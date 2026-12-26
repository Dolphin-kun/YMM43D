using YMM43D.Controls.ChoicePicker;
using YMM43D.Graphics.Models;
using YMM43D.Project.Model;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.MotionPicker
{
    public sealed class MotionPickerViewModel(ItemProperty[] properties) : ChoicePickerViewModel<string>(properties)
    {
        protected override IReadOnlyList<NamedChoice<string>> Build() => NamedChoice.Optional("動かさない", Owners<IMotionHost>().SelectMany(Names).Append(Selected));

        private static IEnumerable<string> Names(IMotionHost host) => host.Model is { } model ? ModelMotions.Names(model, host.MotionFile) : [];
    }
}
