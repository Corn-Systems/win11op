using System;

namespace Win11Optimizer
{
    public class driverPackage
    {
        public string    publishedName { get; set; } = "";   // oem12.inf
        public string    originalName  { get; set; } = "";   // nvhda.inf
        public string    providerName  { get; set; } = "";
        public string    className     { get; set; } = "";
        public string    version       { get; set; } = "";
        public DateTime? driverDate    { get; set; }
        public bool      inUse         { get; set; }
        public long      sizeBytes     { get; set; }

        public string sizeLabel => sizeFormat.bytes(sizeBytes);
        public string dateLabel => driverDate?.ToString("yyyy-MM-dd") ?? "Unknown";
    }
}
