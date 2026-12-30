using System;

namespace CornSystems.CornClean
{
    // One thing CornClean can clean. Pure data — cleanCatalog builds the list, Scanner measures it
    // and Cleaner acts on it.
    public sealed class cleanTarget
    {
        public string    id          { get; init; }   // short, stable, used on the CLI: temp, wucache…
        public string    name        { get; init; }
        public string    category    { get; init; }
        public string    description { get; init; }
        public cleanKind kind        { get; init; } = cleanKind.files;
        public string[]  roots       { get; init; } = [];
        public string    filePattern { get; init; }   // null: every file under Roots; set: only top-level files matching it
        public TimeSpan  minAge      { get; init; }   // files written or created more recently than this are left alone
        public bool      needsAdmin  { get; init; }
        public bool      restorable  { get; init; } = true;   // false: deleted for good, never held
        public cleanRisk risk        { get; init; } = cleanRisk.safe;
        public bool      defaultOn   { get; init; }

        // Services stopped for the clean (so their cache files aren't locked) and started again
        // afterwards — only the ones that were actually running.
        public string[] stopServices { get; init; } = [];

        // The target is skipped while any of these processes is running ("Close Chrome first").
        public string[] blockingProcesses { get; init; } = [];
        public string   blockingAppName   { get; init; }
    }
}
