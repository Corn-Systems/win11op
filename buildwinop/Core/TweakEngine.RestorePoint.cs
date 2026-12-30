using System;
using System.Globalization;
using System.Linq;

namespace Win11Optimizer
{
    // System Restore
    public static partial class tweakEngine
    {
        public enum restorePointStatus { created, recentExists, failed }
        public sealed record restorePointResult(restorePointStatus status, string detail)
        {
            public bool ok => status != restorePointStatus.failed;
        }

        // Creates a restore point, then reads back the newest one. Windows silently skips a new point
        // when one is less than 24 h old (Checkpoint-Computer only warns), and does nothing at all
        // when System Protection is off for the system drive — which is common on new installs.
        // Reading the newest point's age tells those apart instead of guessing from error text,
        // which is translated on non-English Windows.
        public static restorePointResult createRestorePoint(string description)
        {
            try
            {
                string desc = description.Replace("'", "");
                var (_, outp, err) = proc.powerShell(
                    "$w = $null; " +
                    $"try {{ Checkpoint-Computer -Description '{desc}' -RestorePointType MODIFY_SETTINGS -ErrorAction Stop -WarningVariable w -WarningAction SilentlyContinue }} " +
                    "catch { 'ERR=' + $_.Exception.Message }; " +
                    "if ($w) { 'WARN=' + (($w | ForEach-Object { $_.Message }) -join ' ') }; " +
                    "$rp = Get-ComputerRestorePoint -ErrorAction SilentlyContinue | Sort-Object SequenceNumber | Select-Object -Last 1; " +
                    "if ($rp) { 'AGE=' + [int]((Get-Date) - $rp.ConvertToDateTime($rp.CreationTime)).TotalMinutes }");

                var lines = (outp ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                string field(string k) => lines.FirstOrDefault(l => l.StartsWith(k + "=", StringComparison.Ordinal))?[(k.Length + 1)..];
                string error = field("ERR") ?? (string.IsNullOrWhiteSpace(err) ? null : err.Trim().Split('\n')[0]);
                int? age = int.TryParse(field("AGE"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int a) ? a : null;

                if (age is <= 5) return new(restorePointStatus.created, "Restore point created.");
                if (error == null && age is < 24 * 60)
                    return new(restorePointStatus.recentExists,
                        $"Windows makes one restore point per 24 hours, so it kept the one from {(age < 60 ? $"{age} min" : $"{age / 60} h")} ago.");
                return new(restorePointStatus.failed,
                    error ?? field("WARN") ?? "No restore point was made. System Protection is probably turned off for the system drive.");
            }
            catch (Exception ex) { sessionLog.write("RESTORE POINT", ex); return new(restorePointStatus.failed, ex.Message); }
        }

        // Turns System Protection on for the system drive, so a restore point can be made
        public static bool enableSystemProtection(out string error)
        {
            error = null;
            try
            {
                var (code, _, err) = proc.powerShell("Enable-ComputerRestore -Drive \"$env:SystemDrive\\\" -ErrorAction Stop");
                if (code == 0) return true;
                error = string.IsNullOrWhiteSpace(err) ? $"exit code {code}" : err.Trim().Split('\n')[0];
                return false;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }
    }
}
