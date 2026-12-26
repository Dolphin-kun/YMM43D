using System.Windows.Controls.Primitives;
using System.Windows.Input;
using YukkuriMovieMaker.Settings;

namespace YMM43D.Controls
{
    public sealed class ListGrip : Thumb
    {
        private const double Least = 60;
        private const double Most = 600;

        public ListGrip()
        {
            Height = 4;
            Opacity = 0;
            Cursor = Cursors.SizeNS;
            DragDelta += Grip_DragDelta;
        }

        private static void Grip_DragDelta(object sender, DragDeltaEventArgs e)
        {
            var sizes = EffectEditorSettings.Default.VideoEditorSize;

            sizes.ListHeight = Math.Clamp(sizes.ListHeight + e.VerticalChange, Least, Most);
        }
    }
}
