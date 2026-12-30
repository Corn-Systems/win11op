namespace Win11Optimizer
{
    // Registry paths and names used in more than one place, so applying and detecting a tweak can't drift apart
    internal static class regPaths
    {
        public const string lm = "HKEY_LOCAL_MACHINE", cu = "HKEY_CURRENT_USER";
        public const string ctl              = lm + @"\SYSTEM\CurrentControlSet\Control";
        public const string svc              = lm + @"\SYSTEM\CurrentControlSet\Services";
        public const string lmPol            = lm + @"\SOFTWARE\Policies\Microsoft";
        public const string lmCv             = lm + @"\SOFTWARE\Microsoft\Windows\CurrentVersion";
        public const string cuPol            = cu + @"\Software\Policies\Microsoft\Windows";
        public const string cuSw             = cu + @"\Software\Microsoft";
        public const string cuCv             = cuSw + @"\Windows\CurrentVersion";
        public const string cuPanel          = cu + @"\Control Panel";
        public const string desktop          = cuPanel + @"\Desktop";
        public const string explorerAdvanced = cuCv + @"\Explorer\Advanced";
        public const string contentDelivery  = cuCv + @"\ContentDeliveryManager";
        public const string mmProfile        = lm + @"\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";
        public const string dnsParams        = svc + @"\Dnscache\Parameters";
        public const string displayClassGuid = "{4d36e968-e325-11ce-bfc1-08002be10318}";
        public const string boostModeKey     = ctl + @"\Power\PowerSettings\" + tweakEngine.subProcessor + @"\" + tweakEngine.perfBoostMode;
        public const string classicMenuClsid = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";
        public const string classicMenuKey   = cu + @"\" + classicMenuClsid + @"\InprocServer32";
        public const string naglePath        = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces";
        public const string msiSub           = @"\MessageSignaledInterruptProperties", affinitySub = @"\Affinity Policy";
        public const string appPrivacy       = lmPol + @"\Windows\AppPrivacy";
        public const string maintenanceKey   = lm + @"\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\Maintenance";
        public const string gpuPrefKey       = cuSw + @"\DirectX\UserGpuPreferences";
        public const string appCompat        = lmPol + @"\Windows\AppCompat";
        public const string searchSettings   = cuCv + @"\SearchSettings";
        public const string reserveManager   = lmCv + @"\ReserveManager";
        public const string transitionPolicy = lmPol + @"\Windows\TCPIP\v6Transition";
        public const string firewallPolicy   = svc + @"\SharedAccess\Parameters\FirewallPolicy";
        public const string defenderPolicy   = lmPol + @"\Windows Defender";
        public const string deviceGuard      = ctl + @"\DeviceGuard";
        public const string edgePolicy       = lmPol + @"\Edge";
        public const string dwmKey           = lm + @"\SOFTWARE\Microsoft\Windows\Dwm";
        public const string netClassKey      = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}";
        public const string windowsAiPolicy  = lmPol + @"\Windows\WindowsAI";
        public const string paintPolicy      = lmCv + @"\Policies\Paint";
        public const string notepadPolicy    = lm + @"\SOFTWARE\Policies\WindowsNotepad";
        public const string lockScreenPolicy = lmPol + @"\Windows\Personalization";
        public const string explorerPolicy   = lmCv + @"\Policies\Explorer";
        public const string blockedShellExt  = cuCv + @"\Shell Extensions\Blocked";
        public const string galleryClsid     = @"Software\Classes\CLSID\{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}";
        public const string galleryKey       = cu + @"\" + galleryClsid;
        public const string allFoldersShell  = cu + @"\Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags\AllFolders\Shell";
        public const string pinnedToTree     = "System.IsPinnedToNameSpaceTree";

        // Context-menu handlers removed by Resp_ContextCleanup: Ask Copilot, Edit with Clipchamp, Edit with Paint, Edit with Notepad
        public static readonly string[] blockedMenuClsids =
        {
            "{CB3B0003-8088-4EDE-8769-8B354AB2FF8C}", "{8BCF599D-B158-450F-B4C2-430932F2AF2F}",
            "{2430F218-B743-4FD6-97BF-5C76541B4AE9}", "{CA6CC9F1-867A-481E-951E-A28C5E4F01EA}",
        };
        public const string powerPlanUltimate = "e9a42b02-d5df-448d-aa00-03f14749eb61", powerPlanHigh = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    }
}
