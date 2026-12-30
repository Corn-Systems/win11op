using System;
using System.Collections.Generic;
using System.Linq;

namespace CornSystems.CornClean
{
    // What a scan found. Clean acts on exactly these files (Scan → Preview → Clean), so nothing
    // the preview didn't show is ever removed.
    public sealed class scanResult
    {
        public DateTime takenUtc { get; internal init; } = DateTime.UtcNow;
        public IReadOnlyList<scanItem> items { get; internal init; } = [];
        public long totalBytes => items.Where(i => i.sizeKnown).Sum(i => i.bytes);

        public scanItem this[string id] => items.FirstOrDefault(i => string.Equals(i.target.id, id, StringComparison.OrdinalIgnoreCase));

        // The same scan narrowed to the targets the user ticked.
        public scanResult only(IEnumerable<string> ids)
        {
            var keep = new HashSet<string>(ids ?? [], StringComparer.OrdinalIgnoreCase);
            return new scanResult { takenUtc = takenUtc, items = items.Where(i => keep.Contains(i.target.id)).ToList() };
        }
    }
}
