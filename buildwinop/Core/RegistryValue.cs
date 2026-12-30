using Microsoft.Win32;

namespace Win11Optimizer
{
    // One registry value a tweak writes
    public sealed record registryValue(string path, string name, object value, RegistryValueKind kind, string label, bool detect);
}
