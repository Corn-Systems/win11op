using System.Collections.Generic;

namespace CornSystems.CornClean
{
    public sealed class scanItem
    {
        internal readonly List<scanFile> fileList = new();

        public cleanTarget target       { get; internal init; }
        public long        bytes        { get; internal set; }
        public bool        sizeKnown    { get; internal set; } = true;   // false for DISM: no cheap way to measure it
        public string      blockedReason { get; internal set; }          // "Close Chrome first", "Needs Administrator"
        public int         skippedRecent { get; internal set; }          // newer than the target's MinAge
        public int         skippedLinks  { get; internal set; }          // junctions / symlinks not followed
        public IReadOnlyList<scanFile> files => fileList;
        public int fileCount => target.kind == cleanKind.files ? fileList.Count : 0;
        public bool isBlocked => blockedReason != null;
    }
}
