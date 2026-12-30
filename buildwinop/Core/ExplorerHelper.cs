using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace Win11Optimizer
{
    // Many shell/UI tweaks (visual effects, menu delay, taskbar icons, animation
    // masks) take effect after an Explorer restart — no full reboot needed.
    // Blocking (it waits for the shell to come back) — call it from a background thread.
    public static class explorerHelper
    {
        public static bool restart(out string error)
        {
            error = null;
            try
            {
                // Only this session's shell: elevated, a plain /im also killed it for anyone else signed in
                int session;
                using (var self = Process.GetCurrentProcess()) session = self.SessionId;
                var (code, _, err) = proc.run("taskkill.exe", $"/f /fi \"SESSION eq {session}\" /im explorer.exe");
                // 128 = no explorer.exe was running; anything else non-zero means it couldn't be killed
                if (code != 0 && code != 128) { error = string.IsNullOrWhiteSpace(err) ? $"taskkill exit code {code}" : err.Trim(); return false; }

                // Winlogon restarts the shell itself (AutoRestartShell=1, the default) and starts it
                // as the signed-in user. Launching explorer.exe ourselves straight away used to race
                // that: either a second Explorer window popped open, or — when ours won — the shell
                // came back running ELEVATED, because this process is elevated.
                for (int i = 0; i < 20; i++)
                {
                    Thread.Sleep(250);
                    var shells = Process.GetProcessesByName("explorer");
                    bool back  = shells.Any(p => p.SessionId == session);
                    foreach (var p in shells) p.Dispose();
                    if (back) return true;
                }

                // AutoRestartShell is off, so start it ourselves — de-elevated via
                // `runas /trustlevel` (basic-user token), falling back to a plain launch.
                var (rc, _, rerr) = proc.run("runas.exe", "/trustlevel:0x20000 explorer.exe");
                if (rc != 0)
                {
                    Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true })?.Dispose();
                    sessionLog.write($"EXPLORER: runas /trustlevel failed ({rerr?.Trim()}), started explorer.exe directly");
                }
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }
    }
}
