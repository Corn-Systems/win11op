using System;

namespace CornSystems.CornClean
{
    // The engine has no logger of its own. The host app points Sink at its log
    // (win11op: sessionLog), so skipped files and failures land in the same daily log.
    public static class CleanLog
    {
        public static Action<string> Sink { get; set; }

        internal static void Write(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            try { Sink?.Invoke("[CORNCLEAN] " + message); }
            catch { /* the host's logger must never break a clean */ }
        }

        internal static void Write(string tag, Exception ex)
        {
            if (ex != null) Write($"[{tag}] {ex.GetType().Name}: {ex.Message}");
        }
    }
}
