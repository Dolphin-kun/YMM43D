using System.Globalization;
using System.Numerics;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace YMM43D.PreviewTool.Rendering
{
    internal sealed class ModeBarPainter(ID2D1DeviceContext context, ID2D1Factory1 factory, IDWriteFactory writer) : IDisposable
    {
        private const string FontName = "Yu Gothic UI";
        private const float FontSize = 12f;
        private const float Corner = 6f;
        private const float TipGap = 8f;
        private const float TipPad = 6f;
        private const float TipWidth = 300f;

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
        private static readonly Color4 TipBack = new(0f, 0f, 0f, 0.85f);

        private readonly ID2D1SolidColorBrush brush = context.CreateSolidColorBrush(Ink);
        private readonly IDWriteTextFormat format = writer.CreateTextFormat(FontName, FontWeight.Normal, FontStyle.Normal, FontStretch.Normal, FontSize);
        private readonly Dictionary<ModeBarIcon, ID2D1PathGeometry> icons = [];

        public void Draw(ModeBarState state, float height)
        {
            var layout = ModeBar.Layout(state);

            Paint(Panel);
            context.FillRoundedRectangle(new RoundedRectangle(new Rect(layout.Min.X, layout.Min.Y, layout.Max.X - layout.Min.X, layout.Max.Y - layout.Min.Y), Corner, Corner), brush);

            Paint(Line);

            foreach (var y in layout.Separators)
                context.FillRectangle(new Rect(layout.Min.X + 8f, y, layout.Max.X - layout.Min.X - 16f, 1f), brush);

            foreach (var button in layout.Buttons)
                DrawButton(button, state.Hover == button.Action);

            if (layout.Buttons.FirstOrDefault(button => button.Action == state.Hover && button.IsEnabled) is { } hovered)
                DrawTip(hovered, layout.Max.X + TipGap, height);
        }

        public void Dispose()
        {
            foreach (var icon in icons.Values)
                icon.Dispose();

            icons.Clear();
            format.Dispose();
            brush.Dispose();
        }

        private void DrawButton(ModeBarButton button, bool hovered)
        {
            var fade = button.IsEnabled ? 1f : 0.35f;
            var (face, rim) = button.IsChecked
                ? button.Action is ModeBarAction.Edit ? (EditFace, EditRim) : (ChosenFace, ChosenRim)
                : (Face, hovered && button.IsEnabled ? HoverRim : Rim);
            var radius = button.Size / 2f - 0.5f;
            var ellipse = new Ellipse(button.Center, radius, radius);

            Paint(face, fade);
            context.FillEllipse(ellipse, brush);

            Paint(rim, fade);
            context.DrawEllipse(ellipse, brush, 1f);

            var icon = Icon(button.Icon);
            var bounds = icon.GetBounds();
            var span = MathF.Max(bounds.Right - bounds.Left, bounds.Bottom - bounds.Top);

            if (span <= 0f)
                return;

            var scale = button.Size / 2f / span;
            var middle = new Vector2((bounds.Left + bounds.Right) / 2f, (bounds.Top + bounds.Bottom) / 2f);

            context.Transform = Matrix3x2.CreateTranslation(-middle) * Matrix3x2.CreateScale(scale) * Matrix3x2.CreateTranslation(button.Center);
            Paint(Ink, fade);
            context.FillGeometry(icon, brush);
            context.Transform = Matrix3x2.Identity;
        }

        private void DrawTip(ModeBarButton button, float left, float height)
        {
            using var text = writer.CreateTextLayout(string.Join("\n", button.Tip), format, TipWidth, height);

            var metrics = text.Metrics;
            var tall = metrics.Height + TipPad * 2f;
            var top = Math.Clamp(button.Center.Y - tall / 2f, ModeBar.Top, MathF.Max(height - tall - ModeBar.Top, ModeBar.Top));

            Paint(TipBack);
            context.FillRoundedRectangle(new RoundedRectangle(new Rect(left, top, metrics.Width + TipPad * 2f, tall), 3f, 3f), brush);

            Paint(Ink);
            context.DrawTextLayout(new Vector2(left + TipPad, top + TipPad), text, brush);
        }

        private void Paint(Color4 color, float fade = 1f) => brush.Color = new Color4(color.R, color.G, color.B, color.A * fade);

        private ID2D1PathGeometry Icon(ModeBarIcon icon)
        {
            if (!icons.TryGetValue(icon, out var geometry))
                icons[icon] = geometry = Build(icon);

            return geometry;
        }

        private ID2D1PathGeometry Build(ModeBarIcon icon)
        {
            var geometry = factory.CreatePathGeometry();
            var tokens = icon.Figures.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries);
            var at = 0;
            var open = false;

            float Number() => float.Parse(tokens[at++], CultureInfo.InvariantCulture);

            Vector2 Point() => new(Number(), Number());

            using var sink = geometry.Open();

            sink.SetFillMode(icon.IsEvenOdd ? FillMode.Alternate : FillMode.Winding);

            while (at < tokens.Length)
            {
                switch (tokens[at++])
                {
                    case "M":
                        if (open)
                            sink.EndFigure(FigureEnd.Open);

                        sink.BeginFigure(Point(), FigureBegin.Filled);
                        open = true;
                        break;

                    case "L":
                        sink.AddLine(Point());
                        break;

                    case "A":
                        var size = Point();
                        var angle = Number();
                        var large = Number() != 0f;
                        var sweep = Number() != 0f;

                        sink.AddArc(new ArcSegment
                        {
                            Size = new Size(size.X, size.Y),
                            RotationAngle = angle,
                            ArcSize = large ? ArcSize.Large : ArcSize.Small,
                            SweepDirection = sweep ? SweepDirection.Clockwise : SweepDirection.CounterClockwise,
                            Point = Point(),
                        });
                        break;

                    case "Z":
                        sink.EndFigure(FigureEnd.Closed);
                        open = false;
                        break;
                }
            }

            if (open)
                sink.EndFigure(FigureEnd.Open);

            sink.Close();

            return geometry;
        }
    }
}
