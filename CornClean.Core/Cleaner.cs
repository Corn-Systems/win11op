using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace CornSystems.CornClean
{
    // Acts on a ScanResult: moves each file into the holding area (or deletes it), then runs the
    // special handlers (Recycle Bin, DISM, Windows.old). Only files the scan listed are touched,
    // and each one is checked again first:
    //   • still inside its root, with no folder on the way turned into a junction since the scan
    //   • not a link itself, and not rewritten since (newer than MinAge, or a different size)
    //   • in use / access denied → counted, logged, skipped. One locked file never fails a run.
    public sealed class Cleaner
    {
        private readonly HoldingArea _holding;

        public Cleaner(HoldingArea holding) { _holding = holding; }

        public Task<CleanResult> CleanAsync(ScanResult scan, bool useHoldingArea, IProgress<CleanProgress> progress = null, CancellationToken ct = default) =>
            Task.Run(() => Clean(scan, useHoldingArea, progress, ct), CancellationToken.None);   // started even if ct fires: Clean handles it

        public CleanResult Clean(ScanResult scan, bool useHoldingArea, IProgress<CleanProgress> progress = null, CancellationToken ct = default)
        {
            if (useHoldingArea && _holding == null) throw new InvalidOperationException("No holding area configured.");
            var result = new CleanResult();
            var items  = scan.Items.ToList();
            int total  = items.Sum(i => i.Target.Kind == CleanKind.Files ? i.files.Count : 1), done = 0;
            long bytes = 0;

            HoldingSession session = null;
            bool wantHold = useHoldingArea && items.Any(i => i.Target.Restorable && i.Target.Kind == CleanKind.Files && i.files.Count > 0);
            if (wantHold)
            {
                session = _holding.Begin();
                result.HoldingRunId  = session.Run.Id;
                result.PurgeAfterUtc = session.Run.PurgeAfterUtc;
            }

            try
            {
                foreach (var item in items)
                {
                    var t = item.Target;
                    var r = new TargetCleanResult { Target = t };
                    result.Targets.Add(r);
                    int count = t.Kind == CleanKind.Files ? item.files.Count : 1;

                    if (ct.IsCancellationRequested) { result.Cancelled = true; r.SkippedReason = "Cancelled"; done += count; continue; }
                    progress?.Report(new CleanProgress(t.Name, done, total, bytes));
                    if (Scanner.BlockReason(t) is string why)
                    {
                        r.SkippedReason = why;
                        CleanLog.Write($"{t.Id}: skipped — {why}");
                        done += count;
                        continue;
                    }

                    try
                    {
                        switch (t.Kind)
                        {
                            case CleanKind.Files:
                                CleanFiles(item, r, t.Restorable ? session : null, ct, () =>
                                {
                                    done++;
                                    if (done % 250 == 0) progress?.Report(new CleanProgress(t.Name, done, total, bytes + r.FreedBytes + r.HeldBytes));
                                });
                                break;
                            case CleanKind.RecycleBin:     CleanRecycleBin(r); done++; break;
                            case CleanKind.ComponentStore: CleanComponentStore(r); done++; break;
                            case CleanKind.WindowsOld:     CleanWindowsOld(t, r); done++; break;
                        }
                    }
                    catch (OperationCanceledException) { result.Cancelled = true; }
                    catch (Exception ex)
                    {
                        r.Error = ex.Message;
                        CleanLog.Write("CLEAN " + t.Id, ex);
                    }
                    bytes += r.FreedBytes + r.HeldBytes;
                    CleanLog.Write($"{t.Id}: freed {ByteSize.Format(r.FreedBytes)}, held {ByteSize.Format(r.HeldBytes)}, " +
                                   $"{r.SkippedInUse} in use, {r.SkippedDenied} denied, {r.SkippedChanged} changed since scan" +
                                   (r.Error != null ? $", error: {r.Error}" : ""));
                }
            }
            finally
            {
                if (session != null)
                {
                    try { session.Finish(); }
                    catch (Exception ex) { CleanLog.Write("HOLDING SAVE", ex); }
                    if (session.Run.Files.Count == 0) { result.HoldingRunId = null; result.PurgeAfterUtc = null; }
                }
            }
            progress?.Report(new CleanProgress("", total, total, bytes));
            return result;
        }

        // ── Files ─────────────────────────────────────────────────────────
        private enum Outcome { Done, Gone, InUse, Denied }

        private static void CleanFiles(ScanItem item, TargetCleanResult r, HoldingSession session, CancellationToken ct, Action tick)
        {
            var t = item.Target;
            DateTime cutoff = DateTime.UtcNow - t.MinAge;
            var chains  = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            var stopped = StopServices(t.StopServices);
            try
            {
                foreach (var f in item.files)
                {
                    if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);
                    tick();

                    if (!SafePath.IsInside(f.Path, f.Root) || !SafePath.IsRealDirectory(f.Root) || !SafePath.ChainIsReal(f.Path, f.Root, chains))
                    {
                        r.SkippedChanged++;
                        CleanLog.Write($"{t.Id}: path no longer inside {f.Root} without a link, skipped: {f.Path}");
                        continue;
                    }
                    var fi = new FileInfo(f.Path);
                    if (!fi.Exists) continue;   // already gone (the app cleaned up after itself)
                    if (SafePath.IsReparsePoint(fi) || fi.Length != f.Size || Scanner.Newest(fi) > cutoff) { r.SkippedChanged++; continue; }

                    var outcome = session != null ? Try(() => session.Hold(t, f)) : Try(() => Delete(fi));
                    switch (outcome)
                    {
                        case Outcome.Done when session != null: r.FilesHeld++;    r.HeldBytes  += f.Size; break;
                        case Outcome.Done:                      r.FilesDeleted++; r.FreedBytes += f.Size; break;
                        case Outcome.InUse:  r.SkippedInUse++;  break;
                        case Outcome.Denied: r.SkippedDenied++; break;
                    }
                }
                if (t.FilePattern == null)
                    foreach (var root in item.files.Select(f => f.Root).Distinct(StringComparer.OrdinalIgnoreCase))
                        RemoveEmptyFolders(root, cutoff);
            }
            finally { StartServices(stopped); }
            if (r.SkippedInUse + r.SkippedDenied > 0)
                CleanLog.Write($"{t.Id}: skipped {r.SkippedInUse} file(s) in use and {r.SkippedDenied} denied");
        }

        private static Outcome Try(Action act)
        {
            try { act(); return Outcome.Done; }
            catch (FileNotFoundException)      { return Outcome.Gone; }
            catch (DirectoryNotFoundException) { return Outcome.Gone; }
            catch (UnauthorizedAccessException) { return Outcome.Denied; }
            catch (IOException)                { return Outcome.InUse; }   // sharing violation / lock
        }

        private static void Delete(FileInfo fi)
        {
            if ((fi.Attributes & FileAttributes.ReadOnly) != 0) fi.Attributes &= ~FileAttributes.ReadOnly;
            fi.Delete();
        }

        // Empty sub-folders left behind, deepest first. The root itself always stays, links are
        // never entered, and folders created more recently than MinAge stay (an installer may be about
        // to use one).
        private static void RemoveEmptyFolders(string root, DateTime cutoff)
        {
            if (!SafePath.IsRealDirectory(root)) return;
            var found = new List<DirectoryInfo>();
            var stack = new Stack<DirectoryInfo>();
            stack.Push(new DirectoryInfo(root));
            int failed = 0;
            while (stack.Count > 0)
            {
                var d = stack.Pop();
                try
                {
                    foreach (var sub in d.EnumerateDirectories("*", new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = 0 }))
                    {
                        if (SafePath.IsReparsePoint(sub)) continue;
                        found.Add(sub);
                        stack.Push(sub);
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { failed++; }
            }
            foreach (var d in found.OrderByDescending(d => d.FullName.Length))
            {
                try
                {
                    d.Refresh();
                    // Creation time, not last-write: emptying a folder just bumped its last-write time
                    if (!d.Exists || SafePath.IsReparsePoint(d) || d.CreationTimeUtc > cutoff) continue;
                    if (!d.EnumerateFileSystemInfos().Any()) d.Delete(false);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { failed++; }
            }
            if (failed > 0) CleanLog.Write($"left {failed} folder(s) under {root} that couldn't be read or removed");
        }

        // ── Services ──────────────────────────────────────────────────────
        // `net stop` exits 0 only when it stopped a running service, so the list that comes back is
        // exactly what to start again.
        private static List<string> StopServices(string[] names)
        {
            var stopped = new List<string>();
            foreach (var n in names)
            {
                try { if (Interop.Run("net.exe", $"stop {n} /y") == 0) stopped.Add(n); }
                catch (Exception ex) { CleanLog.Write("SERVICE STOP " + n, ex); }
            }
            return stopped;
        }

        private static void StartServices(List<string> names)
        {
            foreach (var n in Enumerable.Reverse(names))
            {
                try { Interop.Run("net.exe", $"start {n}"); }
                catch (Exception ex) { CleanLog.Write("SERVICE START " + n, ex); }
            }
        }

        // ── Permanent handlers ────────────────────────────────────────────
        private static void CleanRecycleBin(TargetCleanResult r)
        {
            long before = Interop.RecycleBinSize();
            r.Error = Interop.EmptyRecycleBin();
            r.FreedBytes = Math.Max(0, before - Interop.RecycleBinSize());
        }

        // Removes superseded components from WinSxS. Deliberately not /ResetBase — that would make
        // every installed update permanent.
        private static void CleanComponentStore(TargetCleanResult r)
        {
            r.FreedKnown = false;
            int code = Interop.Run("Dism.exe", "/Online /Cleanup-Image /StartComponentCleanup", Interop.LongTimeoutMs);
            if (code == Interop.TimedOut) r.Error = "DISM timed out after 60 minutes";
            else if (code != 0) r.Error = $"DISM exited with code {code}";
        }

        private static void CleanWindowsOld(CleanTarget t, TargetCleanResult r)
        {
            string dir = t.Roots.FirstOrDefault();
            if (dir == null || !Directory.Exists(dir)) return;
            if (!SafePath.IsRealDirectory(dir)) { r.Error = "Windows.old is a link, not a folder — left alone"; return; }
            long before = Scanner.DirectorySize(dir);
            // Windows.old is owned by TrustedInstaller. rd /s removes junctions inside it without
            // following them, which is what keeps this from reaching outside the folder.
            Interop.Run("takeown.exe", $"/F \"{dir}\" /R /D Y", Interop.LongTimeoutMs);
            Interop.Run("icacls.exe", $"\"{dir}\" /grant *S-1-5-32-544:F /T /C /Q", Interop.LongTimeoutMs);   // Administrators, by SID
            Interop.Run("cmd.exe", $"/c rd /s /q \"{dir}\"", Interop.LongTimeoutMs);
            r.FreedBytes = Math.Max(0, before - Scanner.DirectorySize(dir));
            if (Directory.Exists(dir)) r.Error = "Some of Windows.old couldn't be removed (files in use?)";
        }
    }
}
