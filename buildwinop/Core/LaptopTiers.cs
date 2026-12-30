using System.Collections.Generic;

namespace Win11Optimizer
{
    // 1 = Light: invisible or near-invisible changes, nothing you'd notice day to day
    // 2 = Balanced: the everyday battery set (what the old single Laptop preset did, plus the new tweaks)
    // 3 = Max battery: noticeable trade-offs — dimmer screen, no background Store apps, no boost clocks…
    public static class laptopTiers
    {
        private static readonly Dictionary<string, int> map = new()
        {
            // Light
            ["Lap_WakeTimers"] = 1, ["Lap_UsbSuspend"] = 1, ["Lap_EnergySaver"] = 1, ["Lap_AdaptiveBright"] = 1,
            ["Lap_VideoBattery"] = 1, ["Lap_CritHibernate"] = 1, ["Lap_LowBattery"] = 1, ["Lap_LidClose"] = 1,
            ["Lap_Slideshow"] = 1, ["Lap_UnattendedSleep"] = 1, ["Lap_MaintenanceWake"] = 1, ["Lap_SearchHighlights"] = 1,
            ["Lap_PcieAspm"] = 1,

            // Balanced
            ["Lap_CpuEfficiency"] = 2, ["Lap_ScreenSleep"] = 2, ["Lap_WifiPowerSave"] = 2, ["Lap_StandbyNetwork"] = 2,
            ["Lap_HibernateAfter"] = 2, ["Lap_DimTimeout"] = 2, ["Lap_LockScreenOff"] = 2, ["Lap_IndexOnBattery"] = 2,
            ["Lap_EdgeBackground"] = 2, ["Lap_VoiceActivation"] = 2, ["Lap_CrossDevice"] = 2, ["Lap_SettingsSync"] = 2,
            ["Lap_NicPower"] = 2, ["Lap_DiskIdle"] = 2, ["Lap_GraphicsSlider"] = 2, ["Lap_GpuPowerSaving"] = 2,
            ["Lap_NoTurbo"] = 2, ["Lap_Transparency"] = 2,

            // Max battery
            ["Lap_MinProcState"] = 3, ["Lap_BatteryBrightness"] = 3, ["Lap_BackgroundApps"] = 3,
        };

        // 0 for anything that isn't a tiered Laptop tweak
        public static int of(string key) => key != null && map.TryGetValue(key, out int t) ? t : 0;
    }
}
