namespace YMM43D.PreviewTool
{
    internal static class ParentBridge
    {
        private static Action? start;

        public static event Action? Changed;

        public static bool IsReady => start is not null;

        public static void Attach(Action starting)
        {
            start = starting;
            Changed?.Invoke();
        }

        public static void Detach(Action starting)
        {
            if (start != starting)
                return;

            start = null;
            Changed?.Invoke();
        }

        public static void Start() => start?.Invoke();
    }
}
