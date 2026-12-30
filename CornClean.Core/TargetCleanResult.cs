
namespace CornSystems.CornClean
{
    public sealed class targetCleanResult
    {
        public cleanTarget target { get; internal init; }
        public long   freedBytes     { get; internal set; }
        public bool   freedKnown     { get; internal set; } = true;   // false for DISM
        public long   heldBytes      { get; internal set; }
        public int    filesDeleted   { get; internal set; }
        public int    filesHeld      { get; internal set; }
        public int    skippedInUse   { get; internal set; }
        public int    skippedDenied  { get; internal set; }
        public int    skippedChanged { get; internal set; }   // rewritten, replaced or turned into a link since the scan
        public string skippedReason  { get; internal set; }   // the whole target was skipped (browser open…)
        public string error          { get; internal set; }
        public bool   ok => error == null;
        public int    skippedFiles => skippedInUse + skippedDenied + skippedChanged;
    }
}
