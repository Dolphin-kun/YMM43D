using System.Numerics;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace YMM43D.PreviewTool.Rendering
{
    internal sealed class SidebarTabsPainter(ID2D1DeviceContext context, OverlayInk ink)
    {
        private const float Corner = 5f;
        private const float IconSize = 18f;
        private const float TipGap = 8f;

        public void Draw(in SidebarTabsState state, float width, float height, Color4 back, Color4 fore)
        {
            var tabs = SidebarTabs.Layout(state, width);

            foreach (var tab in tabs)
            {
                var hovered = tab.Page == state.Hover;
                var shape = new RoundedRectangle(new Rect(tab.Min.X + 0.5f, tab.Min.Y + 0.5f, tab.Max.X - tab.Min.X + Corner * 2f, tab.Max.Y - tab.Min.Y - 1f), Corner, Corner);

                context.FillRoundedRectangle(shape, ink.Paint(tab.IsShown ? back : Color4.Lerp(back, new Color4(0f, 0f, 0f, 1f), 0.35f)));
                context.DrawRoundedRectangle(shape, ink.Paint(fore, hovered ? 0.6f : 0.25f), 1f);
                ink.DrawIcon(tab.Icon, new Vector2((tab.Min.X + tab.Max.X) / 2f, (tab.Min.Y + tab.Max.Y) / 2f), IconSize, fore, tab.IsShown || hovered ? 1f : 0.6f);
            }

            foreach (var tab in tabs)
            {
                if (tab.Page == state.Hover)
                    ink.DrawTip(tab.Tip, tab.Min.X - TipGap, true, (tab.Min.Y + tab.Max.Y) / 2f, height);
            }
        }
    }
}
