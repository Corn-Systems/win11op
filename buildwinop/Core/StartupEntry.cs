using System.Drawing;
using System.Linq;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    public enum startupSource { registryCurrentUser, registryLocalMachine, startupFolder }

    public class startupEntry
    {
        private static readonly string[] highImpact   = { "onedrive", "teams", "discord", "steam", "spotify", "zoom", "slack", "skype" };
        private static readonly string[] mediumImpact = { "update", "helper", "agent", "daemon", "launcher", "tray" };

        public string        name          { get; set; } = "";
        public string        command       { get; set; } = "";
        public string        publisher     { get; set; } = "";
        public bool          isEnabled     { get; set; }
        public startupSource source        { get; set; }
        public string        registryValue { get; set; }   // registry: the value name inside the Run key
        public string        filePath      { get; set; }   // folder: full path to the .lnk / .bat

        // Where the entry lives and where Windows keeps its enabled/disabled flag. Run32 / WOW6432Node
        // holds 32-bit apps' machine-wide entries; startup-folder items are flagged under StartupFolder.
        internal bool   machineWide    { get; set; }
        internal string runSubKey      { get; set; }
        internal string approvedSubKey { get; set; }
        internal string approvedValue  { get; set; }
        internal bool   is32Bit        { get; set; }

        public string sourceLabel => source switch
        {
            startupSource.registryCurrentUser  => "Registry (User)",
            startupSource.registryLocalMachine => is32Bit ? "Registry (System, 32-bit)" : "Registry (System)",
            _                                  => machineWide ? "Startup Folder (All Users)" : "Startup Folder"
        };

        public string impactLabel
        {
            get
            {
                string cmd = command.ToLowerInvariant();
                return highImpact.Any(cmd.Contains) ? "High" : mediumImpact.Any(cmd.Contains) ? "Medium" : "Low";
            }
        }

        public Color impactColor => impactLabel switch
        {
            "High"   => theme.danger,
            "Medium" => theme.warning,
            _        => theme.success
        };
    }
}
