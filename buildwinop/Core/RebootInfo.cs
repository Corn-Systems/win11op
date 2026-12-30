using System;
using System.Collections.Generic;
using System.Linq;

namespace Win11Optimizer
{
    // Tags each tweak with what it needs to take full effect, so the app can report exactly
    // what's pending instead of a blanket "reboot recommended". Three levels, strongest first:
    // a reboot also signs you out, and signing out also restarts Explorer.
    public enum restartLevel { none, explorer, signOut, reboot }

    public static class rebootInfo
    {
        // Tweaks that need a full reboot (bcdedit, interrupt routing, kernel
        // timer, protocol/feature removal, memory manager, boot-time service reads).
        private static readonly HashSet<string> needsReboot = new(StringComparer.OrdinalIgnoreCase)
        {
            "Game_HAGS",            // GPU scheduler flips at boot
            "Perf_TimerRes",        // global timer resolution policy
            "Perf_MemCompression",  // MMAgent changes apply at boot
            "Perf_PowerThrottle",   // PowerThrottlingOff is read by the kernel power manager at boot
            "Perf_NtfsLastAccess",  // NTFS reads the behaviour flag at mount
            "Sec_SMBv1",            // Windows feature removal
            "Sec_NetBIOS",          // adapter binding re-init
            "Net_Nagle",            // per-interface TCP params read at boot
            "Net_TcpTimedWait",     // Tcpip\Parameters read at boot
            "Resp_PlatformTick",    // bcdedit platform tick
            "Resp_ServiceKill",     // the Service Control Manager reads WaitToKillServiceTimeout at boot
            "Adv_DynamicTick",      // bcdedit
            "Adv_TscSync",          // bcdedit
            "Adv_X2Apic",           // bcdedit
            "Adv_MsiMode",          // interrupt mode re-read at device init
            "Adv_IrqAffinity",      // interrupt affinity re-read at device init
            "Lap_IndexOnBattery",   // Windows Search reads policy at service start
            "Net_DeliveryOpt",      // DoSvc reads policy at service start
            "Lap_CrossDevice",      // CDPUserSvc reads policy at service start
            "Perf_ReservedStorage", // servicing stack applies the change at boot
            "Priv_ClipboardSync",   // clipboard user service reads policy at start
            "Sec_LLMNR",            // DNS client reads policy at service start
            "Sec_Teredo",           // IPv6 transition policy applied at boot
            "Sec_PS2",              // optional-feature removal finishes at boot
            "Net_NicPower",         // adapter driver re-reads its properties on restart
            "Adv_VbsOff",           // VBS / HVCI toggles at boot
            "Adv_Mpo",              // Desktop Window Manager reads it at start
        };

        // Tweaks read when you sign in: per-user SystemParametersInfo values (mouse, menus,
        // visual effects, shutdown timeouts) and per-user policy that's applied at logon.
        private static readonly HashSet<string> needsSignOut = new(StringComparer.OrdinalIgnoreCase)
        {
            "Perf_VisualFX",        // UserPreferencesMask / MinAnimate are loaded into the session at sign-in
            "Resp_MenuDelay",       // MenuShowDelay is a session SystemParametersInfo value
            "Resp_AppKill",         // WaitToKillAppTimeout / HungAppTimeout are read at sign-in
            "Resp_AutoEndTasks",    // same
            "Game_MouseAccel",      // mouse speed / thresholds are read at sign-in
            "Game_StickyKeys",      // accessibility hotkey flags read at sign-in
            "Lap_BackgroundApps",   // AppPrivacy policy applied at sign-in
            "Lap_VoiceActivation",  // AppPrivacy policy applied at sign-in
            "Lap_SettingsSync",     // SettingSyncHost reads policy at sign-in
            "Priv_AppDiagInfo",     // AppPrivacy policy applied at sign-in
            "Priv_OneDrive",        // OneDrive reads the policy at sign-in
            "Priv_Copilot",         // per-user Copilot policy applied at sign-in
        };

        // Tweaks that only need the shell restarted.
        private static readonly HashSet<string> needsExplorer = new(StringComparer.OrdinalIgnoreCase)
        {
            "Resp_WinTips", "Resp_SuggestedContent", "Priv_BingStart", "Priv_CloudContent",
            "Perf_Widgets", "Resp_ClassicContext", "Resp_EndTask", "Lap_Transparency", "Lap_SearchHighlights",
            "Priv_RecentFiles", "Priv_SearchCloud", "Resp_NagScreens", "Resp_ThisPC", "Resp_TaskbarClean", "Sec_ShowExt",
            "Resp_ClockSeconds", "Resp_LastActiveClick", "Resp_ContextCleanup", "Resp_HideGallery", "Resp_FolderType",
        };

        public static restartLevel of(string tweakKey) =>
            tweakKey == null                 ? restartLevel.none
            : needsReboot.Contains(tweakKey)   ? restartLevel.reboot
            : needsSignOut.Contains(tweakKey)  ? restartLevel.signOut
            : needsExplorer.Contains(tweakKey) ? restartLevel.explorer
            : restartLevel.none;

        public static (List<string> reboot, List<string> signOut, List<string> explorer) split(IEnumerable<tweakEntry> entries)
        {
            var list = entries.Where(e => e.tweakKey != null).ToList();
            List<string> at(restartLevel l) => list.Where(e => of(e.tweakKey) == l).Select(e => e.name).ToList();
            return (at(restartLevel.reboot), at(restartLevel.signOut), at(restartLevel.explorer));
        }
    }
}
