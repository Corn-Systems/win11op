using System;
using System.Linq;
using Microsoft.Win32;
using static Win11Optimizer.regPaths;

namespace Win11Optimizer
{
    // Adapters, DNS and TCP
    public static partial class tweakEngine
    {
        // Undo has no registry value to put back, so each changed property is backed up as its own
        // entry (keyPath = NICPOWER\<adapter>, valueName = property, valueData = original) and
        // restored through Set-NetAdapterPowerManagement in restoreOwner.
        private const string nicPowerKind = "NicPower";
        private static readonly (string prop, string want, string orig)[] nicProps =
        {
            ("WakeOnMagicPacket",       "Disabled", "Enabled"),
            ("WakeOnPattern",           "Disabled", "Enabled"),
            ("DeviceSleepOnDisconnect", "Enabled",  "Disabled"),
        };

        private static void applyNicPower()
        {
            const string name = "Network adapter power management";
            try
            {
                var (code, outp, _) = proc.powerShell(
                    "Get-NetAdapter -Physical | ForEach-Object { $p = Get-NetAdapterPowerManagement -Name $_.Name -ErrorAction SilentlyContinue; " +
                    "if ($p) { $_.Name + '|' + $p.WakeOnMagicPacket + '|' + $p.WakeOnPattern + '|' + $p.DeviceSleepOnDisconnect } }");
                var rows = (outp ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                                       .Select(l => l.Split('|')).Where(a => a.Length == 4 && !a[0].Contains('"')).ToList();
                if (code != 0 || rows.Count == 0) { report(name, false, "No adapter driver exposes power-management settings"); return; }

                foreach (var row in rows)
                {
                    // Only touch a property that's currently in the opposite state — "Unsupported" stays untouched
                    var changes = nicProps.Where((p, i) => row[i + 1].Equals(p.orig, StringComparison.OrdinalIgnoreCase)).ToList();
                    if (changes.Count == 0) { report($"{row[0]}: already set (or not supported by the driver)"); continue; }

                    foreach (var c in changes) addBackup(nicPowerKind, "NICPOWER", row[0], c.prop, c.orig);
                    runPowerShell($"Set-NetAdapterPowerManagement -Name '{row[0].Replace("'", "''")}' " +
                                  string.Join(" ", changes.Select(c => $"-{c.prop} {c.want}")) + " -ErrorAction Stop",
                                  $"Power management: {row[0]}");
                }
            }
            catch (Exception ex) { report(name, false, ex.Message); }
        }

        // ── DNS (Cloudflare, for the DoH tweak) ───────────────────────────
        private const string cloudflareDns = "1.1.1.1,1.0.0.1";

        // Connected physical adapters only (VPN and virtual adapters keep their own DNS). Each adapter's
        // old servers are saved; an empty entry means "was automatic (DHCP)" and Undo resets it to that.
        private static void applyDnsServers()
        {
            const string name = "Set adapter DNS to Cloudflare";
            try
            {
                var (code, outp, _) = proc.powerShell("Get-NetAdapter -Physical | Where-Object { $_.Status -eq 'Up' } | ForEach-Object { $_.Name + '|' + $_.InterfaceGuid }");
                var rows = (outp ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                                       .Select(l => l.Split('|')).Where(a => a.Length == 2 && !a[0].Contains('"')).ToList();
                if (code != 0 || rows.Count == 0) { report(name, false, "No connected network adapter found"); return; }

                foreach (var row in rows)
                {
                    string raw  = Registry.GetValue(svc + @"\Tcpip\Parameters\Interfaces\" + row[1], "NameServer", "") as string ?? "";
                    string orig = string.Join(",", raw.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries));
                    if (orig == cloudflareDns) { report($"DNS on {row[0]} (already Cloudflare)"); continue; }
                    // 127.x / ::1 = a local resolver (WARP, DNSCrypt, a DoH proxy…) is managing DNS here — replacing it would bypass it
                    if (orig.Split(',').Any(a => a.StartsWith("127.") || a == "::1")) { report($"DNS on {row[0]} (skipped — a local DNS proxy is in use)"); continue; }

                    addBackup(dnsKind, "DNS", row[0], "NameServer", orig);
                    runPowerShell($"Set-DnsClientServerAddress -InterfaceAlias '{row[0].Replace("'", "''")}' -ServerAddresses ('1.1.1.1','1.0.0.1') -ErrorAction Stop",
                                  $"DNS on {row[0]} → Cloudflare");
                }
            }
            catch (Exception ex) { report(name, false, ex.Message); }
        }

        // ── NETWORK ADAPTER LATENCY (desktop) ─────────────────────────────
        // The mirror of Lap_NicPower: stops Windows powering the NIC down and, where the driver has the option,
        // turns off Energy-Efficient / Green Ethernet. Written straight into the adapter's class key (driver
        // properties live there as strings), so the normal registry backup covers Undo.
        private static readonly string[] greenEthernetKeywords = { "*EEE", "EEE", "AdvancedEEE", "EnableGreenEthernet", "GreenEthernet" };

        private static void applyNicLatency()
        {
            const string name = "Network adapter power saving";
            try
            {
                var (code, outp, _) = proc.powerShell("Get-NetAdapter -Physical | ForEach-Object { $_.InterfaceGuid }");
                var guids = (outp ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (code != 0 || guids.Count == 0) { report(name, false, "No physical network adapter found"); return; }

                using var cls = Registry.LocalMachine.OpenSubKey(netClassKey);
                int touched = 0;
                foreach (string sub in cls?.GetSubKeyNames() ?? [])
                {
                    using var k = cls.OpenSubKey(sub);
                    if (k?.GetValue("NetCfgInstanceId") is not string id || !guids.Contains(id)) continue;

                    string path = $@"{lm}\{netClassKey}\{sub}", label = (k.GetValue("DriverDesc") as string) ?? sub;
                    // 0x10 = "Allow the computer to turn off this device" unticked; the wake-related bits are left as they were
                    dw(path, "PnPCapabilities", (k.GetValue("PnPCapabilities") is int caps ? caps : 0) | 0x10, $"{label}: don't power the adapter down");
                    foreach (string kw in greenEthernetKeywords.Where(w => k.GetValue(w) != null))
                        sz(path, kw, "0", $"{label}: {kw} off");
                    touched++;
                }
                if (touched == 0) report(name, false, "No adapter driver key matched");
            }
            catch (Exception ex) { report(name, false, ex.Message); }
        }

        // ── DELAYED ACK (Net_Nagle) ───────────────────────────────────────
        // TcpAckFrequency = 1 acknowledges every segment instead of batching ACKs. Written through
        // dw() so each interface's value is backed up and Undo restores it. The old version also
        // set TCPNoDelay, which the TCP stack ignores in the registry (it's a per-socket option),
        // and wrote both values without a backup.
        private static void applyDelayedAck()
        {
            const string name = "Disable delayed ACK";
            try
            {
                using var root = Registry.LocalMachine.OpenSubKey(naglePath);
                var subs = root?.GetSubKeyNames() ?? [];
                if (subs.Length == 0) { report(name, false, "No TCP/IP interfaces found"); return; }
                foreach (string sub in subs)
                    dw($@"{lm}\{naglePath}\{sub}", "TcpAckFrequency", 1, $"TcpAckFrequency = 1 on {sub}");
            }
            catch (Exception ex) { report(name, false, ex.Message); }
        }

        // Undo for backups from before 1.6.0, which wrote both values with no backup to restore
        private static void removeLegacyNagle()
        {
            const string name = "Restore delayed ACK / Nagle defaults";
            try
            {
                using var root = Registry.LocalMachine.OpenSubKey(naglePath, writable: true);
                if (root == null) return;
                foreach (string sub in root.GetSubKeyNames())
                {
                    using var k = root.OpenSubKey(sub, writable: true);
                    if (k == null) continue;
                    foreach (var v in new[] { "TcpAckFrequency", "TCPNoDelay" }) k.DeleteValue(v, false);
                }
                report(name);
            }
            catch (Exception ex) { report(name, false, ex.Message); }
        }
    }
}
