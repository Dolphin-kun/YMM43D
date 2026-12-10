using YMM43D.Project.Shape;

namespace YMM43D.PreviewTool
{
    internal static class WeightBridge
    {
        public static event Action? Changed;

        private static EditSidebar? sidebar;
        private static Shape3DParameter? shape;

        public static void Attach(EditSidebar editing, Shape3DParameter edited)
        {
            if (ReferenceEquals(sidebar, editing) && ReferenceEquals(shape, edited))
                return;

            sidebar = editing;
            shape = edited;
            Changed?.Invoke();
        }

        public static void Detach(EditSidebar editing)
        {
            if (!ReferenceEquals(sidebar, editing))
                return;

            sidebar = null;
            shape = null;
            Changed?.Invoke();
        }

        public static void Refresh(EditSidebar editing)
        {
            if (ReferenceEquals(sidebar, editing))
                Changed?.Invoke();
        }

        public static EditSidebar? Find(IEnumerable<object?> owners)
            => sidebar is { } found && shape is { } edited && owners.Any(owner => ReferenceEquals(owner, edited)) ? found : null;
    }
}
