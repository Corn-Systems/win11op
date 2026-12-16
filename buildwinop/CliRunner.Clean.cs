using System.Collections.Generic;
using System.Linq;
using CornSystems.CornClean;

namespace Win11Optimizer
{
    // ── CORNCLEAN CLI ───────────────────────────────────────────────────────
    //   Win11Optimizer.exe --clean [ids] [--dry-run] [--no-hold] [--silent]
    //   Win11Optimizer.exe --clean-restore [--silent]
    //   Win11Optimizer.exe --list-clean
    //
    // No ids: the recommended set (the items ticked by default in the Clean tab). Permanent items
    // (recyclebin, winsxs, windowsold) only ever run when named, so "--clean --silent" from a
    // script — CornTools' "Fresh PC" mode — can never empty someone's Recycle Bin.
    public static partial class cliRunner
    {
        private static int clean(string ids, bool dryRun, bool noHold)
        {
            cleanSetup.init();
            var catalog = CleanCatalog.Build();
            var unknown = new List<string>();
            var todo    = ids == null ? CleanCatalog.Defaults(catalog) : CleanCatalog.Resolve(catalog, ids, out unknown);
            if (unknown.Count > 0)
            {
                log($"ERROR: unknown clean item(s): {string.Join(", ", unknown)}. Valid ids: {string.Join(", ", catalog.Select(t => t.Id))}, all");
                return exitCodes.badUsage;
            }
            if (todo.Count == 0) { log("Nothing to clean."); return exitCodes.badUsage; }

            log($"══ Win11 Optimizer v{appVersion.current} — CornClean {(dryRun ? "dry run" : noHold ? "clean (no holding area)" : "clean")} ══");
            if (!dryRun)
            {
                warnIfNotAdmin();
                var purged = cleanSetup.holding.Purge(expiredOnly: true);
                if (purged.Runs > 0) log($"Purged {purged.Runs} expired held clean(s): {ByteSize.Format(purged.Bytes)} freed");
            }

            var scan = Scanner.Scan(todo, null, default, cleanSetup.exclude);
            foreach (var i in scan.Items)
            {
                string size = !i.SizeKnown ? "size not measured" : i.FileCount > 0 ? $"{ByteSize.Format(i.Bytes)} in {i.FileCount:N0} files" : ByteSize.Format(i.Bytes);
                string note = (i.IsBlocked ? $"  — skipped: {i.BlockedReason}" : "")
                            + (i.SkippedRecent > 0 ? $"  ({i.SkippedRecent:N0} recent files left alone)" : "")
                            + (!i.Target.Restorable ? "  [PERMANENT]" : "");
                log($"→ [{i.Target.Category}] {i.Target.Name}: {size}{note}");
            }

            if (dryRun)
            {
                log($"\n══ DRY RUN: {ByteSize.Format(scan.TotalBytes)} could be cleaned. Nothing was changed. ══");
                return exitCodes.ok;
            }

            var res = new Cleaner(noHold ? null : cleanSetup.holding).Clean(scan, useHoldingArea: !noHold);
            foreach (var t in res.Targets)
            {
                if (t.SkippedReason != null) { log($"   - {t.Target.Name}: skipped — {t.SkippedReason}"); continue; }
                string line = $"{t.Target.Name}: " + (t.FreedKnown ? $"freed {ByteSize.Format(t.FreedBytes)}" : "done (not measured)")
                            + (t.HeldBytes > 0 ? $", held {ByteSize.Format(t.HeldBytes)}" : "")
                            + (t.SkippedFiles > 0 ? $", {t.SkippedFiles:N0} file(s) in use or changed left alone" : "");
                log(t.Ok ? $"   ✔ {line}" : $"   ✘ {line} — {t.Error}");
            }
            log($"══ CLEAN COMPLETE: {res.Summary()} ══");
            if (res.HeldBytes > 0) log("Undo with: Win11Optimizer.exe --clean-restore");
            return res.AnyErrors ? exitCodes.someFailed : exitCodes.ok;
        }

        private static int cleanRestore()
        {
            cleanSetup.init();
            log($"══ Win11 Optimizer v{appVersion.current} — CornClean restore ══");
            var s = cleanSetup.holding.Summary();
            if (s.IsEmpty) { log("The holding area is empty. Nothing to restore."); return exitCodes.ok; }
            log($"Restoring {s.Files:N0} file(s), {ByteSize.Format(s.Bytes)}, from {s.Runs} clean(s)…");
            var r = cleanSetup.holding.Restore(CleanCatalog.Build());
            log($"   ✔ Restored {r.Restored:N0} file(s), {ByteSize.Format(r.Bytes)}");
            if (r.Conflicts > 0) log($"   - {r.Conflicts:N0} already had a newer copy in place (held copy kept until the purge)");
            if (r.Missing   > 0) log($"   - {r.Missing:N0} were no longer in the holding area");
            if (r.Refused   > 0) log($"   ✘ {r.Refused:N0} refused: original location is outside the folders CornClean cleans");
            if (r.Failed    > 0) log($"   ✘ {r.Failed:N0} couldn't be moved back (in use or access denied)");
            return r.Failed + r.Refused > 0 ? exitCodes.someFailed : exitCodes.ok;
        }

        private static void listCleanTargets()
        {
            log($"Win11 Optimizer v{appVersion.current} — CornClean items (use with --clean id1,id2):\n");
            foreach (var g in CleanCatalog.Build().GroupBy(t => t.Category))
            {
                log($"[{g.Key}]");
                foreach (var t in g)
                {
                    string flags = (t.DefaultOn ? "  (default)" : "") + (t.Risk == CleanRisk.Permanent ? "  (PERMANENT — only runs when named)" : "")
                                 + (t.NeedsAdmin ? "  (admin)" : "");
                    log($"  {t.Id,-12} {t.Name}{flags}");
                }
                log("");
            }
            log("  all          every item except the permanent ones");
        }
    }
}
