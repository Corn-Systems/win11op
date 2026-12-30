using System;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Win11Optimizer
{
    // The one hidden-process helper every shell-out goes through. Both pipes are drained
    // concurrently — reading them one after the other (or leaving one unread) deadlocks as
    // soon as a chatty child such as DISM fills the unread pipe's buffer.
    public static class proc
    {
        // A child that never exits (a stuck DISM, a PowerShell cmdlet waiting on a hung service)
        // used to freeze the whole run forever. Every shell-out now has a ceiling.
        public const int defaultTimeoutMs = 15 * 60 * 1000;   // 15 min — optional-feature removal can take several
        public const int longTimeoutMs    = 60 * 60 * 1000;   // 60 min — DISM component cleanup, Windows.old
        public const int timedOutCode     = -2;

        public static (int code, string output, string error) run(string file, string args, Encoding encoding = null, int timeoutMs = defaultTimeoutMs)
        {
            var psi = new ProcessStartInfo(file, args)
            {
                CreateNoWindow = true, UseShellExecute = false,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            if (encoding != null) psi.StandardOutputEncoding = psi.StandardErrorEncoding = encoding;
            using var p = Process.Start(psi) ?? throw new InvalidOperationException("Process.Start returned null (shell declined to launch).");
            var o = p.StandardOutput.ReadToEndAsync();
            var e = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(timeoutMs))
            {
                try { p.Kill(entireProcessTree: true); }
                catch (Exception ex) { sessionLog.write("PROC KILL " + file, ex); }
                p.WaitForExit(5000);
                sessionLog.write($"PROC: {file} timed out after {timeoutMs / 60000} min and was stopped");
                string partial = o.IsCompleted ? o.Result : "";
                return (timedOutCode, partial, $"Timed out after {timeoutMs / 60000} min — the process was stopped");
            }
            p.WaitForExit();   // flushes the async output readers
            return (p.ExitCode, o.Result, e.Result);
        }

        public static (int code, string output, string error) cmd(string command, int timeoutMs = defaultTimeoutMs) =>
            run("cmd.exe", "/c " + command, null, timeoutMs);

        // -EncodedCommand (Base64 UTF-16LE) instead of -Command "<script>": a script containing a
        // double quote can't break out of the command line, and output is forced to UTF-8 so
        // adapter / profile names with non-ASCII characters (localized Windows) survive the round
        // trip back into Set-NetAdapter* / Set-DnsClient* calls instead of turning into '?'.
        public static (int code, string output, string error) powerShell(string script, int timeoutMs = defaultTimeoutMs)
        {
            string full = "[Console]::OutputEncoding = [System.Text.Encoding]::UTF8; $ProgressPreference = 'SilentlyContinue'; " + script;
            string b64  = Convert.ToBase64String(Encoding.Unicode.GetBytes(full));
            var (code, output, error) = run("powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + b64, new UTF8Encoding(false), timeoutMs);
            return (code, output, clixmlToText(error));
        }

        // With a redirected stderr PowerShell may serialise its error stream as CLIXML
        // ("#< CLIXML <Objs …><S S="Error">…</S>"). Turn that back into the plain message.
        private static string clixmlToText(string err)
        {
            if (string.IsNullOrEmpty(err) || !err.TrimStart().StartsWith("#< CLIXML", StringComparison.Ordinal)) return err;
            var text = string.Concat(Regex.Matches(err, "<S S=\"Error\">(.*?)</S>", RegexOptions.Singleline).Select(m => m.Groups[1].Value));
            text = Regex.Replace(text, "_x([0-9A-Fa-f]{4})_", m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
            return WebUtility.HtmlDecode(text).Trim();
        }

        // Opens a URL or file with its default handler.
        public static void open(string target)
        {
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose(); }
            catch (Exception ex) { sessionLog.write("OPEN " + target, ex); }
        }
    }
}
