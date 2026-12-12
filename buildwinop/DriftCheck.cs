using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Win11Optimizer
{
    // ── "REVERTED BY WINDOWS" CHECK ──────────────────────────────────────────
    // Feature updates, Settings resets and some cumulative updates quietly put Windows defaults
    // back. On every launch this compares the tweaks the app applied (applied_tweaks.json) with
    // what the live system shows, and lists the ones that are no longer in effect so they can be
    // re-applied in one click (GUI) or with --reapply (CLI / a scheduled task).
    public static class driftCheck
    {
        public sealed record result(List<tweakEntry> reverted, int lastBuild, int currentBuild)
        {
            public bool windowsUpdated => lastBuild > 0 && currentBuild > 0 && lastBuild != currentBuild;
        }

        // Slow (reads services and the power plan) — call from a background thread.
        public static result run()
        {
            var reverted = tweakCatalog.all
                .Where(t => appliedState.isApplied(t.tweakKey) && tweakCatalog.buildBlock(t) == null)
                .Where(t =>
                {
                    try { return tweakDetector.check(t.tweakKey) == false; }   // null = can't tell → never reported
                    catch (Exception ex) { sessionLog.write("DRIFT " + t.tweakKey, ex); return false; }
                })
                .ToList();

            int last = readLastBuild();
            if (winVersion.build > 0 && last != winVersion.build) writeLastBuild(winVersion.build);
            if (reverted.Count > 0) sessionLog.write($"DRIFT: {reverted.Count} applied tweak(s) no longer in effect: {string.Join(", ", reverted.Select(t => t.tweakKey))}");
            return new result(reverted, last, winVersion.build);
        }

        public static string describe(result r)
        {
            string why = r.windowsUpdated
                ? $"Windows was updated since the last check (build {r.lastBuild} → {r.currentBuild}), and these tweaks you applied are no longer in effect:"
                : "These tweaks you applied are no longer in effect. A Windows update, a Settings reset or another app changed them back:";
            return why + "\n\n" + string.Join("\n", r.reverted.Select(t => $"  • {t.name}   [{t.category}]"))
                 + (r.reverted.Any(t => tweakEngine.powerTweaks.ContainsKey(t.tweakKey))
                     ? "\n\nPower-plan tweaks also show up here if you switched to a different power plan — they only change the plan that was active when you ran them."
                     : "")
                 + "\n\nRe-apply puts them back the same way as running them normally (backups are kept, so Undo still works).";
        }

        private static int readLastBuild()
        {
            try { return File.Exists(appPaths.lastBuildFile) && int.TryParse(File.ReadAllText(appPaths.lastBuildFile).Trim(), out int b) ? b : 0; }
            catch (Exception ex) { sessionLog.write("DRIFT BUILD READ", ex); return 0; }
        }

        private static void writeLastBuild(int build)
        {
            try { appPaths.ensureDataDir(); File.WriteAllText(appPaths.lastBuildFile, build.ToString()); }
            catch (Exception ex) { sessionLog.write("DRIFT BUILD WRITE", ex); }
        }
    }
}
