using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using static Win11Optimizer.regPaths;

namespace Win11Optimizer
{
    // GPU preference, Reserved Storage, visual effects, Settings page and the hosts file
    public static partial class tweakEngine
    {
        // Settings → System → Display → Graphics: "GpuPreference=1;" = power saving (the integrated GPU).
        // Each app's original value is backed up like any registry value, so Undo removes what we added.
        private static void applyGpuPreferences()
        {
            var apps = hardware.gpuPreferenceApps(includeStoreTeams: true);
            if (apps.Count == 0) { report("Integrated-GPU preference: no browsers or Teams found to configure"); return; }
            foreach (var exe in apps)
                setRegistry(gpuPrefKey, exe, "GpuPreference=1;", RegistryValueKind.String, "Prefer integrated GPU: " + Path.GetFileName(exe));
        }

        // ── RESERVED STORAGE ──────────────────────────────────────────────
        private static void applyReservedStorage()
        {
            const string name = "Disable Reserved Storage";
            if (Registry.GetValue(reserveManager, "ShippedWithReserves", null) is int and 0) { report(name + " (already off)"); return; }
            int code = exec("DISM.exe /Online /Set-ReservedStorageState /State:Disabled");
            report(name, dismOk(code), dismOk(code) ? null : $"exit code {code}");
            if (dismOk(code)) recordMarker("ReservedStorage");
        }

        // 3010 = done, a restart finishes it
        private static bool dismOk(int code) => code is 0 or 3010;

        // ── VISUAL EFFECTS ────────────────────────────────────────────────
        // VisualFXSetting on its own only picks which radio button the Performance Options dialog
        // shows — the effects themselves are bits in UserPreferencesMask plus a few separate values.
        // Only the bits Windows' own "Adjust for best performance" clears are cleared
        // (9E 3E 07 80 12 → 90 12 03 80 10); every other bit stays as it was, instead of the old
        // Advanced tile overwriting the whole mask. Takes effect at the next sign-in.
        private static void applyVisualEffects()
        {
            dw(cuCv + @"\Explorer\VisualEffects", "VisualFXSetting", 2, "Visual effects: best performance");
            if (Registry.GetValue(desktop, "UserPreferencesMask", null) is byte[] mask && mask.Length >= 5)
            {
                var next = (byte[])mask.Clone();
                next[0] &= unchecked((byte)~0x0E);   // menu animation, combo-box animation, smooth-scrolling lists
                next[1] &= unchecked((byte)~0x2C);   // selection fade, tooltip animation, cursor shadow
                next[2] &= unchecked((byte)~0x04);   // the two remaining bits the best-performance preset clears
                next[4] &= unchecked((byte)~0x02);
                setRegistry(desktop, "UserPreferencesMask", next, RegistryValueKind.Binary, "Animation, fade and shadow effects off");
            }
            else report("Animation, fade and shadow effects off", false, "UserPreferencesMask not found for this user");
            sz(desktop + @"\WindowMetrics", "MinAnimate", "0", "Minimize / maximize animations off");
            dw(explorerAdvanced, "TaskbarAnimations", 0, "Taskbar animations off");
            dw(explorerAdvanced, "ListviewShadow", 0, "Desktop icon label shadows off");
        }

        // ── OPTIMISATIONS FOR WINDOWED GAMES ──────────────────────────────
        // DirectXUserGlobalSettings is a ';'-separated list shared with VRR / Auto HDR — merge, don't overwrite
        private static void applyWindowedOptimisations()
        {
            string cur = Registry.GetValue(gpuPrefKey, "DirectXUserGlobalSettings", null) as string ?? "";
            const string want = "SwapEffectUpgradeEnable=1;";
            var rx = new Regex(@"SwapEffectUpgradeEnable=\d;?", RegexOptions.IgnoreCase);
            string next = rx.IsMatch(cur) ? rx.Replace(cur, want) : cur + (cur.Length == 0 || cur.EndsWith(';') ? "" : ";") + want;
            sz(gpuPrefKey, "DirectXUserGlobalSettings", next, "Optimizations for windowed games");
        }

        // ── SETTINGS HOME PAGE ────────────────────────────────────────────
        // SettingsPageVisibility is one policy string ("hide:a;b" or "showonly:a;b") shared by every
        // hidden Settings page — merge "home" into an existing hide: list instead of overwriting it.
        private const string settingsVisibility = "SettingsPageVisibility";

        internal static bool hidesSettingsHome(string value) =>
            value != null && value.StartsWith("hide:", StringComparison.OrdinalIgnoreCase)
            && value[5..].Split(';').Any(p => same(p.Trim(), "home"));

        private static void applySettingsHome()
        {
            const string friendly = "Skip the Settings Home page";
            string cur = (Registry.GetValue(explorerPolicy, settingsVisibility, null) as string ?? "").Trim();
            if (hidesSettingsHome(cur)) { report(friendly); return; }
            if (cur.StartsWith("showonly:", StringComparison.OrdinalIgnoreCase))
            {
                report(friendly, false, "Settings is already limited by a showonly: policy — left unchanged");
                return;
            }
            string next = cur.StartsWith("hide:", StringComparison.OrdinalIgnoreCase) && cur.Length > 5
                ? cur.TrimEnd(';') + ";home"
                : "hide:home";
            sz(explorerPolicy, settingsVisibility, next, friendly);
        }

        // ── HOSTS BLOCK LIST ──────────────────────────────────────────────
        // Only names Windows actually looks up. The old list also had redirect TARGETS (*.akadns.net,
        // *.nsatc.net, a-msedge / v0cdn edge nodes) — a hosts file only matches the name that's queried,
        // so those never blocked anything — plus the Windows Update service locators
        // (sls / fe2 / statsfe2.update…) and settings-win.data, which would break updates if they had.
        internal static readonly string[] telemetryHosts =
        {
            "vortex.data.microsoft.com",              "vortex-win.data.microsoft.com",
            "telecommand.telemetry.microsoft.com",    "oca.telemetry.microsoft.com",
            "sqm.telemetry.microsoft.com",            "watson.telemetry.microsoft.com",
            "watson.ppe.telemetry.microsoft.com",     "telemetry.microsoft.com",
            "df.telemetry.microsoft.com",             "wes.df.telemetry.microsoft.com",
            "reports.wes.df.telemetry.microsoft.com", "services.wes.df.telemetry.microsoft.com",
            "sqm.df.telemetry.microsoft.com",         "telemetry.urs.microsoft.com",
            "telemetry.appex.bing.net",               "redir.metaservices.microsoft.com",
            "choice.microsoft.com",                   "settings-sandbox.data.microsoft.com",
            "survey.watson.microsoft.com",            "watson.microsoft.com",
            "watson.live.com",                        "statsfe2.ws.microsoft.com",
        };

        internal const string hostsMarkerStart = "# WIN11OPTIMIZER_TELEMETRY_BLOCK_START";
        private  const string hostsMarkerEnd   = "# WIN11OPTIMIZER_TELEMETRY_BLOCK_END";
        internal static string hostsPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"drivers\etc\hosts");

        // Byte for byte: read as UTF-8, a comment in another encoding would be written back damaged
        private static string readHosts() => Encoding.Latin1.GetString(File.ReadAllBytes(hostsPath));

        private static string hostsBlock()
        {
            var sb = new StringBuilder().AppendLine().AppendLine(hostsMarkerStart);
            foreach (var host in telemetryHosts) sb.AppendLine($"0.0.0.0 {host}");
            return sb.AppendLine(hostsMarkerEnd).ToString();
        }

        // Re-applying swaps an older block (the 35-entry list from 1.5.x, which included Windows
        // Update hosts) for the current one instead of saying "already applied" and leaving it.
        private static void applyHostsBlockList()
        {
            try
            {
                string content = File.Exists(hostsPath) ? readHosts() : "";
                if (content.Contains(hostsBlock().Trim())) { report("Block telemetry hosts (already applied)"); return; }
                bool replacing = content.Contains(hostsMarkerStart);
                if (_dryRun)
                {
                    plan($"Hosts file: {(replacing ? "replace the old block with" : "add")} {telemetryHosts.Length} entries (0.0.0.0) between the WIN11OPTIMIZER markers");
                    report("Block telemetry hosts");
                    return;
                }
                if (replacing) removeHostsBlockList(quiet: true);
                File.AppendAllText(hostsPath, hostsBlock());
                report($"Blocked {telemetryHosts.Length} telemetry domains" + (replacing ? " (replaced the old list)" : ""));
            }
            catch (Exception ex) { report("Block telemetry hosts", false, ex.Message); }
        }

        private static void removeHostsBlockList(bool quiet = false)
        {
            try
            {
                if (!File.Exists(hostsPath)) return;
                string content = readHosts();
                int start = content.IndexOf(hostsMarkerStart, StringComparison.Ordinal);
                int end   = content.IndexOf(hostsMarkerEnd,   StringComparison.Ordinal);
                if (start < 0 || end < start) return;
                end += hostsMarkerEnd.Length;
                // Swallow the line break after the end marker (CRLF, LF, or none at EOF)
                // and the blank line we inserted before the start marker.
                if (end < content.Length && content[end] == '\r') end++;
                if (end < content.Length && content[end] == '\n') end++;
                if (start >= 2 && content.Substring(start - 2, 2) == "\r\n") start -= 2;
                else if (start >= 1 && content[start - 1] == '\n') start -= 1;
                File.WriteAllBytes(hostsPath, Encoding.Latin1.GetBytes(content.Remove(start, end - start)));
                if (!quiet) report("Removed telemetry hosts block");
            }
            catch (Exception ex)
            {
                sessionLog.write("HOSTS RESTORE", ex);
                report("Remove telemetry hosts block", false, ex.Message);
            }
        }
    }
}
