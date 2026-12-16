using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CornSystems.CornClean
{
    // Every item CornClean knows how to clean, data-driven like win11op's TweakCatalog.
    //
    // Left out on purpose: Prefetch (Windows manages it and deleting it slows the next launches),
    // registry cleaning and "RAM boost". They don't help, and a trust-first cleaner doesn't ship them.
    public static class CleanCatalog
    {
        private static string WinDir => Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        private static string Local  => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        private static string Common => Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        private static string SystemRoot => Path.GetPathRoot(WinDir) is { Length: > 0 } r ? r : @"C:\";

        // Built fresh each time, because the roots depend on the current user and on which browser
        // profiles exist right now.
        public static List<CleanTarget> Build() =>
        [
            new()
            {
                Id = "temp", Name = "Temp Files", Category = "System",
                Description = "Your TEMP folder and Windows\\Temp. Files from the last 24 hours and files in use are left alone.",
                Roots = [Path.GetTempPath(), Path.Combine(WinDir, "Temp")],
                MinAge = TimeSpan.FromHours(24), DefaultOn = true,
            },
            new()
            {
                Id = "wucache", Name = "Windows Update Cache", Category = "Windows Update",
                Description = "Downloaded update files in SoftwareDistribution\\Download. Windows Update is paused while it runs and re-downloads anything it still needs.",
                Roots = [Path.Combine(WinDir, @"SoftwareDistribution\Download")],
                StopServices = ["wuauserv", "bits"], NeedsAdmin = true, DefaultOn = true,
            },
            new()
            {
                Id = "docache", Name = "Delivery Optimization Cache", Category = "Windows Update",
                Description = "Update files Windows keeps to share with other PCs. Delivery Optimization is paused while it runs.",
                Roots =
                [
                    Path.Combine(WinDir, @"ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache"),
                    Path.Combine(WinDir, @"SoftwareDistribution\DeliveryOptimization"),
                ],
                StopServices = ["dosvc"], NeedsAdmin = true, DefaultOn = true,
            },
            new()
            {
                Id = "thumbs", Name = "Thumbnail Cache", Category = "System",
                Description = "Explorer's thumbnail databases. They rebuild as you browse; the ones Explorer has open are skipped.",
                Roots = [Path.Combine(Local, @"Microsoft\Windows\Explorer")], FilePattern = "thumbcache_*.db",
                DefaultOn = true,
            },
            new()
            {
                Id = "wer", Name = "Error Reports & Crash Dumps", Category = "System",
                Description = "Windows Error Reporting files, app crash dumps and minidumps. Only worth keeping if you're troubleshooting a crash.",
                Roots =
                [
                    Path.Combine(Common, @"Microsoft\Windows\WER\ReportArchive"),
                    Path.Combine(Common, @"Microsoft\Windows\WER\ReportQueue"),
                    Path.Combine(Local, "CrashDumps"),
                    Path.Combine(WinDir, "Minidump"),
                ],
                Risk = CleanRisk.Moderate, NeedsAdmin = true, DefaultOn = true,
            },
            new()
            {
                Id = "shaders", Name = "DirectX Shader Cache", Category = "Graphics",
                Description = "Compiled GPU shaders (Windows, NVIDIA and AMD caches). Games rebuild them, so the first launch afterwards can stutter briefly.",
                Roots =
                [
                    Path.Combine(Local, "D3DSCache"),
                    Path.Combine(Local, @"NVIDIA\DXCache"),
                    Path.Combine(Local, @"NVIDIA\GLCache"),
                    Path.Combine(Local, @"AMD\DxCache"),
                    Path.Combine(Local, @"AMD\GLCache"),
                ],
                DefaultOn = true,
            },
            Browser("chrome", "Chrome Cache", "chrome", "Chrome", ChromiumCaches(Path.Combine(Local, @"Google\Chrome\User Data"))),
            Browser("edge", "Edge Cache", "msedge", "Edge", ChromiumCaches(Path.Combine(Local, @"Microsoft\Edge\User Data"))),
            Browser("firefox", "Firefox Cache", "firefox", "Firefox", FirefoxCaches(Path.Combine(Local, @"Mozilla\Firefox\Profiles"))),
            new()
            {
                Id = "recyclebin", Name = "Recycle Bin", Category = "Permanent", Kind = CleanKind.RecycleBin,
                Description = "Empties the Recycle Bin on every drive. This can't be undone.",
                Restorable = false, Risk = CleanRisk.Permanent,
            },
            new()
            {
                Id = "winsxs", Name = "Component Store Cleanup (DISM)", Category = "Permanent", Kind = CleanKind.ComponentStore,
                Description = "Runs DISM /StartComponentCleanup to remove superseded update files from WinSxS. Takes several minutes and can't be undone. Never uses /ResetBase, so installed updates can still be uninstalled.",
                Restorable = false, Risk = CleanRisk.Permanent, NeedsAdmin = true,
            },
            new()
            {
                Id = "windowsold", Name = "Windows.old", Category = "Permanent", Kind = CleanKind.WindowsOld,
                Description = "The previous Windows installation left by an upgrade. Removing it means you can no longer roll back.",
                Roots = [Path.Combine(SystemRoot, "Windows.old")],
                Restorable = false, Risk = CleanRisk.Permanent, NeedsAdmin = true,
            },
        ];

        public static List<CleanTarget> Defaults(IEnumerable<CleanTarget> catalog) => catalog.Where(t => t.DefaultOn).ToList();

        // Resolves "temp,wucache" to targets. "all" means every non-permanent target; permanent
        // ones only run when named. Unknown ids come back in `unknown`.
        public static List<CleanTarget> Resolve(IEnumerable<CleanTarget> catalog, string ids, out List<string> unknown)
        {
            var all  = catalog.ToList();
            var byId = all.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);
            var picked = new List<CleanTarget>();
            unknown = new List<string>();
            foreach (string raw in (ids ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (raw.Equals("all", StringComparison.OrdinalIgnoreCase)) picked.AddRange(all.Where(t => t.Risk != CleanRisk.Permanent));
                else if (byId.TryGetValue(raw, out var t)) picked.Add(t);
                else unknown.Add(raw);
            }
            return picked.Distinct().OrderBy(all.IndexOf).ToList();
        }

        private static CleanTarget Browser(string id, string name, string process, string app, string[] roots) => new()
        {
            Id = id, Name = name, Category = "Browsers",
            Description = $"{app}'s web caches for every profile. Cookies, passwords, history and sign-ins aren't touched. Skipped while {app} is running.",
            Roots = roots, BlockingProcesses = [process], BlockingAppName = app,
        };

        // Chromium keeps caches per profile: User Data\Default\Cache, User Data\Profile 1\Cache…
        private static string[] ChromiumCaches(string userData) =>
            Subdirs(userData)
                .Where(p => Path.GetFileName(p) is var n && (n == "Default" || n.StartsWith("Profile ", StringComparison.Ordinal)))
                .SelectMany(p => new[] { "Cache", "Code Cache", "GPUCache" }.Select(s => Path.Combine(p, s)))
                .ToArray();

        private static string[] FirefoxCaches(string profiles) =>
            Subdirs(profiles).Select(p => Path.Combine(p, "cache2")).ToArray();

        private static IEnumerable<string> Subdirs(string dir)
        {
            try { return Directory.Exists(dir) ? Directory.GetDirectories(dir).Where(SafePath.IsRealDirectory).ToArray() : []; }
            catch (Exception ex) { CleanLog.Write("CATALOG", ex); return []; }
        }
    }
}
