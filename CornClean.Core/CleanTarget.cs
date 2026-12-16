using System;

namespace CornSystems.CornClean
{
    // Safe: caches that rebuild themselves. Moderate: safe to remove, but you lose something you
    // might want later (crash dumps for troubleshooting). Permanent: can't go through the holding
    // area, so it can't be undone (Recycle Bin, DISM component cleanup, Windows.old).
    public enum CleanRisk { Safe, Moderate, Permanent }

    // Files: walk Roots and hold or delete what's found. The others have a handler of their own.
    public enum CleanKind { Files, RecycleBin, ComponentStore, WindowsOld }

    // One thing CornClean can clean. Pure data — CleanCatalog builds the list, Scanner measures it
    // and Cleaner acts on it.
    public sealed class CleanTarget
    {
        public string    Id          { get; init; }   // short, stable, used on the CLI: temp, wucache…
        public string    Name        { get; init; }
        public string    Category    { get; init; }
        public string    Description { get; init; }
        public CleanKind Kind        { get; init; } = CleanKind.Files;
        public string[]  Roots       { get; init; } = [];
        public string    FilePattern { get; init; }   // null: every file under Roots; set: only top-level files matching it
        public TimeSpan  MinAge      { get; init; }   // files written or created more recently than this are left alone
        public bool      NeedsAdmin  { get; init; }
        public bool      Restorable  { get; init; } = true;   // false: deleted for good, never held
        public CleanRisk Risk        { get; init; } = CleanRisk.Safe;
        public bool      DefaultOn   { get; init; }

        // Services stopped for the clean (so their cache files aren't locked) and started again
        // afterwards — only the ones that were actually running.
        public string[] StopServices { get; init; } = [];

        // The target is skipped while any of these processes is running ("Close Chrome first").
        public string[] BlockingProcesses { get; init; } = [];
        public string   BlockingAppName   { get; init; }
    }
}
