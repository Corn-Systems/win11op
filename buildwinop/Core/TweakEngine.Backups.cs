using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Win11Optimizer
{
    // What each tweak changed, and putting it back
    public static partial class tweakEngine
    {
        // Every backup belongs to the tweak that made it, so a single tweak can be undone on its own.
        // Backups written before 1.6.0 have no TweakKey: they belong to their whole category
        // ("legacy:<Category>") and undo together, the way they always did.
        //
        // Two tweaks can change the same value (the Laptop and Gaming power tweaks share settings,
        // ContentDeliveryManager values are shared by Privacy and Responsiveness). The second tweak
        // copies the TRUE original from the first one's backup instead of reading the already-tweaked
        // value, and Undo only puts a value back once no other applied tweak still relies on it.
        // That's what used to go wrong with the two Win32PrioritySeparation tiles: whichever ran
        // second backed up 38 as the "original", and undoing in the wrong order left 38 behind.
        public class backupEntry
        {
            [JsonPropertyName("Category")]
            public string category  { get; set; }
            [JsonPropertyName("TweakKey")]
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string tweakKey  { get; set; }
            [JsonPropertyName("KeyPath")]
            public string keyPath   { get; set; }
            [JsonPropertyName("ValueName")]
            public string valueName { get; set; }
            [JsonPropertyName("ValueData")]
            public string valueData { get; set; }
            [JsonPropertyName("ValueKind")]
            public string valueKind { get; set; }
            [JsonPropertyName("Existed")]
            public bool   existed   { get; set; }
        }

        private const string powerCfgKind = "PowerCfg";
        // Backups that aren't registry values. keyPath = <PREFIX>\<target>, valueName = what was changed, valueData = the original.
        private const string markerKind = "Marker", dnsKind = "Dns", firewallKind = "Firewall";
        private const string schemeKind = "PowerScheme", fwRulesKind = "FirewallRules";
        // One per tweak a run applied (keyPath = APPLIED\<key>). Undo uses these to run the
        // command-based reverts (services, tasks, bcdedit…) only for tweaks that really ran.
        private const string appliedKind = "Applied";
        private static readonly List<backupEntry> _backups = new();

        private static bool same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private static string legacyOwner(string category) => "legacy:" + category;
        private static string ownerOf(backupEntry b) => b.tweakKey ?? legacyOwner(b.category);

        // ── What can be undone ──
        public static bool canUndo(string tweakKey) => tweakKey != null && _backups.Exists(b => same(b.tweakKey, tweakKey));
        public static bool hasLegacyBackup(string category) => _backups.Exists(b => b.tweakKey == null && same(b.category, category));
        public static List<string> undoableTweaks() => _backups.Where(b => b.tweakKey != null).Select(b => b.tweakKey).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        public static List<string> legacyCategories() => _backups.Where(b => b.tweakKey == null).Select(b => b.category).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        private static (RegistryKey root, string sub) splitPath(string keyPath)
        {
            var parts = keyPath.Split('\\', 2);
            return (parts[0] switch
            {
                "HKEY_LOCAL_MACHINE" => Registry.LocalMachine,
                "HKEY_CURRENT_USER"  => Registry.CurrentUser,
                "HKEY_CLASSES_ROOT"  => Registry.ClassesRoot,
                "HKEY_USERS"         => Registry.Users,
                _                    => null
            }, parts[1]);
        }

        // Only the FIRST backup of a value per tweak is kept — re-applying a tweak must not
        // overwrite the original Windows value with our own tweaked value.
        private static bool alreadyBackedUp(string owner, string keyPath, string valueName) =>
            _backups.Exists(b => same(ownerOf(b), owner) && same(b.keyPath, keyPath) && same(b.valueName, valueName));

        // Kinds that record "this happened" rather than an original value — never shared between tweaks
        private static bool isMarker(backupEntry b) => b.valueKind is appliedKind or markerKind;

        // Another tweak's backup of the same value, which holds the true original
        private static backupEntry sharedOriginal(string keyPath, string valueName) =>
            _backups.FirstOrDefault(b => !isMarker(b) && same(b.keyPath, keyPath) && same(b.valueName, valueName));

        // Another applied tweak still relies on this value staying changed
        private static bool stillNeeded(backupEntry b) =>
            !isMarker(b) && _backups.Exists(o => !ReferenceEquals(o, b) && !isMarker(o) && !same(ownerOf(o), ownerOf(b))
                                                 && same(o.keyPath, b.keyPath) && same(o.valueName, b.valueName));

        private static bool backingUp => !_dryRun && _currentTweak != null;

        private static void addEntry(backupEntry shared, string kind, string keyPath, string valueName, string data, bool existed)
        {
            _backups.Add(new backupEntry
            {
                category  = _currentCategory, tweakKey = _currentTweak, keyPath = keyPath, valueName = valueName,
                valueKind = shared?.valueKind ?? kind,
                valueData = shared != null ? shared.valueData : data,
                existed   = shared?.existed ?? existed
            });
        }

        private static void backupRegistry(string keyPath, string valueName)
        {
            if (!backingUp || alreadyBackedUp(_currentTweak, keyPath, valueName)) return;
            if (sharedOriginal(keyPath, valueName) is { } shared) { addEntry(shared, null, keyPath, valueName, null, false); return; }

            // Unreadable or absent → recorded as "didn't exist", so Undo deletes the value
            string kind = nameof(RegistryValueKind.Unknown), data = "";
            bool existed = false;
            try
            {
                var (root, sub) = splitPath(keyPath);
                using var key = root?.OpenSubKey(sub);
                // DoNotExpand keeps REG_EXPAND_SZ values as written (e.g. %SystemRoot%)
                object cur = key?.GetValue(valueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (cur != null)
                {
                    kind = key.GetValueKind(valueName).ToString();
                    data = cur switch
                    {
                        byte[] b   => Convert.ToBase64String(b),
                        string[] l => string.Join("\n", l),
                        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),   // DWORD / QWORD
                        _          => cur.ToString()
                    };
                    existed = true;
                }
            }
            catch (Exception ex) { sessionLog.write("BACKUP READ", ex); }
            addEntry(null, kind, keyPath, valueName, data, existed);
        }

        // Non-registry backups (powercfg, DNS, firewall, adapter power, markers)
        private static void addBackup(string kind, string prefix, string target, string valueName, string original)
        {
            if (!backingUp) return;
            string keyPath = prefix + @"\" + target;
            if (alreadyBackedUp(_currentTweak, keyPath, valueName)) return;
            var shared = kind is appliedKind or markerKind ? null : sharedOriginal(keyPath, valueName);
            addEntry(shared, kind, keyPath, valueName, original, true);
        }

        // Remembers that a command-based tweak changed something, so Undo only reverts what it really did
        private static void recordMarker(string id) => addBackup(markerKind, "MARKER", id, id, "");

        private static void saveBackups()
        {
            if (!_dryRun) appPaths.saveJson(appPaths.tweaksBackupFile, _backups, "BACKUP");
        }

        public static void loadBackups()
        {
            var loaded = appPaths.loadJson<List<backupEntry>>(appPaths.tweaksBackupFile, "BACKUP");
            if (loaded == null) return;
            _backups.Clear();
            _backups.AddRange(loaded.Where(b => b?.keyPath != null && b.category != null));
        }

        private static bool _schemeRestored;   // set when an undo put the user's own power plan back

        // Restores every backup one owner (a tweak, or a pre-1.6 category) holds. Applied markers are
        // collected into appliedKeys so the caller can run the matching command-based reverts.
        private static List<tweakResult> restoreOwner(string owner, HashSet<string> appliedKeys)
        {
            var res = new List<tweakResult>();
            bool powerTouched = false;

            // A restore that ran but didn't take (adapter unplugged, access denied) keeps its backup, so
            // Undo can be tried again — it used to be dropped, and the original value with it. An entry
            // that can never work (it already carries an error) isn't worth keeping.
            void settle(backupEntry b, tweakResult r)
            {
                if (!r.success && r.error == null) r.error = "Windows didn't accept the change. The original is kept, so you can try Undo again.";
                else _backups.Remove(b);
                res.Add(r);
            }

            foreach (var b in _backups.Where(b => same(ownerOf(b), owner)).ToList())
            {
                try
                {
                    if (b.valueKind == appliedKind)
                    {
                        appliedKeys.Add(b.valueName);
                        _backups.Remove(b);
                        continue;
                    }
                    if (stillNeeded(b))
                    {
                        // The other tweak's backup carries the same original and puts it back when that one is undone
                        res.Add(new tweakResult { name = $"Kept {displayName(b.valueName)} — another applied tweak still uses it", success = true });
                        _backups.Remove(b);
                        continue;
                    }
                    if (b.valueKind == powerCfgKind)
                    {
                        // keyPath = POWERCFG\<scheme>\<subgroup>\<setting>, valueName = AC | DC
                        var p = b.keyPath.Split('\\');
                        bool valid = p.Length == 4 && p.Skip(1).All(isGuid) && int.TryParse(b.valueData, out _) && b.valueName is "AC" or "DC";
                        int code = valid
                            ? exec($"powercfg /{(b.valueName == "AC" ? "setacvalueindex" : "setdcvalueindex")} {p[1]} {p[2]} {p[3]} {b.valueData}")
                            : -1;
                        powerTouched = true;
                        settle(b, new tweakResult { name = $"Restored power setting {(p.Length > 3 ? p[3] : "?")} ({b.valueName})", success = code == 0, error = valid ? null : "Saved entry is invalid" });
                        continue;
                    }
                    else if (restoreSpecial(b) is { } special) { settle(b, special); continue; }
                    else if (b.valueKind == nicPowerKind)
                    {
                        string adapter = b.keyPath[(b.keyPath.IndexOf('\\') + 1)..].Replace("'", "''");
                        bool valid = nicProps.Any(n => n.prop == b.valueName) && b.valueData is "Enabled" or "Disabled";
                        int code = valid ? proc.powerShell($"Set-NetAdapterPowerManagement -Name '{adapter}' -{b.valueName} {b.valueData} -ErrorAction Stop").code : -1;
                        settle(b, new tweakResult { name = $"Restored {b.valueName} on {adapter}", success = code == 0, error = valid ? null : "Saved entry is invalid" });
                        continue;
                    }
                    else if (!b.existed)
                    {
                        var (root, sub) = splitPath(b.keyPath);
                        using var k = root?.OpenSubKey(sub, writable: true);
                        k?.DeleteValue(b.valueName, false);
                        res.Add(new tweakResult { name = $"Removed {displayName(b.valueName)}", success = true });
                    }
                    else
                    {
                        var kind = Enum.Parse<RegistryValueKind>(b.valueKind);
                        Registry.SetValue(b.keyPath, b.valueName, kind switch
                        {
                            RegistryValueKind.DWord       => int.Parse(b.valueData, CultureInfo.InvariantCulture),
                            RegistryValueKind.QWord       => long.Parse(b.valueData, CultureInfo.InvariantCulture),
                            RegistryValueKind.Binary      => Convert.FromBase64String(b.valueData),
                            RegistryValueKind.MultiString => b.valueData.Split('\n'),
                            _                             => (object)b.valueData
                        }, kind);
                        res.Add(new tweakResult { name = $"Restored {displayName(b.valueName)}", success = true });
                    }
                    _backups.Remove(b);
                }
                catch (Exception ex) { res.Add(new tweakResult { name = $"Restore {b.valueName}", error = ex.Message }); }
            }

            if (powerTouched) { exec("powercfg /setactive SCHEME_CURRENT"); invalidatePower(); }
            saveBackups();
            return res;
        }

        private static readonly string[] firewallProfiles = { "Domain", "Private", "Public" };
        private static readonly string[] firewallStates   = { "True", "False", "NotConfigured" };
        // Firewall rule names (e.g. RemoteDesktop-UserMode-In-TCP) — checked before they reach a command line
        private static readonly Regex ruleNameRx = new(@"^[A-Za-z0-9_.\-{} ]{1,128}$");

        // Restores the non-registry backups. Everything read back from the backup file is validated before it
        // reaches a command line. Returns null when the entry isn't one of these kinds.
        private static tweakResult restoreSpecial(backupEntry b)
        {
            string target = b.keyPath.Contains('\\') ? b.keyPath[(b.keyPath.IndexOf('\\') + 1)..] : "";
            string quoted = target.Replace("'", "''");
            switch (b.valueKind)
            {
                case markerKind when b.valueName == "ReservedStorage":
                    return new tweakResult { name = "Re-enabled Reserved Storage", success = dismOk(exec("DISM.exe /Online /Set-ReservedStorageState /State:Enabled")) };
                case markerKind when b.valueName == "PowerShell2":
                    return new tweakResult
                    {
                        name = "Re-enabled PowerShell 2.0",
                        success = proc.powerShell("'MicrosoftWindowsPowerShellV2Root','MicrosoftWindowsPowerShellV2' | ForEach-Object { " +
                                                  "Enable-WindowsOptionalFeature -Online -FeatureName $_ -NoRestart -ErrorAction Stop | Out-Null }").code == 0
                    };
                case markerKind when b.valueName == "Smb1Feature":
                    return new tweakResult
                    {
                        name = "Re-enabled the SMBv1 feature",
                        success = proc.powerShell("Enable-WindowsOptionalFeature -Online -FeatureName SMB1Protocol -All -NoRestart -ErrorAction Stop | Out-Null").code == 0
                    };
                case markerKind when b.valueName == "Smb1Server":
                    return new tweakResult
                    {
                        name = "Re-enabled the SMBv1 server",
                        success = proc.powerShell("Set-SmbServerConfiguration -EnableSMB1Protocol $true -Force -ErrorAction Stop").code == 0
                    };
                case markerKind:
                    return new tweakResult { name = "Unknown marker " + b.valueName, success = false, error = "Not recognised" };

                case schemeKind when isGuid(b.valueData):
                    bool ok = exec($"powercfg -setactive {b.valueData}") == 0;
                    _schemeRestored |= ok;
                    invalidatePower();
                    return new tweakResult { name = "Switched back to your previous power plan", success = ok, error = ok ? null : "That plan no longer exists — Balanced will be used" };

                case fwRulesKind:
                    var names = (b.valueData ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    if (names.Length == 0 || !names.All(ruleNameRx.IsMatch))
                        return new tweakResult { name = "Restore firewall rules", success = false, error = "Saved rule names are invalid" };
                    return new tweakResult
                    {
                        name = $"Re-enabled {names.Length} Remote Desktop firewall rule(s)",
                        success = proc.powerShell($"Enable-NetFirewallRule -Name {string.Join(",", names.Select(n => $"'{n}'"))} -ErrorAction Stop").code == 0
                    };

                case dnsKind when target.Length > 0 && !target.Contains('"'):
                    var servers = b.valueData.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (!servers.All(a => System.Net.IPAddress.TryParse(a, out _)))
                        return new tweakResult { name = $"Restore DNS on {target}", success = false, error = "Saved DNS servers are invalid" };
                    string what = servers.Length == 0 ? "-ResetServerAddresses" : $"-ServerAddresses ({string.Join(",", servers.Select(a => $"'{a}'"))})";
                    return new tweakResult
                    {
                        name = $"Restored DNS servers on {target}",
                        success = proc.powerShell($"Set-DnsClientServerAddress -InterfaceAlias '{quoted}' {what} -ErrorAction Stop").code == 0
                    };

                case firewallKind when firewallProfiles.Contains(target) && firewallStates.Contains(b.valueData):
                    return new tweakResult
                    {
                        name = $"Restored firewall {target} profile",
                        success = proc.powerShell($"Set-NetFirewallProfile -Profile {target} -Enabled {b.valueData} -ErrorAction Stop").code == 0
                    };
                case dnsKind or firewallKind or schemeKind:
                    return new tweakResult { name = $"Restore {b.valueKind} backup", success = false, error = "Saved backup entry is invalid" };
            }
            return null;
        }

        private static string displayName(string valueName) => string.IsNullOrEmpty(valueName) ? "(Default)" : valueName;
    }
}
