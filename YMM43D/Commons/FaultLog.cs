using System.Collections.Concurrent;
using System.Diagnostics;

namespace YMM43D.Commons
{
    internal static class FaultLog
    {
        private static readonly ConcurrentDictionary<string, bool> told = new();

        public static void Once(string failed, Exception error)
        {
            var text = $"[YMM43DPreviewPlugin] {failed}{error.Message}";

            if (told.TryAdd(text, true))
                Trace.TraceWarning(text);
        }
    }
}