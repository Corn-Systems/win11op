using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    // Top bar: links, Settings, and the update and "undone by Windows" badges
    public partial class mainForm
    {
        private void buildTopBar()
        {
            _topBar = new Panel { BackColor = theme.dusk, Height = Dpi.S(60), Dock = DockStyle.Top };
            _topBar.Paint += (s, e) =>
            {
                using var p = new Pen(theme.duskLine);
                e.Graphics.DrawLine(p, 0, _topBar.Height - 1, _topBar.Width, _topBar.Height - 1);
                // Gold bar on the left edge, as in every Corn Systems app
                using var bar = new SolidBrush(theme.accent);
                e.Graphics.FillRectangle(bar, 0, 0, Dpi.S(3), _topBar.Height);
            };

            _adminBadge = uiHelpers.lbl("⚠  Not running as Administrator — some tweaks may fail", theme.mono(7.5f), theme.warning, 18, 44);

            var ghLink = new flatButton("⭐  GITHUB ↗", theme.accent) { Size = new Size(Dpi.S(115), Dpi.S(30)), Font = theme.mono(7.5f, true) };
            ghLink.Click += (s, e) => proc.open(appInfo.repoUrl);

            // Settings has its own page like the sidebar tabs, but lives up here
            _settingsBtn = new flatButton("⚙  SETTINGS", theme.surface2) { Size = new Size(Dpi.S(110), Dpi.S(30)), Font = theme.mono(7.5f, true) };
            _settingsBtn.Click += (s, e) => openCategory(settingsKey);

            // Shown only when an update check finds a newer release
            _updateBadge = new Label
            {
                Font = theme.mono(7.5f, true), ForeColor = theme.accent, BackColor = Color.FromArgb(30, theme.accent),
                AutoSize = true, Padding = new Padding(Dpi.S(6), Dpi.S(4), Dpi.S(6), Dpi.S(4)), Cursor = Cursors.Hand, Visible = false
            };
            _updateBadge.Click += (s, e) => proc.open(appInfo.repoUrl + "/releases/latest");

            // Shown when tweaks the app applied are no longer in effect (a Windows update put defaults back)
            _driftBadge = new Label
            {
                Font = theme.mono(7.5f, true), ForeColor = theme.warning, BackColor = Color.FromArgb(30, theme.warning),
                AutoSize = true, Padding = new Padding(Dpi.S(6), Dpi.S(4), Dpi.S(6), Dpi.S(4)), Cursor = Cursors.Hand, Visible = false,
                UseMnemonic = false
            };
            _driftBadge.Click += (s, e) => onDriftBadgeClicked();

            _ghLink = ghLink;
            _topBar.SizeChanged      += (s, e) => positionTopRight();
            _updateBadge.SizeChanged += (s, e) => positionTopRight();
            _driftBadge.SizeChanged  += (s, e) => positionTopRight();

            _topBar.Controls.AddRange(new Control[]
            {
                uiHelpers.lbl("CORN_SYSTEMS", theme.mono(7f, true), theme.accent, 18, 10),   // website nav-logo style
                uiHelpers.lbl("WIN11 OPTIMIZER  ⚡", theme.mono(9f, true), theme.textPri, 18, 30),
                _adminBadge, _updateBadge, _driftBadge, ghLink, _settingsBtn
            });
        }

        private const string settingsKey = "Settings";
        private flatButton _ghLink, _settingsBtn;

        private void positionTopRight()
        {
            if (_ghLink == null) return;
            _settingsBtn.Location = new Point(_topBar.Width - _settingsBtn.Width - Dpi.S(16), (_topBar.Height - _settingsBtn.Height) / 2);
            _ghLink.Location      = new Point(_settingsBtn.Left - _ghLink.Width - Dpi.S(8), (_topBar.Height - _ghLink.Height) / 2);
            _updateBadge.Location = new Point(_ghLink.Left - _updateBadge.Width - Dpi.S(10), (_topBar.Height - _updateBadge.Height) / 2);
            int left = _updateBadge.Visible ? _updateBadge.Left : _ghLink.Left;
            _driftBadge.Location  = new Point(left - _driftBadge.Width - Dpi.S(10), (_topBar.Height - _driftBadge.Height) / 2);
        }

        private async Task checkForUpdatesAsync()
        {
            var r = await updateChecker.checkAsync();
            if (r.status == updateStatus.available && !IsDisposed) showUpdateBadge(r.version);
        }

        private void showUpdateBadge(string newer)
        {
            _updateBadge.Text    = $"⬆ v{newer} available";
            _updateBadge.Visible = true;
            _topBar.PerformLayout();
            positionTopRight();
        }

        // ── REVERTED-BY-WINDOWS CHECK ─────────────────────────────────────
        private async Task checkRevertedAsync()
        {
            try
            {
                var r = await Task.Run(driftCheck.run);
                if (IsDisposed) return;
                _drift = r;
                refreshDriftBadge();
            }
            catch (Exception ex) { sessionLog.write("DRIFT CHECK", ex); }   // form closed mid-check
        }

        private void refreshDriftBadge()
        {
            int n = _drift?.reverted.Count ?? 0;
            _driftBadge.Text    = $"⚠ {n} tweak{(n == 1 ? "" : "s")} undone by Windows";
            _driftBadge.Visible = n > 0;
            _topBar.PerformLayout();
            _topBar.Invalidate();
            positionTopRight();
        }

        private void onDriftBadgeClicked()
        {
            if (_drift == null || _drift.reverted.Count == 0 || _isRunning) return;
            string choice = reportDialog.show(this, "Tweaks Undone by Windows", $"// {_drift.reverted.Count} TWEAK(S) NO LONGER IN EFFECT",
                driftCheck.describe(_drift),
                ("reapply", "⚡ Re-apply now", true), ("select", "Select them", false), ("dismiss", "Dismiss", false));
            if (choice is not ("reapply" or "select")) return;

            selectOnly(_drift.reverted.Select(t => t.tweakKey));
            setStatus($"Selected {_tiles.Count(t => t.isChecked)} reverted tweak(s).", theme.accent);
            if (choice == "reapply") onRunClicked(this, EventArgs.Empty);
        }
    }
}
