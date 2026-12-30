using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using static Win11Optimizer.regPaths;

namespace Win11Optimizer
{
    // Power plan settings
    public static partial class tweakEngine
    {
        private static readonly Regex guidRx = new(@"[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}");
        // The whole string is a GUID — values read back from the backup file reach a command line
        private static readonly Regex exactGuidRx = new(@"^[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}$");
        private static bool isGuid(string s) => s != null && exactGuidRx.IsMatch(s);

        private static string activeSchemeGuid()
        {
            try
            {
                var m = guidRx.Match(proc.cmd("powercfg /getactivescheme").output ?? "");
                return m.Success ? m.Value : null;
            }
            catch (Exception ex) { sessionLog.write("POWERCFG", ex); return null; }
        }

        // ── POWER SETTINGS SNAPSHOT ───────────────────────────────────────
        // One `powercfg /qh` dump of the active scheme, parsed once and reused instead of one process
        // per setting (the detection scan reads ~30). Parsed by structure (indentation, GUIDs, hex
        // values) rather than by label, so it doesn't depend on Windows' display language.
        internal sealed class powerInfo
        {
            public int? ac, dc;
            public readonly List<(int index, string name)> options = new();
        }

        private static Dictionary<string, powerInfo> _powerSnap;
        private static DateTime _powerSnapAt;
        private static readonly object _powerLock = new();
        private static readonly Regex hexRx = new(@":\s*0x([0-9a-fA-F]+)\s*$"), indexRx = new(@":\s*(\d+)\s*$");

        private static string powerKey(string sub, string setting) => (sub + "|" + setting).ToLowerInvariant();

        private static Dictionary<string, powerInfo> parsePowerDump(string dump)
        {
            var map = new Dictionary<string, powerInfo>();
            string sub = null;
            powerInfo cur = null;
            int? pendingIndex = null;
            var hex = new List<int>();

            // The last two hex values in a block are always Current AC / Current DC — range settings
            // list Minimum / Maximum / Increment (also hex) before them.
            void flush()
            {
                if (cur != null && hex.Count >= 2) (cur.ac, cur.dc) = (hex[^2], hex[^1]);
                hex.Clear();
            }

            foreach (var raw in dump.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                int indent = line.Length - line.TrimStart().Length;
                var g = guidRx.Match(line);
                if (g.Success && indent == 2) { flush(); cur = null; sub = g.Value; }
                else if (g.Success && indent == 4)
                {
                    flush();
                    cur = new powerInfo();
                    if (sub != null) map[powerKey(sub, g.Value)] = cur;
                }
                else if (cur != null)
                {
                    Match m;
                    if ((m = hexRx.Match(line)).Success) hex.Add(Convert.ToInt32(m.Groups[1].Value, 16));
                    else if ((m = indexRx.Match(line)).Success) pendingIndex = int.Parse(m.Groups[1].Value);
                    else if (pendingIndex != null && line.IndexOf(':') is var c and >= 0)
                    {
                        cur.options.Add((pendingIndex.Value, line[(c + 1)..].Trim()));
                        pendingIndex = null;
                    }
                }
            }
            flush();
            return map;
        }

        // Current AC/DC values (and option names) of one power setting; null when this device
        // doesn't expose it. Cached briefly — writes update the cache in place.
        internal static powerInfo queryPower(string subgroup, string setting)
        {
            lock (_powerLock)
            {
                if (_powerSnap == null || DateTime.UtcNow - _powerSnapAt > TimeSpan.FromSeconds(10))
                {
                    try
                    {
                        _powerSnap   = parsePowerDump(proc.cmd("powercfg /qh SCHEME_CURRENT").output ?? "");
                        _powerSnapAt = DateTime.UtcNow;
                    }
                    catch (Exception ex) { sessionLog.write("POWERCFG", ex); return null; }
                }
                return _powerSnap.TryGetValue(powerKey(subgroup, setting), out var info) ? info : null;
            }
        }

        internal static void invalidatePower() { lock (_powerLock) _powerSnap = null; }

        // ── LAPTOP POWER-PLAN TWEAKS ──────────────────────────────────────
        // One power-plan value (battery side unless ac is set). Ok decides whether the current value already satisfies the
        // tweak (so nothing is written or backed up, and a stricter user setting is never loosened);
        // Fmt/Short render it for the tooltip. byName picks the option whose driver-supplied name
        // contains the text (Intel/AMD slider indexes differ by vendor) instead of a fixed target.
        internal sealed record powerPart(string sub, string setting, int target, string label, string shortName,
            Func<int, string> fmt = null, Func<int, int, bool> ok = null, string byName = null, bool ac = false)
        {
            public bool satisfied(int cur, int want) => ok != null ? ok(cur, want) : cur == want;
            // Which side of the plan this part edits: battery (DC) by default, plugged-in (AC) for the desktop-latency tweaks
            public int?   now(powerInfo info) => ac ? info.ac : info.dc;
            public string side                => ac ? "AC" : "DC";
            public string show(powerInfo info, int v) =>
                fmt?.Invoke(v) ?? info?.options.FirstOrDefault(o => o.index == v).name ?? v.ToString();
        }

        internal static int? powerTarget(powerPart p, powerInfo info) =>
            p.byName == null ? p.target
            : info.options.Where(o => o.name.Contains(p.byName, StringComparison.OrdinalIgnoreCase))
                          .Select(o => (int?)o.index).FirstOrDefault();

        private static string pct(int v)  => v + "%";
        private static string secs(int v) => v == 0 ? "never" : v < 60 ? v + " s" : $"{v / 60.0:0.#} min";
        private static Func<int, string> opts(params string[] names) =>
            v => v >= 0 && v < names.Length ? names[v] : v.ToString();

        // "Already good enough" tests: (current, target) → satisfied?
        private static bool within(int cur, int max) => cur > 0 && cur <= max;   // timeouts — 0 means never
        private static bool atMost(int cur, int max) => cur <= max;
        private static bool atLeast(int cur, int min) => cur >= min;
        private static bool notNothing(int cur, int _) => cur != 0;               // lid: anything but "Do nothing"

        // Sets one power setting on the active scheme (the battery side unless the part says otherwise),
        // recording the previous value so Undo can put it back. The other side is never touched.
        private enum powerResult { changed, already, unsupported, failed }

        private static powerResult applyPowerPart(powerPart p, string scheme)
        {
            var info = queryPower(p.sub, p.setting);
            if (info == null || p.now(info) is not int cur || powerTarget(p, info) is not int target) return powerResult.unsupported;

            if (p.satisfied(cur, target)) { report($"{p.label} (already set)"); return powerResult.already; }
            if (_dryRun)
            {
                plan($"{p.label}: {p.shortName} {p.show(info, cur)} → {p.show(info, target)}  (power plan, {(p.ac ? "plugged in" : "battery")})");
                report(p.label);
                return powerResult.changed;
            }

            addBackup(powerCfgKind, "POWERCFG", $@"{scheme}\{p.sub}\{p.setting}", p.side, cur.ToString(CultureInfo.InvariantCulture));
            int code = exec($"powercfg /set{p.side.ToLowerInvariant()}valueindex {scheme} {p.sub} {p.setting} {target} && powercfg /setactive SCHEME_CURRENT");
            report(p.label, code == 0, code == 0 ? null : $"exit code {code}");
            if (code != 0) return powerResult.failed;
            if (p.ac) info.ac = target; else info.dc = target;
            return powerResult.changed;
        }

        // Power setting GUIDs (subgroup, setting) — verified with powercfg /qh on Windows 11
        private const string subEnergySaver   = "de830923-a562-41af-a086-e3a2c6bad2da";
        private const string esBattThreshold  = "e69653ca-cf7f-4f05-aa73-cb833fa90ad4";
        private const string esBrightness     = "13d09884-f74e-474a-a852-b6bde8ad03a8";
        internal const string subProcessor     = "54533251-82be-4824-96c1-47b60b740d00";
        internal const string perfBoostMode    = "be337238-0d82-4146-a960-4f3749d470c7";
        private const string perfEpp          = "36687f9e-e3a5-4dbf-b1dc-15eb381c6863";
        private const string perfEppClass1    = "36687f9e-e3a5-4dbf-b1dc-15eb381c6864";
        private const string subVideo         = "7516b95f-f776-4464-8c53-06167f40cc99";
        private const string videoIdle        = "3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e";
        private const string adaptBright      = "fbd9aa66-9553-4097-ba44-ed6e9d65eab8";
        private const string subSleep         = "238c9fa8-0aad-41ed-83f4-97be242c8f20";
        private const string standbyIdle      = "29f6c1db-86da-48c5-9fdb-f2b67b1f44da";
        private const string rtcWake          = "bd3b718a-0680-4d9d-8ab2-e1d2b4ac806d";
        private const string subPciExpress    = "501a4d13-42af-4429-9fd1-a8218c268e20";
        private const string aspm             = "ee12f906-d277-404b-b6da-e5fa1a576df5";
        private const string subWireless      = "19cbb8fa-5279-450e-9fac-8a3d5fedd0c1";
        private const string wifiPowerMode    = "12bbebe6-58d6-4636-95bb-3217ef867c1a";
        private const string subUsb           = "2a737441-1930-4402-8d77-b2bebba308a3";
        private const string usbSuspend       = "48e6b7a6-50f5-4782-a5d4-53bb8f07e226";
        private const string subNone          = "fea3413e-7e05-4911-9a71-700331f1c294";
        private const string standbyNetwork   = "f15576e8-98b7-4186-b944-eafa664402d9";
        private const string subMultimedia    = "9596fb26-9850-41fd-ac3e-f7c3c00afd4b";
        private const string videoPlayback    = "34c7b99f-9a6d-4b3c-8dc7-b6693b78cef4";
        private const string videoQualityBias = "10778347-1370-4ee0-8bbd-33bdacaade49";
        private const string subBattery       = "e73a048d-bf27-4f12-9731-8b2076e8891f";
        private const string batActionCrit    = "637ea02f-bbcb-4015-8e2c-a1c7b9c0b546";
        private const string batLevelLow      = "8183ba9a-e910-48da-8769-14ae6dc1170a";
        private const string batLevelCrit     = "9a66d8d7-4ff7-4ef9-b5a2-5a326ca2a469";
        private const string hibernateIdle    = "9d7815a6-7ee4-497e-8888-515a05f02364";
        private const string unattendSleep    = "7bc4a2f9-d8fc-4469-b07b-33eb785aaca0";
        private const string videoDim         = "17aaa29b-8b43-4b94-aafe-35f64daaf1ee";
        private const string videoConLock     = "8ec4b3a5-6868-48c2-be75-4f3044be88a7";
        private const string videoNormalLevel = "aded5e82-b909-4619-9949-f5d71dac0bcb";
        private const string procThrottleMin  = "893dee8e-2bef-41e0-89c6-b55d0929964c";
        private const string sysCoolPol       = "94d3a615-a899-4ac5-ae2b-e4d8f634367f";
        private const string subButtons       = "4f971e89-eebd-4455-a8de-9e59040e7347";
        private const string lidAction        = "5ca83367-6e45-459f-a27b-476b1d01c936";
        private const string subDisk          = "0012ee47-9041-4b5d-9b77-535fba8b1442";
        private const string diskIdle         = "6738e2c4-e8a5-4a42-b16a-e040e769756e";
        private const string subSlideshow     = "0d7dbae2-4294-402a-ba8e-26777e8488cd";
        private const string slideshow        = "309dce9b-bef4-4119-9921-a851fb12f0f4";
        private const string mediaSharing     = "03680956-93bc-4294-bba6-4e0f09bb717f";
        private const string subGraphics      = "5fb4938d-1ee8-4b0f-9a3c-5036b0ab995c";
        private const string gpuPrefPolicy    = "dd848b2a-8a5d-4451-9ae2-39cd41658f6c";
        private const string subIntelGfx      = "44f3beca-a7c0-460e-9df2-bb8b99e0cba6";
        private const string intelGfxPower    = "3619c3f2-afb2-4afc-b0e9-e7fef372de36";
        private const string subAmdSlider     = "c763b4ec-0e50-4b6b-9bed-2b92a6ee884e";
        private const string amdOverlay       = "7ec1751b-60ed-4588-afb5-9819d3d77d90";

        // Power-plan tweaks (Laptop battery side, plus the plugged-in Game_AcLatency), one entry per tweak: the first part is the headline setting,
        // the rest are companions that only exist on some hardware (a tweak fails only if NONE of
        // its parts are supported here). tweakDetector and the tooltip's "now" line read the same table.
        private static powerPart p(string sub, string setting, int target, string label, string shortName,
            Func<int, string> fmt = null, Func<int, int, bool> ok = null, string byName = null, bool ac = false) =>
            new(sub, setting, target, label, shortName, fmt, ok, byName, ac);

        internal static readonly Dictionary<string, powerPart[]> powerTweaks = new()
        {
            ["Lap_EnergySaver"] =
            [
                p(subEnergySaver, esBattThreshold, 30, "Energy Saver turns on at 30%", "Energy Saver at", pct, atLeast),
                p(subEnergySaver, esBrightness,    50, "Energy Saver dims screen to 50%", "Energy Saver brightness", pct, atMost),
            ],
            ["Lap_NoTurbo"] =
            [
                p(subProcessor, perfBoostMode, 0, "Disable CPU turbo boost on battery", "Boost mode",
                  opts("Disabled", "Enabled", "Aggressive", "Efficient enabled", "Efficient aggressive", "Aggressive at guaranteed", "Efficient aggressive at guaranteed")),
            ],
            ["Lap_CpuEfficiency"] =
            [
                p(subProcessor, perfEpp,       80, "CPU energy preference → efficiency (battery)", "Energy preference", pct, atLeast),
                p(subProcessor, perfEppClass1, 80, "E-core energy preference → efficiency (battery)", "E-core preference", pct, atLeast),
            ],
            ["Lap_ScreenSleep"] =
            [
                p(subVideo, videoIdle,   180, "Screen off after 3 min on battery", "Screen off after", secs, within),
                p(subSleep, standbyIdle, 600, "Sleep after 10 min on battery",     "Sleep after",      secs, within),
            ],
            ["Lap_AdaptiveBright"] =
            [
                p(subVideo, adaptBright, 1, "Adaptive brightness on battery", "Adaptive brightness", opts("Off", "On")),
            ],
            ["Lap_PcieAspm"] =
            [
                p(subPciExpress, aspm, 2, "PCIe link state: maximum power savings (battery)", "Link state power", opts("Off", "Moderate", "Maximum savings")),
            ],
            ["Lap_WifiPowerSave"] =
            [
                p(subWireless, wifiPowerMode, 3, "Wi-Fi: maximum power saving (battery)", "Wi-Fi power saving",
                  opts("Maximum performance", "Low", "Medium", "Maximum power saving")),
            ],
            ["Lap_UsbSuspend"] =
            [
                p(subUsb, usbSuspend, 1, "USB selective suspend on battery", "USB suspend", opts("Disabled", "Enabled")),
            ],
            ["Lap_WakeTimers"] =
            [
                p(subSleep, rtcWake, 0, "Disable wake timers on battery", "Wake timers", opts("Disabled", "Enabled", "Important only")),
            ],
            ["Lap_StandbyNetwork"] =
            [
                p(subNone, standbyNetwork, 0, "Disconnect network in Modern Standby (battery)", "Standby network", opts("Disconnected", "Connected", "Managed by Windows")),
            ],
            ["Lap_VideoBattery"] =
            [
                p(subMultimedia, videoPlayback,    2, "Video playback: optimise for battery", "Video playback", opts("Video quality", "Balanced", "Power savings")),
                p(subMultimedia, videoQualityBias, 0, "Video quality bias: power saving", "Quality bias", opts("Power-saving", "Performance")),
            ],
            ["Lap_CritHibernate"] =
            [
                p(subBattery, batActionCrit, 2, "Critical battery action → Hibernate", "At critical battery", opts("Do nothing", "Sleep", "Hibernate", "Shut down")),
            ],
            ["Lap_HibernateAfter"] =
            [
                p(subSleep, hibernateIdle, 3600, "Hibernate after 60 min asleep on battery", "Hibernate after", secs, within),
            ],
            ["Lap_UnattendedSleep"] =
            [
                p(subSleep, unattendSleep, 60, "Sleep again 1 min after an unattended wake (battery)", "Unattended sleep after", secs, within),
            ],
            ["Lap_DimTimeout"] =
            [
                p(subVideo, videoDim, 60, "Dim display after 1 min on battery", "Dim after", secs, within),
            ],
            ["Lap_BatteryBrightness"] =
            [
                p(subVideo, videoNormalLevel, 40, "Display brightness capped at 40% on battery", "Brightness", pct, atMost),
            ],
            ["Lap_LockScreenOff"] =
            [
                p(subVideo, videoConLock, 30, "Lock-screen display off after 30 s on battery", "Lock screen off after", secs, within),
            ],
            ["Lap_MinProcState"] =
            [
                p(subProcessor, procThrottleMin, 5, "Minimum processor state 5% on battery", "Min CPU state", pct, atMost),
                p(subProcessor, sysCoolPol,      0, "Passive cooling on battery", "Cooling", opts("Passive", "Active")),
            ],
            ["Lap_LidClose"] =
            [
                p(subButtons, lidAction, 1, "Lid close → Sleep on battery", "Lid close", opts("Do nothing", "Sleep", "Hibernate", "Shut down"), notNothing),
            ],
            ["Lap_LowBattery"] =
            [
                p(subBattery, batLevelLow,  15, "Low battery warning at 15%", "Low battery at", pct, atLeast),
                p(subBattery, batLevelCrit, 7,  "Critical battery action at 7%", "Critical at", pct, atLeast),
            ],
            ["Lap_Slideshow"] =
            [
                p(subSlideshow,  slideshow,    1, "Desktop slide show paused on battery", "Slide show", opts("Available", "Paused")),
                p(subMultimedia, mediaSharing, 0, "Sleep allowed while sharing media (battery)", "Media sharing", opts("Allow sleep", "Prevent sleep", "Away mode")),
            ],
            ["Lap_DiskIdle"] =
            [
                p(subDisk, diskIdle, 300, "Hard disk off after 5 min on battery", "Disk off after", secs, within),
            ],
            ["Lap_GraphicsSlider"] =
            [
                p(subIntelGfx,   intelGfxPower, 0, "Intel graphics power → maximum battery life", "Intel graphics", byName: "battery"),
                p(subAmdSlider,  amdOverlay,    0, "AMD power slider → battery saver", "AMD slider", byName: "battery"),
            ],
            // Desktop mirror of the Laptop ASPM / USB tweaks: plugged-in side, trading idle power for latency
            ["Game_AcLatency"] =
            [
                p(subUsb,        usbSuspend, 0, "USB selective suspend off (plugged in)", "USB suspend", opts("Disabled", "Enabled"), ac: true),
                p(subPciExpress, aspm,       0, "PCIe link state power management off (plugged in)", "Link state power", opts("Off", "Moderate", "Maximum savings"), ac: true),
            ],
            // Companion: the powercfg side of "prefer integrated GPU" (the per-app side is in applyGpuPreferences)
            ["Lap_GpuPowerSaving"] =
            [
                p(subGraphics, gpuPrefPolicy, 1, "GPU preference policy → low power (battery)", "GPU policy", opts("None", "Low power")),
            ],
        };

        // Need hibernation on — refuse rather than silently re-enabling what Performance → Disable Hibernation turned off
        private static readonly HashSet<string> needsHibernation = new() { "Lap_CritHibernate", "Lap_HibernateAfter" };

        // True when the driver exposes an Intel or AMD power slider in the active plan
        internal static bool hasGraphicsSlider() =>
            queryPower(subIntelGfx, intelGfxPower) != null || queryPower(subAmdSlider, amdOverlay) != null;

        // ── POWER PLAN ────────────────────────────────────────────────────
        // Ultimate Performance where Windows will provide it, High Performance otherwise. Duplicating a
        // scheme onto its own GUID is idempotent and makes it selectable on builds that ship it hidden.
        // The plan that was active before is saved, so Undo switches back to it — Undo used to
        // hard-code Balanced, which threw away a custom or OEM plan.
        private static void applyPerformancePlan()
        {
            string previous = activeSchemeGuid();
            foreach (var (guid, label) in new[] { (powerPlanUltimate, "Ultimate Performance"), (powerPlanHigh, "High Performance") })
            {
                exec($"powercfg -duplicatescheme {guid} {guid}");   // fails harmlessly if it already exists or isn't offered
                if (exec($"powercfg -setactive {guid}") != 0) continue;
                if (previous != null) addBackup(schemeKind, "POWERSCHEME", "Active", "Scheme", previous);
                invalidatePower();
                report($"{label} power plan");
                return;
            }
            report("Performance power plan", false, "Neither Ultimate nor High Performance is available on this PC");
        }
    }
}
