using System.Reflection;

namespace Win11Optimizer
{
    // Read from the assembly, so <Version> in the .csproj is the only thing to bump (the
    // .iss reads it from the published exe). The SDK may append "+<commit>" — strip it.
    public static class appInfo
    {
        public static readonly string version =
            typeof(appInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
                ?.InformationalVersion.Split('+')[0] ?? "0.0.0";

        private const string repo = "Corn-Systems/win11op";
        public const string repoUrl        = "https://github.com/" + repo;
        public const string releasesApiUrl = "https://api.github.com/repos/" + repo + "/releases/latest";
    }
}
