using System.Numerics;

namespace YMM43D.PreviewTool
{
    internal readonly record struct SidebarTabsState(IReadOnlyList<SidebarPage> Pages, SidebarPage? Shown, SidebarPage? Hover);

    internal sealed record SidebarTab(SidebarPage Page, Vector2 Min, Vector2 Max, OverlayIcon Icon, bool IsShown, string Tip)
    {
        public bool Contains(Vector2 point) => point.X >= Min.X && point.X <= Max.X && point.Y >= Min.Y && point.Y < Max.Y;
    }

    internal static class SidebarTabs
    {
        private const float Top = 8f;
        private const float Width = 30f;
        private const float ShownWidth = 36f;
        private const float Height = 34f;

        private static readonly OverlayIcon ItemIcon = new("M 8,0.8 L 14.6,4.4 L 14.6,11.6 L 8,15.2 L 1.4,11.6 L 1.4,4.4 Z M 8,2.3 L 3.6,4.7 L 8,7.1 L 12.4,4.7 Z M 2.7,5.7 L 2.7,10.8 L 7.35,13.35 L 7.35,8.25 Z M 13.3,5.7 L 8.65,8.25 L 8.65,13.35 L 13.3,10.8 Z", true);

        private static readonly OverlayIcon BoneIcon = new("M 10.2,4.4 A 2.3,2.3 0 1 1 13,3 A 2.3,2.3 0 1 1 11.6,5.8 L 5.8,11.6 A 2.3,2.3 0 1 1 3,13 A 2.3,2.3 0 1 1 4.4,10.2 Z");

        private static readonly OverlayIcon MeshIcon = new("M 3,3 L 13,3 L 13,13 L 3,13 Z M 4.1,4.1 L 4.1,11.9 L 11.9,11.9 L 11.9,4.1 Z M 4.02,3.18 L 12.82,11.98 L 11.98,12.82 L 3.18,4.02 Z M 1.3,1.3 L 4.7,1.3 L 4.7,4.7 L 1.3,4.7 Z M 11.3,1.3 L 14.7,1.3 L 14.7,4.7 L 11.3,4.7 Z M 11.3,11.3 L 14.7,11.3 L 14.7,14.7 L 11.3,14.7 Z M 1.3,11.3 L 4.7,11.3 L 4.7,14.7 L 1.3,14.7 Z");

        private static readonly OverlayIcon PaintIcon = new("M 8,1.2 A 6.8,6.8 0 1 0 8,14.8 A 1.6,1.6 0 0 0 9.2,12.2 A 1.6,1.6 0 0 1 10.4,9.6 L 12,9.6 A 2.9,2.9 0 0 0 14.8,6.8 A 6.8,5.8 0 0 0 8,1.2 Z M 3,8 A 1.1,1.1 0 1 1 5.2,8 A 1.1,1.1 0 1 1 3,8 Z M 4.6,4.8 A 1.1,1.1 0 1 1 6.8,4.8 A 1.1,1.1 0 1 1 4.6,4.8 Z M 8.6,4.4 A 1.1,1.1 0 1 1 10.8,4.4 A 1.1,1.1 0 1 1 8.6,4.4 Z M 11.2,6.9 A 1.1,1.1 0 1 1 13.4,6.9 A 1.1,1.1 0 1 1 11.2,6.9 Z", true);

        private static readonly OverlayIcon DeformIcon = new("M 1,4 A 7,4 0 0 1 8,4 A 7,4 0 0 0 15,4 L 15,12 A 7,4 0 0 1 8,12 A 7,4 0 0 0 1,12 Z M 2.2,5 L 2.2,10.7 A 7,4 0 0 1 7.4,10.6 L 7.4,5.2 A 7,4 0 0 0 2.2,5 Z M 8.6,5.4 L 8.6,10.9 A 7,4 0 0 0 13.8,11 L 13.8,5.3 A 7,4 0 0 1 8.6,5.4 Z", true);

        public static SidebarTab[] Layout(in SidebarTabsState state, float viewWidth)
        {
            var tabs = new SidebarTab[state.Pages.Count];

            for (var i = 0; i < tabs.Length; i++)
            {
                var page = state.Pages[i];
                var shown = page == state.Shown;
                var top = Top + Height * i;
                var (icon, tip) = Face(page);

                tabs[i] = new SidebarTab(page, new Vector2(viewWidth - (shown ? ShownWidth : Width), top), new Vector2(viewWidth, top + Height), icon, shown, tip);
            }

            return tabs;
        }

        private static (OverlayIcon Icon, string Tip) Face(SidebarPage page) => page switch
        {
            SidebarPage.Bone => (BoneIcon, "ボーン"),
            SidebarPage.Mesh => (MeshIcon, "メッシュ"),
            SidebarPage.Paint => (PaintIcon, "材質"),
            SidebarPage.Deform => (DeformIcon, "変形"),
            _ => (ItemIcon, "アイテム"),
        };
    }
}
