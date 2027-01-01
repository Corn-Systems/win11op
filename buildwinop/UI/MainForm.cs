using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    // The main window. The other MainForm.*.cs files each hold one part of it.
    public partial class mainForm : Form
    {
        private const string runText    = "⚡  RUN SELECTED";
        private const string searchHint = "Search tweaks...";
        private const string rule       = "└─────────────────────────────────────";

        private static readonly string[] sidebarCategories =
            ["All", .. tweakCatalog.categoryOrder, "Startup", "Services", "History", "Driver Cleanup", "Clean"];

        private static readonly Dictionary<string, string> catEmoji = new()
        {
            ["All"]            = "🏠",
            ["Performance"]    = "⚡",
            ["Privacy"]        = "🔒",
            ["Responsiveness"] = "🖥",
            ["Gaming"]         = "🎮",
            ["Network"]        = "🌐",
            ["Bloatware"]      = "🗑",
            ["Advanced"]       = "⚠",
            ["Security"]       = "🛡",
            ["Laptop"]         = "💻",
            ["Startup"]        = "🚀",
            ["Services"]       = "🛠",
            ["History"]        = "📋",
            ["Driver Cleanup"] = "🔧",
            ["Clean"]          = "🧹",
        };

        private Panel           _topBar, _sidebar, _mainArea, _bottomBar, _logPanel, _searchBar, _histPanel;
        private Panel           _progOuter, _progInner, _tooltip;
        private Label           _adminBadge, _updateBadge, _driftBadge, _rebootBadge, _statusLabel, _selCountLabel, _ttTitle, _ttWhat;
        private TextBox         _searchBox;
        private flatButton      _clearSearchBtn, _runBtn, _undoBtn, _previewBtn;
        private CheckBox        _restoreChk;
        private FlowLayoutPanel _tileGrid;
        private CornScrollHost  _sidebarHost, _gridHost, _histHost;   // themed scrollbars around the panels that scroll
        private RichTextBox     _logBox;
        private System.Windows.Forms.Timer _ttHideTimer;
        private Dictionary<string, listTab> _tabs;

        private string _activeCategory = "All";
        private string _searchQuery    = "";
        private bool   _bulkSelecting;
        // Field (not a local) so clearSearch can reset it — otherwise clearing after a
        // search wrote the placeholder text back as a real query and hid every tile.
        private bool _searchHasPlaceholder = true;
        private bool _isRunning;
        private CancellationTokenSource _scanCts;
        private Control[] _lockWhileRunning = [];   // buttons that would rebuild or reselect the grid mid-run
        private Action _dpiCheck;                   // re-runs the DPI check — used when a postponed rebuild can go ahead

        private readonly List<tweakTile> _tiles = new();
        // Persists each tweak's checked state across grid rebuilds (category switches,
        // preset applies, profile loads) so Select All/None and manual toggles survive
        // a re-render instead of snapping back to defaultOn every time.
        private readonly Dictionary<string, bool> _selectionState = new();
        // Tweak names applied this session that are still waiting on a reboot, a sign-out
        // or an Explorer restart to take full effect.
        private readonly List<string> _pendingReboot = new(), _pendingSignOut = new(), _pendingExplorer = new();
        // Tweaks the app applied that the live system no longer shows (see driftCheck)
        private driftCheck.result _drift;

        public mainForm(bool showAdminWarning = false)
        {
            initUI();
            DarkTitleBar.Apply(this, theme.dusk, theme.textPri, theme.duskLine);
            _dpiCheck = DpiLayout.Attach(this, rebuildForDpi);
            populateGrid("All");
            _adminBadge.Visible = showAdminWarning;
            _ = detectHardwareAsync();
            _ = checkRevertedAsync();
        }

        // Everything that asks something or goes online waits until the window is up: first the
        // privacy policy and the two opt-ins, and only then whatever they allow. Closing that window
        // instead of accepting closes the app.
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (appSettings.needsWelcome)
            {
                if (!welcomeDialog.show(this)) { Close(); return; }
                if (_activeCategory == settingsKey) _tabs[settingsKey].activate();
            }
            checkWhatsNew();
            if (appSettings.current.checkForUpdates) _ = checkForUpdatesAsync();
            discordPresence.apply(appSettings.current.discordRichPresence);
            _ = purgeExpiredHoldsAsync();
        }

        // Held files are promised to go after 7 days. That only happened when the Clean tab was opened.
        private static async Task purgeExpiredHoldsAsync()
        {
            try { await Task.Run(() => cleanSetup.holding.purge(expiredOnly: true)); }
            catch (Exception ex) { sessionLog.write("HOLDING PURGE", ex); }
        }

        // Closing mid-run used to just exit, leaving a category half-applied with no word about it
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_isRunning && e.CloseReason == CloseReason.UserClosing && MessageBox.Show(
                    "Tweaks are still being applied. Closing now can leave a category half-applied.\n\nClose anyway?",
                    "Run in Progress", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                e.Cancel = true;
                return;
            }
            // Same for a clean, restore, purge or driver removal in one of the tabs
            if (e.CloseReason == CloseReason.UserClosing && _tabs.FirstOrDefault(t => t.Value.isChangingFiles).Key is string busyTab && MessageBox.Show(
                    $"{busyTab} is still working. Closing now stops it halfway.\n\nClose anyway?",
                    "Work in Progress", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                e.Cancel = true;
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _scanCts?.Cancel();
            _ttHideTimer.Dispose();
            discordPresence.apply(false);
            base.OnFormClosed(e);
        }

        // Offers the release notes once after an upgrade — not on a fresh install, which has no last_version.txt yet.
        private static void checkWhatsNew()
        {
            string current = appInfo.version, file = appPaths.lastVersionFile;
            try
            {
                string last = File.Exists(file) ? File.ReadAllText(file).Trim() : "";
                if (last == current) return;
                File.WriteAllText(file, current);
                if (last.Length > 0 && MessageBox.Show(
                        $"Win11 Optimizer has been updated to v{current}!\n\nWould you like to see what's new?",
                        "What's New in v" + current, MessageBoxButtons.YesNo, MessageBoxIcon.Information,
                        MessageBoxDefaultButton.Button1) == DialogResult.Yes)
                    proc.open($"{appInfo.repoUrl}/releases/tag/v{current}");
            }
            catch (Exception ex) { sessionLog.write("WHATS NEW", ex); }
        }

        private void initUI()
        {
            Dpi.Update(this);
            AutoScaleMode = AutoScaleMode.None;
            Text          = "Win11 Optimizer";
            Size          = new Size(Dpi.S(1200), Dpi.S(760));
            BackColor     = theme.bg;
            ForeColor     = theme.textPri;
            StartPosition = FormStartPosition.CenterScreen;
            buildControls();

            // The log panel floats over the main area rather than docking, so re-seat it on resize
            Resize += (s, e) => layoutAll();
        }

        // Everything with a Dpi.S() size or a theme font. Called once at start-up, and again by
        // rebuildForDpi after the window moves to a monitor with different scaling.
        private void buildControls()
        {
            MinimumSize = new Size(Dpi.S(1040), Dpi.S(620));   // narrower, Import Profile covers the restore point checkbox
            Font        = theme.ui(10f);

            buildTopBar();
            buildSidebar();
            buildMainArea();
            buildBottomBar();
            buildLogPanel();
            Controls.AddRange(new Control[] { _mainArea, _sidebarHost, _bottomBar, _topBar, _logPanel });
            buildTooltip();
            foreach (var tab in _tabs.Values) tab.idle += (s, e) => { if (_dpiCheck != null) BeginInvoke(_dpiCheck); };   // retry a postponed rebuild
        }

        // DPI change (another monitor, or the scaling setting): the old handler only resized the four
        // outer panels, so every tile, row, button and font inside kept the old monitor's size —
        // clipped text going to 150%, oversized chrome going back to 100%. Rebuilding at the new
        // scale fixes all of it at once. Postponed (returns false) while a run or a tab's scan /
        // cleanup is in flight; DpiLayout retries on the next activation or when that work ends.
        private bool rebuildForDpi()
        {
            if (_isRunning || _tabs.Values.Any(t => t.isBusy)) return false;

            // What the user would notice losing
            string query      = _searchHasPlaceholder ? "" : _searchBox.Text;
            string log        = _logBox.Text;
            bool   logOpen    = _logPanel.Visible, restore = _restoreChk.Checked, admin = _adminBadge.Visible;
            string status     = _statusLabel.Text;
            Color  statusCol  = _statusLabel.ForeColor;
            string update     = _updateBadge.Visible ? _updateBadge.Text : null;
            var    tileStates = new Dictionary<string, tileStatus>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in _tiles) tileStates[t.entry.tweakKey] = t.status;

            _scanCts?.Cancel();
            _ttHideTimer.Dispose();
            _ttTile = null;
            _tiles.Clear();
            uiHelpers.clearAndDispose(this);
            buildControls();

            _logBox.Text         = log;
            _logPanel.Visible    = logOpen;
            _restoreChk.Checked  = restore;
            _adminBadge.Visible  = admin;
            if (update != null) { _updateBadge.Text = update; _updateBadge.Visible = true; }
            if (_drift != null) refreshDriftBadge();
            refreshRebootBadge();
            refreshSidebar();

            if (_activeCategory == "History")                         showView(_histHost, buildHistoryContent);
            else if (_tabs.TryGetValue(_activeCategory, out var tab)) showView(tab, tab.activate);
            else
            {
                populateGrid(_activeCategory);
                foreach (var t in _tiles)
                    if (tileStates.TryGetValue(t.entry.tweakKey, out var st) && st != tileStatus.none) t.setStatus(st);
                if (query.Length > 0)
                {
                    _searchHasPlaceholder = false;
                    _searchBox.ForeColor  = theme.textPri;
                    _searchBox.Text       = query;   // TextChanged re-applies the filter
                }
            }
            setStatus(status, statusCol);
            layoutAll();
            return true;
        }

        private void layoutAll()
        {
            int logH = _logPanel.Visible ? _logPanel.Height : 0;
            if (logH > 0)
            {
                _logPanel.SetBounds(_sidebarHost.Width, ClientSize.Height - _bottomBar.Height - logH, ClientSize.Width - _sidebarHost.Width, logH);
                _logPanel.BringToFront();
            }
            _mainArea.Padding = new Padding(0, 0, 0, logH);
        }
    }
}
