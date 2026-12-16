using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace CornSystems.CornClean
{
    // Measures what each target would free. Read-only: it never deletes, moves or changes a file.
    public static class Scanner
    {
        private static readonly EnumerationOptions OneLevel = new()
        {
            RecurseSubdirectories = false, IgnoreInaccessible = true, AttributesToSkip = 0, ReturnSpecialDirectories = false,
        };
        private static readonly EnumerationOptions Pattern = new()
        {
            RecurseSubdirectories = false, IgnoreInaccessible = true, AttributesToSkip = 0, MatchType = MatchType.Win32,
        };

        // excludeDirs: folders never to scan into, even when they sit under a root — the host app's
        // own folder and the holding area (a portable copy run from %TEMP% must not clean itself).
        public static Task<ScanResult> ScanAsync(IEnumerable<CleanTarget> targets, IProgress<ScanProgress> progress = null,
                                                 CancellationToken ct = default, IEnumerable<string> excludeDirs = null) =>
            Task.Run(() => Scan(targets, progress, ct, excludeDirs), ct);

        public static ScanResult Scan(IEnumerable<CleanTarget> targets, IProgress<ScanProgress> progress = null,
                                      CancellationToken ct = default, IEnumerable<string> excludeDirs = null)
        {
            var list    = targets.ToList();
            var exclude = (excludeDirs ?? []).Where(d => !string.IsNullOrWhiteSpace(d)).ToList();
            var items   = new List<ScanItem>();
            for (int i = 0; i < list.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var t    = list[i];
                var item = new ScanItem { Target = t, BlockedReason = BlockReason(t) };
                progress?.Report(new ScanProgress(t.Name, i, list.Count, 0, 0));
                try
                {
                    switch (t.Kind)
                    {
                        case CleanKind.RecycleBin:     item.Bytes = Interop.RecycleBinSize(); break;
                        case CleanKind.ComponentStore: item.SizeKnown = false; break;
                        case CleanKind.WindowsOld:     item.Bytes = t.Roots.Sum(DirectorySize); break;
                        default:                       ScanFiles(item, exclude, p => progress?.Report(p with { TargetIndex = i, TargetCount = list.Count }), ct); break;
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { CleanLog.Write("SCAN " + t.Id, ex); }
                items.Add(item);
            }
            progress?.Report(new ScanProgress("", list.Count, list.Count, 0, 0));
            return new ScanResult { Items = items };
        }

        // Why a target can't run right now, or null. Checked at scan time for the UI, and again
        // right before cleaning in case the user closed (or opened) the app in between.
        public static string BlockReason(CleanTarget t)
        {
            if (t.NeedsAdmin && !Interop.IsAdmin) return "Needs Administrator";
            if (t.BlockingProcesses.Length > 0 && Interop.RunningProcess(t.BlockingProcesses) is string p)
                return $"Close {t.BlockingAppName ?? p} first";
            return null;
        }

        // Folder size without following junctions or symlinks. Missing folder: 0.
        public static long DirectorySize(string dir)
        {
            long total = 0;
            Walk(dir, null, f => total += f.Length, () => { }, null, CancellationToken.None);
            return total;
        }

        private static void ScanFiles(ScanItem item, List<string> exclude, Action<ScanProgress> report, CancellationToken ct)
        {
            var t = item.Target;
            DateTime cutoff = DateTime.UtcNow - t.MinAge;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // Temp and Windows\Temp can be the same folder
            foreach (string raw in t.Roots)
            {
                string root;
                try { root = SafePath.Normalize(raw); }
                catch (Exception ex) { CleanLog.Write("SCAN ROOT", ex); continue; }
                if (!seen.Add(root)) continue;
                if (Directory.Exists(root) && !SafePath.IsRealDirectory(root))
                {
                    // The root itself is a junction (someone moved TEMP to another drive with a link).
                    // Following it is exactly the bug this cleaner refuses to have, so skip it.
                    item.SkippedLinks++;
                    CleanLog.Write($"SCAN {t.Id}: root is a link, skipped: {root}");
                    continue;
                }
                Walk(root, t.FilePattern, f =>
                {
                    if (Newest(f) > cutoff) { item.SkippedRecent++; return; }
                    item.files.Add(new ScanFile(f.FullName, f.Length, root));
                    item.Bytes += f.Length;
                    if (item.files.Count % 2000 == 0) report(new ScanProgress(t.Name, 0, 0, item.files.Count, item.Bytes));
                }, () => item.SkippedLinks++, exclude, ct);
            }
        }

        internal static DateTime Newest(FileSystemInfo f) =>
            f.LastWriteTimeUtc > f.CreationTimeUtc ? f.LastWriteTimeUtc : f.CreationTimeUtc;

        // Depth-first walk that never descends into, or reports, a reparse point. With a pattern it
        // only looks at the root's own files.
        internal static void Walk(string root, string pattern, Action<FileInfo> onFile, Action onLink,
                                  List<string> exclude, CancellationToken ct)
        {
            if (!SafePath.IsRealDirectory(root)) return;
            if (pattern != null)
            {
                try
                {
                    foreach (var f in new DirectoryInfo(root).EnumerateFiles(pattern, Pattern))
                        if (SafePath.IsReparsePoint(f)) onLink(); else onFile(f);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { CleanLog.Write("WALK " + root, ex); }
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
                    foreach (var e in dir.EnumerateFileSystemInfos("*", OneLevel))
                    {
                        if (SafePath.IsReparsePoint(e)) { onLink(); continue; }
                        if (e is DirectoryInfo d)
                        {
                            if (exclude != null && exclude.Count > 0 && SafePath.IsInsideAny(d.FullName, exclude)) continue;
                            stack.Push(d);
                        }
                        else if (e is FileInfo f) onFile(f);
                    }
                }
                // A folder vanishing or locking mid-walk costs that folder, not the whole scan
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { CleanLog.Write("WALK " + dir.FullName, ex); }
            }
        }
    }
}
