using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace CornSystems.CornClean
{
    // Acts on a scanResult: moves each file into the holding area (or deletes it), then runs the
    // special handlers (Recycle Bin, DISM, Windows.old). Only files the scan listed are touched,
    // and each one is checked again first:
    //   • still inside its root, with no folder on the way turned into a junction since the scan
    //   • not a link itself, and not rewritten since (newer than MinAge, or a different size)
    //   • in use / access denied → counted, logged, skipped. One locked file never fails a run.
    public sealed class cleaner
    {
        private readonly holdingArea _holding;

        public cleaner(holdingArea holding) { _holding = holding; }

        public Task<cleanResult> cleanAsync(scanResult scan, bool useHoldingArea, IProgress<cleanProgress> progress = null, CancellationToken ct = default) =>
            Task.Run(() => clean(scan, useHoldingArea, progress, ct), CancellationToken.None);   // started even if ct fires: Clean handles it

        public cleanResult clean(scanResult scan, bool useHoldingArea, IProgress<cleanProgress> progress = null, CancellationToken ct = default)
        {
            if (useHoldingArea && _holding == null) throw new InvalidOperationException("No holding area configured.");
            var result = new cleanResult();
            var items  = scan.items.ToList();
            int total  = items.Sum(i => i.target.kind == cleanKind.files ? i.fileList.Count : 1), done = 0;
            long bytes = 0;

            holdingSession session = null;
            bool wantHold = useHoldingArea && items.Any(i => i.target.restorable && i.target.kind == cleanKind.files && i.fileList.Count > 0);
            if (wantHold)
            {
                session = _holding.begin();
                result.holdingRunId  = session.run.id;
                result.purgeAfterUtc = session.run.purgeAfterUtc;
            }

            try
            {
                foreach (var item in items)
                {
                    var t = item.target;
                    var r = new targetCleanResult { target = t };
                    result.targets.Add(r);
                    int count = t.kind == cleanKind.files ? item.fileList.Count : 1;

                    if (ct.IsCancellationRequested) { result.cancelled = true; r.skippedReason = "Cancelled"; done += count; continue; }
                    progress?.Report(new cleanProgress(t.name, done, total, bytes));
                    if (scanner.blockReason(t) is string why)
                    {
                        r.skippedReason = why;
                        cleanLog.write($"{t.id}: skipped — {why}");
                        done += count;
                        continue;
                    }

                    try
                    {
                        switch (t.kind)
                        {
                            case cleanKind.files:
                                cleanFiles(item, r, t.restorable ? session : null, ct, () =>
                                {
                                    done++;
                                    if (done % 250 == 0) progress?.Report(new cleanProgress(t.name, done, total, bytes + r.freedBytes + r.heldBytes));
                                });
                                break;
                            case cleanKind.recycleBin:     cleanRecycleBin(r); done++; break;
                            case cleanKind.componentStore: cleanComponentStore(r); done++; break;
                            case cleanKind.windowsOld:     cleanWindowsOld(t, r); done++; break;
                        }
                    }
                    catch (OperationCanceledException) { result.cancelled = true; }
                    catch (Exception ex)
                    {
                        r.error = ex.Message;
                        cleanLog.write("CLEAN " + t.id, ex);
                    }
                    bytes += r.freedBytes + r.heldBytes;
                    cleanLog.write($"{t.id}: freed {byteSize.format(r.freedBytes)}, held {byteSize.format(r.heldBytes)}, " +
                                   $"{r.skippedInUse} in use, {r.skippedDenied} denied, {r.skippedChanged} changed since scan" +
                                   (r.error != null ? $", error: {r.error}" : ""));
                }
            }
            finally
            {
                if (session != null)
                {
                    try { session.finish(); }
                    catch (Exception ex) { cleanLog.write("HOLDING SAVE", ex); }
                    if (session.run.files.Count == 0) { result.holdingRunId = null; result.purgeAfterUtc = null; }
                }
            }
            progress?.Report(new cleanProgress("", total, total, bytes));
            return result;
        }

        // ── Files ─────────────────────────────────────────────────────────
        private enum outcome { done, gone, inUse, denied }

        private static void cleanFiles(scanItem item, targetCleanResult r, holdingSession session, CancellationToken ct, Action tick)
        {
            var t = item.target;
            DateTime cutoff = DateTime.UtcNow - t.minAge;
            var chains  = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            var stopped = stopServices(t.stopServices);
            try
            {
                foreach (var f in item.fileList)
                {
                    if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);
                    tick();

                    if (!safePath.isInside(f.path, f.root) || !safePath.isRealDirectory(f.root) || !safePath.chainIsReal(f.path, f.root, chains))
                    {
                        r.skippedChanged++;
                        cleanLog.write($"{t.id}: path no longer inside {f.root} without a link, skipped: {f.path}");
                        continue;
                    }
                    var fi = new FileInfo(f.path);
                    if (!fi.Exists) continue;   // already gone (the app cleaned up after itself)
                    if (safePath.isReparsePoint(fi) || fi.Length != f.size || scanner.newest(fi) > cutoff) { r.skippedChanged++; continue; }

                    var outcome = session != null ? attempt(() => session.hold(t, f)) : attempt(() => delete(fi));
                    switch (outcome)
                    {
                        case outcome.done when session != null: r.filesHeld++;    r.heldBytes  += f.size; break;
                        case outcome.done:                      r.filesDeleted++; r.freedBytes += f.size; break;
                        case outcome.inUse:  r.skippedInUse++;  break;
                        case outcome.denied: r.skippedDenied++; break;
                    }
                }
                if (t.filePattern == null)
                    foreach (var root in item.fileList.Select(f => f.root).Distinct(StringComparer.OrdinalIgnoreCase))
                        removeEmptyFolders(root, cutoff);
            }
            finally { startServices(stopped); }
            if (r.skippedInUse + r.skippedDenied > 0)
                cleanLog.write($"{t.id}: skipped {r.skippedInUse} file(s) in use and {r.skippedDenied} denied");
        }

        private static outcome attempt(Action act)
        {
            try { act(); return outcome.done; }
            catch (FileNotFoundException)      { return outcome.gone; }
            catch (DirectoryNotFoundException) { return outcome.gone; }
            catch (UnauthorizedAccessException) { return outcome.denied; }
            catch (IOException)                { return outcome.inUse; }   // sharing violation / lock
        }

        private static void delete(FileInfo fi)
        {
            if ((fi.Attributes & FileAttributes.ReadOnly) != 0) fi.Attributes &= ~FileAttributes.ReadOnly;
            fi.Delete();
        }

        // Empty sub-folders left behind, deepest first. The root itself always stays, links are
        // never entered, and folders created more recently than MinAge stay (an installer may be about
        // to use one).
        private static void removeEmptyFolders(string root, DateTime cutoff)
        {
            if (!safePath.isRealDirectory(root)) return;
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
                        if (safePath.isReparsePoint(sub)) continue;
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
                    if (!d.Exists || safePath.isReparsePoint(d) || d.CreationTimeUtc > cutoff) continue;
                    if (!d.EnumerateFileSystemInfos().Any()) d.Delete(false);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { failed++; }
            }
            if (failed > 0) cleanLog.write($"left {failed} folder(s) under {root} that couldn't be read or removed");
        }

        // ── Services ──────────────────────────────────────────────────────
        // `net stop` exits 0 only when it stopped a running service, so the list that comes back is
        // exactly what to start again.
        private static List<string> stopServices(string[] names)
        {
            var stopped = new List<string>();
            foreach (var n in names)
            {
                try { if (interop.run("net.exe", $"stop {n} /y") == 0) stopped.Add(n); }
                catch (Exception ex) { cleanLog.write("SERVICE STOP " + n, ex); }
            }
            return stopped;
        }

        private static void startServices(List<string> names)
        {
            foreach (var n in Enumerable.Reverse(names))
            {
                try { interop.run("net.exe", $"start {n}"); }
                catch (Exception ex) { cleanLog.write("SERVICE START " + n, ex); }
            }
        }

        // ── Permanent handlers ────────────────────────────────────────────
        private static void cleanRecycleBin(targetCleanResult r)
        {
            long before = interop.recycleBinSize();
            r.error = interop.emptyRecycleBin();
            r.freedBytes = Math.Max(0, before - interop.recycleBinSize());
        }

        // Removes superseded components from WinSxS. Deliberately not /ResetBase — that would make
        // every installed update permanent.
        private static void cleanComponentStore(targetCleanResult r)
        {
            r.freedKnown = false;
            int code = interop.run("Dism.exe", "/Online /Cleanup-Image /StartComponentCleanup", interop.longTimeoutMs);
            if (code == interop.timedOut) r.error = "DISM timed out after 60 minutes";
            else if (code is not (0 or interop.rebootRequired)) r.error = $"DISM exited with code {code}";
        }

        private static void cleanWindowsOld(cleanTarget t, targetCleanResult r)
        {
            string dir = t.roots.FirstOrDefault();
            if (dir == null || !Directory.Exists(dir)) return;
            if (!safePath.isRealDirectory(dir)) { r.error = "Windows.old is a link, not a folder — left alone"; return; }
            long before = scanner.directorySize(dir);
            // Windows.old is owned by TrustedInstaller. rd /s removes junctions inside it without
            // following them, which is what keeps this from reaching outside the folder.
            interop.run("takeown.exe", $"/F \"{dir}\" /R /D Y", interop.longTimeoutMs);
            interop.run("icacls.exe", $"\"{dir}\" /grant *S-1-5-32-544:F /T /C /Q", interop.longTimeoutMs);   // Administrators, by SID
            interop.run("cmd.exe", $"/c rd /s /q \"{dir}\"", interop.longTimeoutMs);
            r.freedBytes = Math.Max(0, before - scanner.directorySize(dir));
            if (Directory.Exists(dir)) r.error = "Some of Windows.old couldn't be removed (files in use?)";
        }
    }
}
