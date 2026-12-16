using System;
using System.Collections.Generic;
using System.IO;

namespace CornSystems.CornClean
{
    // The rules that keep a cleaner from wiping something it shouldn't:
    //   • never follow a reparse point (junction, symlink, mount point) — skip it
    //   • only act on a path that resolves to somewhere inside a known root
    //   • re-check both right before acting, because a folder can be swapped for a link after the scan
    internal static class SafePath
    {
        public static string Normalize(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

        public static bool IsReparsePoint(FileSystemInfo info) => (info.Attributes & FileAttributes.ReparsePoint) != 0;

        // True only for a directory that exists and is not itself a link.
        public static bool IsRealDirectory(string dir)
        {
            try
            {
                var a = File.GetAttributes(dir);
                return (a & FileAttributes.Directory) != 0 && (a & FileAttributes.ReparsePoint) == 0;
            }
            catch (Exception) { return false; }   // missing or unreadable: not something to clean
        }

        // `path` is strictly inside `root` after both are resolved. A drive root is never a valid
        // clean root, so "C:\" contains nothing as far as this check is concerned.
        public static bool IsInside(string path, string root)
        {
            if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(root)) return false;
            string p, r;
            try { p = Normalize(path); r = Normalize(root); }
            catch (Exception) { return false; }   // malformed path
            if (string.Equals(Path.GetPathRoot(r), r, StringComparison.OrdinalIgnoreCase)) return false;
            return p.Length > r.Length + 1
                && p.StartsWith(r, StringComparison.OrdinalIgnoreCase)
                && p[r.Length] == Path.DirectorySeparatorChar;
        }

        public static bool IsInsideAny(string path, IEnumerable<string> roots)
        {
            if (roots == null) return false;
            foreach (var r in roots)
                if (string.Equals(Normalize(path), Normalize(r), StringComparison.OrdinalIgnoreCase) || IsInside(path, r)) return true;
            return false;
        }

        // Every folder from `root` down to the one holding `file` is still a real directory, so no
        // part of the path was replaced by a junction since the scan. `cache` is per clean run.
        public static bool ChainIsReal(string file, string root, Dictionary<string, bool> cache)
        {
            string r = Normalize(root);
            string dir = Path.GetDirectoryName(Normalize(file));
            var pending = new List<string>();
            bool ok = true;
            while (dir != null && dir.Length >= r.Length)
            {
                if (cache.TryGetValue(dir, out bool known)) { ok = known; break; }   // its ancestors were checked with it
                pending.Add(dir);
                if (string.Equals(dir, r, StringComparison.OrdinalIgnoreCase)) break;
                dir = Path.GetDirectoryName(dir);
            }
            if (ok)
                foreach (var d in pending)
                    if (!IsRealDirectory(d)) { ok = false; break; }
            foreach (var d in pending) cache[d] = ok;
            return ok;
        }
    }
}
