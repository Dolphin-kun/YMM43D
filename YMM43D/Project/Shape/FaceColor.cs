using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Windows.Media;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Controls;

namespace YMM43D.Project.Shape
{
    public class FaceColor : Animatable
    {
        private const string Group = "色";

        [Display(GroupName = Group, Name = "面", Description = "面の色で、上から面の並びと同じ順に並びます")]
        [ColorPicker]
        public Color Color { get => color; set => Set(ref color, value); }
        private Color color = Colors.White;

        internal static ImmutableList<Color> Fitted(ImmutableList<Color> colors, int count)
            => colors.Count >= count ? colors.GetRange(0, count) : colors.AddRange(Enumerable.Range(colors.Count, count - colors.Count).Select(face => DefaultAt(face, count)));

        private static Color DefaultAt(int face, int count)
        {
            var level = (byte)(0x60 + 0x9F * face / Math.Max(1, count - 1));

            return Color.FromRgb(level, level, level);
        }

        protected override IEnumerable<IAnimatable> GetAnimatables() => [];
    }
}
