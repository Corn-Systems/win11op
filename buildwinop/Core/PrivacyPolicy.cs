namespace Win11Optimizer
{
    // The Corn Systems privacy policy, the same one for every app. When the wording changes, update
    // effectiveDate and raise `version` by one: everyone who already accepted an older version
    // is shown the start-up window again. policyBox draws it: "# " is a heading, "• Name:" is bold, "[words](url)" is a link.
    internal static class privacyPolicy
    {
        public const int version = 3;

        public const string effectiveDate = "12/30/2026";

        public const string text =
            "# Corn Systems privacy policy\n" +
            "Corn Systems apps don't collect, send or sell any personal data. This policy covers every desktop app and tool published by " +
            "Corn Systems, including Win11 Optimizer, CornDownloader, CornTools, CornWatch, CornClean and CornClicker, and any app that links to this page.\n\n" +
            "Effective date: " + effectiveDate + "\n\n" +

            "# What we collect\n" +
            "Nothing. Corn Systems apps have no analytics, no tracking, no ads and no accounts. We run no server and no database, and we keep " +
            "no logs of how you use our apps. Nothing you do in an app is sent to Corn Systems.\n\n" +

            "# Data stored on your device\n" +
            "Some apps save files on your own computer so they work the way you set them up. These files never leave your device and " +
            "Corn Systems can't see them.\n" +
            "• Settings and presets: your choices, window size and saved presets.\n" +
            "• History: some apps, like CornWatch, keep recent readings so they can show trends.\n" +
            "• Diagnostic logs: some apps write error logs to help you troubleshoot. Older logs are deleted automatically after 14 days.\n" +
            "These files live in the app's folder or under the CornSystems folder in your Windows AppData. You can delete them at any time.\n\n" +

            "# Discord status\n" +
            "Discord status is optional and off by default. If you turn it on, the app tells the Discord app on your computer which " +
            "Corn Systems tool you're using, a short general status, when you started and, in some apps, a link to the Corn Systems website. Discord may show this to others on your profile and " +
            "handles it under its own [privacy policy](https://discord.com/privacy). Corn Systems doesn't receive or store it. " +
            "Turn it off any time in Settings.\n\n" +

            "# Other services the apps connect to\n" +
            "A few features reach outside services directly from your computer. Those services see standard connection details, such as your " +
            "IP address, and handle them under their own privacy policies. Corn Systems doesn't receive any of it.\n" +
            "• GitHub: update checks contact GitHub, which can see your IP address. App downloads and updates also come from GitHub.\n" +
            "• Software publishers and winget: when you install apps with CornDownloader or CornTools, they download from the publisher's own " +
            "site or through Microsoft's winget.\n" +
            "• Modrinth: Corn Systems modpacks are downloaded through Modrinth.\n" +
            "• Your web browser: links and online search buttons open in your browser and go to the site they name.\n" +
            "Settings you apply in Win11 Optimizer change how Windows itself behaves. Some, like a DNS option, change which services " +
            "Windows connects to.\n\n" +

            "# Children\n" +
            "Corn Systems apps don't collect personal data from anyone, including children under 13.\n\n" +

            "# Changes to this policy\n" +
            "If this policy changes, we'll update this page and the effective date at the top.\n\n" +

            "# Contact\n" +
            "Questions about this policy? Email cornsystemsdev@gmail.com";
    }
}
