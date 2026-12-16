using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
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
    public sealed class HoldingArea
    {
        private const string ManifestName = "manifest.json";
        private const string FilesDirName = "files";
        private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

        public string   Root      { get; }
        public TimeSpan Retention { get; }

        public HoldingArea(string root, TimeSpan retention)
        {
            Root      = SafePath.Normalize(root);
            Retention = retention;
        }

        internal HoldingSession Begin()
        {
            Directory.CreateDirectory(Root);
            var now = DateTime.UtcNow;
            var run = new HeldRun
            {
                Id = $"{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}"[..24],
                CreatedUtc = now, PurgeAfterUtc = now + Retention,
            };
            run.Directory = Path.Combine(Root, run.Id);
            Directory.CreateDirectory(Path.Combine(run.Directory, FilesDirName));
            var s = new HoldingSession(this, run);
            Save(run);   // a manifest exists from the start, so a crash mid-clean still leaves a restorable run
            return s;
        }

        // Every run still held, oldest first. A folder with no readable manifest (a crash before the
        // first save) can't be restored, but is still purged on schedule.
        public List<HeldRun> Runs()
        {
            var runs = new List<HeldRun>();
            if (!SafePath.IsRealDirectory(Root)) return runs;
            IEnumerable<string> dirs;
            try { dirs = Directory.GetDirectories(Root); }
            catch (Exception ex) { CleanLog.Write("HOLDING LIST", ex); return runs; }
            foreach (var dir in dirs.Where(SafePath.IsRealDirectory))
            {
                HeldRun run = null;
                try
                {
                    string m = Path.Combine(dir, ManifestName);
                    if (File.Exists(m)) run = JsonSerializer.Deserialize<HeldRun>(File.ReadAllText(m));
                }
                catch (Exception ex) { CleanLog.Write("HOLDING MANIFEST " + Path.GetFileName(dir), ex); }
                if (run == null)
                {
                    DateTime created = Directory.GetCreationTimeUtc(dir);
                    run = new HeldRun { Id = Path.GetFileName(dir), CreatedUtc = created, PurgeAfterUtc = created + Retention, Orphan = true };
                }
                run.Files ??= new List<HeldFile>();
                run.Directory = dir;
                runs.Add(run);
            }
            return runs.OrderBy(r => r.CreatedUtc).ToList();
        }

        public HoldingSummary Summary()
        {
            var runs = Runs();
            return new HoldingSummary
            {
                Runs         = runs.Count,
                Files        = runs.Sum(r => r.Files.Count),
                Bytes        = runs.Sum(r => r.Orphan ? Scanner.DirectorySize(r.Directory) : r.Files.Sum(f => f.Size)),
                NextPurgeUtc = runs.Count > 0 ? runs.Min(r => r.PurgeAfterUtc) : null,
            };
        }

        // Puts every held file back where it came from. A file is only moved back when its original
        // path is still inside a root of the target that held it — a tampered manifest can't be used
        // to move files anywhere else. If something already exists at the original path (Windows
        // rebuilt the cache), the held copy is left alone and purged later.
        public RestoreResult Restore(IEnumerable<CleanTarget> catalog, IProgress<CleanProgress> progress = null, CancellationToken ct = default)
        {
            var targets = catalog.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);
            var res     = new RestoreResult();
            var runs    = Runs().Where(r => !r.Orphan).ToList();
            int total   = runs.Sum(r => r.Files.Count), done = 0;
            var checkedDirs = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

            foreach (var run in runs)
            {
                string filesDir = Path.Combine(run.Directory, FilesDirName);
                var keep = new List<HeldFile>();
                foreach (var f in run.Files)
                {
                    if (++done % 200 == 0) progress?.Report(new CleanProgress("Restoring", done, total, res.Bytes));
                    if (ct.IsCancellationRequested) { keep.Add(f); continue; }

                    string held = Path.Combine(filesDir, f.Held ?? "");
                    string root = targets.TryGetValue(f.TargetId ?? "", out var t)
                        ? t.Roots.FirstOrDefault(r => SafePath.IsInside(f.Original, r)) : null;
                    if (root == null || !SafePath.IsInside(held, filesDir))
                    {
                        res.Refused++;
                        CleanLog.Write($"RESTORE refused (outside its target's roots): {f.Original}");
                        keep.Add(f);
                        continue;
                    }
                    if (!File.Exists(held)) { res.Missing++; continue; }
                    if (File.Exists(f.Original) || Directory.Exists(f.Original)) { res.Conflicts++; keep.Add(f); continue; }

                    try
                    {
                        if (!SafePath.IsRealDirectory(root)) Directory.CreateDirectory(root);
                        if (!SafePath.IsRealDirectory(root) || !ExistingChainIsReal(f.Original, root, checkedDirs))
                        {
                            res.Refused++;
                            CleanLog.Write($"RESTORE refused (a folder on the way is now a link): {f.Original}");
                            keep.Add(f);
                            continue;
                        }
                        Directory.CreateDirectory(Path.GetDirectoryName(f.Original));
                        File.Move(held, f.Original);
                        res.Restored++;
                        res.Bytes += f.Size;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        res.Failed++;
                        CleanLog.Write("RESTORE " + f.Original, ex);
                        keep.Add(f);
                    }
                }
                run.Files = keep;
                if (keep.Count == 0) DeleteRun(run); else Save(run);
            }
            progress?.Report(new CleanProgress("Restoring", total, total, res.Bytes));
            return res;
        }

        // expiredOnly: just the runs past their purge date (call at start-up); otherwise everything.
        public PurgeResult Purge(bool expiredOnly)
        {
            var res = new PurgeResult();
            foreach (var run in Runs().Where(r => !expiredOnly || r.PurgeAfterUtc <= DateTime.UtcNow))
            {
                long bytes = run.Orphan ? Scanner.DirectorySize(run.Directory) : run.Files.Sum(f => f.Size);
                if (DeleteRun(run)) { res.Runs++; res.Bytes += bytes; }
                else res.Failed++;
            }
            if (res.Runs > 0) CleanLog.Write($"Purged {res.Runs} held run(s), {ByteSize.Format(res.Bytes)}");
            return res;
        }

        // ── internals ────────────────────────────────────────────────────
        internal string FilesDir(HeldRun run) => Path.Combine(run.Directory, FilesDirName);

        internal void Save(HeldRun run)
        {
            string path = Path.Combine(run.Directory, ManifestName), tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(run, Json));
            File.Move(tmp, path, overwrite: true);   // never a half-written manifest
        }

        // Folders between `root` and the original path that exist already must be real folders.
        private static bool ExistingChainIsReal(string original, string root, Dictionary<string, bool> cache)
        {
            string dir = Path.GetDirectoryName(SafePath.Normalize(original));
            while (dir != null && !Directory.Exists(dir) && SafePath.IsInside(dir, root)) dir = Path.GetDirectoryName(dir);
            return dir != null && SafePath.ChainIsReal(Path.Combine(dir, "x"), root, cache);
        }

        // Deletes one run folder without following any link inside it.
        internal bool DeleteRun(HeldRun run)
        {
            if (!SafePath.IsInside(run.Directory, Root) || !SafePath.IsRealDirectory(run.Directory)) return false;
            try
            {
                var dirs = new List<string> { run.Directory };
                var stack = new Stack<string>();
                stack.Push(run.Directory);
                while (stack.Count > 0)
                {
                    var d = stack.Pop();
                    foreach (var e in new DirectoryInfo(d).EnumerateFileSystemInfos())
                    {
                        if (SafePath.IsReparsePoint(e))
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
                CleanLog.Write("HOLDING PURGE " + run.Id, ex);
                return false;
            }
        }
    }

    // One clean's worth of held files, open while the clean runs.
    internal sealed class HoldingSession
    {
        private const int SaveEvery = 500;
        private readonly HoldingArea _area;
        private int _sinceSave;

        public HeldRun Run { get; }

        public HoldingSession(HoldingArea area, HeldRun run) { _area = area; Run = run; }

        // Moves one file in. Throws like File.Move does; the caller sorts in-use from denied.
        public void Hold(CleanTarget target, ScanFile file)
        {
            int rootIndex = Math.Max(0, Array.FindIndex(target.Roots, r => string.Equals(SafePath.Normalize(r), file.Root, StringComparison.OrdinalIgnoreCase)));
            string rel  = Path.Combine(target.Id, rootIndex.ToString(), Path.GetRelativePath(file.Root, file.Path));
            string dest = Path.Combine(_area.FilesDir(Run), rel);
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            File.Move(file.Path, dest);
            Run.Files.Add(new HeldFile { TargetId = target.Id, Original = file.Path, Held = rel, Size = file.Size });
            if (++_sinceSave >= SaveEvery) { _area.Save(Run); _sinceSave = 0; }
        }

        // Writes the final manifest, or drops the run if nothing ended up in it.
        public void Finish()
        {
            if (Run.Files.Count == 0) _area.DeleteRun(Run);
            else _area.Save(Run);
        }
    }

    public sealed class HeldRun
    {
        public string   Id            { get; set; }
        public DateTime CreatedUtc    { get; set; }
        public DateTime PurgeAfterUtc { get; set; }
        public List<HeldFile> Files   { get; set; } = new();

        [JsonIgnore] public long   Bytes     => Files.Sum(f => f.Size);
        [JsonIgnore] public bool   Orphan    { get; internal set; }
        [JsonIgnore] internal string Directory { get; set; }
    }

    public sealed class HeldFile
    {
        public string TargetId { get; set; }
        public string Original { get; set; }
        public string Held     { get; set; }   // relative to the run's files\ folder
        public long   Size     { get; set; }
    }

    public sealed class HoldingSummary
    {
        public int       Runs         { get; init; }
        public int       Files        { get; init; }
        public long      Bytes        { get; init; }
        public DateTime? NextPurgeUtc { get; init; }
        public bool      IsEmpty => Runs == 0;
    }

    public sealed class RestoreResult
    {
        public int  Restored  { get; internal set; }
        public long Bytes     { get; internal set; }
        public int  Conflicts { get; internal set; }   // a newer copy is already there; the held one stays until purge
        public int  Missing   { get; internal set; }
        public int  Refused   { get; internal set; }
        public int  Failed    { get; internal set; }
    }

    public sealed class PurgeResult
    {
        public int  Runs   { get; internal set; }
        public long Bytes  { get; internal set; }
        public int  Failed { get; internal set; }
    }
}
