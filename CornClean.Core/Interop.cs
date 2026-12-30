using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace CornSystems.CornClean
{
    // The small bits of Windows the engine needs: elevation, the Recycle Bin API and running a
    // system tool with a time limit. Kept here so Scanner and Cleaner read as plain logic.
    internal static class interop
    {
        // ── Elevation ────────────────────────────────────────────────────
        private static bool? _admin;
        public static bool isAdmin => _admin ??= checkAdmin();

        private static bool checkAdmin()
        {
            if (!OperatingSystem.IsWindows()) return false;
            try
            {
                using var id = WindowsIdentity.GetCurrent();
                return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch (Exception ex) { cleanLog.write("ADMIN CHECK", ex); return false; }
        }

        public static string runningProcess(string[] names)
        {
            foreach (var name in names)
            {
                Process[] found = [];
                try
                {
                    found = Process.GetProcessesByName(name);
                    if (found.Length > 0) return name;
                }
                catch (Exception ex) { cleanLog.write("PROCESS CHECK", ex); }
                finally { foreach (var p in found) p.Dispose(); }
            }
            return null;
        }

        // ── Recycle Bin ──────────────────────────────────────────────────
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHQueryRecycleBinW")]
        private static extern int shQueryRecycleBin(string pszRootPath, ref SHQUERYRBINFO pSHQueryRBInfo);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHEmptyRecycleBinW")]
        private static extern int shEmptyRecycleBin(IntPtr hwnd, string pszRootPath, uint dwFlags);

        [StructLayout(LayoutKind.Sequential)]
        private struct SHQUERYRBINFO
        {
            public int  cbSize;
            public long i64Size;
            public long i64NumItems;
        }

        private const uint SHERB_NOCONFIRMATION = 0x1, SHERB_NOPROGRESSUI = 0x2, SHERB_NOSOUND = 0x4;
        private const int  E_UNEXPECTED = unchecked((int)0x8000FFFF);   // what SHEmptyRecycleBin returns for an empty bin

        public static long recycleBinSize()
        {
            if (!OperatingSystem.IsWindows()) return 0;
            try
            {
                var info = new SHQUERYRBINFO { cbSize = Marshal.SizeOf<SHQUERYRBINFO>() };
                return shQueryRecycleBin(null, ref info) == 0 ? info.i64Size : 0;
            }
            catch (Exception ex) { cleanLog.write("RECYCLE BIN", ex); return 0; }
        }

        // Returns null on success, or the error.
        public static string emptyRecycleBin()
        {
            if (!OperatingSystem.IsWindows()) return "Not supported on this OS";
            int hr = shEmptyRecycleBin(IntPtr.Zero, null, SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND);
            return hr == 0 || hr == E_UNEXPECTED ? null : $"SHEmptyRecycleBin failed (0x{hr:X8})";
        }

        // ── System tools ─────────────────────────────────────────────────
        public const int defaultTimeoutMs = 15 * 60 * 1000;   // 15 min
        public const int longTimeoutMs    = 60 * 60 * 1000;   // 60 min — DISM, Windows.old
        public const int timedOut         = -2;
        public const int rebootRequired   = 3010;   // ERROR_SUCCESS_REBOOT_REQUIRED: it worked, a restart finishes it

        // Always the copy in System32, never whatever an earlier PATH entry offers.
        public static int run(string exe, string args, int timeoutMs = defaultTimeoutMs)
        {
            var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, exe), args)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
            };
            using var p = Process.Start(psi);
            if (p == null) return -1;
            // Drain both pipes so a chatty tool (DISM's progress bar) can't block on a full buffer
            p.OutputDataReceived += (s, e) => { };
            p.ErrorDataReceived  += (s, e) => { };
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            if (!p.WaitForExit(timeoutMs))
            {
                try { p.Kill(entireProcessTree: true); }
                catch (Exception ex) { cleanLog.write("TOOL KILL " + exe, ex); }
                return timedOut;
            }
            p.WaitForExit();
            return p.ExitCode;
        }
    }
}
