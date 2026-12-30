using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace CornSystems.CornClean
{
    // Measures what each target would free. Read-only: it never deletes, moves or changes a file.
    public static class scanner
    {
        private static readonly EnumerationOptions oneLevel = new()
        {
            RecurseSubdirectories = false, IgnoreInaccessible = true, AttributesToSkip = 0, ReturnSpecialDirectories = false,
        };
        private static readonly EnumerationOptions pattern = new()
        {
            RecurseSubdirectories = false, IgnoreInaccessible = true, AttributesToSkip = 0, MatchType = MatchType.Win32,
        };

        // excludeDirs: folders never to scan into, even when they sit under a root — the host app's
        // own folder and the holding area (a portable copy run from %TEMP% must not clean itself).
        public static Task<scanResult> scanAsync(IEnumerable<cleanTarget> targets, IProgress<scanProgress> progress = null,
                                                 CancellationToken ct = default, IEnumerable<string> excludeDirs = null) =>
            Task.Run(() => scan(targets, progress, ct, excludeDirs), ct);

        public static scanResult scan(IEnumerable<cleanTarget> targets, IProgress<scanProgress> progress = null,
                                      CancellationToken ct = default, IEnumerable<string> excludeDirs = null)
        {
            var list    = targets.ToList();
            var exclude = (excludeDirs ?? []).Where(d => !string.IsNullOrWhiteSpace(d)).ToList();
            var items   = new List<scanItem>();
            for (int i = 0; i < list.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var t    = list[i];
                var item = new scanItem { target = t, blockedReason = blockReason(t) };
                progress?.Report(new scanProgress(t.name, i, list.Count, 0, 0));
                try
                {
                    switch (t.kind)
                    {
                        case cleanKind.recycleBin:     item.bytes = interop.recycleBinSize(); break;
                        case cleanKind.componentStore: item.sizeKnown = false; break;
                        case cleanKind.windowsOld:     item.bytes = t.roots.Sum(directorySize); break;
                        default:                       scanFiles(item, exclude, p => progress?.Report(p with { targetIndex = i, targetCount = list.Count }), ct); break;
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { cleanLog.write("SCAN " + t.id, ex); }
                items.Add(item);
            }
            progress?.Report(new scanProgress("", list.Count, list.Count, 0, 0));
            return new scanResult { items = items };
        }

        // Why a target can't run right now, or null. Checked at scan time for the UI, and again
        // right before cleaning in case the user closed (or opened) the app in between.
        public static string blockReason(cleanTarget t)
        {
            if (t.needsAdmin && !interop.isAdmin) return "Needs Administrator";
            if (t.blockingProcesses.Length > 0 && interop.runningProcess(t.blockingProcesses) is string p)
                return $"Close {t.blockingAppName ?? p} first";
            return null;
        }

        // Folder size without following junctions or symlinks. Missing folder: 0.
        public static long directorySize(string dir)
        {
            long total = 0;
            walk(dir, null, f => total += f.Length, () => { }, null, CancellationToken.None);
            return total;
        }

        private static void scanFiles(scanItem item, List<string> exclude, Action<scanProgress> report, CancellationToken ct)
        {
            var t = item.target;
            DateTime cutoff = DateTime.UtcNow - t.minAge;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // Temp and Windows\Temp can be the same folder
            foreach (string raw in t.roots)
            {
                string root;
                try { root = safePath.normalize(raw); }
                catch (Exception ex) { cleanLog.write("SCAN ROOT", ex); continue; }
                if (!seen.Add(root)) continue;
                if (Directory.Exists(root) && !safePath.isRealDirectory(root))
                {
                    // The root itself is a junction (someone moved TEMP to another drive with a link).
                    // Following it is exactly the bug this cleaner refuses to have, so skip it.
                    item.skippedLinks++;
                    cleanLog.write($"SCAN {t.id}: root is a link, skipped: {root}");
                    continue;
                }
                walk(root, t.filePattern, f =>
                {
                    if (newest(f) > cutoff) { item.skippedRecent++; return; }
                    item.fileList.Add(new scanFile(f.FullName, f.Length, root));
                    item.bytes += f.Length;
                    if (item.fileList.Count % 2000 == 0) report(new scanProgress(t.name, 0, 0, item.fileList.Count, item.bytes));
                }, () => item.skippedLinks++, exclude, ct);
            }
        }

        internal static DateTime newest(FileSystemInfo f) =>
            f.LastWriteTimeUtc > f.CreationTimeUtc ? f.LastWriteTimeUtc : f.CreationTimeUtc;

        // Depth-first walk that never descends into, or reports, a reparse point. With a pattern it
        // only looks at the root's own files.
        internal static void walk(string root, string pattern, Action<FileInfo> onFile, Action onLink,
                                  List<string> exclude, CancellationToken ct)
        {
            if (!safePath.isRealDirectory(root)) return;
            if (pattern != null)
            {
                try
                {
                    foreach (var f in new DirectoryInfo(root).EnumerateFiles(pattern, scanner.pattern))
                        if (safePath.isReparsePoint(f)) onLink(); else onFile(f);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { cleanLog.write("WALK " + root, ex); }
                return;
            }

            var stack = new Stack<DirectoryInfo>();
            stack.Push(new DirectoryInfo(root));
            while (stack.Count > 0)
            {
                ct.ThrowIfCancellationRequested();
                var dir = stack.Pop();
                try
                {
                    foreach (var e in dir.EnumerateFileSystemInfos("*", oneLevel))
                    {
                        if (safePath.isReparsePoint(e)) { onLink(); continue; }
                        if (e is DirectoryInfo d)
                        {
                            if (exclude != null && exclude.Count > 0 && safePath.isInsideAny(d.FullName, exclude)) continue;
                            stack.Push(d);
                        }
                        else if (e is FileInfo f) onFile(f);
                    }
                }
                // A folder vanishing or locking mid-walk costs that folder, not the whole scan
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { cleanLog.write("WALK " + dir.FullName, ex); }
            }
        }
    }
}
