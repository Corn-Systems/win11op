using System;
using System.IO;

namespace CornSystems.CornClean
{
    // One clean's worth of held files, open while the clean runs.
    internal sealed class holdingSession
    {
        private const int saveEvery = 500;
        private readonly holdingArea _area;
        private int _sinceSave;

        public heldRun run { get; }

        public holdingSession(holdingArea area, heldRun run) { _area = area; this.run = run; }

        // Moves one file in. Throws like File.Move does; the caller sorts in-use from denied.
        public void hold(cleanTarget target, scanFile file)
        {
            int rootIndex = Math.Max(0, Array.FindIndex(target.roots, r => string.Equals(safePath.normalize(r), file.root, StringComparison.OrdinalIgnoreCase)));
            string rel  = Path.Combine(target.id, rootIndex.ToString(), Path.GetRelativePath(file.root, file.path));
            string dest = Path.Combine(_area.filesDir(run), rel);
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            File.Move(file.path, dest);
            run.files.Add(new heldFile { targetId = target.id, original = file.path, held = rel, size = file.size });
            if (++_sinceSave >= saveEvery) { _area.save(run); _sinceSave = 0; }
        }

        // Writes the final manifest, or drops the run if nothing ended up in it.
        public void finish()
        {
            if (run.files.Count == 0) _area.deleteRun(run);
            else _area.save(run);
        }
    }
}
