using YMM43D.Controls.ChoicePicker;
using YMM43D.Graphics.Models;
using YMM43D.Project.Tachie;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Project;
using YukkuriMovieMaker.Project.Items;

namespace YMM43D.Controls.ExpressionPicker
{
    public sealed class ExpressionPickerViewModel(ItemProperty[] properties) : ChoicePickerViewModel<string>(properties)
    {
        protected override IReadOnlyList<NamedChoice<string>> Build() => NamedChoice.Optional("なし", Models().SelectMany(model => model.Expressions).Select(expression => expression.Name).Append(Selected));

        private IEnumerable<ModelData> Models() => Properties.Select(LookOf).Select(look => ModelLibrary.Find(look?.File)).OfType<ModelData>().Distinct();

        private static Model3DCharacterParameter? LookOf(ItemProperty property)
        {
            if (property.PropertyOwner is Model3DCharacterParameter own)
                return own;

            var character = property.Item switch
            {
                TachieFaceItem face => face.Character,
                VoiceItem voice => voice.Character,
                _ => property.Item as Character,
            };

            return character?.TachieCharacterParameter as Model3DCharacterParameter;
        }
    }
}
