using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace YMM43D.PreviewTool.Rendering
{
    internal sealed class ModeBarPainter(ID2D1DeviceContext context, OverlayInk ink)
    {
        private const float Corner = 6f;
        private const float TipGap = 8f;

        private static readonly Color4 Panel = new(0.149f, 0.149f, 0.149f, 0.9f);
        private static readonly Color4 Line = new(1f, 1f, 1f, 0.25f);
        private static readonly Color4 Ink = new(0.925f, 0.925f, 0.925f, 1f);
        private static readonly Color4 Face = new(0.125f, 0.125f, 0.125f, 0.7f);
        private static readonly Color4 Rim = new(1f, 1f, 1f, 0.25f);
        private static readonly Color4 HoverRim = new(1f, 1f, 1f, 0.75f);
        private static readonly Color4 ChosenFace = new(0.118f, 0.533f, 0.898f, 0.8f);
        private static readonly Color4 ChosenRim = new(0.565f, 0.792f, 0.976f, 1f);
        private static readonly Color4 EditFace = new(0.961f, 0.486f, 0f, 0.8f);
        private static readonly Color4 EditRim = new(1f, 0.8f, 0.502f, 1f);

        public void Draw(ModeBarState state, float height)
        {
            var layout = ModeBar.Layout(state);

            context.FillRoundedRectangle(new RoundedRectangle(new Rect(layout.Min.X, layout.Min.Y, layout.Max.X - layout.Min.X, layout.Max.Y - layout.Min.Y), Corner, Corner), ink.Paint(Panel));

            foreach (var y in layout.Separators)
                context.FillRectangle(new Rect(layout.Min.X + 8f, y, layout.Max.X - layout.Min.X - 16f, 1f), ink.Paint(Line));

            foreach (var button in layout.Buttons)
                DrawButton(button, state.Hover == button.Action);

            if (layout.Buttons.FirstOrDefault(button => button.Action == state.Hover) is { } hovered)
                ink.DrawTip(string.Join("\n", hovered.Tip), layout.Max.X + TipGap, false, hovered.Center.Y, height);
        }

        private void DrawButton(ModeBarButton button, bool hovered)
        {
            var fade = button.IsEnabled ? 1f : 0.35f;
            var (face, rim) = button.IsChecked
                ? button.Action is ModeBarAction.Edit or ModeBarAction.Pose ? (EditFace, EditRim) : (ChosenFace, ChosenRim)
                : (Face, hovered && button.IsEnabled ? HoverRim : Rim);
            var radius = button.Size / 2f - 0.5f;
            var ellipse = new Ellipse(button.Center, radius, radius);

            context.FillEllipse(ellipse, ink.Paint(face, fade));
            context.DrawEllipse(ellipse, ink.Paint(rim, fade), 1f);
            ink.DrawIcon(button.Icon, button.Center, button.Size / 2f, Ink, fade);
        }
    }
}
