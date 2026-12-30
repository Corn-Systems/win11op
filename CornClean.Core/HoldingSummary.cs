using System;

namespace CornSystems.CornClean
{
    public sealed class holdingSummary
    {
        public int       runs         { get; init; }
        public int       files        { get; init; }
        public long      bytes        { get; init; }
        public DateTime? nextPurgeUtc { get; init; }
        public bool      isEmpty => runs == 0;
    }
}
