using YMM43D.Controls.ChoicePicker;
using YMM43D.Project.Shape;
using YukkuriMovieMaker.Commons;

namespace YMM43D.Controls.SolidPicker
{
    public sealed class SolidPickerViewModel(ItemProperty[] properties) : ChoicePickerViewModel<SolidKind>(properties)
    {
        private static readonly NamedChoice<SolidKind>[] solids =
        [
            new(SolidKind.Plane, "平面"),
            new(SolidKind.Cube, "立方体"),
            new(SolidKind.Sphere, "球"),
            new(SolidKind.Cylinder, "円柱"),
            new(SolidKind.Cone, "円錐"),
            new(SolidKind.Torus, "ドーナツ"),
            new(SolidKind.Tetrahedron, "四面体"),
            new(SolidKind.Octahedron, "八面体"),
            new(SolidKind.Dodecahedron, "十二面体"),
            new(SolidKind.Icosahedron, "二十面体"),
        ];

        protected override IReadOnlyList<NamedChoice<SolidKind>> Build() => solids;

        protected override void Write(SolidKind value)
        {
            foreach (var parameter in Owners<Shape3DParameter>())
                parameter.DropMesh();

            base.Write(value);
        }
    }
}
