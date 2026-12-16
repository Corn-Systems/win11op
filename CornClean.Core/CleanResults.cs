using System;
using System.Collections.Generic;
using System.Linq;

namespace CornSystems.CornClean
{
    // One file the scan found. Root is the target root it was found under, which Cleaner uses to
    // re-check containment before touching it.
    public readonly record struct ScanFile(string Path, long Size, string Root);

    public sealed class ScanItem
    {
        internal readonly List<ScanFile> files = new();

        public CleanTarget Target       { get; internal init; }
        public long        Bytes        { get; internal set; }
        public bool        SizeKnown    { get; internal set; } = true;   // false for DISM: no cheap way to measure it
        public string      BlockedReason { get; internal set; }          // "Close Chrome first", "Needs Administrator"
        public int         SkippedRecent { get; internal set; }          // newer than the target's MinAge
        public int         SkippedLinks  { get; internal set; }          // junctions / symlinks not followed
        public IReadOnlyList<ScanFile> Files => files;
        public int FileCount => Target.Kind == CleanKind.Files ? files.Count : 0;
        public bool IsBlocked => BlockedReason != null;
    }

    // What a scan found. Clean acts on exactly these files (Scan → Preview → Clean), so nothing
    // the preview didn't show is ever removed.
    public sealed class ScanResult
    {
        public DateTime TakenUtc { get; internal init; } = DateTime.UtcNow;
        public IReadOnlyList<ScanItem> Items { get; internal init; } = [];
        public long TotalBytes => Items.Where(i => i.SizeKnown).Sum(i => i.Bytes);

        public ScanItem this[string id] => Items.FirstOrDefault(i => string.Equals(i.Target.Id, id, StringComparison.OrdinalIgnoreCase));

        // The same scan narrowed to the targets the user ticked.
        public ScanResult Only(IEnumerable<string> ids)
        {
            var keep = new HashSet<string>(ids ?? [], StringComparer.OrdinalIgnoreCase);
            return new ScanResult { TakenUtc = TakenUtc, Items = Items.Where(i => keep.Contains(i.Target.Id)).ToList() };
        }
    }

    public sealed class TargetCleanResult
    {
        public CleanTarget Target { get; internal init; }
        public long   FreedBytes     { get; internal set; }
        public bool   FreedKnown     { get; internal set; } = true;   // false for DISM
        public long   HeldBytes      { get; internal set; }
        public int    FilesDeleted   { get; internal set; }
        public int    FilesHeld      { get; internal set; }
        public int    SkippedInUse   { get; internal set; }
        public int    SkippedDenied  { get; internal set; }
        public int    SkippedChanged { get; internal set; }   // rewritten, replaced or turned into a link since the scan
        public string SkippedReason  { get; internal set; }   // the whole target was skipped (browser open…)
        public string Error          { get; internal set; }
        public bool   Ok => Error == null;
        public int    SkippedFiles => SkippedInUse + SkippedDenied + SkippedChanged;
    }

    public sealed class CleanResult
    {
        public List<TargetCleanResult> Targets { get; } = new();
        public string   HoldingRunId  { get; internal set; }
        public DateTime? PurgeAfterUtc { get; internal set; }
        public bool     Cancelled     { get; internal set; }

        public long FreedBytes   => Targets.Sum(t => t.FreedBytes);
        public long HeldBytes    => Targets.Sum(t => t.HeldBytes);
        public int  SkippedInUse => Targets.Sum(t => t.SkippedInUse);
        public int  SkippedFiles => Targets.Sum(t => t.SkippedFiles);
        public bool AnyErrors    => Targets.Any(t => !t.Ok);

        // Holding files frees nothing until they're purged, and this line says so:
        // "Freed: 1.2 GB · Held for restore: 3.4 GB · purges in 7 days"
        public string Summary()
        {
            string s = $"Freed: {ByteSize.Format(FreedBytes)}";
            if (Targets.Any(t => !t.FreedKnown && t.Ok && t.SkippedReason == null)) s += " (+ DISM, not measured)";
            if (HeldBytes > 0)
            {
                s += $" · Held for restore: {ByteSize.Format(HeldBytes)}";
                if (PurgeAfterUtc is DateTime p) s += $" · purges in {ByteSize.Days(p)}";
            }
            return s;
        }
    }

    public readonly record struct ScanProgress(string TargetName, int TargetIndex, int TargetCount, int FilesFound, long BytesFound);
    public readonly record struct CleanProgress(string TargetName, int Done, int Total, long Bytes);

    public static class ByteSize
    {
        public static string Format(long bytes)
        {
            double b = Math.Max(0, bytes);
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            int i = 0;
            while (b >= 1024 && i < units.Length - 1) { b /= 1024; i++; }
            return $"{b:0.#} {units[i]}";
        }

        // "7 days", "1 day", "today"
        public static string Days(DateTime utc)
        {
            int d = (int)Math.Ceiling((utc - DateTime.UtcNow).TotalDays);
            return d <= 0 ? "today" : d == 1 ? "1 day" : $"{d} days";
        }
    }
}
