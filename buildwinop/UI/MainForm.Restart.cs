using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Win11Optimizer
{
    // What applied tweaks are waiting on: Explorer restart, sign-out or reboot
    public partial class mainForm
    {
        // Records what a batch of applied (or undone) tweaks is waiting on and refreshes the badge
        private (List<string> reboot, List<string> signOut, List<string> explorer) notePending(IEnumerable<tweakEntry> entries)
        {
            var (reboot, signOut, explorer) = rebootInfo.split(entries);
            _pendingReboot.AddRange(reboot.Except(_pendingReboot).ToList());
            _pendingSignOut.AddRange(signOut.Except(_pendingSignOut).ToList());
            _pendingExplorer.AddRange(explorer.Except(_pendingExplorer).ToList());
            refreshRebootBadge();
            return (reboot, signOut, explorer);
        }

        private static string pendingSummary(List<string> reboot, List<string> signOut, List<string> explorer) =>
            reboot.Count   > 0 ? $" {reboot.Count} tweak(s) need a reboot."
          : signOut.Count  > 0 ? $" {signOut.Count} tweak(s) need you to sign out."
          : explorer.Count > 0 ? $" {explorer.Count} tweak(s) need an Explorer restart."
          : " No restart needed.";

        // Asks for the strongest restart that's needed — a reboot also covers sign-out and Explorer,
        // and signing out also restarts Explorer — so you're only ever asked once.
        private void promptPending(List<string> reboot, List<string> signOut, List<string> explorer)
        {
            if (reboot.Count > 0) promptReboot(reboot);
            else if (signOut.Count > 0) promptSignOut(signOut);
            else if (explorer.Count > 0 && MessageBox.Show(
                         $"{explorer.Count} tweak(s) take effect after an Explorer restart.\n\n" +
                         "Restart Explorer now? (Taskbar and folder windows reload — other apps are unaffected.)",
                         "Explorer Restart", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                         MessageBoxDefaultButton.Button1) == DialogResult.Yes)
                restartExplorer();
        }

        private void promptSignOut(List<string> pendingNames)
        {
            string list = pendingNames.Count <= 6
                ? "\n\nWaiting on the sign-out:" + bullets(pendingNames)
                : $"\n\n{pendingNames.Count} applied tweaks are waiting on the sign-out.";
            if (MessageBox.Show($"Some tweaks take effect the next time you sign in.{list}\n\n" +
                                "Sign out now? Save your work in other apps first — they will be closed.",
                    "Sign Out Required", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            if (!signOutHelper.signOut(out string err)) appendLog($"✘ Sign-out failed: {err}");
        }

        private void promptReboot(List<string> pendingNames)
        {
            string list = pendingNames.Count <= 6
                ? "\n\nWaiting on the reboot:" + bullets(pendingNames)
                : $"\n\n{pendingNames.Count} applied tweaks are waiting on the reboot.";
            if (MessageBox.Show($"Some tweaks require a reboot to take full effect.{list}\n\nWould you like to reboot now?",
                    "Reboot Required", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            try
            {
                var (code, _, err) = proc.run("shutdown.exe", "/r /t 10 /c \"Win11 Optimizer: Rebooting to apply tweaks.\"");
                if (code != 0) appendLog($"✘ Reboot failed: {err.Trim()} (exit code {code})");
            }
            catch (Exception ex)
            {
                sessionLog.write("REBOOT", ex);
                appendLog($"✘ Reboot failed: {ex.Message}");
            }
        }

        // Off the UI thread — the helper now waits (up to ~5 s) for Windows to bring the shell back
        private async void restartExplorer()
        {
            appendLog("⟳ Restarting Explorer…");
            string err = null;
            bool ok;
            try { ok = await Task.Run(() => explorerHelper.restart(out err)); }
            catch (Exception ex) { (ok, err) = (false, ex.Message); }
            if (IsDisposed) return;
            if (!ok)
            {
                appendLog($"✘ Explorer restart failed: {err}");
                return;
            }
            appendLog("⟳ Explorer restarted.");
            _pendingExplorer.Clear();
            refreshRebootBadge();
        }

        private void refreshRebootBadge()
        {
            var parts = new List<string>();
            if (_pendingReboot.Count   > 0) parts.Add($"{_pendingReboot.Count} awaiting reboot");
            if (_pendingSignOut.Count  > 0) parts.Add($"{_pendingSignOut.Count} awaiting sign-out");
            if (_pendingExplorer.Count > 0) parts.Add($"{_pendingExplorer.Count} awaiting Explorer restart");
            _rebootBadge.Text    = "⚠ " + string.Join("  ·  ", parts) + "  (click for list)";
            _rebootBadge.Visible = parts.Count > 0;
        }
    }
}
