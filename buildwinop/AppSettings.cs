using System.Text.Json.Serialization;

namespace Win11Optimizer
{
    // The user's own choices, saved in Data\settings.json. Anything that goes online or talks to
    // another app is off until the user turns it on, in the start-up dialog or in ⚙ Settings.
    public static class appSettings
    {
        public class values
        {
            [JsonPropertyName("CheckForUpdates")]
            public bool checkForUpdates { get; set; }
            [JsonPropertyName("DiscordRichPresence")]
            public bool discordRichPresence { get; set; }
            // The privacyPolicy.version the user last saw and continued past; 0 = never asked
            [JsonPropertyName("PrivacyPolicyVersion")]
            public int  privacyPolicyVersion { get; set; }
        }

        public static values current { get; private set; } = new();

        // First launch, or the policy changed since the user last saw it
        public static bool needsWelcome => current.privacyPolicyVersion < privacyPolicy.version;

        public static void load() => current = appPaths.loadJson<values>(appPaths.settingsFile, "SETTINGS") ?? new();
        public static void save() => appPaths.saveJson(appPaths.settingsFile, current, "SETTINGS");
    }
}
