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
            var catalog = cleanCatalog.build();
            var unknown = new List<string>();
            var todo    = ids == null ? cleanCatalog.defaults(catalog) : cleanCatalog.resolve(catalog, ids, out unknown);
            if (unknown.Count > 0)
            {
                log($"ERROR: unknown clean item(s): {string.Join(", ", unknown)}. Valid ids: {string.Join(", ", catalog.Select(t => t.id))}, all");
                return exitCodes.badUsage;
            }
            if (todo.Count == 0) { log("Nothing to clean."); return exitCodes.badUsage; }

            log($"══ Win11 Optimizer v{appInfo.version} — CornClean {(dryRun ? "dry run" : noHold ? "clean (no holding area)" : "clean")} ══");
            if (!dryRun)
            {
                warnIfNotAdmin();
                var purged = cleanSetup.holding.purge(expiredOnly: true);
                if (purged.runs > 0) log($"Purged {purged.runs} expired held clean(s): {byteSize.format(purged.bytes)} freed");
            }

            var scan = scanner.scan(todo, null, default, cleanSetup.exclude);
            foreach (var i in scan.items)
            {
                string size = !i.sizeKnown ? "size not measured" : i.fileCount > 0 ? $"{byteSize.format(i.bytes)} in {i.fileCount:N0} files" : byteSize.format(i.bytes);
                string note = (i.isBlocked ? $"  — skipped: {i.blockedReason}" : "")
                            + (i.skippedRecent > 0 ? $"  ({i.skippedRecent:N0} recent files left alone)" : "")
                            + (!i.target.restorable ? "  [PERMANENT]" : "");
                log($"→ [{i.target.category}] {i.target.name}: {size}{note}");
            }

            if (dryRun)
            {
                log($"\n══ DRY RUN: {byteSize.format(scan.totalBytes)} could be cleaned. Nothing was changed. ══");
                return exitCodes.ok;
            }

            var res = new cleaner(noHold ? null : cleanSetup.holding).clean(scan, useHoldingArea: !noHold);
            foreach (var t in res.targets)
            {
                if (t.skippedReason != null) { log($"   - {t.target.name}: skipped — {t.skippedReason}"); continue; }
                string line = $"{t.target.name}: " + (t.freedKnown ? $"freed {byteSize.format(t.freedBytes)}" : "done (not measured)")
                            + (t.heldBytes > 0 ? $", held {byteSize.format(t.heldBytes)}" : "")
                            + (t.skippedFiles > 0 ? $", {t.skippedFiles:N0} file(s) in use or changed left alone" : "");
                log(t.ok ? $"   ✔ {line}" : $"   ✘ {line} — {t.error}");
            }
            log($"══ CLEAN COMPLETE: {res.summary()} ══");
            if (res.heldBytes > 0) log("Undo with: Win11Optimizer.exe --clean-restore");
            return res.anyErrors ? exitCodes.someFailed : exitCodes.ok;
        }

        private static int cleanRestore()
        {
            cleanSetup.init();
            log($"══ Win11 Optimizer v{appInfo.version} — CornClean restore ══");
            var s = cleanSetup.holding.summary();
            if (s.isEmpty) { log("The holding area is empty. Nothing to restore."); return exitCodes.ok; }
            log($"Restoring {s.files:N0} file(s), {byteSize.format(s.bytes)}, from {s.runs} clean(s)…");
            var r = cleanSetup.holding.restore(cleanCatalog.build());
            log($"   ✔ Restored {r.restored:N0} file(s), {byteSize.format(r.bytes)}");
            if (r.conflicts > 0) log($"   - {r.conflicts:N0} already had a newer copy in place (held copy kept until the purge)");
            if (r.missing   > 0) log($"   - {r.missing:N0} were no longer in the holding area");
            if (r.refused   > 0) log($"   ✘ {r.refused:N0} refused: original location is outside the folders CornClean cleans");
            if (r.failed    > 0) log($"   ✘ {r.failed:N0} couldn't be moved back (in use or access denied)");
            return r.failed + r.refused > 0 ? exitCodes.someFailed : exitCodes.ok;
        }

        private static void listCleanTargets()
        {
            log($"Win11 Optimizer v{appInfo.version} — CornClean items (use with --clean id1,id2):\n");
            foreach (var g in cleanCatalog.build().GroupBy(t => t.category))
            {
                log($"[{g.Key}]");
                foreach (var t in g)
                {
                    string flags = (t.defaultOn ? "  (default)" : "") + (t.risk == cleanRisk.permanent ? "  (PERMANENT — only runs when named)" : "")
                                 + (t.needsAdmin ? "  (admin)" : "");
                    log($"  {t.id,-12} {t.name}{flags}");
                }
                log("");
            }
            log("  all          every item except the permanent ones");
        }
    }
}
