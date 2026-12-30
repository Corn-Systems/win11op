using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Serialization;

namespace Win11Optimizer
{
    public static class changeLog
    {
        public class runEntry
        {
            [JsonPropertyName("Timestamp")]
            public string       timestamp    { get; set; } = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            [JsonPropertyName("WindowsVer")]
            public string       windowsVer   { get; set; } = winVersion.displayName;
            [JsonPropertyName("Categories")]
            public string       categories   { get; set; } = "";
            [JsonPropertyName("Passed")]
            public int          passed       { get; set; }
            [JsonPropertyName("Failed")]
            public int          failed       { get; set; }
            [JsonPropertyName("RestorePoint")]
            public bool         restorePoint { get; set; }
            [JsonPropertyName("Details")]
            public List<string> details      { get; set; } = new();
        }

        private static List<runEntry> _entries = new();
        public static IReadOnlyList<runEntry> entries => _entries.AsReadOnly();

        public static void load() =>
            _entries = appPaths.loadJson<List<runEntry>>(appPaths.changeLogFile, "CHANGELOG") ?? _entries;

        public static void addEntry(runEntry entry)
        {
            _entries.Insert(0, entry);
            appPaths.saveJson(appPaths.changeLogFile, _entries, "CHANGELOG");
        }

        public static void clear()
        {
            _entries.Clear();
            try { if (File.Exists(appPaths.changeLogFile)) File.Delete(appPaths.changeLogFile); }
            catch (Exception ex) { sessionLog.write("CHANGELOG CLEAR", ex); }
        }
    }
}
