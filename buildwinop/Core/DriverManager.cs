using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Win11Optimizer
{
    public static class driverManager
    {
        private static string driverStore =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"System32\DriverStore\FileRepository");

        public static List<driverPackage> loadAll()
        {
            var pkgs  = parse(capture(() => proc.run("pnputil.exe", "/enum-drivers")));
            var inUse = inUseInfNames();
            foreach (var p in pkgs)
            {
                // If the in-use lookup failed, lock everything — an empty set used to mark
                // every package (including live device drivers) as safe to remove.
                p.inUse     = inUse == null || inUse.Contains(p.publishedName);
                p.sizeBytes = folderSize(p);
            }
            return pkgs.OrderByDescending(p => p.sizeBytes).ToList();
        }

        // pnputil /enum-drivers prints blocks like:
        //   Published Name:     oem12.inf
        //   Original Name:      nvhda.inf
        //   Provider Name:      NVIDIA
        //   Class Name:         MEDIA
        //   Class GUID:         {...}
        //   Driver Version:     10/02/2025 32.0.15.7652
        //   Signer Name:        ...
        private static List<driverPackage> parse(string output) =>
            Regex.Split(output, @"(?=Published Name\s*:)")
                .Select(block => (block, pub: fieldValue(block, "Published Name")))
                .Where(x => x.pub.Length > 0)
                .Select(x =>
                {
                    string ver = fieldValue(x.block, "Driver Version");
                    var parts  = ver.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                    // Always MM/dd/yyyy, whatever the PC's date format. Reading it as dd/MM swapped or lost dates
                    // (and with them the version, so the package size showed as 0 B).
                    DateTime? date = parts.Length == 2 && DateTime.TryParseExact(parts[0], "MM/dd/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
                    return new driverPackage
                    {
                        publishedName = x.pub,
                        originalName  = fieldValue(x.block, "Original Name"),
                        providerName  = orUnknown(fieldValue(x.block, "Provider Name")),
                        className     = orUnknown(fieldValue(x.block, "Class Name")),
                        version       = orUnknown(date == null ? ver : parts[1]),
                        driverDate    = date
                    };
                }).ToList();

        private static string fieldValue(string block, string label)
        {
            var m = Regex.Match(block, Regex.Escape(label) + @"\s*:\s*(.+)");
            return m.Success ? m.Groups[1].Value.Trim() : "";
        }

        private static string orUnknown(string s) => string.IsNullOrWhiteSpace(s) ? "Unknown" : s;

        // Drivers actually bound to a device right now, so a currently-in-use package never
        // gets flagged as removable. Null when the lookup fails or comes back empty.
        private static HashSet<string> inUseInfNames()
        {
            var set = capture(() => proc.powerShell("Get-CimInstance Win32_PnPSignedDriver | Select-Object -ExpandProperty InfName"))
                .Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (set.Count > 0) return set;
            sessionLog.write("DRIVER: in-use driver lookup returned nothing — treating every package as in use");
            return null;
        }

        // FileRepository folders look like "nvhda.inf_amd64_8f3a2c1...". Several versions of one
        // driver share the INF name, so taking the first match gave every old version the size of
        // one arbitrary folder (and inflated "unused" totals). Match on the INF's DriverVer instead.
        private static long folderSize(driverPackage pkg)
        {
            if (string.IsNullOrWhiteSpace(pkg.originalName) || !Directory.Exists(driverStore)) return 0;
            try
            {
                string infName = Path.GetFileName(pkg.originalName);
                var candidates = Directory.GetDirectories(driverStore, Path.GetFileNameWithoutExtension(infName) + ".inf_*");
                if (candidates.Length == 0) return 0;
                string match = candidates.Length == 1 ? candidates[0]
                    : candidates.FirstOrDefault(d => infVersion(Path.Combine(d, infName)) is string v && v.Equals(pkg.version, StringComparison.OrdinalIgnoreCase));
                return match == null ? 0 : CornSystems.CornClean.scanner.directorySize(match);   // ambiguous → unknown, not a guess
            }
            catch (Exception ex) { sessionLog.write("DRIVER SIZE", ex); return 0; }
        }

        // "DriverVer = 10/02/2025,32.0.15.7652" → "32.0.15.7652"
        private static readonly Regex driverVerRx = new(@"^\s*DriverVer\s*=\s*[^,]*,\s*([0-9.]+)", RegexOptions.IgnoreCase | RegexOptions.Multiline);
        private static string infVersion(string infPath)
        {
            try
            {
                if (!File.Exists(infPath)) return null;
                using var reader = new StreamReader(infPath, detectEncodingFromByteOrderMarks: true);
                var m = driverVerRx.Match(reader.ReadToEnd());
                return m.Success ? m.Groups[1].Value : null;
            }
            catch (Exception ex) { sessionLog.write("DRIVER INF", ex); return null; }
        }

        private const int rebootRequired = 3010;   // ERROR_SUCCESS_REBOOT_REQUIRED

        public static bool delete(driverPackage pkg, out string error)
        {
            try
            {
                // No /force: pnputil then refuses a package a device is still using — a safety net
                // behind the in-use lock in case the WMI lookup missed a binding.
                if (!Regex.IsMatch(pkg.publishedName, @"^oem\d+\.inf$", RegexOptions.IgnoreCase))
                {
                    error = "Not a third-party (oem*.inf) package";
                    return false;
                }
                var (code, stdOut, stdErr) = proc.run("pnputil.exe", $"/delete-driver {pkg.publishedName} /uninstall");
                bool ok = code is 0 or rebootRequired;   // 3010: removed, Windows finishes at the next restart
                error = ok ? null : (string.IsNullOrWhiteSpace(stdErr) ? stdOut : stdErr).Trim();
                return ok;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        private static string capture(Func<(int code, string output, string error)> run)
        {
            try { return run().output ?? ""; }
            catch (Exception ex) { sessionLog.write("DRIVER", ex); return ""; }
        }
    }
}
