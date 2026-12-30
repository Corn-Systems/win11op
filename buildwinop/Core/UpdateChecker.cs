using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace Win11Optimizer
{
    // Asks GitHub Releases for the newest version: at launch when the user allowed it, or from
    // Check Now in ⚙ Settings. Never throws, never downloads — the caller decides what to show.
    public enum updateStatus { upToDate, available, failed }

    public static class updateChecker
    {
        // version is the newer one (e.g. "1.7.0") when status is available, otherwise null
        public static async Task<(updateStatus status, string version)> checkAsync()
        {
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
                // GitHub's API rejects requests without a User-Agent
                http.DefaultRequestHeaders.UserAgent.ParseAdd($"Win11Optimizer/{appInfo.version}");
                using var doc = JsonDocument.Parse(await http.GetStringAsync(appInfo.releasesApiUrl).ConfigureAwait(false));
                string tag = (doc.RootElement.GetProperty("tag_name").GetString() ?? "").TrimStart('v', 'V');
                if (!Version.TryParse(tag, out var remote) || !Version.TryParse(appInfo.version, out var local))
                {
                    sessionLog.write($"UPDATE CHECK: can't compare release '{tag}' with v{appInfo.version}");
                    return (updateStatus.failed, null);
                }
                return remote > local ? (updateStatus.available, tag) : (updateStatus.upToDate, null);
            }
            catch (Exception ex) { sessionLog.write("UPDATE CHECK", ex); return (updateStatus.failed, null); }   // offline, rate-limited, blocked by our own hosts tweak…
        }
    }
}
