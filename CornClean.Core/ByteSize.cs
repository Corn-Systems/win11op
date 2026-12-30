using System;

namespace CornSystems.CornClean
{
    public static class byteSize
    {
        public static string format(long bytes)
        {
            double b = Math.Max(0, bytes);
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            int i = 0;
            while (b >= 1024 && i < units.Length - 1) { b /= 1024; i++; }
            return $"{b:0.#} {units[i]}";
        }

        // "7 days", "1 day", "today"
        public static string days(DateTime utc)
        {
            int d = (int)Math.Ceiling((utc - DateTime.UtcNow).TotalDays);
            return d <= 0 ? "today" : d == 1 ? "1 day" : $"{d} days";
        }
    }
}
