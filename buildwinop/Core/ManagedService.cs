
namespace Win11Optimizer
{
    public enum serviceStartType { boot = 0, system = 1, automatic = 2, manual = 3, disabled = 4, unknown = -1 }

    public class managedService
    {
        public string key         { get; set; } = "";   // service name (sc name)
        public string displayName { get; set; } = "";
        public string description { get; set; } = "";
        public bool   caution     { get; set; }         // disabling breaks a real feature some people use

        // Live state (filled by scan)
        public bool             exists    { get; set; }
        public bool             isRunning { get; set; }
        public serviceStartType startType { get; set; } = serviceStartType.unknown;

        public bool   isDisabled     => startType == serviceStartType.disabled;
        public string startTypeLabel => startType.ToString();
    }
}
