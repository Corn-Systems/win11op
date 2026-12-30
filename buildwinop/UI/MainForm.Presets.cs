using System;
using System.Drawing;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    // What each preset selects
    public partial class mainForm
    {
        private void applyPreset(string preset)
        {
            showAllTweaks();
            clearSearch();

            bool hasBattery = hardware.hasBattery;

            // Recommended + privacy/responsiveness/security + the Laptop tweaks up to a tier, minus
            // anything that trades battery for speed (or breaks hibernate-on-critical), and minus
            // cosmetic or security-trading tiles that have nothing to do with battery life.
            bool laptopPick(tweakEntry e, int maxTier) =>
                (e.defaultOn || e.category is "Privacy" or "Responsiveness" or "Security" or "Laptop")
                && !tweakCatalog.costsBattery(e.tweakKey)
                && e.tweakKey is not ("Resp_VerboseStatus" or "Adv_DynamicTick" or "Game_HAGS" or
                    "Priv_SmartScreen" or "Priv_OneDrive" or "Resp_ThisPC" or "Resp_TaskbarClean" or "Sec_ShowExt" or
                    "Resp_ClockSeconds" or "Resp_LastActiveClick" or "Resp_NoLockScreen" or "Resp_SettingsHome" or
                    "Resp_ContextCleanup" or "Resp_HideGallery" or "Resp_FolderType" or
                    // Things a laptop actually needs: the webcam for calls (new Teams is a Store app), location for
                    // time zone and Find my device, Teredo for some games' NAT traversal. Search stays on —
                    // Lap_IndexOnBattery pauses indexing on battery instead of killing the indexer.
                    "Priv_Camera" or "Priv_Location" or "Priv_HostsBlock" or "Sec_Teredo" or "Perf_WSearch")
                && (e.category != "Laptop" || laptopTiers.of(e.tweakKey) is > 0 && laptopTiers.of(e.tweakKey) <= maxTier);

            string noBattery = "Laptop — note: no battery detected, the battery-only settings won't do anything on this PC";
            (Func<tweakEntry, bool> pick, string msg, Color col) p = preset switch
            {
                "Recommended" => (e => tweakCatalog.recommendedOn(e, hasBattery),
                    hasBattery ? "Recommended (laptop: skipped the tweaks that cost battery life)" : "Recommended (safe defaults)", theme.accent),
                // Net_DoH swaps your DNS provider — nothing to do with gaming. Fast Startup off gives a true cold boot
                "Gaming" => (e => (e.defaultOn || e.category is "Gaming" or "Network" || e.tweakKey == "Perf_FastStartup")
                                  && e.tweakKey != "Net_DoH",
                    "Gaming PC (recommended + gaming + network)", theme.success),
                // OneDrive sync is a workflow decision, not a privacy default — it's Clean Install / Nuclear only
                "Privacy" => (e => (tweakCatalog.recommendedOn(e, hasBattery) || e.category == "Privacy") && e.tweakKey != "Priv_OneDrive",
                    "Privacy (recommended + all privacy tweaks)", theme.skyPurple),
                // A Security preset must not weaken security: no SmartScreen-off, and no hosts-file block (Defender flags it as a hijack)
                "Security" => (e => (tweakCatalog.recommendedOn(e, hasBattery) || e.category == "Security") && e.tweakKey is not ("Priv_SmartScreen" or "Priv_HostsBlock"),
                    "Security (recommended + all security tweaks)", theme.skyPurple),
                // Everything except Bloatware (irreversible), Advanced (risky) and Laptop (use the Laptop preset)
                "Nuclear" => (e => e.category is not ("Bloatware" or "Advanced" or "Laptop"),
                    "Nuclear — all tweaks except Bloatware, Advanced & Laptop", theme.danger),
                // Only the lightest, safest tweaks — responsiveness + privacy basics
                "Minimal" => (e => e.tweakKey is
                        "Resp_MenuDelay" or "Resp_AppKill" or "Resp_ServiceKill" or
                        "Resp_AutoEndTasks" or "Resp_WinTips" or "Resp_SuggestedContent" or
                        "Priv_AdvertisingId" or "Priv_BingStart" or
                        "Priv_Feedback" or "Priv_AppTracking" or "Priv_Recall" or
                        "Perf_StartupDelay" or "Perf_VisualFX" or "Priv_CloudContent" or
                        "Resp_NagScreens" or "Priv_SearchCloud" or "Priv_ClickToDo",
                    "Minimal — safe UI & privacy tweaks only", theme.textSec),
                // Light: only the near-invisible battery tweaks — no privacy/responsiveness extras
                "LaptopLight" => (e => e.category == "Laptop" && laptopTiers.of(e.tweakKey) is > 0 and <= 1,
                    hasBattery ? "Laptop Light — invisible battery tweaks only" : noBattery,
                    hasBattery ? theme.textDim : theme.warning),
                // Balanced: the everyday set. Lap_BackgroundApps and the brightness cap are Max-only (visible trade-offs)
                "Laptop" => (e => laptopPick(e, 2),
                    hasBattery ? "Laptop Balanced — battery-life tweaks + battery-safe privacy & responsiveness" : noBattery,
                    hasBattery ? theme.textDim : theme.warning),
                "LaptopMax" => (e => laptopPick(e, 3),
                    hasBattery ? "Laptop Max battery — everything in Balanced, plus dimmer screen, passive cooling & no background Store apps" : noBattery,
                    hasBattery ? theme.textDim : theme.warning),
                "CleanInstall" => (e => (e.category is "Bloatware" or "Privacy"
                        || e.tweakKey is "Sec_Defender" or "Sec_NetBIOS" or "Sec_RDP"
                                      or "Resp_WinTips" or "Resp_SuggestedContent" or "Perf_StartupDelay"
                                      or "Resp_NagScreens" or "Resp_NoForcedRestart" or "Resp_ThisPC" or "Resp_TaskbarClean"
                                      or "Perf_ReservedStorage" or "Sec_ShowExt" or "Sec_LLMNR" or "Sec_Firewall"
                                      or "Sec_DefenderPUA" or "Sec_PS2" or "Sec_RemoteAssist")
                        && e.tweakKey != "Priv_SmartScreen",
                    "Clean Install — bloatware removed, telemetry killed, baseline secured", theme.success),
                "DevMachine" => (e => (e.category is "Performance" or "Responsiveness" or "Network"
                        || e.tweakKey is "Adv_DynamicTick" or "Adv_TRIM"
                                      or "Priv_Telemetry" or "Priv_TelemetryTasks" or "Priv_DiagTrack"
                                      or "Priv_Feedback" or "Priv_WER" or "Game_CPUPriority"
                                      or "Priv_AppCompatTelemetry" or "Sec_ShowExt")
                        // Net_DoH would swap the DNS provider (breaks VPN / split-DNS); ReservedStorage matters when a dev disk fills
                        && e.tweakKey is not ("Perf_WSearch" or "Perf_Hibernate" or "Game_DVR" or "Game_HAGS"
                                              or "Game_FSO" or "Game_GameMode"
                                              or "Net_DoH" or "Perf_ReservedStorage" or "Resp_TaskbarClean"),
                    "Dev Machine — max performance, keeps Search & Hibernate", theme.accent),
                _ => throw new ArgumentOutOfRangeException(nameof(preset), preset, "Unknown preset")
            };

            foreach (var t in _tiles) t.isChecked = p.pick(t.entry);
            setStatus("Preset applied: " + p.msg, p.col);
            updateSelCount();
        }
    }
}
