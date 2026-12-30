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
    public static class cleanCatalog
    {
        private static string winDir => Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        private static string local  => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        private static string common => Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        private static string systemRoot => Path.GetPathRoot(winDir) is { Length: > 0 } r ? r : @"C:\";

        // Built fresh each time, because the roots depend on the current user and on which browser
        // profiles exist right now.
        public static List<cleanTarget> build() =>
        [
            new()
            {
                id = "temp", name = "Temp Files", category = "System",
                description = "Your TEMP folder and Windows\\Temp. Files from the last 24 hours and files in use are left alone.",
                roots = [Path.GetTempPath(), Path.Combine(winDir, "Temp")],
                minAge = TimeSpan.FromHours(24), defaultOn = true,
            },
            new()
            {
                id = "wucache", name = "Windows Update Cache", category = "Windows Update",
                description = "Downloaded update files in SoftwareDistribution\\Download. Windows Update is paused while it runs and re-downloads anything it still needs.",
                roots = [Path.Combine(winDir, @"SoftwareDistribution\Download")],
                stopServices = ["wuauserv", "bits"], needsAdmin = true, defaultOn = true,
            },
            new()
            {
                id = "docache", name = "Delivery Optimization Cache", category = "Windows Update",
                description = "Update files Windows keeps to share with other PCs. Delivery Optimization is paused while it runs.",
                roots =
                [
                    Path.Combine(winDir, @"ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache"),
                    Path.Combine(winDir, @"SoftwareDistribution\DeliveryOptimization"),
                ],
                stopServices = ["dosvc"], needsAdmin = true, defaultOn = true,
            },
            new()
            {
                id = "thumbs", name = "Thumbnail Cache", category = "System",
                description = "Explorer's thumbnail databases. They rebuild as you browse; the ones Explorer has open are skipped.",
                roots = [Path.Combine(local, @"Microsoft\Windows\Explorer")], filePattern = "thumbcache_*.db",
                defaultOn = true,
            },
            new()
            {
                id = "wer", name = "Error Reports & Crash Dumps", category = "System",
                description = "Windows Error Reporting files, app crash dumps and minidumps. Only worth keeping if you're troubleshooting a crash.",
                roots =
                [
                    Path.Combine(common, @"Microsoft\Windows\WER\ReportArchive"),
                    Path.Combine(common, @"Microsoft\Windows\WER\ReportQueue"),
                    Path.Combine(local, "CrashDumps"),
                    Path.Combine(winDir, "Minidump"),
                ],
                risk = cleanRisk.moderate, needsAdmin = true, defaultOn = true,
            },
            new()
            {
                id = "shaders", name = "DirectX Shader Cache", category = "Graphics",
                description = "Compiled GPU shaders (Windows, NVIDIA and AMD caches). Games rebuild them, so the first launch afterwards can stutter briefly.",
                roots =
                [
                    Path.Combine(local, "D3DSCache"),
                    Path.Combine(local, @"NVIDIA\DXCache"),
                    Path.Combine(local, @"NVIDIA\GLCache"),
                    Path.Combine(local, @"AMD\DxCache"),
                    Path.Combine(local, @"AMD\GLCache"),
                ],
                defaultOn = true,
            },
            browser("chrome", "Chrome Cache", "chrome", "Chrome", chromiumCaches(Path.Combine(local, @"Google\Chrome\User Data"))),
            browser("edge", "Edge Cache", "msedge", "Edge", chromiumCaches(Path.Combine(local, @"Microsoft\Edge\User Data"))),
            browser("firefox", "Firefox Cache", "firefox", "Firefox", firefoxCaches(Path.Combine(local, @"Mozilla\Firefox\Profiles"))),
            new()
            {
                id = "recyclebin", name = "Recycle Bin", category = "Permanent", kind = cleanKind.recycleBin,
                description = "Empties the Recycle Bin on every drive. This can't be undone.",
                restorable = false, risk = cleanRisk.permanent,
            },
            new()
            {
                id = "winsxs", name = "Component Store Cleanup (DISM)", category = "Permanent", kind = cleanKind.componentStore,
                description = "Runs DISM /StartComponentCleanup to remove superseded update files from WinSxS. Takes several minutes and can't be undone. Never uses /ResetBase, so installed updates can still be uninstalled.",
                restorable = false, risk = cleanRisk.permanent, needsAdmin = true,
            },
            new()
            {
                id = "windowsold", name = "Windows.old", category = "Permanent", kind = cleanKind.windowsOld,
                description = "The previous Windows installation left by an upgrade. Removing it means you can no longer roll back.",
                roots = [Path.Combine(systemRoot, "Windows.old")],
                restorable = false, risk = cleanRisk.permanent, needsAdmin = true,
            },
        ];

        public static List<cleanTarget> defaults(IEnumerable<cleanTarget> catalog) => catalog.Where(t => t.defaultOn).ToList();

        // Resolves "temp,wucache" to targets. "all" means every non-permanent target; permanent
        // ones only run when named. Unknown ids come back in `unknown`.
        public static List<cleanTarget> resolve(IEnumerable<cleanTarget> catalog, string ids, out List<string> unknown)
        {
            var all  = catalog.ToList();
            var byId = all.ToDictionary(t => t.id, StringComparer.OrdinalIgnoreCase);
            var picked = new List<cleanTarget>();
            unknown = new List<string>();
            foreach (string raw in (ids ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (raw.Equals("all", StringComparison.OrdinalIgnoreCase)) picked.AddRange(all.Where(t => t.risk != cleanRisk.permanent));
                else if (byId.TryGetValue(raw, out var t)) picked.Add(t);
                else unknown.Add(raw);
            }
            return picked.Distinct().OrderBy(all.IndexOf).ToList();
        }

        private static cleanTarget browser(string id, string name, string process, string app, string[] roots) => new()
        {
            id = id, name = name, category = "Browsers",
            description = $"{app}'s web caches for every profile. Cookies, passwords, history and sign-ins aren't touched. Skipped while {app} is running.",
            roots = roots, blockingProcesses = [process], blockingAppName = app,
        };

        // Chromium keeps caches per profile: User Data\Default\Cache, User Data\Profile 1\Cache…
        private static string[] chromiumCaches(string userData) =>
            subdirs(userData)
                .Where(p => Path.GetFileName(p) is var n && (n == "Default" || n.StartsWith("Profile ", StringComparison.Ordinal)))
                .SelectMany(p => new[] { "Cache", "Code Cache", "GPUCache" }.Select(s => Path.Combine(p, s)))
                .ToArray();

        private static string[] firefoxCaches(string profiles) =>
            subdirs(profiles).Select(p => Path.Combine(p, "cache2")).ToArray();

        private static IEnumerable<string> subdirs(string dir)
        {
            try { return Directory.Exists(dir) ? Directory.GetDirectories(dir).Where(safePath.isRealDirectory).ToArray() : []; }
            catch (Exception ex) { cleanLog.write("CATALOG", ex); return []; }
        }
    }
}
