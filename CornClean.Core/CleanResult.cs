using System;
using System.Collections.Generic;
using System.Linq;

namespace CornSystems.CornClean
{
    public sealed class cleanResult
    {
        public List<targetCleanResult> targets { get; } = new();
        public string   holdingRunId  { get; internal set; }
        public DateTime? purgeAfterUtc { get; internal set; }
        public bool     cancelled     { get; internal set; }

        public long freedBytes   => targets.Sum(t => t.freedBytes);
        public long heldBytes    => targets.Sum(t => t.heldBytes);
        public int  skippedInUse => targets.Sum(t => t.skippedInUse);
        public int  skippedFiles => targets.Sum(t => t.skippedFiles);
        public bool anyErrors    => targets.Any(t => !t.ok);

        // Holding files frees nothing until they're purged, and this line says so:
        // "Freed: 1.2 GB · Held for restore: 3.4 GB · purges in 7 days"
        public string summary()
        {
            string s = $"Freed: {byteSize.format(freedBytes)}";
            if (targets.Any(t => !t.freedKnown && t.ok && t.skippedReason == null)) s += " (+ DISM, not measured)";
            if (heldBytes > 0)
            {
                s += $" · Held for restore: {byteSize.format(heldBytes)}";
                if (purgeAfterUtc is DateTime p) s += $" · purges in {byteSize.days(p)}";
            }
            return s;
        }
    }
}
