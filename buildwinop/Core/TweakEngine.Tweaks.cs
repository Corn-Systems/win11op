using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;
using static Win11Optimizer.regPaths;

namespace Win11Optimizer
{
    // Which steps each tweak runs. Plain registry values are in RegistryTweaks.cs
    public static partial class tweakEngine
    {
        private static readonly Dictionary<string, string[]> bloatPatterns = new()
        {
            ["Bloat_Bing"]      = new[] { "*BingNews*",  "*BingWeather*", "*BingSearch*" },
            ["Bloat_Zune"]      = new[] { "*ZuneVideo*", "*ZuneMusic*" },
            ["Bloat_Solitaire"] = new[] { "*SolitaireCollection*" },
            ["Bloat_Maps"]      = new[] { "*WindowsMaps*" },
            ["Bloat_PhoneLink"] = new[] { "*YourPhone*",  "*PhoneLink*" },
            ["Bloat_Clipchamp"] = new[] { "*Clipchamp*" },
            ["Bloat_Xbox"]      = new[] { "*Xbox.TCUI*",  "*XboxApp*", "*XboxGameOverlay*", "*XboxGamingOverlay*", "*XboxSpeechToTextOverlay*" },
            ["Bloat_AdTiles"]   = new[] { "*LinkedIn*",   "*Disney*", "*Spotify*", "*TikTok*", "*Instagram*", "*Facebook*",
                                          "*CandyCrush*", "*king.com*", "*Netflix*", "*PrimeVideo*", "*Duolingo*", "*Hulu*",
                                          "*Pandora*",    "*Twitter*", "*AdobePhotoshopExpress*", "*AdobeExpress*" },
            ["Bloat_Office"]    = new[] { "*OfficeHub*",  "*OneNote*" },
            ["Bloat_3D"]        = new[] { "*3DViewer*",   "*Print3D*" },
            ["Bloat_Copilot"]   = new[] { "*Microsoft.Copilot*", "*Windows.Ai.Copilot*" },
            ["Bloat_HelpApps"]  = new[] { "*GetHelp*", "*Getstarted*", "*WindowsFeedbackHub*" },
            ["Bloat_Outlook"]   = new[] { "*OutlookForWindows*", "*windowscommunicationsapps*" },
            ["Bloat_Misc"]      = new[] { "*MixedReality.Portal*", "*DevHome*", "*PowerAutomateDesktop*" },
        };

        private static void removeApps(string[] patterns)
        {
            foreach (var pattern in patterns)
            {
                string name = pattern.Replace("*", "").Trim();
                runPowerShell($"Get-AppxPackage {pattern} | Remove-AppxPackage -ErrorAction SilentlyContinue", $"Remove (user) {name}");
                runPowerShell($"Get-AppxProvisionedPackage -Online | Where-Object {{ $_.PackageName -like '{pattern}' }}" +
                              " | Remove-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue", $"Remove (provisioned) {name}");
            }
        }

        // ── ADVANCED (advancedKey) TWEAKS ─────────────────────────────────
        private static void applyAdvanced(string advancedKey)
        {
            switch (advancedKey)
            {
                case "DisableDynamicTick":
                    runCommand("bcdedit /set disabledynamictick yes", "Disable dynamic tick"); break;
                case "EnableTrim":
                    runCommand("fsutil behavior set disabledeletenotify 0", "Enable SSD TRIM"); break;
            }
        }

        // Interrupt settings (MSI mode, affinity policy) are read from the PCI device instance key
        // under Enum — NOT the display class key, which Windows ignores for this. One key per
        // display adapter (iGPU + dGPU): "HKEY_LOCAL_MACHINE\...\Enum\PCI\<dev>\<inst>\Device Parameters\Interrupt Management".
        internal static List<string> gpuInterruptKeys()
        {
            var list = new List<string>();
            try
            {
                using var pci = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\PCI");
                foreach (var dev in pci?.GetSubKeyNames() ?? [])
                {
                    using var devKey = pci.OpenSubKey(dev);
                    foreach (var inst in devKey?.GetSubKeyNames() ?? [])
                    {
                        using var instKey = devKey.OpenSubKey(inst);
                        if (same(instKey?.GetValue("ClassGUID") as string, displayClassGuid))
                            list.Add($@"{lm}\SYSTEM\CurrentControlSet\Enum\PCI\{dev}\{inst}\Device Parameters\Interrupt Management");
                    }
                }
            }
            catch (Exception ex) { sessionLog.write("GPU ENUM", ex); }
            return list;
        }

        private static void setGpuInterrupt(string sub, string valueName, int value, string friendlyName, string missingName)
        {
            var gpus = gpuInterruptKeys();
            if (gpus.Count == 0) report(missingName, false, "No PCI display adapter found");
            foreach (var g in gpus) dw(g + sub, valueName, value, friendlyName);
        }

        private const string werQueueTask = @"\Microsoft\Windows\Windows Error Reporting\QueueReporting";

        private static readonly string[] telemetryTasks =
        {
            @"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser",
            @"\Microsoft\Windows\Application Experience\ProgramDataUpdater",
            @"\Microsoft\Windows\Autochk\Proxy",
            @"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator",
            @"\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip",
            @"\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector",
            // Diagnostics invocation and push notification telemetry — separate from DiagTrack service
            @"\Microsoft\Windows\Diagnosis\Scheduled",
            @"\Microsoft\Windows\WindowsUpdate\Automatic App Update",
            @"\Microsoft\Windows\Push Notifications\LockApplicationComponent",
        };

        private static readonly string[] nvidiaServices = { "NvTelemetryContainer", "NvDisplayContainerLS" };
        private static readonly string[] nvidiaTasks =
        {
            @"\NvTmRepOnLogon_{B2FE1952-0186-46C3-BAEC-A80AA35AC5B8}",
            @"\NvTmRep_{B2FE1952-0186-46C3-BAEC-A80AA35AC5B8}",
            @"\NvTmMon_{B2FE1952-0186-46C3-BAEC-A80AA35AC5B8}",
        };

        // ── INDIVIDUAL TWEAKS (by tweakKey) ───────────────────────────────
        private static void applyTweak(string key)
        {
            if (powerTweaks.TryGetValue(key, out var parts))
            {
                string headline = parts[0].label;
                string scheme   = activeSchemeGuid();
                if (needsHibernation.Contains(key) && tweakDetector.hibernationEnabled() == false)
                    report(headline, false, "Hibernation is off (Performance → Disable Hibernation). Run 'powercfg -h on' first.");
                else if (scheme == null)
                    report(headline, false, "Could not read active power scheme");
                else
                {
                    int supported = parts.Count(p => applyPowerPart(p, scheme) != powerResult.unsupported);
                    // The GPU preference tweak also has a per-app half, so an older Windows without the policy isn't a failure
                    if (supported == 0 && key != "Lap_GpuPowerSaving") report(headline, false, "Setting not supported on this device");
                }
                if (key == "Lap_GpuPowerSaving") applyGpuPreferences();
                return;
            }

            // Plain registry values first, then whatever else the tweak does
            bool hasValues = registryTweaks.all.TryGetValue(key, out var values);
            if (hasValues) foreach (var v in values) setRegistry(v.path, v.name, v.value, v.kind, v.label);

            switch (key)
            {
                // ── PERFORMANCE ───────────────────────────────────────
                case "Perf_PowerPlan":      applyPerformancePlan(); break;
                case "Perf_SysMain":        disableService("SysMain"); break;
                case "Perf_WSearch":        disableService("WSearch"); break;
                case "Perf_VisualFX":       applyVisualEffects(); break;
                case "Perf_NtfsLastAccess": runCommand("fsutil behavior set disablelastaccess 1", "Disable NTFS last-access"); break;
                case "Perf_8Dot3":          runCommand("fsutil behavior set disable8dot3 1", "Disable 8.3 filenames"); break;
                case "Perf_Hibernate":      runCommand("powercfg -h off", "Disable hibernation"); break;
                case "Perf_MemCompression":
                    runPowerShell("Disable-MMAgent -MemoryCompression", "Disable memory compression");
                    // Page combining wastes CPU cycles combining identical pages — low value on 16GB+ systems
                    runPowerShell("Disable-MMAgent -PageCombining", "Disable page combining"); break;
                case "Perf_ReservedStorage": applyReservedStorage(); break;

                // ── PRIVACY ───────────────────────────────────────────
                case "Priv_DiagTrack":
                    foreach (var s in new[] { "DiagTrack", "dmwappushservice", "RetailDemo", "WerSvc" }) disableService(s); break;
                case "Priv_WER":
                    // Also kill the scheduled upload queue — WerSvc being disabled doesn't prevent this task
                    setTask(werQueueTask, false); break;
                case "Priv_TelemetryTasks": foreach (var t in telemetryTasks) setTask(t, false); break;
                case "Priv_HostsBlock":     applyHostsBlockList(); break;
                // ── RESPONSIVENESS ────────────────────────────────────
                case "Resp_PlatformTick":
                    runCommand("bcdedit /set useplatformtick yes", "Platform tick");
                    runCommand("bcdedit /set useplatformclock no", "Disable platform clock (HPET)"); break;
                case "Resp_SettingsHome":   applySettingsHome(); break;
                // ── GAMING ────────────────────────────────────────────
                case "Game_WindowedOpt":    applyWindowedOptimisations(); break;
                // ── NETWORK ───────────────────────────────────────────
                case "Net_Nagle":           applyDelayedAck(); break;
                case "Net_RSS":             runCommand("netsh int tcp set global rss=enabled", "Enable RSS"); break;
                case "Net_TCPAutoTune":     runCommand("netsh int tcp set global autotuninglevel=normal", "TCP auto-tuning"); break;
                case "Net_LargeOffload":
                    // Some NIC drivers add inconsistent latency batching large sends
                    runPowerShell(lso("Disabled"), "Disable Large Send Offload (LSO) v2 IPv4/IPv6"); break;
                case "Net_DoH":
                    // The DoH templates only apply to the servers they're registered for, so point the adapters at them too
                    applyDnsServers();
                    runCommand("ipconfig /flushdns", "Flush DNS cache"); break;
                case "Net_NicPower":        applyNicLatency(); break;
                // ── SECURITY ──────────────────────────────────────────
                case "Sec_RDP":             applyRdpFirewall(); break;
                case "Sec_SMBv1":           applySmb1(); break;
                case "Sec_NetBIOS":
                    // CIM, not the deprecated Get-WmiObject (gone from PowerShell 7; Undo already used CIM)
                    runPowerShell("Get-CimInstance Win32_NetworkAdapterConfiguration | Where-Object { $_.TcpipNetbiosOptions -ne $null } | " +
                                  "ForEach-Object { Invoke-CimMethod -InputObject $_ -MethodName SetTcpipNetbios -Arguments @{TcpipNetbiosOptions=2} | Out-Null }",
                        "Disable NetBIOS over TCP/IP"); break;
                case "Sec_Firewall":        applyFirewall(); break;
                case "Sec_PS2":             applyPowerShell2(); break;
                case "Sec_Defender":        runPowerShell("Set-MpPreference -DisableRealtimeMonitoring $false", "Enable Defender real-time"); break;
                // ── ADVANCED ──────────────────────────────────────────
                case "Adv_CoreParking":
                    // CPMINCORES 100 keeps every core unparked — parking causes micro-stutter on some desktops
                    runCommand(coreParking(100), "Disable CPU core parking"); break;
                case "Adv_MsiMode":
                    // No MessageNumberLimit override — forcing a value the device doesn't support can stop it initialising
                    setGpuInterrupt(msiSub, "MSISupported", 1, "Enable MSI mode for GPU", "Enable MSI mode for GPU"); break;
                case "Adv_IrqAffinity":
                    // DevicePolicy 5 = IrqPolicySpreadMessagesAcrossAllProcessors
                    setGpuInterrupt(affinitySub, "DevicePolicy", 5, "GPU IRQ: spread across all processors", "GPU IRQ affinity"); break;
                case "Adv_TscSync":         runCommand("bcdedit /set tscsyncpolicy legacy", "TSC sync policy → legacy"); break;
                case "Adv_X2Apic":          runCommand("bcdedit /set x2apicpolicy enable", "Enable x2APIC mode"); break;
                // ── LAPTOP (registry-based; power-plan ones handled above) ─
                case "Lap_NicPower":        applyNicPower(); break;
                default: if (!hasValues) report($"Unknown key: {key}", false, "No handler"); break;
            }
        }
    }
}
