using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace CornSystems.CornClean
{
    // Where cleaned files wait before they're really deleted, so a clean can be undone.
    //
    //   <Root>\<run id>\manifest.json   what was moved, from where
    //   <Root>\<run id>\files\<target>\<root #>\<path relative to that root>
    //
    // Moving a file here frees no space until the run is purged, and the UI says so. Put Root on
    // the same drive as what gets cleaned so a move is a rename, not a copy.
    public sealed class holdingArea
    {
        private const string manifestName = "manifest.json";
        private const string filesDirName = "files";
        private static readonly JsonSerializerOptions json = new() { WriteIndented = true };

        public string   root      { get; }
        public TimeSpan retention { get; }

        public holdingArea(string root, TimeSpan retention)
        {
            this.root      = safePath.normalize(root);
            this.retention = retention;
        }

        internal holdingSession begin()
        {
            Directory.CreateDirectory(root);
            var now = DateTime.UtcNow;
            var run = new heldRun
            {
                id = $"{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}"[..24],
                createdUtc = now, purgeAfterUtc = now + retention,
            };
            run.directory = Path.Combine(root, run.id);
            Directory.CreateDirectory(Path.Combine(run.directory, filesDirName));
            var s = new holdingSession(this, run);
            save(run);   // a manifest exists from the start, so a crash mid-clean still leaves a restorable run
            return s;
        }

        // Every run still held, oldest first. A folder with no readable manifest (a crash before the
        // first save) can't be restored, but is still purged on schedule.
        public List<heldRun> heldRuns()
        {
            var runs = new List<heldRun>();
            if (!safePath.isRealDirectory(root)) return runs;
            IEnumerable<string> dirs;
            try { dirs = Directory.GetDirectories(root); }
            catch (Exception ex) { cleanLog.write("HOLDING LIST", ex); return runs; }
            foreach (var dir in dirs.Where(safePath.isRealDirectory))
            {
                heldRun run = null;
                try
                {
                    string m = Path.Combine(dir, manifestName);
                    if (File.Exists(m)) run = JsonSerializer.Deserialize<heldRun>(File.ReadAllText(m));
                }
                catch (Exception ex) { cleanLog.write("HOLDING MANIFEST " + Path.GetFileName(dir), ex); }
                if (run == null)
                {
                    DateTime created = Directory.GetCreationTimeUtc(dir);
                    run = new heldRun { id = Path.GetFileName(dir), createdUtc = created, purgeAfterUtc = created + retention, orphan = true };
                }
                run.files ??= new List<heldFile>();
                run.directory = dir;
                runs.Add(run);
            }
            return runs.OrderBy(r => r.createdUtc).ToList();
        }

        public holdingSummary summary()
        {
            var runs = heldRuns();
            return new holdingSummary
            {
                runs         = runs.Count,
                files        = runs.Sum(r => r.files.Count),
                bytes        = runs.Sum(r => r.orphan ? scanner.directorySize(r.directory) : r.files.Sum(f => f.size)),
                nextPurgeUtc = runs.Count > 0 ? runs.Min(r => r.purgeAfterUtc) : null,
            };
        }

        // Puts every held file back where it came from. A file is only moved back when its original
        // path is still inside a root of the target that held it — a tampered manifest can't be used
        // to move files anywhere else. If something already exists at the original path (Windows
        // rebuilt the cache), the held copy is left alone and purged later.
        public restoreResult restore(IEnumerable<cleanTarget> catalog, IProgress<cleanProgress> progress = null, CancellationToken ct = default)
        {
            var targets = catalog.ToDictionary(t => t.id, StringComparer.OrdinalIgnoreCase);
            var res     = new restoreResult();
            var runs    = heldRuns().Where(r => !r.orphan).ToList();
            int total   = runs.Sum(r => r.files.Count), done = 0;
            var checkedDirs = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

            foreach (var run in runs)
            {
                string filesDir = Path.Combine(run.directory, filesDirName);
                var keep = new List<heldFile>();
                foreach (var f in run.files)
                {
                    if (++done % 200 == 0) progress?.Report(new cleanProgress("Restoring", done, total, res.bytes));
                    if (ct.IsCancellationRequested) { keep.Add(f); continue; }

                    string held = Path.Combine(filesDir, f.held ?? "");
                    string root = targets.TryGetValue(f.targetId ?? "", out var t)
                        ? t.roots.FirstOrDefault(r => safePath.isInside(f.original, r)) : null;
                    if (root == null || !safePath.isInside(held, filesDir))
                    {
                        res.refused++;
                        cleanLog.write($"RESTORE refused (outside its target's roots): {f.original}");
                        keep.Add(f);
                        continue;
                    }
                    if (!File.Exists(held)) { res.missing++; continue; }
                    if (File.Exists(f.original) || Directory.Exists(f.original)) { res.conflicts++; keep.Add(f); continue; }

                    try
                    {
                        if (!safePath.isRealDirectory(root)) Directory.CreateDirectory(root);
                        if (!safePath.isRealDirectory(root) || !existingChainIsReal(f.original, root, checkedDirs))
                        {
                            res.refused++;
                            cleanLog.write($"RESTORE refused (a folder on the way is now a link): {f.original}");
                            keep.Add(f);
                            continue;
                        }
                        Directory.CreateDirectory(Path.GetDirectoryName(f.original));
                        File.Move(held, f.original);
                        res.restored++;
                        res.bytes += f.size;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        res.failed++;
                        cleanLog.write("RESTORE " + f.original, ex);
                        keep.Add(f);
                    }
                }
                run.files = keep;
                if (keep.Count == 0) deleteRun(run); else save(run);
            }
            progress?.Report(new cleanProgress("Restoring", total, total, res.bytes));
            return res;
        }

        // expiredOnly: just the runs past their purge date (call at start-up); otherwise everything.
        public purgeResult purge(bool expiredOnly)
        {
            var res = new purgeResult();
            foreach (var run in heldRuns().Where(r => !expiredOnly || r.purgeAfterUtc <= DateTime.UtcNow))
            {
                long bytes = run.orphan ? scanner.directorySize(run.directory) : run.files.Sum(f => f.size);
                if (deleteRun(run)) { res.runs++; res.bytes += bytes; }
                else res.failed++;
            }
            if (res.runs > 0) cleanLog.write($"Purged {res.runs} held run(s), {byteSize.format(res.bytes)}");
            return res;
        }

        // ── internals ────────────────────────────────────────────────────
        internal string filesDir(heldRun run) => Path.Combine(run.directory, filesDirName);

        internal void save(heldRun run)
        {
            string path = Path.Combine(run.directory, manifestName), tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(run, json));
            File.Move(tmp, path, overwrite: true);   // never a half-written manifest
        }

        // Folders between `root` and the original path that exist already must be real folders.
        private static bool existingChainIsReal(string original, string root, Dictionary<string, bool> cache)
        {
            string dir = Path.GetDirectoryName(safePath.normalize(original));
            while (dir != null && !Directory.Exists(dir) && safePath.isInside(dir, root)) dir = Path.GetDirectoryName(dir);
            return dir != null && safePath.chainIsReal(Path.Combine(dir, "x"), root, cache);
        }

        // Deletes one run folder without following any link inside it.
        internal bool deleteRun(heldRun run)
        {
            if (!safePath.isInside(run.directory, root) || !safePath.isRealDirectory(run.directory)) return false;
            try
            {
                var dirs = new List<string> { run.directory };
                var stack = new Stack<string>();
                stack.Push(run.directory);
                while (stack.Count > 0)
                {
                    var d = stack.Pop();
                    foreach (var e in new DirectoryInfo(d).EnumerateFileSystemInfos())
                    {
                        if (safePath.isReparsePoint(e))
                        {
                            // Remove the link itself, never what it points at
                            if (e is DirectoryInfo) Directory.Delete(e.FullName, false); else File.Delete(e.FullName);
                        }
                        else if (e is DirectoryInfo sub) { dirs.Add(sub.FullName); stack.Push(sub.FullName); }
                        else
                        {
                            if ((e.Attributes & FileAttributes.ReadOnly) != 0) e.Attributes &= ~FileAttributes.ReadOnly;
                            File.Delete(e.FullName);
                        }
                    }
                }
                foreach (var d in dirs.OrderByDescending(d => d.Length)) Directory.Delete(d, false);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                cleanLog.write("HOLDING PURGE " + run.id, ex);
                return false;
            }
        }
    }
}
