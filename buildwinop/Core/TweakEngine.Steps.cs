using System;
using System.Linq;
using Microsoft.Win32;

namespace Win11Optimizer
{
    // The steps tweaks are made of: registry values, commands, services, tasks. Each one honours the dry run
    public static partial class tweakEngine
    {
        private static string _currentCategory = "";
        private static string _currentTweak;   // owner of the backups being written; null = don't back up (Bloatware)

        private static void setRegistry(string keyPath, string valueName, object value, RegistryValueKind kind, string friendlyName)
        {
            if (_dryRun)
            {
                object cur = null;
                try { cur = Registry.GetValue(keyPath, valueName, null); }
                catch (Exception ex) { sessionLog.write("PREVIEW READ", ex); }
                string want = describeValue(value), now = describeValue(cur);
                plan(want == now
                    ? $"{friendlyName} — already {want}"
                    : $"{friendlyName}: {shortPath(keyPath)}\\{displayName(valueName)} = {want}  (now {now})");
                report(friendlyName);
                return;
            }
            backupRegistry(keyPath, valueName);
            // Registry.SetValue creates missing keys itself
            try { Registry.SetValue(keyPath, valueName, value, kind); report(friendlyName); }
            catch (Exception ex) { report(friendlyName, false, ex.Message); }
        }

        private static void dw(string key, string name, int value, string friendly)    => setRegistry(key, name, value, RegistryValueKind.DWord, friendly);
        private static void sz(string key, string name, string value, string friendly) => setRegistry(key, name, value, RegistryValueKind.String, friendly);

        // Exit code of a cmd.exe command line, or -1 if it couldn't run. Only ever used for writes,
        // so a dry run lists the command and reports it as if it worked.
        private static int exec(string command)
        {
            if (_dryRun) { _plan.Add("Run: " + clip(command, 160)); return 0; }
            try { return proc.cmd(command).code; }
            catch (Exception ex) { sessionLog.write("EXEC", ex); return -1; }
        }

        private static void runCommand(string command, string friendlyName)
        {
            if (_dryRun) { plan($"{friendlyName}  —  run: {clip(command, 160)}"); report(friendlyName); return; }
            try
            {
                var (code, _, err) = proc.cmd(command);
                report(friendlyName, code == 0, code == 0 ? null : code == proc.timedOutCode ? err : $"exit code {code}");
            }
            catch (Exception ex) { report(friendlyName, false, ex.Message); }
        }

        private static void runPowerShell(string script, string friendlyName)
        {
            if (_dryRun) { plan($"{friendlyName}  —  PowerShell: {clip(script, 160)}"); report(friendlyName); return; }
            try
            {
                var (code, _, err) = proc.powerShell(script);
                err = err.Trim();
                report(friendlyName, code == 0, code == 0 ? null : err.Length > 0 ? err.Split('\n')[0].Trim() : $"exit code {code}");
            }
            catch (Exception ex) { report(friendlyName, false, ex.Message); }
        }

        // Services missing on this edition/OEM image are skipped (exit 0) instead of failing, and
        // net stop/start no longer decides the result — it returns 2 when the service is already
        // in the target state, which used to report perfectly good runs as failures.
        private static void setService(string s, string startType, string netVerb, string label)
        {
            if (_dryRun) { plan($"{label}: service {s} → start type {startType}"); report($"{label}: {s}"); return; }
            runCommand($"(sc query {s} >nul 2>&1 || exit /b 0) && sc config {s} start= {startType} >nul && (net {netVerb} {s} >nul 2>&1 & exit /b 0)",
                       $"{label}: {s}");
        }
        private static void disableService(string s) => setService(s, "disabled", "stop", "Disable");
        // startType: auto | delayed-auto | demand — must match the Windows default for that service
        private static void enableService(string s, string startType = "auto") => setService(s, startType, "start", "Re-enable");

        // Tasks that don't exist on this build are skipped instead of reported as failures
        private static void setTask(string t, bool enable)
        {
            string label = $"{(enable ? "Re-enable" : "Disable")} task: {t}";
            if (_dryRun) { plan(label); report(label); return; }
            runCommand($"(schtasks /Query /TN \"{t}\" >nul 2>&1 || exit /b 0) && schtasks /Change /TN \"{t}\" /{(enable ? "Enable" : "Disable")} >nul", label);
        }

        private static string coreParking(int minCores) =>
            $"powercfg -setacvalueindex SCHEME_CURRENT SUB_PROCESSOR CPMINCORES {minCores} & " +
            $"powercfg -setdcvalueindex SCHEME_CURRENT SUB_PROCESSOR CPMINCORES {minCores} & " +
            "powercfg -setactive SCHEME_CURRENT";

        // Large Send Offload v2 (IPv4/IPv6) on every physical adapter; drivers name it either way
        private static string lso(string value) =>
            "Get-NetAdapter -Physical | ForEach-Object { " +
            string.Join("; ", new[] { "V2 (IPv4)", "V2 (IPv6)", "Version 2 (IPv4)", "Version 2 (IPv6)" }.Select(n =>
                $"  try {{ Set-NetAdapterAdvancedProperty -Name $_.Name -DisplayName 'Large Send Offload {n}' -DisplayValue '{value}' -ErrorAction SilentlyContinue }} catch {{}}")) +
            " }";
    }
}
