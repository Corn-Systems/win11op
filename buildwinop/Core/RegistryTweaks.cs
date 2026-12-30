using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;
using static Win11Optimizer.regPaths;

namespace Win11Optimizer
{
    // Every tweak that is made of fixed registry values. tweakEngine writes this table and
    // tweakDetector reads it back, so a new registry tweak is added here once (plus its tile in
    // TweakCatalog.cs) and can't end up applying one value and looking for another.
    public static class registryTweaks
    {
        // detect: the values that decide whether the tweak counts as applied. With none marked, the first one decides.
        private static registryValue dw(string path, string name, int value, string label, bool detect = false) =>
            new(path, name, value, RegistryValueKind.DWord, label, detect);
        private static registryValue sz(string path, string name, string value, string label, bool detect = false) =>
            new(path, name, value, RegistryValueKind.String, label, detect);

        private static registryValue[] mmcssTask(string task)
        {
            string k = mmProfile + @"\Tasks\" + task, m = $"MMCSS {task}: ";
            return
            [
                dw(k, "Affinity",            0,       m + "Affinity"),
                sz(k, "Background Only",     "False", m + "not background-only"),
                dw(k, "Clock Rate",          10000,   m + "Clock Rate"),
                dw(k, "GPU Priority",        8,       m + "GPU Priority"),
                dw(k, "Priority",            6,       m + "Priority"),
                sz(k, "Scheduling Category", "High",  m + "Scheduling Category"),
                sz(k, "SFIO Rate",           "High",  m + "SFIO Rate"),
            ];
        }

        public static readonly Dictionary<string, registryValue[]> all = new()
        {
            // ── PERFORMANCE ───────────────────────────────────────
            ["Perf_PowerThrottle"] = [ dw(ctl + @"\Power\PowerThrottling", "PowerThrottlingOff", 1, "Disable Power Throttling") ],
            ["Perf_StartupDelay"] = [ dw(cuCv + @"\Explorer\Serialize", "StartupDelayInMSec", 0, "Remove startup delay") ],
            // Only the policy matters — the old in-process timeBeginPeriod(1) lasted until this app closed
            ["Perf_TimerRes"] = [ dw(ctl + @"\Session Manager\kernel", "GlobalTimerResolutionRequests", 1, "Global timer resolution requests") ],
            ["Perf_Widgets"] = [ dw(lmPol + @"\Dsh", "AllowNewsAndInterests", 0, "Disable Widgets board") ],
            ["Perf_FastStartup"] = [ dw(ctl + @"\Session Manager\Power", "HiberbootEnabled", 0, "Disable Fast Startup") ],

            // ── PRIVACY ───────────────────────────────────────────
            ["Priv_Telemetry"] =
            [
                dw(lmPol + @"\Windows\DataCollection", "AllowTelemetry", 0, "Disable telemetry"),
                dw(lmCv + @"\Policies\DataCollection", "AllowTelemetry", 0, "Disable telemetry (legacy)"),
            ],
            ["Priv_AdvertisingId"] =
            [
                dw(cuCv + @"\AdvertisingInfo", "Enabled", 0, "Disable Advertising ID"),
                dw(lmPol + @"\Windows\AdvertisingInfo", "DisabledByGroupPolicy", 1, "Disable Advertising ID (policy)"),
            ],
            ["Priv_BingStart"] =
            [
                dw(cuPol + @"\Explorer", "DisableSearchBoxSuggestions", 1, "Disable Bing in Start"),
                dw(cuCv + @"\Search", "BingSearchEnabled", 0, "Disable Bing Search"),
            ],
            ["Priv_ActivityFeed"] =
            [
                dw(lmPol + @"\Windows\System", "EnableActivityFeed",    0, "Disable Activity Feed"),
                dw(lmPol + @"\Windows\System", "PublishUserActivities", 0, "Disable publishing activities"),
                dw(lmPol + @"\Windows\System", "UploadUserActivities",  0, "Disable uploading activities"),
            ],
            ["Priv_Location"] = [ dw(lmPol + @"\Windows\LocationAndSensors", "DisableLocation", 1, "Disable location tracking") ],
            ["Priv_Camera"] = [ dw(lmPol + @"\Windows\AppPrivacy", "LetAppsAccessCamera", 2, "Block app camera access") ],
            ["Priv_WER"] = [ dw(lmPol + @"\Windows\Windows Error Reporting", "Disabled", 1, "Disable Windows Error Reporting") ],
            ["Priv_SmartScreen"] = [ dw(lmPol + @"\Windows\System", "EnableSmartScreen", 0, "Disable SmartScreen") ],
            ["Priv_AppTracking"] = [ dw(explorerAdvanced, "Start_TrackProgs", 0, "Disable app launch tracking") ],
            ["Priv_Feedback"] = [ dw(cuSw + @"\Siuf\Rules", "NumberOfSIUFInPeriod", 0, "Disable feedback requests") ],
            ["Priv_Recall"] =
            [
                dw(windowsAiPolicy, "DisableAIDataAnalysis", 1, "Disable Windows Recall (machine)"),
                dw(cuPol + @"\WindowsAI", "DisableAIDataAnalysis", 1, "Disable Windows Recall (user)"),
            ],
            ["Priv_CloudContent"] =
            [
                dw(lmPol + @"\Windows\CloudContent", "DisableWindowsConsumerFeatures", 1, "Disable Windows consumer features"),
                dw(lmPol + @"\Windows\CloudContent", "DisableCloudOptimizedContent",   1, "Disable cloud-optimized content"),
                dw(lmPol + @"\Windows\CloudContent", "DisableSoftLanding",             1, "Disable soft landing tips"),
                // ContentDeliveryManager: lock screen Spotlight, suggested apps, silent installs
                dw(contentDelivery, "ContentDeliveryAllowed",          0, "Disable content delivery"),
                dw(contentDelivery, "OemPreInstalledAppsEnabled",      0, "Disable OEM pre-installed apps"),
                dw(contentDelivery, "PreInstalledAppsEnabled",         0, "Disable pre-installed apps"),
                dw(contentDelivery, "SilentInstalledAppsEnabled",      0, "Disable silent app installs"),
                dw(contentDelivery, "SystemPaneSuggestionsEnabled",    0, "Disable Start suggested apps"),
                dw(contentDelivery, "SubscribedContent-310093Enabled", 0, "Disable Spotlight lock screen"),
                dw(contentDelivery, "SubscribedContent-338388Enabled", 0, "Disable Start suggestions"),
                dw(contentDelivery, "SubscribedContent-338389Enabled", 0, "Disable tips/tricks"),
            ],
            ["Priv_Copilot"] =
            [
                dw(lmPol + @"\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1, "Disable Windows Copilot (machine)"),
                dw(cuPol + @"\WindowsCopilot", "TurnOffWindowsCopilot", 1, "Disable Windows Copilot (user)"),
            ],
            ["Priv_ClickToDo"] =
            [
                dw(windowsAiPolicy, "DisableClickToDo", 1, "Disable Click to Do (machine)"),
                dw(cuPol + @"\WindowsAI", "DisableClickToDo", 1, "Disable Click to Do (user)"),
            ],
            ["Priv_PaintAI"] =
            [
                dw(paintPolicy, "DisableCocreator",      1, "Disable Cocreator in Paint", detect: true),
                dw(paintPolicy, "DisableGenerativeFill", 1, "Disable Generative Fill in Paint", detect: true),
                dw(paintPolicy, "DisableImageCreator",   1, "Disable Image Creator in Paint", detect: true),
            ],
            ["Priv_NotepadAI"] = [ dw(notepadPolicy, "DisableAIFeatures", 1, "Disable AI features in Notepad") ],
            ["Priv_TailoredExp"] =
            [
                dw(cuCv + @"\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0, "Disable tailored experiences"),
                dw(cuPol + @"\CloudContent", "DisableTailoredExperiencesWithDiagnosticData", 1, "Disable tailored experiences (policy)"),
            ],
            ["Priv_AppCompatTelemetry"] =
            [
                dw(appCompat, "AITEnable",        0, "Disable application-impact telemetry"),
                dw(appCompat, "DisableInventory", 1, "Disable application inventory", detect: true),
                dw(appCompat, "DisableUAR",       1, "Disable Steps Recorder"),
                dw(lmPol + @"\SQMClient\Windows", "CEIPEnable", 0, "Disable Customer Experience Improvement Program"),
            ],
            ["Priv_SearchCloud"] =
            [
                dw(searchSettings, "IsAADCloudSearchEnabled",      0, "Disable work/school cloud search", detect: true),
                dw(searchSettings, "IsMSACloudSearchEnabled",      0, "Disable Microsoft-account cloud search", detect: true),
                dw(searchSettings, "IsDeviceSearchHistoryEnabled", 0, "Disable search history on this device"),
            ],
            ["Priv_OnlineSpeech"] =
            [
                dw(cuSw + @"\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", 0, "Disable online speech recognition"),
                dw(lmPol + @"\InputPersonalization", "AllowInputPersonalization", 0, "Disable online speech recognition (policy)"),
            ],
            ["Priv_ClipboardSync"] = [ dw(lmPol + @"\Windows\System", "AllowCrossDeviceClipboard", 0, "Disable clipboard sync across devices") ],
            ["Priv_EdgeTelemetry"] =
            [
                dw(edgePolicy, "MetricsReportingEnabled",                       0, "Edge: stop usage and crash reporting", detect: true),
                dw(edgePolicy, "PersonalizationReportingEnabled",               0, "Edge: stop personalised ads/news data", detect: true),
                dw(edgePolicy, "ShowRecommendationsEnabled",                    0, "Edge: no recommendations"),
                dw(edgePolicy, "SpotlightExperiencesAndRecommendationsEnabled", 0, "Edge: no spotlight experiences"),
                dw(edgePolicy, "HubsSidebarEnabled",                            0, "Edge: hide the sidebar"),
                dw(edgePolicy, "EdgeShoppingAssistantEnabled",                  0, "Edge: disable shopping assistant"),
                dw(edgePolicy, "UserFeedbackAllowed",                           0, "Edge: disable feedback prompts"),
            ],
            ["Priv_AppDiagInfo"] =
            [
                dw(appPrivacy, "LetAppsGetDiagnosticInfo",    2, "Block app access to other apps' diagnostics"),
                dw(appPrivacy, "LetAppsAccessCallHistory",    2, "Block app access to call history"),
                dw(appPrivacy, "LetAppsAccessTasks",          2, "Block app access to tasks"),
                dw(appPrivacy, "LetAppsAccessTrustedDevices", 2, "Block app access to trusted devices"),
            ],
            ["Priv_RecentFiles"] =
            [
                dw(cuCv + @"\Explorer", "ShowRecent",   0, "Hide recent files in Quick Access"),
                dw(cuCv + @"\Explorer", "ShowFrequent", 0, "Hide frequent folders in Quick Access"),
                dw(explorerAdvanced, "Start_TrackDocs", 0, "Stop tracking opened documents"),
            ],
            ["Priv_OneDrive"] = [ dw(lmPol + @"\Windows\OneDrive", "DisableFileSyncNGSC", 1, "Disable OneDrive file sync") ],
            ["Priv_InkTyping"] =
            [
                dw(cuSw + @"\InputPersonalization", "RestrictImplicitInkCollection",  1, "Stop inking data collection"),
                dw(cuSw + @"\InputPersonalization", "RestrictImplicitTextCollection", 1, "Stop typing data collection", detect: true),
                dw(cuSw + @"\InputPersonalization\TrainedDataStore", "HarvestContacts", 0, "Stop contact harvesting"),
                dw(cuSw + @"\Personalization\Settings", "AcceptedPrivacyPolicy", 0, "Revoke inking & typing consent"),
            ],

            // ── RESPONSIVENESS ────────────────────────────────────
            ["Resp_MenuDelay"] = [ sz(desktop, "MenuShowDelay", "0", "Instant menu show") ],
            ["Resp_AppKill"] =
            [
                sz(desktop, "WaitToKillAppTimeout", "2000", "Fast app kill timeout"),
                sz(desktop, "HungAppTimeout",       "1000", "Fast hung app timeout"),
            ],
            ["Resp_ServiceKill"] = [ sz(ctl, "WaitToKillServiceTimeout", "2000", "Fast service kill timeout") ],
            ["Resp_AutoEndTasks"] = [ sz(desktop, "AutoEndTasks", "1", "Auto end tasks on shutdown") ],
            ["Resp_VerboseStatus"] = [ dw(lmCv + @"\Policies\System", "verbosestatus", 1, "Verbose boot/shutdown status messages") ],
            ["Resp_WinTips"] = [ dw(contentDelivery, "SoftLandingEnabled", 0, "Disable Windows Tips") ],
            ["Resp_SuggestedContent"] =
            [
                dw(contentDelivery, "SubscribedContent-338389Enabled", 0, "Disable suggested content (338389)"),
                dw(contentDelivery, "SubscribedContent-338393Enabled", 0, "Disable suggested content (338393)", detect: true),
                dw(contentDelivery, "SubscribedContent-353694Enabled", 0, "Disable suggested content (353694)"),
                dw(contentDelivery, "SubscribedContent-353696Enabled", 0, "Disable suggested content (353696)"),
                dw(explorerAdvanced, "Start_IrisRecommendations", 0, "Disable Start menu recommendations"),
            ],
            ["Resp_NagScreens"] =
            [
                dw(cuCv + @"\UserProfileEngagement", "ScoobeSystemSettingEnabled", 0, "Disable 'finish setting up your device' nag"),
                dw(explorerAdvanced, "ShowSyncProviderNotifications", 0, "Disable File Explorer sync-provider ads"),
                dw(explorerAdvanced, "Start_AccountNotifications",    0, "Disable Start account notifications"),
            ],
            ["Resp_NoForcedRestart"] = [ dw(lmPol + @"\Windows\WindowsUpdate\AU", "NoAutoRebootWithLoggedOnUsers", 1, "No automatic restart while signed in") ],
            ["Resp_ThisPC"] = [ dw(explorerAdvanced, "LaunchTo", 1, "File Explorer opens to This PC") ],
            ["Resp_TaskbarClean"] =
            [
                dw(cuCv + @"\Search", "SearchboxTaskbarMode", 0, "Hide taskbar search box", detect: true),
                dw(explorerAdvanced, "ShowTaskViewButton", 0, "Hide Task View button", detect: true),
            ],
            ["Resp_ClassicContext"] = [ sz(classicMenuKey, "", "", "Classic right-click menu") ],
            ["Resp_EndTask"] = [ dw(explorerAdvanced + @"\TaskbarDeveloperSettings", "TaskbarEndTask", 1, "Add End Task to taskbar menu") ],
            ["Resp_ClockSeconds"] = [ dw(explorerAdvanced, "ShowSecondsInSystemClock", 1, "Show seconds in the taskbar clock") ],
            ["Resp_LastActiveClick"] = [ dw(explorerAdvanced, "LastActiveClick", 1, "Taskbar click opens last active window") ],
            ["Resp_NoLockScreen"] = [ dw(lockScreenPolicy, "NoLockScreen", 1, "Skip the lock screen") ],
            ["Resp_ContextCleanup"] = [ .. blockedMenuClsids.Select(id => sz(blockedShellExt, id, "", "Block context-menu handler " + id, detect: true)) ],
            ["Resp_HideGallery"] = [ dw(galleryKey, pinnedToTree, 0, "Hide Gallery in File Explorer") ],
            ["Resp_FolderType"] = [ sz(allFoldersShell, "FolderType", "NotSpecified", "Generic folder layout (no folder-type sniffing)") ],

            // ── GAMING ────────────────────────────────────────────
            ["Game_HAGS"] = [ dw(ctl + @"\GraphicsDrivers", "HwSchMode", 2, "Enable HAGS") ],
            ["Game_GameMode"] =
            [
                dw(cuSw + @"\GameBar", "AllowAutoGameMode",   1, "Enable Game Mode"),
                dw(cuSw + @"\GameBar", "AutoGameModeEnabled", 1, "Enable Auto Game Mode"),
            ],
            ["Game_MouseAccel"] =
            [
                sz(cuPanel + @"\Mouse", "MouseSpeed",      "0", "Disable mouse acceleration", detect: true),
                sz(cuPanel + @"\Mouse", "MouseThreshold1", "0", "Mouse threshold 1", detect: true),
                sz(cuPanel + @"\Mouse", "MouseThreshold2", "0", "Mouse threshold 2", detect: true),
            ],
            ["Game_CPUPriority"] = [ dw(ctl + @"\PriorityControl", "Win32PrioritySeparation", 38, "CPU foreground priority boost") ],
            // Without these, the controller's Guide button still pops the 'ms-gamingoverlay' prompt once the Xbox apps are gone
            ["Game_DVR"] =
            [
                dw(cuCv + @"\GameDVR", "AppCaptureEnabled", 0, "Disable Game DVR capture"),
                dw(lmPol + @"\Windows\GameDVR", "AllowGameDVR", 0, "Disable Game DVR (policy)"),
                dw(cu + @"\System\GameConfigStore", "GameDVR_Enabled", 0, "Disable Game DVR (GameConfigStore)"),
                dw(cuSw + @"\GameBar", "UseNexusForGameBarEnabled", 0, "Disable Game Bar controller shortcut"),
                dw(cuSw + @"\GameBar", "ShowStartupPanel",          0, "Disable Game Bar startup panel"),
            ],
            ["Game_FSO"] =
            [
                dw(cu + @"\System\GameConfigStore", "GameDVR_FSEBehaviorMode",          2, "Disable FSO globally"),
                dw(cu + @"\System\GameConfigStore", "GameDVR_HonorUserFSEBehaviorMode", 1, "Honor FSO setting"),
            ],
            // Keeps the accessibility features usable from Settings — only the 5×Shift / hold-key hotkeys are turned off
            ["Game_StickyKeys"] =
            [
                sz(cuPanel + @"\Accessibility\StickyKeys",        "Flags", "506", "Disable Sticky Keys hotkey"),
                sz(cuPanel + @"\Accessibility\ToggleKeys",        "Flags", "58",  "Disable Toggle Keys hotkey"),
                sz(cuPanel + @"\Accessibility\Keyboard Response", "Flags", "122", "Disable Filter Keys hotkey"),
            ],

            // ── NETWORK ───────────────────────────────────────────
            ["Net_Throttle"] = [ dw(mmProfile, "NetworkThrottlingIndex", unchecked((int)0xffffffff), "Disable network throttling") ],
            ["Net_MMResponsive"] =
            [
                dw(mmProfile, "SystemResponsiveness", 0, "Max multimedia responsiveness"),
                // Games: scheduling headroom for game threads. Pro Audio: lower latency for the audio stack (Discord, game audio)
                .. mmcssTask("Games"),
                .. mmcssTask("Pro Audio"),
            ],
            // TIME_WAIT hold 240s → 30s
            ["Net_TcpTimedWait"] = [ dw(svc + @"\Tcpip\Parameters", "TcpTimedWaitDelay", 30, "TCP TIME_WAIT delay → 30s") ],
            ["Net_DoH"] =
            [
                dw(dnsParams, "EnableAutoDoh", 2, "Enable DoH"),
                dw(dnsParams + @"\DohWellKnownServers\1.1.1.1", "DohFlags", 3, "Register 1.1.1.1"),
                sz(dnsParams + @"\DohWellKnownServers\1.1.1.1", "DohTemplate", "https://cloudflare-dns.com/dns-query", "Cloudflare DoH template"),
                dw(dnsParams + @"\DohWellKnownServers\1.0.0.1", "DohFlags", 3, "Register 1.0.0.1"),
                sz(dnsParams + @"\DohWellKnownServers\1.0.0.1", "DohTemplate", "https://cloudflare-dns.com/dns-query", "Cloudflare DoH template (secondary)"),
            ],
            ["Net_DeliveryOpt"] = [ dw(lmPol + @"\Windows\DeliveryOptimization", "DODownloadMode", 0, "Delivery Optimization: HTTP only (no P2P)") ],

            // ── SECURITY ──────────────────────────────────────────
            ["Sec_AutoRun"] =
            [
                sz(lm + @"\SOFTWARE\Microsoft\Windows NT\CurrentVersion\IniFileMapping\Autorun.inf", "", "@SYS:DoesNotExist", "Block Autorun.inf"),
                dw(cuCv + @"\Policies\Explorer", "NoDriveTypeAutoRun", 0xFF, "Disable AutoRun (user)"),
                dw(lmCv + @"\Policies\Explorer", "NoDriveTypeAutoRun", 0xFF, "Disable AutoRun (machine)", detect: true),
            ],
            ["Sec_RDP"] = [ dw(ctl + @"\Terminal Server", "fDenyTSConnections", 1, "Disable RDP") ],
            ["Sec_LLMNR"] = [ dw(lmPol + @"\Windows NT\DNSClient", "EnableMulticast", 0, "Disable LLMNR") ],
            ["Sec_DefenderPUA"] =
            [
                dw(defenderPolicy, "PUAProtection", 1, "Defender: block potentially unwanted apps"),
                dw(defenderPolicy + @"\Windows Defender Exploit Guard\Network Protection", "EnableNetworkProtection", 1, "Defender: Network Protection on"),
            ],
            ["Sec_RemoteAssist"] =
            [
                dw(ctl + @"\Remote Assistance", "fAllowToGetHelp",   0, "Disable Remote Assistance invitations"),
                dw(ctl + @"\Remote Assistance", "fAllowFullControl", 0, "Disable Remote Assistance full control"),
            ],
            ["Sec_ShowExt"] = [ dw(explorerAdvanced, "HideFileExt", 0, "Show file extensions") ],
            ["Sec_Teredo"] =
            [
                sz(transitionPolicy, "Teredo_State", "Disabled", "Disable IPv6 transition: Teredo"),
                sz(transitionPolicy, "6to4_State", "Disabled", "Disable IPv6 transition: 6to4"),
                sz(transitionPolicy, "ISATAP_State", "Disabled", "Disable IPv6 transition: ISATAP"),
            ],
            ["Sec_Defender"] =
            [
                dw(defenderPolicy, "DisableAntiSpyware", 0, "Ensure Defender not disabled"),
                dw(defenderPolicy + @"\Real-Time Protection", "DisableRealtimeMonitoring", 0, "Ensure Defender real-time ON"),
            ],

            // ── ADVANCED ──────────────────────────────────────────
            // Only unhides the setting (Attributes=2) — doesn't set a boost value; backed up and undoable
            ["Adv_BoostMode"] = [ dw(boostModeKey, "Attributes", 2, "Unhide Processor Performance Boost Mode") ],
            ["Adv_VbsOff"] =
            [
                dw(deviceGuard, "EnableVirtualizationBasedSecurity", 0, "Turn off virtualization-based security", detect: true),
                dw(deviceGuard + @"\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled", 0, "Turn off Memory Integrity (HVCI)", detect: true),
            ],
            ["Adv_Mpo"] = [ dw(dwmKey, "OverlayTestMode", 5, "Disable Multiplane Overlay") ],

            // ── LAPTOP ─
            ["Lap_IndexOnBattery"] = [ dw(lmPol + @"\Windows\Windows Search", "PreventIndexOnBattery", 1, "Pause search indexing on battery") ],
            ["Lap_BackgroundApps"] = [ dw(lmPol + @"\Windows\AppPrivacy", "LetAppsRunInBackground", 2, "Block Store apps running in background") ],
            ["Lap_VoiceActivation"] =
            [
                dw(appPrivacy, "LetAppsActivateWithVoice",          2, "Block apps activating with voice"),
                dw(appPrivacy, "LetAppsActivateWithVoiceAboveLock", 2, "Block voice activation above the lock screen"),
            ],
            ["Lap_CrossDevice"] =
            [
                dw(lmPol + @"\Windows\System", "EnableCdp", 0, "Disable cross-device experiences (policy)"),
                dw(cuCv + @"\CDP", "CdpSessionUserAuthzPolicy",       0, "Share across devices: off"),
                dw(cuCv + @"\CDP", "NearShareChannelUserAuthzPolicy", 0, "Nearby sharing: off"),
                dw(cuCv + @"\CDP", "RomeSdkChannelUserAuthzPolicy",    0, "Cross-device channel: off"),
            ],
            ["Lap_SearchHighlights"] =
            [
                dw(cuCv + @"\SearchSettings", "IsDynamicSearchBoxEnabled", 0, "Disable Search Highlights"),
                dw(lmPol + @"\Windows\Windows Search", "EnableDynamicContentInWSB", 0, "Disable Search Highlights (policy)"),
            ],
            ["Lap_SettingsSync"] =
            [
                dw(lmPol + @"\Windows\SettingSync", "DisableSettingSync",             2, "Disable settings sync"),
                dw(lmPol + @"\Windows\SettingSync", "DisableSettingSyncUserOverride", 1, "Lock settings sync off"),
            ],
            ["Lap_MaintenanceWake"] =
            [
                dw(maintenanceKey, "WakeUp", 0, "Automatic Maintenance: don't wake the PC"),
                dw(lmPol + @"\Windows\ScheduledMaintenance", "WakeUp", 0, "Automatic Maintenance wake-up (policy)"),
            ],
            ["Lap_EdgeBackground"] =
            [
                dw(lmPol + @"\Edge", "StartupBoostEnabled",   0, "Disable Edge Startup Boost"),
                dw(lmPol + @"\Edge", "BackgroundModeEnabled", 0, "Stop Edge running after close"),
            ],
            ["Lap_Transparency"] = [ dw(cuCv + @"\Themes\Personalize", "EnableTransparency", 0, "Disable transparency effects") ],
        };

        // True when the deciding values are all in place, false when one isn't, null when the tweak isn't in this table
        public static bool? isApplied(string key)
        {
            if (!all.TryGetValue(key, out var values)) return null;
            var deciding = values.Any(v => v.detect) ? values.Where(v => v.detect) : values.Take(1);
            return deciding.All(isSet);
        }

        private static bool isSet(registryValue v)
        {
            object now = Registry.GetValue(v.path, v.name, null);
            // Some tools write numbers as text, and Windows reads those too
            if (v.value is int want) return now is int i ? i == want : int.TryParse(now?.ToString(), out int parsed) && parsed == want;
            return now?.ToString() == (string)v.value;
        }
    }
}
