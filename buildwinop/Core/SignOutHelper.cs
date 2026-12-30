using System;

namespace Win11Optimizer
{
    public static class signOutHelper
    {
        // `shutdown /l` ends the interactive session this process belongs to. Elevation doesn't
        // change that — an elevated admin token still lives in the signed-in user's session.
        public static bool signOut(out string error)
        {
            error = null;
            try
            {
                var (code, _, err) = proc.run("shutdown.exe", "/l");
                if (code == 0) return true;
                error = string.IsNullOrWhiteSpace(err) ? $"shutdown /l exit code {code}" : err.Trim();
                return false;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }
    }
}
