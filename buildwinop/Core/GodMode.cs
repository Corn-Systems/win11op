using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace Win11Optimizer
{
    // ── GOD MODE ─────────────────────────────────────────────────────────────
    // "God Mode" is the All Tasks shell folder: a flat list of every Control Panel
    // setting (~200 of them). Any folder whose name ends in .{ED7BA470-…} turns into
    // it, so creating one on the desktop is all this does — no registry, nothing to
    // undo. Deleting the folder removes it.
    public static class godMode
    {
        public const string clsid      = "{ED7BA470-8E54-465E-825C-99712043E01C}";
        public const string folderName = "GodMode." + clsid;

        private const int  SHCNE_MKDIR       = 0x00000008;
        private const uint SHCNF_PATHW       = 0x0005;
        private const uint SHCNF_FLUSHNOWAIT = 0x3000;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHChangeNotify")]
        private static extern void shChangeNotify(int eventId, uint flags, string item1, IntPtr item2);

        // GetFolderPath follows OneDrive / folder redirection, so this is the desktop the user
        // actually sees. (If a standard user elevated with someone else's admin credentials,
        // this is the admin's desktop — same caveat as every per-user tweak in the app.)
        public static string desktopDir => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

        // Any existing God Mode folder on the desktop, whatever its prefix ("GodMode.", "All Tasks."…)
        public static string findExisting()
        {
            try
            {
                string desk = desktopDir;
                if (string.IsNullOrEmpty(desk) || !Directory.Exists(desk)) return null;
                return Directory.EnumerateDirectories(desk)
                                .FirstOrDefault(d => d.EndsWith("." + clsid, StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception ex) { sessionLog.write("GODMODE FIND", ex); return null; }
        }

        // Returns the folder's path, or null with an error message
        public static string create(out string error)
        {
            error = null;
            try
            {
                string desk = desktopDir;
                if (string.IsNullOrEmpty(desk)) { error = "Couldn't locate the Desktop folder."; return null; }

                string path = Path.Combine(desk, folderName);
                Directory.CreateDirectory(path);

                // Explorer usually notices on its own; nudge it so the icon shows up straight away
                shChangeNotify(SHCNE_MKDIR, SHCNF_PATHW | SHCNF_FLUSHNOWAIT, path, IntPtr.Zero);
                sessionLog.write("GODMODE: created " + path);
                return path;
            }
            catch (Exception ex)
            {
                sessionLog.write("GODMODE CREATE", ex);
                error = ex.Message;
                return null;
            }
        }
    }
}
