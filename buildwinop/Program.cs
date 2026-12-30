using System;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;

namespace Win11Optimizer
{
    static class program
    {
        // Prevents two copies racing on the same Data\*.json files (registry/service
        // tweaks and their Undo state aren't safe to write from two processes at once).
        private const string mutexName = @"Global\CornSystems.Win11Optimizer.SingleInstance";

        [STAThread]
        static void Main(string[] args)
        {
            Mutex mutex = null;
            bool owned = false;
            _headless = cliRunner.isCli(args);
            try
            {
                if (_headless) cliRunner.openConsole(args);   // first, so every message below has somewhere to go
                Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => logCrash(e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => logCrash(e.ExceptionObject as Exception);

                mutex = new Mutex(false, mutexName);
                owned = tryOwn(mutex);
                if (!owned)
                {
                    // Scripts get a console message and their own exit code, not a MessageBox nothing will dismiss
                    if (_headless)
                    {
                        Console.Error.WriteLine("Win11 Optimizer is already running — close it before running from the command line.");
                        Environment.ExitCode = cliRunner.exitCodes.alreadyRunning;
                    }
                    else MessageBox.Show("Win11 Optimizer is already running.", "Win11 Optimizer", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                // After the single-instance check, so a second launch can't race the first one's move
                appPaths.migrateLegacyFiles();   // also creates Data\

                sessionLog.pruneOld();
                winVersion.detect();
                changeLog.load();
                appliedState.load();
                appSettings.load();
                tweakEngine.loadBackups();   // so per-category Undo survives an app restart

                // Headless mode: --apply / --list-tweaks / --help run without the GUI
                if (cliRunner.tryRun(args, out int cliExit))
                {
                    Environment.ExitCode = cliExit;
                    return;
                }

                bool admin = isAdmin();
                if (!admin && MessageBox.Show(
                        "Win11 Optimizer needs Administrator privileges to apply registry and service tweaks.\n\n" +
                        "Would you like to relaunch as Administrator now?",
                        "Administrator Required", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                        MessageBoxDefaultButton.Button1) == DialogResult.Yes)
                {
                    // Free the single-instance lock first so the elevated copy can't lose the race for it
                    mutex.ReleaseMutex();
                    owned = false;
                    try
                    {
                        Process.Start(new ProcessStartInfo { FileName = Application.ExecutablePath, UseShellExecute = true, Verb = "runas" })?.Dispose();
                        return;
                    }
                    catch (Exception ex) { sessionLog.write("RELAUNCH AS ADMIN", ex); }   // UAC declined — carry on unelevated
                    if (!(owned = tryOwn(mutex))) return;
                }

                Application.Run(new mainForm(showAdminWarning: !admin));
            }
            catch (Exception ex) { logCrash(ex); }
            finally
            {
                // Only the owner may release — a second instance releasing here used to throw on exit
                if (owned) mutex.ReleaseMutex();
                mutex?.Dispose();
            }
        }

        private static bool _headless;   // running from the command line: never open a dialog

        // The mutex can exist without an owner (a copy relaunching itself as admin has just let go of
        // it), so ask for ownership instead of checking who created it.
        private static bool tryOwn(Mutex m)
        {
            try { return m.WaitOne(0); }
            catch (AbandonedMutexException) { return true; }   // the last copy crashed; it's ours now
        }

        internal static bool isAdmin()
        {
            try
            {
                using var id = WindowsIdentity.GetCurrent();
                return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch (Exception ex) { sessionLog.write("ADMIN CHECK", ex); return false; }
        }

        static void logCrash(Exception ex)
        {
            try
            {
                appPaths.ensureDataDir();
                File.AppendAllText(appPaths.crashLog, $"[{DateTime.Now}]\n{ex}\n\n");
                if (_headless)
                {
                    Environment.ExitCode = cliRunner.exitCodes.someFailed;
                    Console.Error.WriteLine($"ERROR: {ex?.Message}\nDetails: {appPaths.crashLog}");
                    return;
                }
                MessageBox.Show($"Crash logged to:\n{appPaths.crashLog}\n\n{ex?.Message}",
                    "Win11Optimizer — Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch { /* nothing left to log to — last-ditch crash handler */ }
        }
    }
}
