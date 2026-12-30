using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Win11Optimizer
{
    // ── HEADLESS CLI MODE ────────────────────────────────────────────────────
    //   Win11Optimizer.exe --apply <profile.w11profile> [--dry-run] [--silent] [--no-restore-point | --require-restore-point]
    //   Win11Optimizer.exe --reapply [--dry-run] [--silent] [--no-restore-point | --require-restore-point]
    //   Win11Optimizer.exe --undo <TweakKey | Category | all> [--silent]
    //   Win11Optimizer.exe --list-tweaks
    //   Win11Optimizer.exe --clean [ids] [--dry-run] [--no-hold] [--silent]   (CornClean — see CliRunner.Clean.cs)
    //   Win11Optimizer.exe --clean-restore | --list-clean
    //   Win11Optimizer.exe --help
    //
    // Designed for fresh-install scripting (pairs with CornDownloader): export a profile once,
    // then apply it on any machine with one command. --reapply suits a scheduled task that puts
    // back whatever a Windows update reverted.
    public static partial class cliRunner
    {
        [DllImport("kernel32.dll", EntryPoint = "AttachConsole")] private static extern bool attachConsole(int pid);
        [DllImport("kernel32.dll", EntryPoint = "AllocConsole")]  private static extern bool allocConsole();
        private const int attachParentProcess = -1;
        private static readonly string[] helpFlags = { "--help", "-h", "/?" };
        private static readonly string[] modeFlags = { "--apply", "--reapply", "--undo", "--list-tweaks", "--clean", "--clean-restore", "--list-clean" };

        // Named exit codes — scripts and deployment tools branch on these
        public static class exitCodes
        {
            public const int ok                 = 0;
            public const int someFailed         = 1;
            public const int badUsage           = 2;
            public const int alreadyRunning     = 5;      // another copy of the app has the backup files open
            public const int restorePointFailed = 4;      // --require-restore-point and none could be made
            public const int rebootRequired     = 3010;   // ERROR_SUCCESS_REBOOT_REQUIRED: all good, reboot to finish
        }

        private static StreamWriter _log;
        private static bool _silent;

        public static bool isCli(string[] args) => args != null && args.Any(a => modeFlags.Contains(a) || helpFlags.Contains(a));

        // WinExe has no console — attach to the parent cmd/powershell window so output lands
        // where the user typed the command. --silent never opens a new console window (it used
        // to AllocConsole one whenever there was no parent console, e.g. from Task Scheduler).
        public static void openConsole(string[] args)
        {
            _silent = args.Contains("--silent");
            if (!attachConsole(attachParentProcess) && !_silent) allocConsole();
        }

        // Returns true when the process ran in CLI mode (caller should exit),
        // false when no CLI flags were present (caller should launch the GUI).
        public static bool tryRun(string[] args, out int exitCode)
        {
            exitCode = exitCodes.ok;
            if (!isCli(args)) return false;

            try
            {
                appPaths.ensureDataDir();
                _log = new StreamWriter(appPaths.cliRunLog, append: true) { AutoFlush = true };
            }
            catch (Exception ex) { sessionLog.write("CLI LOG", ex); }   // the log file is best-effort

            try
            {
                bool dryRun = args.Contains("--dry-run");
                bool noRp   = args.Contains("--no-restore-point"), needRp = args.Contains("--require-restore-point");
                if (noRp && needRp)
                {
                    log("ERROR: --no-restore-point and --require-restore-point can't be used together.");
                    exitCode = exitCodes.badUsage;
                }
                else if (args.Any(helpFlags.Contains)) printHelp();
                else if (args.Contains("--list-tweaks")) listTweaks();
                else if (args.Contains("--undo"))
                {
                    string target = valueAfter(args, "--undo");
                    if (target == null) { log("ERROR: --undo needs a tweak key, a category or 'all'."); printHelp(); exitCode = exitCodes.badUsage; }
                    else exitCode = undo(target);
                }
                else if (args.Contains("--list-clean"))    listCleanTargets();
                else if (args.Contains("--clean-restore")) exitCode = cleanRestore();
                else if (args.Contains("--clean"))         exitCode = clean(valueAfter(args, "--clean"), dryRun, args.Contains("--no-hold"));
                else if (args.Contains("--reapply")) exitCode = reapply(dryRun, noRp, needRp);
                else
                {
                    string path = valueAfter(args, "--apply");
                    if (path == null)
                    {
                        log("ERROR: --apply requires a profile path.");
                        printHelp();
                        exitCode = exitCodes.badUsage;
                    }
                    else exitCode = applyProfile(path, dryRun, noRp, needRp);
                }
                return true;
            }
            finally
            {
                try { _log?.Dispose(); } catch (Exception ex) { sessionLog.write("CLI LOG", ex); }
                _log = null;
            }
        }

        private static string valueAfter(string[] args, string flag)
        {
            int i = Array.IndexOf(args, flag);
            string v = i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            return string.IsNullOrWhiteSpace(v) || v.StartsWith("--") ? null : v;
        }

        private static void warnIfNotAdmin()
        {
            if (!program.isAdmin())
                log("WARNING: not running as Administrator — most tweaks will fail. Re-run from an elevated prompt.");
        }

        // ── --apply ──────────────────────────────────────────────────────
        private static int applyProfile(string path, bool dryRun, bool noRp, bool needRp)
        {
            if (!File.Exists(path)) { log($"ERROR: profile not found: {path}"); return exitCodes.badUsage; }

            tweakProfile.profile profile;
            try { profile = JsonSerializer.Deserialize<tweakProfile.profile>(File.ReadAllText(path)); }
            catch (Exception ex) { log($"ERROR: could not parse profile: {ex.Message}"); return exitCodes.badUsage; }
            if (profile?.tweakKeys == null || profile.tweakKeys.Count == 0) { log("ERROR: profile is empty or invalid."); return exitCodes.badUsage; }

            var (resolved, notes) = tweakCatalog.resolveKeys(profile.tweakKeys);
            var keys = new HashSet<string>(resolved, StringComparer.OrdinalIgnoreCase);
            var todo = tweakCatalog.all.Where(t => keys.Contains(t.tweakKey)).ToList();

            log($"══ Win11 Optimizer v{appInfo.version} — CLI {(dryRun ? "dry run" : "apply")} ══");
            log($"Profile:  \"{profile.name}\" ({path})");
            log($"Matched:  {todo.Count} of {profile.tweakKeys.Count} tweaks in this version");
            foreach (var n in notes) log($"Retired:  {n}");
            return run(todo, dryRun, noRp, needRp, "CLI");
        }

        // ── --reapply ────────────────────────────────────────────────────
        private static int reapply(bool dryRun, bool noRp, bool needRp)
        {
            log($"══ Win11 Optimizer v{appInfo.version} — re-apply reverted tweaks ══");
            var drift = driftCheck.run();
            if (drift.windowsUpdated) log($"Windows was updated: build {drift.lastBuild} → {drift.currentBuild}");
            if (drift.reverted.Count == 0) { log("Every tweak this app applied is still in effect. Nothing to do."); return exitCodes.ok; }
            foreach (var t in drift.reverted) log($"Reverted: [{t.category}] {t.name}");
            return run(drift.reverted, dryRun, noRp, needRp, "CLI re-apply");
        }

        private static int run(List<tweakEntry> entries, bool dryRun, bool noRp, bool needRp, string label)
        {
            var todo = new List<tweakEntry>();
            foreach (var t in entries.OrderBy(t => tweakCatalog.orderOf(t.category)))
            {
                if (tweakCatalog.buildBlock(t) is string why) log($"Skipped:  {t.name} — {why}");
                else todo.Add(t);
            }
            if (todo.Count == 0) { log("Nothing to do."); return exitCodes.badUsage; }

            if (dryRun) return preview(todo);
            warnIfNotAdmin();

            bool rp = false;
            if (!noRp)
            {
                log("Creating System Restore Point…");
                var r = tweakEngine.createRestorePoint("Win11Optimizer — " + label);
                rp = r.status == tweakEngine.restorePointStatus.created;
                log(r.ok ? r.detail : $"WARNING: restore point failed — {r.detail}");
                if (!r.ok && needRp)
                {
                    log("ERROR: --require-restore-point was given, so nothing was changed. " +
                        "Turn on System Protection (or drop the flag) and run again.");
                    return exitCodes.restorePointFailed;
                }
            }

            tweakEngine.clearResults();
            var all = new List<tweakEngine.tweakResult>();
            var succeeded = new List<tweakEntry>();
            foreach (var entry in todo)
            {
                log($"→ [{entry.category}] {entry.name}");
                var res = tweakEngine.apply(entry);
                foreach (var r in res) log(r.success ? $"   ✔ {r.name}" : $"   ✘ {r.name}: {r.error}");
                all.AddRange(res);
                if (res.All(r => r.success)) succeeded.Add(entry);
            }

            int fail = all.Count(r => !r.success), pass = all.Count - fail;
            // Only tweaks whose every step worked count as applied (failed ones used to be marked too)
            appliedState.markApplied(succeeded.Select(t => t.tweakKey));
            changeLog.addEntry(new changeLog.runEntry
            {
                categories   = string.Join(", ", todo.Select(t => t.category).Distinct()) + $" ({label})",
                passed       = pass,
                failed       = fail,
                restorePoint = rp,
                details      = all.Select(r => r.line).ToList()
            });

            log($"══ COMPLETE: {pass} succeeded, {fail} failed ══");
            return finish(todo, fail);
        }

        private static int preview(List<tweakEntry> todo)
        {
            log("DRY RUN — nothing is changed. Each line is what the tweak would write, and its current value.\n");
            foreach (var (entry, changes) in tweakEngine.preview(todo))
            {
                log($"→ [{entry.category}] {entry.name}");
                foreach (var c in changes.DefaultIfEmpty("(nothing to change)")) log($"     {c}");
            }
            var (reboot, signOut, explorer) = rebootInfo.split(todo);
            log($"\n══ DRY RUN: {todo.Count} tweak(s) ══");
            if (reboot.Count > 0)  log($"Would need a reboot for: {string.Join(", ", reboot)}");
            if (signOut.Count > 0) log($"Would need a sign-out for: {string.Join(", ", signOut)}");
            return exitCodes.ok;
        }

        // Exit code for a finished run: failures win, then "reboot to finish"
        private static int finish(IEnumerable<tweakEntry> done, int failed)
        {
            var (reboot, signOut, explorer) = rebootInfo.split(done);
            if (reboot.Count > 0)        log($"Reboot required for: {string.Join(", ", reboot)}");
            else if (signOut.Count > 0)  log($"Sign out and back in for: {string.Join(", ", signOut)}");
            else if (explorer.Count > 0) log($"Explorer restart recommended for: {string.Join(", ", explorer)}");
            return failed > 0 ? exitCodes.someFailed : reboot.Count > 0 ? exitCodes.rebootRequired : exitCodes.ok;
        }

        // ── --undo ───────────────────────────────────────────────────────
        private static int undo(string target)
        {
            log($"══ Win11 Optimizer v{appInfo.version} — CLI undo: {target} ══");
            warnIfNotAdmin();

            var results = new List<tweakEngine.tweakResult>();
            var undone  = new List<string>();
            string category = tweakCatalog.categoryOrder.FirstOrDefault(c => string.Equals(c, target, StringComparison.OrdinalIgnoreCase));

            if (string.Equals(target, "all", StringComparison.OrdinalIgnoreCase))
            {
                results.AddRange(tweakEngine.undoAll(out var keys));
                undone.AddRange(keys);
            }
            else if (category != null)
            {
                foreach (var key in tweakCatalog.allKeysIn(category).Where(tweakEngine.canUndo))
                {
                    results.AddRange(tweakEngine.undoTweak(key));
                    if (!tweakEngine.canUndo(key)) undone.Add(key);   // still undoable = something couldn't be restored
                }
                if (tweakEngine.hasLegacyBackup(category))
                {
                    results.AddRange(tweakEngine.undoLegacyCategory(category));
                    undone.AddRange(tweakCatalog.allKeysIn(category));
                }
            }
            else if (tweakEngine.canUndo(target))
            {
                results.AddRange(tweakEngine.undoTweak(target));
                if (!tweakEngine.canUndo(target)) undone.Add(target);
            }
            else if (tweakCatalog.byKey(target) is { } t && tweakEngine.hasLegacyBackup(t.category))
            {
                log($"'{target}' was applied by a version older than 1.6.0, which kept one backup per category — undoing all of {t.category}.");
                results.AddRange(tweakEngine.undoLegacyCategory(t.category));
                undone.AddRange(tweakCatalog.allKeysIn(t.category));
            }
            else
            {
                log($"Nothing to undo for '{target}'. Use a tweak key from --list-tweaks, a category name, or 'all'.");
                return tweakCatalog.byKey(target) == null && category == null ? exitCodes.badUsage : exitCodes.ok;
            }

            foreach (var r in results) log(r.success ? $"   ✔ {r.name}" : $"   ✘ {r.name}: {r.error}");
            appliedState.markUndone(undone);
            int fail = results.Count(r => !r.success);
            log($"══ UNDO COMPLETE: {results.Count - fail} restored, {fail} failed ══");
            return finish(undone.Distinct(StringComparer.OrdinalIgnoreCase).Select(tweakCatalog.byKey).Where(e => e != null), fail);
        }

        private static void listTweaks()
        {
            log($"Win11 Optimizer v{appInfo.version} — available tweak keys:\n");
            foreach (var g in tweakCatalog.all.GroupBy(t => t.category).OrderBy(g => tweakCatalog.orderOf(g.Key)))
            {
                log($"[{g.Key}]");
                foreach (var t in g)
                {
                    string flags = (tweakEngine.canUndo(t.tweakKey) ? "  (applied — can undo)" : "")
                                 + (tweakCatalog.buildBlock(t) is string why ? $"  ({why})" : "");
                    log($"  {t.tweakKey,-28} {t.name}{flags}");
                }
                log("");
            }
        }

        private static void printHelp()
        {
            log($@"
Win11 Optimizer v{appInfo.version} — Corn Systems
Headless usage:

  Win11Optimizer.exe --apply <profile.w11profile> [options]
      Applies every tweak in the profile without opening the GUI.

  Win11Optimizer.exe --reapply [options]
      Re-applies the tweaks this app applied that are no longer in effect
      (a Windows update or a Settings reset put the defaults back). Handy as a
      scheduled task that runs at sign-in.

  Options for --apply and --reapply:
        --dry-run                list every change without making any
        --silent                 suppress console output (still logs to cli_run.log)
        --no-restore-point       skip creating a System Restore Point first
        --require-restore-point  stop without changing anything if one can't be made

  Win11Optimizer.exe --undo <TweakKey | Category | all> [--silent]
      Undoes one tweak, every tweak in a category, or everything this app changed.

  Win11Optimizer.exe --list-tweaks
      Prints every tweak key, grouped by category (for building profiles by hand).

  Win11Optimizer.exe --clean [id1,id2,...] [--dry-run] [--no-hold] [--silent]
      CornClean: cleans the listed items, or the recommended set when no ids are
      given. Cleaned files wait in a holding area for 7 days so they can be put
      back; --no-hold deletes them straight away. --dry-run only scans and reports.
      Permanent items (recyclebin, winsxs, windowsold) only run when named.

  Win11Optimizer.exe --clean-restore [--silent]
      Puts back every file still in CornClean's holding area.

  Win11Optimizer.exe --list-clean
      Prints every CornClean item id.

  Win11Optimizer.exe --help
      Shows this text.

Profiles are created in the GUI via 'Export Profile', or written by hand:
  {{ ""Name"": ""My Setup"", ""TweakKeys"": [ ""Perf_PowerPlan"", ""Priv_Telemetry"" ] }}

Exit codes:
  0     all succeeded
  1     some tweaks failed
  2     bad usage or input
  4     --require-restore-point was given and no restore point could be made
  5     Win11 Optimizer is already running
  3010  all succeeded, reboot required to finish
Run from an elevated prompt — tweaks need Administrator.");
        }

        // The logger itself — a failed console/file write has nowhere else to go.
        private static void log(string msg)
        {
            if (!_silent) try { Console.WriteLine(msg); } catch { }
            try { _log?.WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {msg}"); } catch { }
        }
    }
}
