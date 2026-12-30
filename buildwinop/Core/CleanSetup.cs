using System;
using CornSystems.CornClean;

namespace Win11Optimizer
{
    // win11op's side of CornClean: where the holding area lives, how long it keeps files, and the
    // folders a clean must never reach into. Shared by the Clean tab and the --clean CLI.
    public static class cleanSetup
    {
        public const int holdDays = 7;
        private static holdingArea _holding;

        // CornClean.Core has no logger of its own — its skipped files and failures go to the session log
        static cleanSetup() => cleanLog.sink = sessionLog.write;

        public static void init() { }   // runs the static constructor before the first scan

        public static holdingArea holding => _holding ??= new holdingArea(appPaths.cleanHoldingDir, TimeSpan.FromDays(holdDays));

        // The app's own folder (a portable copy run from %TEMP% must not clean its own Data\) and
        // the holding area itself.
        public static string[] exclude => [appPaths.baseDir, appPaths.cleanHoldingDir];
    }
}
