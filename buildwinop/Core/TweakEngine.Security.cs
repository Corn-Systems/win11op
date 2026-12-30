using System;
using System.Linq;

namespace Win11Optimizer
{
    // SMBv1, PowerShell 2.0, firewall and Remote Desktop
    public static partial class tweakEngine
    {
        // Remembers which halves were on, so Undo turns back on exactly those. It used to have no
        // revert at all: Undo reported success and left SMBv1 off.
        private static void applySmb1()
        {
            var (_, outp, _) = proc.powerShell(
                "'SERVER=' + (Get-SmbServerConfiguration -ErrorAction SilentlyContinue).EnableSMB1Protocol; " +
                "'FEATURE=' + (Get-WindowsOptionalFeature -Online -FeatureName SMB1Protocol -ErrorAction SilentlyContinue).State");
            var lines = (outp ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            string server = lines.FirstOrDefault(l => l.StartsWith("SERVER="))?[7..], feature = lines.FirstOrDefault(l => l.StartsWith("FEATURE="))?[8..];

            if (same(server, "False")) report("Disable SMBv1 server (already off)");
            else
            {
                runPowerShell("Set-SmbServerConfiguration -EnableSMB1Protocol $false -Force -ErrorAction Stop", "Disable SMBv1 server");
                if (_results[^1].success && same(server, "True")) recordMarker("Smb1Server");
            }

            if (feature?.StartsWith("Disabled", StringComparison.OrdinalIgnoreCase) == true) report("Remove SMBv1 feature (already off)");
            else
            {
                runPowerShell("Disable-WindowsOptionalFeature -Online -FeatureName SMB1Protocol -NoRestart -ErrorAction Stop | Out-Null", "Remove SMBv1 feature");
                if (_results[^1].success && same(feature, "Enabled")) recordMarker("Smb1Feature");
            }
        }

        // ── POWERSHELL 2.0 ────────────────────────────────────────────────
        private static void applyPowerShell2()
        {
            const string name = "Remove PowerShell 2.0";
            try
            {
                var (code, outp, _) = proc.powerShell("(Get-WindowsOptionalFeature -Online -FeatureName MicrosoftWindowsPowerShellV2Root -ErrorAction SilentlyContinue).State");
                string state = (outp ?? "").Trim();
                if (code != 0 || state.Length == 0) { report(name + " (not present on this Windows build)"); return; }
                if (state.Equals("Disabled", StringComparison.OrdinalIgnoreCase)) { report(name + " (already off)"); return; }

                runPowerShell("'MicrosoftWindowsPowerShellV2','MicrosoftWindowsPowerShellV2Root' | ForEach-Object { " +
                              "Disable-WindowsOptionalFeature -Online -FeatureName $_ -NoRestart -ErrorAction Stop | Out-Null }", name);
                if (_results[^1].success) recordMarker("PowerShell2");
            }
            catch (Exception ex) { report(name, false, ex.Message); }
        }

        // ── FIREWALL ──────────────────────────────────────────────────────
        // Only profiles that are currently off (or unconfigured) are touched, and each one's old state is kept for Undo.
        private static void applyFirewall()
        {
            const string name = "Windows Firewall";
            try
            {
                var (code, outp, _) = proc.powerShell("Get-NetFirewallProfile | ForEach-Object { $_.Name + '|' + $_.Enabled }");
                var rows = (outp ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                                       .Select(l => l.Split('|')).Where(a => a.Length == 2 && firewallProfiles.Contains(a[0])).ToList();
                if (code != 0 || rows.Count == 0) { report(name, false, "Could not read the firewall profiles"); return; }

                foreach (var (profile, state) in rows.Select(r => (r[0], r[1])))
                {
                    if (state.Equals("True", StringComparison.OrdinalIgnoreCase)) { report($"Firewall {profile} profile (already on)"); continue; }
                    if (firewallStates.Contains(state)) addBackup(firewallKind, "FIREWALL", profile, "Enabled", state);
                    runPowerShell($"Set-NetFirewallProfile -Profile {profile} -Enabled True -ErrorAction Stop", $"Enable firewall: {profile} profile");
                }
            }
            catch (Exception ex) { report(name, false, ex.Message); }
        }

        // ── REMOTE DESKTOP FIREWALL RULES ─────────────────────────────────
        // Uses the group's resource ID, not the name "Remote Desktop" (translated on non-English
        // Windows, so the old netsh call failed there). Saves exactly which rules were on so Undo
        // turns those back on — the old Undo restored the registry value and left RDP blocked.
        private static void applyRdpFirewall()
        {
            const string name = "Block Remote Desktop firewall rules";
            try
            {
                var (code, outp, _) = proc.powerShell(
                    $"Get-NetFirewallRule -Group '{rdpFirewallGroup}' -ErrorAction SilentlyContinue | Where-Object {{ $_.Enabled -eq 'True' }} | ForEach-Object {{ $_.Name }}");
                if (code != 0) { report(name, false, "Could not read the Remote Desktop firewall rules"); return; }
                var names = (outp ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                                        .Where(n => ruleNameRx.IsMatch(n)).ToList();
                if (names.Count == 0) { report(name + " (already off)"); return; }
                addBackup(fwRulesKind, "FWRULES", "RemoteDesktop", "Enabled", string.Join(",", names));
                runPowerShell($"Disable-NetFirewallRule -Name {string.Join(",", names.Select(n => $"'{n}'"))} -ErrorAction Stop", name);
            }
            catch (Exception ex) { report(name, false, ex.Message); }
        }
    }
}
