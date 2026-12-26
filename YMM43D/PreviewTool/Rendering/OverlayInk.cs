using System.Globalization;
using System.Numerics;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace YMM43D.PreviewTool.Rendering
{
    internal sealed class OverlayInk(ID2D1DeviceContext context, ID2D1Factory1 factory, IDWriteFactory writer) : IDisposable
    {
        private const string FontName = "Yu Gothic UI";
        private const float FontSize = 12f;
        private const float TipPad = 6f;
        private const float TipWidth = 300f;
        private const float TipMargin = 8f;

        private static readonly Color4 TipBack = new(0f, 0f, 0f, 0.85f);
        private static readonly Color4 TipText = new(0.925f, 0.925f, 0.925f, 1f);

        private readonly IDWriteTextFormat format = writer.CreateTextFormat(FontName, FontWeight.Normal, FontStyle.Normal, FontStretch.Normal, FontSize);
        private readonly Dictionary<OverlayIcon, ID2D1PathGeometry> icons = [];

        public ID2D1SolidColorBrush Brush { get; } = context.CreateSolidColorBrush(TipText);

        public ID2D1SolidColorBrush Paint(Color4 color, float fade = 1f)
        {
            Brush.Color = new Color4(color.R, color.G, color.B, color.A * fade);

            return Brush;
        }

        public void DrawIcon(OverlayIcon shape, Vector2 center, float size, Color4 color, float fade = 1f)
        {
            var icon = Icon(shape);
            var bounds = icon.GetBounds();
            var span = MathF.Max(bounds.Right - bounds.Left, bounds.Bottom - bounds.Top);

            if (span <= 0f)
                return;

            var middle = new Vector2((bounds.Left + bounds.Right) / 2f, (bounds.Top + bounds.Bottom) / 2f);

            context.Transform = Matrix3x2.CreateTranslation(-middle) * Matrix3x2.CreateScale(size / span) * Matrix3x2.CreateTranslation(center);
            context.FillGeometry(icon, Paint(color, fade));
            context.Transform = Matrix3x2.Identity;
        }

        public void DrawTip(string tip, float edge, bool growsLeft, float middle, float height)
        {
            using var text = writer.CreateTextLayout(tip, format, TipWidth, height);

            var metrics = text.Metrics;
            var wide = metrics.Width + TipPad * 2f;
            var tall = metrics.Height + TipPad * 2f;
            var left = growsLeft ? edge - wide : edge;
            var top = Math.Clamp(middle - tall / 2f, TipMargin, MathF.Max(height - tall - TipMargin, TipMargin));

            context.FillRoundedRectangle(new RoundedRectangle(new Rect(left, top, wide, tall), 3f, 3f), Paint(TipBack));
            context.DrawTextLayout(new Vector2(left + TipPad, top + TipPad), text, Paint(TipText));
        }

        public void Dispose()
        {
            foreach (var icon in icons.Values)
                icon.Dispose();

            icons.Clear();
            format.Dispose();
            Brush.Dispose();
        }

        private ID2D1PathGeometry Icon(OverlayIcon icon)
        {
            if (!icons.TryGetValue(icon, out var geometry))
                icons[icon] = geometry = Build(icon);

            return geometry;
        }

        private ID2D1PathGeometry1 Build(OverlayIcon icon)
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
