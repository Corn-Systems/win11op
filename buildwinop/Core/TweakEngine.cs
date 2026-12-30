using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.Win32;
using static Win11Optimizer.regPaths;

namespace Win11Optimizer
{
    // Applies, previews and undoes tweaks. The other TweakEngine.*.cs files hold the parts it uses.
    public static partial class tweakEngine
    {
        public class tweakResult
        {
            public string name    { get; set; } = "";
            public bool   success { get; set; }
            public string error   { get; set; }
            public string line    => (success ? "✔ " : "✘ ") + name;
        }

        private static readonly List<tweakResult> _results = new();
        public static void clearResults() => _results.Clear();
        private static void report(string name, bool ok = true, string error = null)
        {
            _results.Add(new tweakResult { name = name, success = ok, error = error });
            // Dry run: a step that described itself with plan() is already listed; anything else it
            // reports ("already set", "not supported here", a skipped adapter) is worth showing as-is.
            if (_dryRun)
            {
                if (!_planned) _plan.Add(ok ? name : $"✘ {name}: {error}");
                _planned = false;
            }
        }

        // ── DRY RUN ───────────────────────────────────────────────────────
        // preview() runs the normal apply path with every write swapped for a line describing it.
        // Reads still happen (current values, adapters, power plan), so the preview shows what
        // would change on THIS PC, and nothing is backed up, saved or marked applied.
        private static bool _dryRun, _planned;
        private static readonly List<string> _plan = new();
        public static bool isDryRun => _dryRun;

        private static void plan(string line)
        {
            _plan.Add(line);
            _planned = true;
        }

        public static List<(tweakEntry entry, List<string> changes)> preview(IEnumerable<tweakEntry> entries)
        {
            var list = new List<(tweakEntry, List<string>)>();
            _dryRun = true;
            try
            {
                foreach (var e in entries)
                {
                    _plan.Clear();
                    _planned = false;
                    clearResults();
                    apply(e);
                    list.Add((e, _plan.ToList()));
                }
            }
            finally
            {
                _dryRun = _planned = false;
                _plan.Clear();
                clearResults();
                invalidatePower();
            }
            return list;
        }

        private static string describeValue(object v) => v switch
        {
            null       => "not set",
            byte[] b   => BitConverter.ToString(b).Replace('-', ' '),
            string[] l => string.Join(" | ", l),
            string s   => $"\"{s}\"",
            int i      => i < 0 || i > 0xFFFF ? $"0x{i:X8}" : i.ToString(CultureInfo.InvariantCulture),
            _          => Convert.ToString(v, CultureInfo.InvariantCulture)
        };

        private static string shortPath(string keyPath) =>
            keyPath.Replace("HKEY_LOCAL_MACHINE", "HKLM").Replace("HKEY_CURRENT_USER", "HKCU");

        private static string clip(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";

        // ── APPLY ─────────────────────────────────────────────────────────
        private static void dispatch(string category, string tweakKey, Action action)
        {
            _currentCategory = category;
            _currentTweak    = tweakKey;
            try { action(); }
            catch (Exception ex)
            {
                report($"{category} tweak", false, ex.Message);
                sessionLog.write("TWEAK", ex);
            }
            finally { _currentCategory = ""; _currentTweak = null; }
            saveBackups();
        }

        // Single entry point used by the GUI, the headless CLI and the dry-run preview, so the
        // Bloatware / Advanced / regular routing can't drift between them. Returns just the
        // results this tweak produced.
        public static List<tweakResult> apply(tweakEntry entry)
        {
            int start = _results.Count;
            if (entry.category == "Bloatware")
            {
                // App removal has no Undo, so it writes no backups (null owner)
                if (bloatPatterns.TryGetValue(entry.tweakKey, out var patterns)) dispatch("Bloatware", null, () => removeApps(patterns));
                else report(entry.name, false, "No removal rule for " + entry.tweakKey);
            }
            else if (entry.isAdvanced && entry.advancedKey != null)
                dispatch("Advanced", entry.tweakKey, () => { recordApplied(entry.tweakKey); applyAdvanced(entry.advancedKey); });
            else dispatch(entry.category, entry.tweakKey, () => { recordApplied(entry.tweakKey); applyTweak(entry.tweakKey); });
            return _results.GetRange(start, _results.Count - start);
        }

        private static void recordApplied(string tweakKey)
        {
            if (!string.IsNullOrEmpty(tweakKey)) addBackup(appliedKind, "APPLIED", tweakKey, tweakKey, "");
        }

        // ── UNDO ──────────────────────────────────────────────────────────
        // Undo restores a tweak's registry / powercfg / DNS / firewall backups, then runs the
        // command-based reverts that have nothing to restore (services, tasks, bcdedit…) — only
        // when that tweak really ran, so undoing one tile never switches something else back on.
        public static List<tweakResult> undoTweak(string tweakKey)
        {
            clearResults();
            _schemeRestored = false;
            var applied = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var r = restoreOwner(tweakKey, applied);
            if (applied.Contains(tweakKey)) revertCommands(tweakKey, legacy: false);
            r.AddRange(_results);
            return r;
        }

        // Backups from before 1.6.0 were kept per category, so they still undo per category. Those
        // without Applied markers (pre-1.5) fall back to the persisted applied-tweak list.
        public static List<tweakResult> undoLegacyCategory(string category)
        {
            clearResults();
            _schemeRestored = false;
            var applied = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var r = restoreOwner(legacyOwner(category), applied);
            var keys = applied.Count > 0
                ? applied.ToList()
                : tweakCatalog.allKeysIn(category).Where(appliedState.isApplied).ToList();
            foreach (var k in keys) revertCommands(k, legacy: true);
            r.AddRange(_results);
            return r;
        }

        // Everything this app has backed up: every tweak, then every pre-1.6 category
        public static List<tweakResult> undoAll(out List<string> undoneKeys)
        {
            var all = new List<tweakResult>();
            undoneKeys = undoableTweaks();
            foreach (var key in undoneKeys) all.AddRange(undoTweak(key));
            undoneKeys.RemoveAll(canUndo);   // something in it couldn't be restored — still applied
            foreach (var cat in legacyCategories())
            {
                undoneKeys.AddRange(tweakCatalog.allKeysIn(cat));
                all.AddRange(undoLegacyCategory(cat));
            }
            return all;
        }

        private const string balancedPlan = "381b4222-f694-41f0-9685-ff5bb260df2e";
        private const string rdpFirewallGroup = "@FirewallAPI.dll,-28752";   // "Remote Desktop" in every display language

        private static void revertCommands(string key, bool legacy)
        {
            switch (key)
            {
                // ── Performance
                case "Perf_PowerPlan":
                    // Backups from 1.6.0 on hold the plan you had; older ones (or a deleted plan) fall back to Balanced
                    if (!_schemeRestored) runCommand($"powercfg -setactive {balancedPlan}", "Switch to the Balanced power plan");
                    invalidatePower();
                    break;
                case "Perf_SysMain":        enableService("SysMain"); break;
                case "Perf_WSearch":        enableService("WSearch", "delayed-auto"); break;   // Windows default is Automatic (Delayed Start)
                case "Perf_NtfsLastAccess": runCommand("fsutil behavior set disablelastaccess 2", "Restore NTFS last-access (system managed)"); break;
                case "Perf_8Dot3":          runCommand("fsutil behavior set disable8dot3 2", "Restore 8.3 filenames (per-volume default)"); break;
                case "Perf_Hibernate":      runCommand("powercfg -h on", "Re-enable hibernation"); break;
                case "Perf_MemCompression":
                    runPowerShell("Enable-MMAgent -MemoryCompression", "Re-enable memory compression");
                    runPowerShell("Enable-MMAgent -PageCombining", "Re-enable page combining");
                    break;

                // ── Privacy
                case "Priv_DiagTrack":
                    enableService("DiagTrack");
                    // These three default to Manual (demand) — "auto" would leave them running permanently
                    foreach (var s in new[] { "dmwappushservice", "RetailDemo", "WerSvc" }) enableService(s, "demand");
                    break;
                case "Priv_TelemetryTasks": foreach (var t in telemetryTasks) setTask(t, true); break;
                case "Priv_WER":            setTask(werQueueTask, true); break;
                case "Priv_HostsBlock":     removeHostsBlockList(); break;

                // ── Responsiveness
                case "Resp_PlatformTick":
                    runCommand("bcdedit /deletevalue useplatformtick 2>nul",  "Restore platform tick default");
                    runCommand("bcdedit /deletevalue useplatformclock 2>nul", "Restore platform clock default");
                    break;
                case "Resp_ClassicContext":
                    // The classic menu lives in its own CLSID key — remove the whole key to bring back the Win11 menu
                    try { Registry.CurrentUser.DeleteSubKeyTree(classicMenuClsid, throwOnMissingSubKey: false); report("Restore Windows 11 context menu"); }
                    catch (Exception ex) { report("Restore Windows 11 context menu", false, ex.Message); }
                    break;
                case "Resp_HideGallery":
                    // The registry restore removed our value; drop the per-user Gallery key too if that left it
                    // empty, so it can't shadow the machine-wide registration under HKCR.
                    try
                    {
                        bool empty;
                        using (var k = Registry.CurrentUser.OpenSubKey(galleryClsid))
                            empty = k != null && k.ValueCount == 0 && k.SubKeyCount == 0;
                        if (empty) Registry.CurrentUser.DeleteSubKey(galleryClsid, throwOnMissingSubKey: false);
                    }
                    catch (Exception ex) { report("Remove empty Gallery key", false, ex.Message); }
                    break;

                // ── Network
                case "Net_Nagle":        if (legacy) removeLegacyNagle(); break;   // 1.6.0+ restores TcpAckFrequency from its backups
                case "Net_TCPAutoTune":  runCommand("netsh int tcp set global autotuninglevel=normal", "Restore TCP auto-tuning"); break;
                case "Net_LargeOffload": runPowerShell(lso("Enabled"), "Re-enable Large Send Offload (LSO)"); break;

                // ── Advanced
                case "Adv_DynamicTick": runCommand("bcdedit /deletevalue disabledynamictick 2>nul", "Restore dynamic tick default"); break;
                case "Adv_CoreParking": runCommand(coreParking(0), "Restore CPU core parking"); break;   // 0 = Windows-managed, park freely
                case "Adv_TscSync":     runCommand("bcdedit /deletevalue tscsyncpolicy 2>nul", "Restore TSC sync policy default"); break;
                case "Adv_X2Apic":      runCommand("bcdedit /deletevalue x2apicpolicy 2>nul",  "Restore x2APIC policy default"); break;

                // ── Security
                case "Sec_NetBIOS":
                    // 0 = use the NetBIOS setting from the DHCP server (Windows default)
                    runPowerShell(
                        "Get-CimInstance Win32_NetworkAdapterConfiguration | Where-Object { $_.TcpipNetbiosOptions -ne $null } | " +
                        "ForEach-Object { Invoke-CimMethod -InputObject $_ -MethodName SetTcpipNetbios -Arguments @{TcpipNetbiosOptions=0} | Out-Null }",
                        "Restore NetBIOS over TCP/IP default");
                    break;
                case "Sec_RDP":
                    // 1.6.0+ saved exactly which rules were on and restores them from the backup. 1.5.x
                    // switched the whole group off by its English name: turn it back on if RDP is allowed again.
                    if (legacy && Registry.GetValue(ctl + @"\Terminal Server", "fDenyTSConnections", 1) is int and 0)
                        runPowerShell($"Enable-NetFirewallRule -Group '{rdpFirewallGroup}' -ErrorAction Stop", "Re-enable Remote Desktop firewall rules");
                    break;

                // ── Retired tweaks: only reachable through backups an older version wrote
                case "Game_NvidiaTelemetry":
                    foreach (var s in nvidiaServices) enableService(s);
                    foreach (var t in nvidiaTasks) setTask(t, true);
                    break;
                case "Adv_CPUThrottle":
                    runCommand("powercfg -setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PERFAUTONOMOUS 1 & powercfg -setactive SCHEME_CURRENT",
                               "Restore CPU autonomous (Speed Shift / CPPC) mode");
                    invalidatePower();
                    break;
                // Laptop and the rest: registry, powercfg and adapter-power backups cover everything
            }
        }
    }
}
