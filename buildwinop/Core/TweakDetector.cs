using System;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using static Win11Optimizer.regPaths;
using static Win11Optimizer.tweakEngine;

namespace Win11Optimizer
{
    // ── LIVE SYSTEM STATE DETECTOR ────────────────────────────────────────────
    // Checks whether each tweak is already applied on the current system, independent of
    // whether win11op has ever run. true = applied, false = not applied (Windows default),
    // null = can't tell. Tweaks with no readable state (BCD, netsh globals, AppX removal,
    // MMAgent, WMI adapter config, scheduled tasks, the SMBv1 feature) fall through to null.
    public static class tweakDetector
    {
        // Registry DWORD (or a numeric string); null if absent or unreadable
        private static int? dw(string key, string name)
        {
            try
            {
                object v = Registry.GetValue(key, name, null);
                return v is int i ? i : int.TryParse(v?.ToString(), out int p) ? p : null;
            }
            catch (Exception ex) { sessionLog.write("DETECT " + name, ex); return null; }
        }

        private static string sz(string key, string name)
        {
            try { return Registry.GetValue(key, name, null)?.ToString(); }
            catch (Exception ex) { sessionLog.write("DETECT " + name, ex); return null; }
        }

        // `sc qc` → true when the service's start type is DISABLED
        private static bool? serviceDisabled(string name)
        {
            try
            {
                string o = proc.run("sc.exe", $"qc {name}").output;
                if (o.Contains("DISABLED")) return true;
                return new[] { "AUTO_START", "DEMAND_START", "BOOT_START", "SYSTEM_START" }.Any(o.Contains) ? false : null;
            }
            catch (Exception ex) { sessionLog.write("DETECT " + name, ex); return null; }
        }

        // Nagle — the first adapter that has TcpAckFrequency decides
        private static bool? nagleDisabled()
        {
            try
            {
                using var root = Registry.LocalMachine.OpenSubKey(naglePath);
                if (root == null) return null;
                foreach (string sub in root.GetSubKeyNames())
                {
                    using var k = root.OpenSubKey(sub);
                    if (k?.GetValue("TcpAckFrequency") is { } v) return (int)v == 1;
                }
                return false;   // no adapter has it = not applied
            }
            catch (Exception ex) { sessionLog.write("DETECT NAGLE", ex); return null; }
        }

        private static bool hostsBlockApplied()
        {
            try { return File.Exists(hostsPath) && File.ReadAllText(hostsPath).Contains(hostsMarkerStart); }
            catch (Exception ex) { sessionLog.write("DETECT HOSTS", ex); return false; }
        }

        internal static bool? hibernationEnabled() => dw(ctl + @"\Power", "HibernateEnabled") is int v ? v != 0 : null;

        // true when every part this device exposes already satisfies the tweak; null when none are readable
        private static bool? powerApplied(powerPart[] parts)
        {
            bool any = false;
            foreach (var p in parts)
            {
                var info = queryPower(p.sub, p.setting);
                if (info == null || p.now(info) is not int cur || powerTarget(p, info) is not int target) continue;
                any = true;
                if (!p.satisfied(cur, target)) return false;
            }
            return any ? true : null;
        }

        // Every installed browser / Teams already prefers the integrated GPU; null when there are none
        private static bool? gpuPreferencesApplied()
        {
            var apps = hardware.gpuPreferenceApps();
            return apps.Count == 0 ? null : apps.All(a => sz(gpuPrefKey, a) == "GpuPreference=1;");
        }

        // One line for the tooltip: what the plan's settings are right now, and what the tweak would change them to
        public static string currentSummary(string key)
        {
            if (!powerTweaks.TryGetValue(key, out var parts)) return null;
            var bits = new System.Collections.Generic.List<string>();
            foreach (var p in parts)
            {
                var info = queryPower(p.sub, p.setting);
                if (info == null || p.now(info) is not int cur || powerTarget(p, info) is not int target) continue;
                bits.Add(p.satisfied(cur, target)
                    ? $"{p.shortName} {p.show(info, cur)} ✔"
                    : $"{p.shortName} {p.show(info, cur)} → {p.show(info, target)}");
            }
            return bits.Count == 0 ? null : string.Join("  ·  ", bits);
        }

        // True when every display adapter already has the given interrupt value set
        private static bool? allGpus(string sub, string name, int expected)
        {
            var gpus = gpuInterruptKeys();
            return gpus.Count == 0 ? null : gpus.All(g => dw(g + sub, name) == expected);
        }

        public static bool? check(string key)
        {
            if (key == null) return null;
            // Power-plan tweaks: every readable part of the active plan (battery side, or plugged-in for Game_AcLatency) must be satisfied
            if (powerTweaks.TryGetValue(key, out var parts))
            {
                bool? power = powerApplied(parts);
                if (key != "Lap_GpuPowerSaving") return power;
                bool? apps = gpuPreferencesApplied();
                return power == null ? apps : apps == null ? power : power == true && apps == true;
            }
            try
            {
                return key switch
                {
                    // ── PERFORMANCE ───────────────────────────────────────────
                    "Perf_PowerPlan"        => sz(ctl + @"\Power\User\PowerSchemes", "ActivePowerScheme") is { } plan
                                                   ? plan.Equals(powerPlanUltimate, StringComparison.OrdinalIgnoreCase) || plan.Equals(powerPlanHigh, StringComparison.OrdinalIgnoreCase)
                                                   : null,
                    "Perf_SysMain"          => serviceDisabled("SysMain"),
                    "Perf_WSearch"          => serviceDisabled("WSearch"),
                    "Perf_VisualFX"         => dw(cuCv + @"\Explorer\VisualEffects", "VisualFXSetting") == 2,
                    // fsutil keeps these in the FileSystem key
                    "Perf_NtfsLastAccess"   => dw(ctl + @"\FileSystem", "NtfsDisableLastAccessUpdate") is int v && (v & 1) == 1,
                    "Perf_8Dot3"            => dw(ctl + @"\FileSystem", "NtfsDisable8dot3NameCreation") == 1,
                    "Perf_Hibernate"        => hibernationEnabled() == false,
                    "Perf_ReservedStorage"  => dw(reserveManager, "ShippedWithReserves") == 0,

                    // ── PRIVACY ───────────────────────────────────────────────
                    "Priv_DiagTrack"        => serviceDisabled("DiagTrack"),
                    "Priv_HostsBlock"       => hostsBlockApplied(),

                    // ── RESPONSIVENESS ────────────────────────────────────────
                    "Resp_SettingsHome"     => hidesSettingsHome(sz(explorerPolicy, "SettingsPageVisibility")),

                    // ── GAMING ────────────────────────────────────────────────
                    "Game_WindowedOpt"      => sz(gpuPrefKey, "DirectXUserGlobalSettings")?.Contains("SwapEffectUpgradeEnable=1", StringComparison.OrdinalIgnoreCase) == true,

                    // ── NETWORK ───────────────────────────────────────────────
                    "Net_Nagle"             => nagleDisabled(),

                    // ── SECURITY ──────────────────────────────────────────────
                    "Sec_Firewall"          => new[] { "DomainProfile", "StandardProfile", "PublicProfile" }.All(p => dw(firewallPolicy + @"\" + p, "EnableFirewall") == 1),

                    // ── ADVANCED ──────────────────────────────────────────────
                    "Adv_MsiMode"           => allGpus(msiSub, "MSISupported", 1),
                    "Adv_IrqAffinity"       => allGpus(affinitySub, "DevicePolicy", 5),

                    // ── LAPTOP (registry-based; power-plan ones handled above) ─
                    "Lap_MaintenanceWake"   => dw(maintenanceKey, "WakeUp") == 0 || dw(lmPol + @"\Windows\ScheduledMaintenance", "WakeUp") == 0,

                    _ => registryTweaks.isApplied(key)   // fixed registry values; null for anything that can't be read back
                };
            }
            catch (Exception ex) { sessionLog.write("DETECT " + key, ex); return null; }
        }
    }
}
