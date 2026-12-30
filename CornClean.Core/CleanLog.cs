using System;

namespace CornSystems.CornClean
{
    // The engine has no logger of its own. The host app points Sink at its log
    // (win11op: sessionLog), so skipped files and failures land in the same daily log.
    public static class cleanLog
    {
        public static Action<string> sink { get; set; }

        internal static void write(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            try { sink?.Invoke("[CORNCLEAN] " + message); }
            catch { /* the host's logger must never break a clean */ }
        }

        internal static void write(string tag, Exception ex)
        {
            if (ex != null) write($"[{tag}] {ex.GetType().Name}: {ex.Message}");
        }
    }
}
