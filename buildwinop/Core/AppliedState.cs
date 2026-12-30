using System;
using System.Collections.Generic;
using System.Linq;

namespace Win11Optimizer
{
    // Tweak keys applied by this app or detected on the system. The detection scan marks
    // keys from a worker thread while the UI reads and writes them, so every access locks.
    public static class appliedState
    {
        private static readonly object _lock = new();
        private static HashSet<string> _applied = new(StringComparer.OrdinalIgnoreCase);

        public static void load()
        {
            var list = appPaths.loadJson<List<string>>(appPaths.appliedStateFile, "APPLIEDSTATE");
            if (list != null) lock (_lock) _applied = new(list, StringComparer.OrdinalIgnoreCase);
        }

        public static bool isApplied(string tweakKey) { lock (_lock) return _applied.Contains(tweakKey); }
        public static void markApplied(IEnumerable<string> tweakKeys) => update(tweakKeys, true);
        public static void markUndone(IEnumerable<string> tweakKeys)  => update(tweakKeys, false);

        private static void update(IEnumerable<string> keys, bool add)
        {
            lock (_lock)
            {
                foreach (var k in keys) if (add) _applied.Add(k); else _applied.Remove(k);
                appPaths.saveJson(appPaths.appliedStateFile, _applied.ToList(), "APPLIEDSTATE");
            }
        }
    }
}
