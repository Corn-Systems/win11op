using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CornSystems;   // shared Dpi helper — byte-identical across Corn Systems repos

namespace Win11Optimizer
{
    public class mainForm : Form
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
        private RichTextBox     _logBox;
        private System.Windows.Forms.Timer _ttHideTimer;
        private Dictionary<string, listTab> _tabs;

        private string _activeCategory = "All";
        private string _searchQuery    = "";
        // Field (not a local) so clearSearch can reset it — otherwise clearing after a
        // search wrote the placeholder text back as a real query and hid every tile.
        private bool _searchHasPlaceholder = true;
        private bool _isRunning;
        private CancellationTokenSource _scanCts;
        private Control[] _lockWhileRunning = [];   // bottom-bar buttons that would rebuild or reselect the grid mid-run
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
            DarkTitleBar.Apply(this, theme.surface, theme.textPri, theme.border);
            _dpiCheck = DpiLayout.Attach(this, rebuildForDpi);
            populateGrid("All");
            _adminBadge.Visible = showAdminWarning;
            checkWhatsNew();
            _ = checkForUpdatesAsync();
            _ = detectHardwareAsync();
            _ = checkRevertedAsync();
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
            _driftBadge.Text    = $"⚠ {n} tweak{(n == 1 ? "" : "s")} undone by Windows — click to review";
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

        // Shows every tweak and checks exactly these keys
        private void selectOnly(IEnumerable<string> keys)
        {
            showAllTweaks();
            clearSearch();
            var set = new HashSet<string>(keys, StringComparer.OrdinalIgnoreCase);
            foreach (var t in _tiles) t.isChecked = set.Contains(t.entry.tweakKey);
            updateSelCount();
        }

        // The slow hardware probes run in the background; tiles are then greyed out or hidden in place
        // (no grid rebuild, so nothing jumps under the cursor).
        private async Task detectHardwareAsync()
        {
            try
            {
                await Task.Run(hardware.detect);
                applyHardwareState();
            }
            catch (Exception ex) { sessionLog.write("HARDWARE SCAN", ex); }   // form closed mid-scan
        }

        // Greys out or hides Laptop tiles this PC can't use, then refreshes visibility and the counter
        private void applyHardwareState()
        {
            foreach (var t in _tiles)
            {
                var (state, reason) = hardware.check(t.entry.tweakKey);
                // Windows 11-only tweaks are greyed out on Windows 10 and older 11 builds
                if (state == avail.ok && tweakCatalog.buildBlock(t.entry) is string why) (state, reason) = (avail.disabled, why);
                t.setAvailability(state, reason);
            }
            applySearchFilter();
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
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _scanCts?.Cancel();
            _ttHideTimer.Dispose();
            base.OnFormClosed(e);
        }

        private async Task checkForUpdatesAsync()
        {
            string newer = await updateChecker.checkAsync();
            if (newer == null || IsDisposed) return;
            try
            {
                Invoke(new Action(() =>
                {
                    _updateBadge.Text    = $"⬆ v{newer} available";
                    _updateBadge.Visible = true;
                    _topBar.PerformLayout();
                }));
            }
            catch (Exception ex) { sessionLog.write("UPDATE BADGE", ex); }   // form closed mid-check
        }

        // Offers the release notes once after an upgrade — not on a fresh install, which has no last_version.txt yet.
        private static void checkWhatsNew()
        {
            string current = appVersion.current, file = appPaths.lastVersionFile;
            try
            {
                string last = File.Exists(file) ? File.ReadAllText(file).Trim() : "";
                if (last == current) return;
                File.WriteAllText(file, current);
                if (last.Length > 0 && MessageBox.Show(
                        $"Win11 Optimizer has been updated to v{current}!\n\nWould you like to see what's new?",
                        "What's New in v" + current, MessageBoxButtons.YesNo, MessageBoxIcon.Information,
                        MessageBoxDefaultButton.Button1) == DialogResult.Yes)
                    proc.open($"{appVersion.repoUrl}/releases/tag/v{current}");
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
            MinimumSize = new Size(Dpi.S(960), Dpi.S(620));
            Font        = theme.ui(9f);

            buildTopBar();
            buildSidebar();
            buildMainArea();
            buildBottomBar();
            buildLogPanel();
            Controls.AddRange(new Control[] { _mainArea, _sidebar, _bottomBar, _topBar, _logPanel });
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

            if (_activeCategory == "History")                         showView(_histPanel, buildHistoryContent);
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
                _logPanel.SetBounds(_sidebar.Width, ClientSize.Height - _bottomBar.Height - logH, ClientSize.Width - _sidebar.Width, logH);
                _logPanel.BringToFront();
            }
            _mainArea.Padding = new Padding(0, 0, 0, logH);
        }

        // ── TOP BAR ───────────────────────────────────────────────────────
        private void buildTopBar()
        {
            _topBar = new Panel { BackColor = theme.surface, Height = Dpi.S(60), Dock = DockStyle.Top };
            _topBar.Paint += (s, e) =>
            {
                using var p = new Pen(theme.border);
                e.Graphics.DrawLine(p, 0, _topBar.Height - 1, _topBar.Width, _topBar.Height - 1);
                // Subtle gold top accent bar (like website nav)
                using var bar = new SolidBrush(Color.FromArgb(30, theme.accent));
                e.Graphics.FillRectangle(bar, 0, 0, _topBar.Width, Dpi.S(2));
            };

            _adminBadge = uiHelpers.lbl("⚠  Not running as Administrator — some tweaks may fail", theme.mono(7.5f), theme.warning, 18, 44);

            var ghLink = new flatButton("⭐  GITHUB ↗", theme.accent) { Size = new Size(Dpi.S(115), Dpi.S(30)), Font = theme.mono(7.5f, true) };
            ghLink.Click += (s, e) => proc.open(appVersion.repoUrl);

            // Shown only when the launch-time GitHub check finds a newer release
            _updateBadge = new Label
            {
                Font = theme.mono(7.5f, true), ForeColor = theme.accent, BackColor = Color.FromArgb(30, theme.accent),
                AutoSize = true, Padding = new Padding(Dpi.S(6), Dpi.S(4), Dpi.S(6), Dpi.S(4)), Cursor = Cursors.Hand, Visible = false
            };
            _updateBadge.Click += (s, e) => proc.open(appVersion.repoUrl + "/releases/latest");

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
                _adminBadge, _updateBadge, _driftBadge, ghLink
            });
        }

        private flatButton _ghLink;

        private void positionTopRight()
        {
            if (_ghLink == null) return;
            _ghLink.Location      = new Point(_topBar.Width - _ghLink.Width - Dpi.S(16), (_topBar.Height - _ghLink.Height) / 2);
            _updateBadge.Location = new Point(_ghLink.Left - _updateBadge.Width - Dpi.S(10), (_topBar.Height - _updateBadge.Height) / 2);
            int left = _updateBadge.Visible ? _updateBadge.Left : _ghLink.Left;
            _driftBadge.Location  = new Point(left - _driftBadge.Width - Dpi.S(10), (_topBar.Height - _driftBadge.Height) / 2);
        }

        // ── SIDEBAR ───────────────────────────────────────────────────────
        private void buildSidebar()
        {
            // AutoScroll: with 14 category buttons plus the Select All/None row, the stack is taller
            // than the sidebar at minimum window height — without it the bottom entries clip off-screen.
            _sidebar = new Panel { BackColor = theme.surface, Width = Dpi.S(210), AutoScroll = true, Dock = DockStyle.Left };
            _sidebar.Paint += (s, e) =>
            {
                using var p = new Pen(theme.border);
                e.Graphics.DrawLine(p, _sidebar.Width - 1, 0, _sidebar.Width - 1, _sidebar.Height);
                // Subtle purple gradient at top — matches website section hero
                using var grad = new LinearGradientBrush(new Rectangle(0, 0, _sidebar.Width, Dpi.S(80)),
                    Color.FromArgb(18, theme.skyPurple), Color.Transparent, LinearGradientMode.Vertical);
                e.Graphics.FillRectangle(grad, 0, 0, _sidebar.Width, Dpi.S(80));
            };

            // "// CATEGORIES" — website section-label mono style with gold accent
            _sidebar.Controls.Add(uiHelpers.lbl("// CATEGORIES", theme.mono(7f, true), theme.accent, 14, 14));

            int y = Dpi.S(38);
            foreach (var cat in sidebarCategories)
            {
                if (cat is "Startup" or "History" or "Driver Cleanup")
                {
                    _sidebar.Controls.Add(new Panel { BackColor = theme.border, Bounds = new Rectangle(Dpi.S(8), y + Dpi.S(2), Dpi.S(194), 1) });
                    y += Dpi.S(10);
                }
                var btn = makeSidebarBtn(cat);
                btn.SetBounds(Dpi.S(8), y, Dpi.S(194), Dpi.S(36));
                _sidebar.Controls.Add(btn);
                y += Dpi.S(38);
            }

            y += Dpi.S(8);
            var selAll  = new flatButton("✔ Select All", theme.accent)  { Bounds = new Rectangle(Dpi.S(8),   y, Dpi.S(92), Dpi.S(28)) };
            var selNone = new flatButton("✘ None",       theme.surface2) { Bounds = new Rectangle(Dpi.S(108), y, Dpi.S(94), Dpi.S(28)) };
            selAll.Click  += (s, e) => setAllInView(true);
            selNone.Click += (s, e) => setAllInView(false);
            _sidebar.Controls.AddRange(new Control[] { selAll, selNone });
        }

        private static string emoji(string cat) => catEmoji.TryGetValue(cat, out var em) ? em : "📦";

        private Button makeSidebarBtn(string cat)
        {
            var btn = new Button
            {
                Text = $"  {emoji(cat)}  {cat}", TextAlign = ContentAlignment.MiddleLeft,
                FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Tag = cat
            };
            btn.FlatAppearance.BorderSize = 0;
            styleSidebarBtn(btn);

            // Badge paint — small pill with the selection count on the right
            btn.Paint += (s, e) =>
            {
                int count = _tiles.Count(t => t.isChecked && (cat == "All" || t.entry.category == cat));
                if (count == 0) return;

                bool   active = cat == _activeCategory;
                string badge  = count.ToString();
                var    font   = theme.ui(7.5f, true);
                var    g      = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                SizeF sz = g.MeasureString(badge, font);
                int pw = (int)sz.Width + Dpi.S(10), ph = Dpi.S(16), px = btn.Width - pw - Dpi.S(8), py = (btn.Height - ph) / 2;
                using var pill = new SolidBrush(active ? theme.accent : Color.FromArgb(50, theme.accent));
                g.fillRoundedRect(pill, px, py, pw, ph, ph / 2);
                using var text = new SolidBrush(active ? theme.accentText : theme.accent);
                g.DrawString(badge, font, text, px + (pw - sz.Width) / 2f, py + (ph - sz.Height) / 2f);
            };

            btn.Click += (s, e) =>
            {
                _activeCategory = cat;
                clearSearch();
                refreshSidebar();
                if (cat == "History")                        showView(_histPanel, buildHistoryContent);
                else if (_tabs.TryGetValue(cat, out var tab)) showView(tab, tab.activate);
                else                                          populateGrid(cat);
            };
            return btn;
        }

        private void styleSidebarBtn(Button btn)
        {
            bool active   = (string)btn.Tag == _activeCategory;
            btn.BackColor = active ? theme.accent : Color.Transparent;
            btn.ForeColor = active ? theme.accentText : theme.textDim;
            btn.Font      = theme.mono(8f, active);
            btn.FlatAppearance.MouseOverBackColor = active ? theme.accentHov : theme.surface2;
        }

        private void refreshSidebar()
        {
            foreach (var btn in _sidebar.Controls.OfType<Button>().Where(b => b.Tag is string)) styleSidebarBtn(btn);
        }

        // ── MAIN AREA ─────────────────────────────────────────────────────
        private void buildMainArea()
        {
            _mainArea = new Panel { BackColor = theme.bg, Dock = DockStyle.Fill };
            buildSearchBar();

            _tileGrid = new FlowLayoutPanel { AutoScroll = true, BackColor = theme.bg, Padding = new Padding(Dpi.S(12)), Dock = DockStyle.Fill };
            _tileGrid.HorizontalScroll.Enabled = false;
            _tileGrid.HorizontalScroll.Visible = false;
            // Stock FlowLayoutPanel isn't double-buffered; with ~90 tiles repainting at once
            // (Select All / None) that can flash the grid mid-redraw. DoubleBuffered is protected.
            typeof(Panel).GetProperty("DoubleBuffered", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(_tileGrid, true);

            _histPanel = new Panel { AutoScroll = true, BackColor = theme.bg, Padding = new Padding(Dpi.S(20)), Dock = DockStyle.Fill, Visible = false };
            _tabs = new()
            {
                ["Startup"]        = new startupTab(),
                ["Services"]       = new servicesTab(),
                ["Driver Cleanup"] = new driverCleanupTab(),
                ["Clean"]          = new cleanPanel(),
            };
            // CornClean reports through the bottom bar's status label and progress bar
            if (_tabs["Clean"] is cleanPanel clean)
            {
                clean.statusChanged   += setStatus;
                clean.progressChanged += setProgress;
            }

            _mainArea.Controls.Add(_histPanel);
            _mainArea.Controls.AddRange(_tabs.Values.ToArray<Control>());
            _mainArea.Controls.Add(_tileGrid);
            _mainArea.Controls.Add(_searchBar);   // add last so it docks on top
        }

        private void buildSearchBar()
        {
            _searchBar = new Panel { BackColor = theme.surface, Height = Dpi.S(88), Dock = DockStyle.Top };
            uiHelpers.bottomBorder(_searchBar);

            // ── Row 1: search box
            var searchIcon = new Label
            {
                Text = "🔍", Font = theme.f("Segoe UI Emoji", 11f), BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(Dpi.S(28), Dpi.S(32)), Location = new Point(Dpi.S(10), Dpi.S(8))
            };

            _searchBox = new TextBox
            {
                Font = theme.ui(10f), ForeColor = theme.textSec, BackColor = theme.card, BorderStyle = BorderStyle.None,
                Location = new Point(Dpi.S(42), Dpi.S(14)), Height = Dpi.S(24), Width = Dpi.S(280), Text = searchHint
            };
            _searchBox.Enter += (s, e) =>
            {
                if (!_searchHasPlaceholder) return;
                _searchHasPlaceholder = false;
                _searchBox.Text       = "";
                _searchBox.ForeColor  = theme.textPri;
            };
            _searchBox.Leave += (s, e) => { if (string.IsNullOrWhiteSpace(_searchBox.Text)) resetSearchBox(); };
            _searchBox.TextChanged += (s, e) =>
            {
                if (_searchHasPlaceholder) return;
                _searchQuery = _searchBox.Text.Trim().ToLower();
                _clearSearchBtn.Visible = _searchQuery.Length > 0;
                applySearchFilter();
            };

            _clearSearchBtn = new flatButton("✕", theme.surface2)
            {
                Size = new Size(Dpi.S(22), Dpi.S(22)), Location = new Point(Dpi.S(326), Dpi.S(11)),
                Font = theme.ui(8f), ForeColor = theme.textSec, Visible = false
            };
            _clearSearchBtn.Click += (s, e) => clearSearch();

            var rowDivider = new Panel
            {
                BackColor = theme.border, Bounds = new Rectangle(0, Dpi.S(42), _searchBar.Width, 1),
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };

            // ── Row 2: preset strip (FlowLayoutPanel — auto-reflows, DPI-safe)
            var presetStrip = new FlowLayoutPanel
            {
                BackColor = Color.Transparent, WrapContents = false,
                Bounds = new Rectangle(0, Dpi.S(43), _searchBar.Width, Dpi.S(44)),
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };
            _searchBar.SizeChanged += (s, e) => rowDivider.Width = presetStrip.Width = _searchBar.Width;
            presetStrip.Controls.Add(new Label
            {
                Text = "PRESETS", Font = theme.mono(6.5f, true), ForeColor = theme.accent, BackColor = Color.Transparent,
                AutoSize = true, Margin = new Padding(Dpi.S(8), Dpi.S(15), Dpi.S(4), 0)
            });

            flatButton makePreset(string label, string key, Color fg, Color bg, Color border, Color hover, int gap = 4)
            {
                var b = new flatButton(label, bg)
                {
                    Size      = new Size(TextRenderer.MeasureText(label, theme.ui(8.5f)).Width + Dpi.S(20), Dpi.S(28)),
                    Margin    = new Padding(0, Dpi.S(7), Dpi.S(gap), 0),
                    ForeColor = fg
                };
                b.FlatAppearance.BorderColor        = border;
                b.FlatAppearance.MouseOverBackColor = hover;
                if (key != "LaptopMenu") b.Click += (s, e) => applyPreset(key);   // that one opens the tier menu instead
                return b;
            }

            // Laptop is three presets behind one button — a small menu picks the tier
            var laptopMenu = new ContextMenuStrip { BackColor = theme.surface2, ForeColor = theme.textPri, ShowImageMargin = false, Font = theme.ui(8.5f) };
            foreach (var (text, key) in new[]
            {
                ("🔋  Light — invisible tweaks only",              "LaptopLight"),
                ("💻  Balanced — the everyday battery set",        "Laptop"),
                ("🪫  Max battery — also dims screen & blocks background apps", "LaptopMax"),
            })
                laptopMenu.Items.Add(text, null, (s, e) => applyPreset(key));

            var lime = Color.FromArgb(204, 255, 0);
            foreach (var (label, key) in new[]
            {
                ("⭐ Recommended", "Recommended"), ("🎮 Gaming PC", "Gaming"), ("🔒 Privacy", "Privacy"),
                ("🛡 Security", "Security"), ("🪶 Minimal", "Minimal"), ("💻 Laptop ▾", "LaptopMenu"),
                ("🧹 Clean Install", "CleanInstall"), ("🔬 Dev Machine", "DevMachine"),
            })
            {
                var btn = makePreset(label, key, theme.accent, theme.surface2, lime, Color.FromArgb(30, lime));
                if (key == "LaptopMenu")
                {
                    btn.Click += (s, e) => laptopMenu.Show(btn, new Point(0, btn.Height));
                    btn.Disposed += (s, e) => laptopMenu.Dispose();
                }
                presetStrip.Controls.Add(btn);
            }
            // Nuclear stays red — intentionally different to signal danger
            presetStrip.Controls.Add(makePreset("☢ Nuclear", "Nuclear", theme.danger, Color.FromArgb(45, 20, 20),
                Color.FromArgb(100, 40, 40), Color.FromArgb(60, 30, 30), gap: 8));

            _searchBar.Controls.AddRange(new Control[] { searchIcon, _searchBox, _clearSearchBtn, rowDivider, presetStrip });
        }

        private bool matches(tweakEntry e) =>
            _searchQuery.Length == 0 ||
            new[] { e.name, e.description, e.category, e.whatItChanges }.Any(f => f?.ToLower().Contains(_searchQuery) == true);

        // Hides non-matching tiles, and any section header left with no visible tile under it
        private void applySearchFilter()
        {
            sectionHeader header = null;
            bool headerHasHit = false;
            foreach (Control c in _tileGrid.Controls)
            {
                if (c is sectionHeader hdr)
                {
                    if (header != null) header.Visible = headerHasHit;
                    (header, headerHasHit) = (hdr, false);
                }
                else if (c is tweakTile tile)
                {
                    bool match = !tile.hiddenByHardware && matches(tile.entry);
                    tile.Visible  = match;
                    headerHasHit |= match;
                }
            }
            if (header != null) header.Visible = headerHasHit;
            updateSelCount();
        }

        private void resetSearchBox()
        {
            _searchHasPlaceholder = true;   // set BEFORE Text so TextChanged ignores it
            _searchBox.Text       = searchHint;
            _searchBox.ForeColor  = theme.textSec;
        }

        private void clearSearch()
        {
            _searchQuery = "";
            resetSearchBox();
            _clearSearchBtn.Visible = false;
            applySearchFilter();
        }

        // Presets and profile imports span every category — switch to All first, otherwise one
        // clicked while viewing e.g. "Gaming" would only touch the tiles on screen.
        private void showAllTweaks()
        {
            if (_activeCategory == "All") return;
            _activeCategory = "All";
            refreshSidebar();
            populateGrid("All");
        }

        private void applyPreset(string preset)
        {
            showAllTweaks();
            clearSearch();

            bool hasBattery = hardware.hasBattery;

            // Recommended + privacy/responsiveness/security + the Laptop tweaks up to a tier, minus
            // anything that trades battery for speed (or breaks hibernate-on-critical), and minus
            // cosmetic or security-trading tiles that have nothing to do with battery life.
            bool laptopPick(tweakEntry e, int maxTier) =>
                (e.defaultOn || e.category is "Privacy" or "Responsiveness" or "Security" or "Laptop")
                && !tweakCatalog.costsBattery(e.tweakKey)
                && e.tweakKey is not ("Resp_VerboseStatus" or "Adv_DynamicTick" or "Game_HAGS" or
                    "Priv_SmartScreen" or "Priv_OneDrive" or "Resp_ThisPC" or "Resp_TaskbarClean" or "Sec_ShowExt" or
                    "Resp_ClockSeconds" or "Resp_LastActiveClick" or "Resp_NoLockScreen" or "Resp_SettingsHome" or
                    "Resp_ContextCleanup" or "Resp_HideGallery" or "Resp_FolderType" or
                    // Things a laptop actually needs: the webcam for calls (new Teams is a Store app), location for
                    // time zone and Find my device, Teredo for some games' NAT traversal. Search stays on —
                    // Lap_IndexOnBattery pauses indexing on battery instead of killing the indexer.
                    "Priv_Camera" or "Priv_Location" or "Priv_HostsBlock" or "Sec_Teredo" or "Perf_WSearch")
                && (e.category != "Laptop" || laptopTiers.of(e.tweakKey) is > 0 && laptopTiers.of(e.tweakKey) <= maxTier);

            string noBattery = "Laptop — note: no battery detected, the battery-only settings won't do anything on this PC";
            (Func<tweakEntry, bool> pick, string msg, Color col) p = preset switch
            {
                "Recommended" => (e => tweakCatalog.recommendedOn(e, hasBattery),
                    hasBattery ? "Recommended (laptop: skipped the tweaks that cost battery life)" : "Recommended (safe defaults)", theme.accent),
                // Net_DoH swaps your DNS provider — nothing to do with gaming. Fast Startup off gives a true cold boot
                "Gaming" => (e => (e.defaultOn || e.category is "Gaming" or "Network" || e.tweakKey == "Perf_FastStartup")
                                  && e.tweakKey != "Net_DoH",
                    "Gaming PC (recommended + gaming + network)", theme.success),
                // OneDrive sync is a workflow decision, not a privacy default — it's Clean Install / Nuclear only
                "Privacy" => (e => (tweakCatalog.recommendedOn(e, hasBattery) || e.category == "Privacy") && e.tweakKey != "Priv_OneDrive",
                    "Privacy (recommended + all privacy tweaks)", Color.FromArgb(168, 85, 247)),
                // A Security preset must not weaken security: no SmartScreen-off, and no hosts-file block (Defender flags it as a hijack)
                "Security" => (e => (tweakCatalog.recommendedOn(e, hasBattery) || e.category == "Security") && e.tweakKey is not ("Priv_SmartScreen" or "Priv_HostsBlock"),
                    "Security (recommended + all security tweaks)", Color.FromArgb(16, 185, 129)),
                // Everything except Bloatware (irreversible), Advanced (risky) and Laptop (use the Laptop preset)
                "Nuclear" => (e => e.category is not ("Bloatware" or "Advanced" or "Laptop"),
                    "Nuclear — all tweaks except Bloatware, Advanced & Laptop", theme.danger),
                // Only the lightest, safest tweaks — responsiveness + privacy basics
                "Minimal" => (e => e.tweakKey is
                        "Resp_MenuDelay" or "Resp_AppKill" or "Resp_ServiceKill" or
                        "Resp_AutoEndTasks" or "Resp_WinTips" or "Resp_SuggestedContent" or
                        "Priv_AdvertisingId" or "Priv_BingStart" or
                        "Priv_Feedback" or "Priv_AppTracking" or "Priv_Recall" or
                        "Perf_StartupDelay" or "Perf_VisualFX" or "Priv_CloudContent" or
                        "Resp_NagScreens" or "Priv_SearchCloud" or "Priv_ClickToDo",
                    "Minimal — safe UI & privacy tweaks only", theme.textSec),
                // Light: only the near-invisible battery tweaks — no privacy/responsiveness extras
                "LaptopLight" => (e => e.category == "Laptop" && laptopTiers.of(e.tweakKey) is > 0 and <= 1,
                    hasBattery ? "Laptop Light — invisible battery tweaks only" : noBattery,
                    hasBattery ? Color.FromArgb(125, 211, 252) : theme.warning),
                // Balanced: the everyday set. Lap_BackgroundApps and the brightness cap are Max-only (visible trade-offs)
                "Laptop" => (e => laptopPick(e, 2),
                    hasBattery ? "Laptop Balanced — battery-life tweaks + battery-safe privacy & responsiveness" : noBattery,
                    hasBattery ? Color.FromArgb(56, 189, 248) : theme.warning),
                "LaptopMax" => (e => laptopPick(e, 3),
                    hasBattery ? "Laptop Max battery — everything in Balanced, plus dimmer screen, passive cooling & no background Store apps" : noBattery,
                    hasBattery ? Color.FromArgb(14, 165, 233) : theme.warning),
                "CleanInstall" => (e => (e.category is "Bloatware" or "Privacy"
                        || e.tweakKey is "Sec_Defender" or "Sec_NetBIOS" or "Sec_RDP"
                                      or "Resp_WinTips" or "Resp_SuggestedContent" or "Perf_StartupDelay"
                                      or "Resp_NagScreens" or "Resp_NoForcedRestart" or "Resp_ThisPC" or "Resp_TaskbarClean"
                                      or "Perf_ReservedStorage" or "Sec_ShowExt" or "Sec_LLMNR" or "Sec_Firewall"
                                      or "Sec_DefenderPUA" or "Sec_PS2" or "Sec_RemoteAssist")
                        && e.tweakKey != "Priv_SmartScreen",
                    "Clean Install — bloatware removed, telemetry killed, baseline secured", Color.FromArgb(52, 211, 153)),
                "DevMachine" => (e => (e.category is "Performance" or "Responsiveness" or "Network"
                        || e.tweakKey is "Adv_DynamicTick" or "Adv_TRIM"
                                      or "Priv_Telemetry" or "Priv_TelemetryTasks" or "Priv_DiagTrack"
                                      or "Priv_Feedback" or "Priv_WER" or "Game_CPUPriority"
                                      or "Priv_AppCompatTelemetry" or "Sec_ShowExt")
                        // Net_DoH would swap the DNS provider (breaks VPN / split-DNS); ReservedStorage matters when a dev disk fills
                        && e.tweakKey is not ("Perf_WSearch" or "Perf_Hibernate" or "Game_DVR" or "Game_HAGS"
                                              or "Game_FSO" or "Game_GameMode"
                                              or "Net_DoH" or "Perf_ReservedStorage" or "Resp_TaskbarClean"),
                    "Dev Machine — max performance, keeps Search & Hibernate", Color.FromArgb(167, 139, 250)),
                _ => throw new ArgumentOutOfRangeException(nameof(preset), preset, "Unknown preset")
            };

            foreach (var t in _tiles) t.isChecked = p.pick(t.entry);
            setStatus("Preset applied: " + p.msg, p.col);
            updateSelCount();
        }

        // Hides every full-page view in the main area, then shows the requested one.
        private void showView(Control view, Action init)
        {
            foreach (Control c in _mainArea.Controls) c.Visible = c == view;
            init?.Invoke();
        }

        private void populateGrid(string filter)
        {
            showView(_tileGrid, null);
            _searchBar.Visible = true;

            _tileGrid.SuspendLayout();
            uiHelpers.clearAndDispose(_tileGrid);
            _tiles.Clear();
            sectionHeader.resetIndex();

            foreach (var group in tweakCatalog.forCategory(filter).GroupBy(t => t.category).OrderBy(g => tweakCatalog.orderOf(g.Key)))
            {
                _tileGrid.Controls.Add(new sectionHeader(group.Key, emoji(group.Key)));
                foreach (var entry in group)
                {
                    // Restore whatever the user last set this tweak to; only fall back
                    // to defaultOn the first time a tile is ever created.
                    var tile = new tweakTile(entry)
                    {
                        isChecked = _selectionState.TryGetValue(entry.tweakKey, out var wasChecked) ? wasChecked : tweakCatalog.recommendedOn(entry, hardware.hasBattery)
                    };
                    // Applied by the app in a previous session
                    if (appliedState.isApplied(entry.tweakKey)) tile.setApplied(appliedSource.appliedByApp);
                    tile.checkedChanged += (s, e) =>
                    {
                        _selectionState[entry.tweakKey] = tile.isChecked;
                        updateSelCount();
                        setStatus("Ready", theme.textSec);
                    };
                    foreach (var c in tile.Controls.Cast<Control>().Prepend(tile))
                    {
                        c.MouseEnter += (s, e) => showTooltip(tile);
                        c.MouseLeave += (s, e) => hideTooltip();
                    }
                    _tiles.Add(tile);
                    _tileGrid.Controls.Add(tile);
                }
            }

            _tileGrid.ResumeLayout(true);
            applyHardwareState();   // also refreshes the counter; the slow probes re-run it once they finish
            _ = runDetectionScanAsync();
        }

        private void setAllInView(bool check)
        {
            _tileGrid.SuspendLayout();
            foreach (var t in _tiles.Where(t => t.Visible)) t.isChecked = check;
            _tileGrid.ResumeLayout(true);
            updateSelCount();
        }

        private void updateSelCount()
        {
            // Run applies every checked tile in the view — including ones a search is
            // hiding — so the counter must count those too, and call them out.
            var selected = _tiles.Where(t => t.isChecked).ToList();
            int hidden   = _searchQuery.Length == 0 ? 0 : selected.Count(t => !t.Visible);
            foreach (var btn in _sidebar.Controls.OfType<Button>()) btn.Invalidate();   // refresh count badges

            _selCountLabel.Text = selected.Count == 0
                ? "No tweaks selected"
                : $"{selected.Count} tweak{(selected.Count == 1 ? "" : "s")} selected" + (hidden > 0 ? $"  ({hidden} hidden by search)" : "");
            _undoBtn.Enabled    = !_isRunning && selected.Any(canUndo);
            _previewBtn.Enabled = !_isRunning && selected.Count > 0;
        }

        // Scans the live system state for each tile in the background. Tiles already applied by
        // the app keep that state; only unknown ones are checked against the live system. A new
        // grid cancels the previous scan instead of stacking another one on top of it.
        private async Task runDetectionScanAsync()
        {
            _scanCts?.Cancel();
            var cts      = _scanCts = new CancellationTokenSource();
            var snapshot = _tiles.ToList();
            try
            {
                await Task.Run(() =>
                {
                    foreach (var tile in snapshot)
                    {
                        if (cts.IsCancellationRequested) return;
                        string key = tile.entry.tweakKey;
                        if (appliedState.isApplied(key) || tweakDetector.check(key) != true) continue;
                        // Not persisted: saving it made the tile show "applied by app" (green) on the
                        // next launch, gated Undo on it, and stopped it ever being re-checked — so a
                        // setting you later changed back in Windows still read as applied. The scan
                        // re-runs on every grid build anyway.
                        BeginInvoke(new Action(() => tile.setApplied(appliedSource.detectedOnSystem)));
                    }
                });
            }
            catch (Exception ex) { sessionLog.write("DETECT SCAN", ex); }   // form closed mid-scan
            finally
            {
                if (_scanCts == cts) _scanCts = null;
                cts.Dispose();
            }
        }

        // ── HISTORY ───────────────────────────────────────────────────────
        private void buildHistoryContent()
        {
            _histPanel.SuspendLayout();
            uiHelpers.clearAndDispose(_histPanel);
            int w = _histPanel.ClientSize.Width;

            var topRow = new Panel
            {
                Bounds = new Rectangle(0, 0, w, Dpi.S(44)), BackColor = Color.Transparent,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            var clearBtn = new flatButton("Clear History", theme.danger)
            {
                Size = new Size(Dpi.S(120), Dpi.S(28)), Location = new Point(w - Dpi.S(124), Dpi.S(8)), ForeColor = Color.White,
                Anchor = AnchorStyles.Right | AnchorStyles.Top
            };
            clearBtn.Click += (s, e) =>
            {
                if (MessageBox.Show("Clear all run history?", "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                changeLog.clear();
                BeginInvoke(new Action(buildHistoryContent));   // rebuilding disposes this button — let its click finish first
            };
            topRow.Controls.AddRange(new Control[] { uiHelpers.lbl("// RUN HISTORY", theme.ui(9f, true), theme.textSec, 0, 13), clearBtn });
            _histPanel.Controls.Add(topRow);

            int y = Dpi.S(52);
            if (changeLog.entries.Count == 0)
                _histPanel.Controls.Add(uiHelpers.lbl("No runs recorded yet. Apply some tweaks to start tracking history.", theme.ui(10f), theme.textSec, 0, 62));

            foreach (var entry in changeLog.entries)
            {
                var card = new Panel
                {
                    Bounds = new Rectangle(0, y, w - Dpi.S(4), Dpi.S(86)), BackColor = theme.surface,
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
                };
                card.Paint += (s, e) =>
                {
                    using var pen    = new Pen(theme.border);
                    using var stripe = new SolidBrush(theme.accent);
                    e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
                    e.Graphics.FillRectangle(stripe, 0, 0, Dpi.S(3), card.Height);
                };

                string stats = $"✔ {entry.passed} succeeded   ✘ {entry.failed} failed" + (entry.restorePoint ? "   🛡 Restore Point" : "");
                card.Controls.AddRange(new Control[]
                {
                    uiHelpers.lbl(entry.timestamp,                   theme.ui(9f, true), theme.accent,   14, 10),
                    uiHelpers.lbl(entry.windowsVer,                  theme.ui(8.5f),     theme.textSec, 14, 28),
                    uiHelpers.lbl($"Categories: {entry.categories}", theme.ui(9f),       theme.textPri, 14, 46),
                    uiHelpers.lbl(stats, theme.ui(9f, true), entry.failed == 0 ? theme.success : theme.warning, 14, 64),
                });

                var details = entry.details ?? new();   // null when hand-edited JSON drops the field
                if (details.Count > 0)
                {
                    var dl = uiHelpers.lbl(string.Join("  ·  ", details.Take(8)) + (details.Count > 8 ? $"  … +{details.Count - 8} more" : ""),
                                           theme.f("Consolas", 7.5f), theme.textSec, 14, 82, 30);
                    dl.Width = card.Width - Dpi.S(30);
                    card.Controls.Add(dl);
                    card.Height = Dpi.S(118);
                }

                _histPanel.Controls.Add(card);
                y += card.Height + Dpi.S(8);
            }
            _histPanel.ResumeLayout(true);
        }

        // ── BOTTOM BAR ────────────────────────────────────────────────────
        private void buildBottomBar()
        {
            _bottomBar = new Panel { BackColor = theme.surface, Height = Dpi.S(136), Dock = DockStyle.Bottom };
            _bottomBar.Paint += (s, e) =>
            {
                using var p = new Pen(theme.border);
                e.Graphics.DrawLine(p, 0, 0, _bottomBar.Width, 0);
            };

            _progInner = new Panel { BackColor = theme.accent, Size = new Size(0, Dpi.S(6)) };
            _progOuter = new Panel { BackColor = theme.border, Location = new Point(Dpi.S(16), Dpi.S(12)), Size = new Size(Dpi.S(500), Dpi.S(6)) };
            _progOuter.Controls.Add(_progInner);

            _statusLabel   = uiHelpers.lbl("Ready",              null, theme.textDim, 16, 24);
            _selCountLabel = uiHelpers.lbl("No tweaks selected", null, theme.textDim, 16, 46);

            _restoreChk = new CheckBox
            {
                Text = "🛡 Create Restore Point before running", ForeColor = theme.textDim, BackColor = Color.Transparent,
                Checked = true, AutoSize = true, Location = new Point(Dpi.S(16), Dpi.S(92)), FlatStyle = FlatStyle.Flat
            };
            _restoreChk.FlatAppearance.BorderColor        = theme.border;
            _restoreChk.FlatAppearance.CheckedBackColor   = theme.accent;
            _restoreChk.FlatAppearance.MouseOverBackColor = theme.surface;

            _undoBtn = new flatButton("↩ Undo Selected", theme.surface2) { Size = new Size(Dpi.S(150), Dpi.S(36)), Enabled = false };
            _undoBtn.Click += onUndoClicked;

            // Dry run: lists every registry value, command and power setting the selection would change
            _previewBtn = new flatButton("👁 Preview Changes", theme.surface2) { Size = new Size(Dpi.S(150), Dpi.S(26)), ForeColor = theme.textSec, Enabled = false };
            _previewBtn.Click += onPreviewClicked;

            var clearBtn = new flatButton("Clear Selection", theme.surface2) { Size = new Size(Dpi.S(130), Dpi.S(36)) };
            clearBtn.Click += (s, e) => setAllInView(false);

            _runBtn = new flatButton(runText, theme.accent) { Size = new Size(Dpi.S(165), Dpi.S(36)), Font = theme.mono(8.5f, true) };
            _runBtn.Click += onRunClicked;

            var logToggle = new flatButton("📋 Log", theme.surface2) { Size = new Size(Dpi.S(70), Dpi.S(26)) };
            logToggle.Click += (s, e) => { _logPanel.Visible = !_logPanel.Visible; layoutAll(); };

            // Shell/UI tweaks (visual effects, menu delay, taskbar icons) only need Explorer
            // restarted — this makes those feel instant instead of waiting on a full reboot.
            var explorerBtn = new flatButton("⟳ Restart Explorer", theme.surface2) { Size = new Size(Dpi.S(140), Dpi.S(26)), ForeColor = theme.textSec };
            explorerBtn.Click += (s, e) =>
            {
                if (MessageBox.Show(
                        "Restart Windows Explorer now?\n\nThe taskbar and open folder windows " +
                        "will briefly disappear and come back. Unsaved work in other apps is not affected.",
                        "Restart Explorer", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    restartExplorer();
            };

            // Drops the "God Mode" (All Tasks) folder on the desktop — every Control Panel setting in one list
            var godModeBtn = new flatButton("🛠 God Mode", theme.surface2) { Size = new Size(Dpi.S(110), Dpi.S(26)), ForeColor = theme.textSec };
            godModeBtn.Click += (s, e) => onGodModeClicked();

            // Amber badge listing exactly what's waiting on a reboot / Explorer
            // restart after a run — click it for the full tweak list.
            _rebootBadge = new Label
            {
                Font = theme.mono(7.5f, true), ForeColor = theme.warning, BackColor = Color.FromArgb(30, theme.warning),
                AutoSize = true, Padding = new Padding(Dpi.S(6), Dpi.S(3), Dpi.S(6), Dpi.S(3)), Location = new Point(Dpi.S(16), Dpi.S(66)),
                Cursor = Cursors.Hand, Visible = false
            };
            _rebootBadge.Click += (s, e) =>
            {
                string msg = (_pendingReboot.Count   > 0 ? "Waiting on a REBOOT:" + bullets(_pendingReboot) + "\n\n" : "")
                           + (_pendingSignOut.Count  > 0 ? "Waiting on a SIGN-OUT:" + bullets(_pendingSignOut) + "\n\n" : "")
                           + (_pendingExplorer.Count > 0 ? "Waiting on an EXPLORER RESTART:" + bullets(_pendingExplorer) : "");
                if (msg.Length > 0)
                    MessageBox.Show(msg.TrimEnd(), "Pending Changes", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            var exportBtn = new flatButton("↑ Export Profile", theme.surface2) { Size = new Size(Dpi.S(130), Dpi.S(36)) };
            exportBtn.Click += (s, e) => tweakProfile.export(_tiles.Where(t => t.isChecked).Select(t => t.entry.tweakKey));

            var importBtn = new flatButton("↓ Import Profile", theme.surface2) { Size = new Size(Dpi.S(130), Dpi.S(36)) };
            importBtn.Click += (s, e) =>
            {
                var keys = tweakProfile.import();
                if (keys == null) return;
                selectOnly(keys);   // import already swapped retired keys for their replacements
                setStatus($"Profile imported — {_tiles.Count(t => t.isChecked)} tweaks selected.", theme.accent);
            };

            _lockWhileRunning = new Control[] { clearBtn, exportBtn, importBtn };

            _bottomBar.SizeChanged += (s, e) =>
            {
                int r = _bottomBar.Width - Dpi.S(16), y = Dpi.S(82);
                _runBtn.Location     = new Point(r - Dpi.S(160), y);
                clearBtn.Location    = new Point(r - Dpi.S(300), y);
                _undoBtn.Location    = new Point(r - Dpi.S(460), y);
                exportBtn.Location   = new Point(r - Dpi.S(606), y);
                importBtn.Location   = new Point(r - Dpi.S(750), y);
                logToggle.Location   = new Point(r - Dpi.S(76), Dpi.S(12));
                explorerBtn.Location = new Point(r - Dpi.S(76) - Dpi.S(6) - explorerBtn.Width, Dpi.S(12));
                godModeBtn.Location  = new Point(explorerBtn.Left - Dpi.S(6) - godModeBtn.Width, Dpi.S(12));
                _previewBtn.Location = new Point(godModeBtn.Left - Dpi.S(6) - _previewBtn.Width, Dpi.S(12));
                _progOuter.Width     = Math.Max(Dpi.S(160), _previewBtn.Left - Dpi.S(12) - _progOuter.Left);
            };

            _bottomBar.Controls.AddRange(new Control[]
            {
                _progOuter, _statusLabel, _selCountLabel, _rebootBadge, _restoreChk,
                _undoBtn, clearBtn, exportBtn, importBtn, _runBtn, logToggle, explorerBtn, godModeBtn, _previewBtn
            });
        }

        private static string bullets(IEnumerable<string> items) => "\n  • " + string.Join("\n  • ", items);

        private void buildLogPanel()
        {
            var bg = Color.FromArgb(8, 8, 20);
            _logBox = new darkRichTextBox
            {
                BackColor = bg, ForeColor = Color.FromArgb(180, 200, 255), BorderStyle = BorderStyle.None, ReadOnly = true,
                Font = theme.f("Consolas", 8.5f), Dock = DockStyle.Fill, ScrollBars = RichTextBoxScrollBars.Vertical
            };
            _logPanel = new Panel { BackColor = bg, Visible = false, Height = Dpi.S(180) };

            var hdr = new Panel { Dock = DockStyle.Top, Height = Dpi.S(26), BackColor = theme.surface };
            var closeBtn = new flatButton("✕", theme.surface) { Size = new Size(Dpi.S(24), Dpi.S(24)), Font = theme.ui(8f), ForeColor = theme.textSec };
            closeBtn.Click += (s, e) => { _logPanel.Visible = false; layoutAll(); };
            hdr.SizeChanged += (s, e) => closeBtn.Location = new Point(hdr.Width - Dpi.S(26), Dpi.S(1));
            hdr.Controls.AddRange(new Control[] { uiHelpers.lbl("// OUTPUT LOG", theme.mono(7.5f, true), theme.textSec, 10, 6), closeBtn });

            _logPanel.Controls.Add(_logBox);
            _logPanel.Controls.Add(hdr);
        }

        // ── TOOLTIP ───────────────────────────────────────────────────────
        private void buildTooltip()
        {
            _ttTitle = new Label
            {
                Font = theme.f("Segoe UI Semibold", 9f), ForeColor = theme.textPri, BackColor = Color.Transparent,
                Location = new Point(Dpi.S(20), Dpi.S(10)), Size = new Size(Dpi.S(268), Dpi.S(18)),
                UseMnemonic = false   // "Inking & Typing" etc. — the & was being eaten as a mnemonic
            };
            _ttWhat = new Label
            {
                Font = theme.f("Consolas", 7.5f), ForeColor = theme.textSec, BackColor = Color.Transparent,
                Location = new Point(Dpi.S(20), Dpi.S(32)), Size = new Size(Dpi.S(268), Dpi.S(120)), UseMnemonic = false
            };
            _tooltip = new Panel { BackColor = Color.FromArgb(13, 12, 28), Size = new Size(Dpi.S(300), 0), Visible = false };
            _tooltip.Paint += (s, e) =>
            {
                using var pen = new Pen(Color.FromArgb(80, theme.accent), 1f);
                e.Graphics.DrawRectangle(pen, 0, 0, _tooltip.Width - 1, _tooltip.Height - 1);
                using var bar = new SolidBrush(theme.accent);
                e.Graphics.FillRectangle(bar, 0, 0, Dpi.S(3), _tooltip.Height);
            };
            _tooltip.Controls.AddRange(new Control[] { _ttTitle, _ttWhat });

            // Hide timer — small delay so moving between tiles doesn't flicker
            _ttHideTimer = new System.Windows.Forms.Timer { Interval = 120 };
            _ttHideTimer.Tick += (s, e) => { _ttHideTimer.Stop(); _tooltip.Visible = false; };

            Controls.Add(_tooltip);
            _tooltip.BringToFront();
        }

        // Live "what is it set to right now" lines for power-plan tweaks. Read off the UI thread the
        // first time a tile is hovered, cached until the next run/undo. "" = nothing to show.
        private readonly Dictionary<string, string> _nowCache = new();
        private readonly HashSet<string> _nowPending = new();
        private tweakTile _ttTile;

        private async void loadCurrentValueAsync(string key)
        {
            if (!_nowPending.Add(key)) return;
            try
            {
                string now = await Task.Run(() => tweakDetector.currentSummary(key));
                _nowCache[key] = now ?? "";
                if (_ttTile?.entry.tweakKey == key && _tooltip.Visible) showTooltip(_ttTile);
            }
            catch (Exception ex) { sessionLog.write("TOOLTIP NOW", ex); }   // form closed mid-read
            finally { _nowPending.Remove(key); }
        }

        private void showTooltip(tweakTile tile)
        {
            _ttHideTimer.Stop();
            string raw = tile.entry.whatItChanges;
            if (string.IsNullOrEmpty(raw)) return;

            _ttTile       = tile;
            _ttTitle.Text = tile.entry.name;
            // First line is the command / registry change, the rest explains it
            int split = raw.IndexOf('\n');
            _ttWhat.Text = split < 0 ? raw : raw[..split].Trim() + "\n\n" + raw[(split + 1)..].Trim();

            if (tile.unavailableReason != null) _ttWhat.Text += "\n\n⛔ Not available here: " + tile.unavailableReason;
            else if (tweakEngine.powerTweaks.ContainsKey(tile.entry.tweakKey))
            {
                string side = tile.entry.tweakKey.StartsWith("Lap_", StringComparison.Ordinal) ? "battery" : "plugged in";
                if (_nowCache.TryGetValue(tile.entry.tweakKey, out string now)) { if (now.Length > 0) _ttWhat.Text += $"\n\nNow ({side}): " + now; }
                else loadCurrentValueAsync(tile.entry.tweakKey);
            }
            using (var g = _ttWhat.CreateGraphics())
                _ttWhat.Height = Math.Max((int)g.MeasureString(_ttWhat.Text, _ttWhat.Font, _ttWhat.Width).Height + Dpi.S(8), Dpi.S(30));
            _tooltip.Height = _ttWhat.Bottom + Dpi.S(16);

            // Right of the tile, flipped left if it would overflow; clamped above the bottom bar,
            // and below the top bar (a tall tooltip on a short window used to go off the top)
            Point pt = PointToClient(tile.PointToScreen(Point.Empty));
            int x = pt.X + tile.Width + Dpi.S(6);
            if (x + _tooltip.Width > ClientSize.Width - Dpi.S(10)) x = pt.X - _tooltip.Width - Dpi.S(6);
            int y = Math.Min(pt.Y, ClientSize.Height - _bottomBar.Height - _tooltip.Height - Dpi.S(10));
            y = Math.Max(y, _topBar.Bottom + Dpi.S(4));

            _tooltip.Location = new Point(x, y);
            _tooltip.Visible  = true;
            _tooltip.BringToFront();
        }

        private void hideTooltip() => _ttHideTimer.Start();

        // ── RUN / UNDO ────────────────────────────────────────────────────
        private void setRunning(bool running, string runText = null)
        {
            _isRunning      = running;
            if (!running) _nowCache.Clear();   // a run/undo just changed the power plan — re-read the tooltip values
            _runBtn.Enabled = !running;
            if (runText != null) _runBtn.Text = runText;
            // Switching category, applying a preset or importing a profile mid-run rebuilt the grid
            // and disposed the tiles the run loop was still updating and scrolling to.
            _sidebar.Enabled = _searchBar.Enabled = !running;
            foreach (var c in _lockWhileRunning) c.Enabled = !running;
            updateSelCount();   // also gates Undo on _isRunning
            if (!running && _dpiCheck != null) BeginInvoke(_dpiCheck);   // a DPI rebuild may have been postponed
        }

        private async void onRunClicked(object sender, EventArgs e)
        {
            if (_isRunning) return;

            var selected = _tiles.Where(t => t.isChecked).OrderBy(t => tweakCatalog.orderOf(t.entry.category)).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("Please select at least one tweak to run.", "Nothing selected", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            setRunning(true, "⏳ Running...");
            var results = new List<tweakEngine.tweakResult>();
            var tileOk  = new Dictionary<tweakTile, bool>();
            List<string> needReboot = new(), needSignOut = new(), needExplorer = new();
            int ran = 0;
            try
            {
                tweakEngine.clearResults();
                bool rpCreated = false;
                if (_restoreChk.Checked)
                {
                    var rp = await createRestorePointAsync();
                    if (rp == null)
                    {
                        appendLog("✘ Run cancelled — no restore point.");
                        setStatus("Run cancelled.", theme.textSec);
                        return;
                    }
                    rpCreated = rp.status == tweakEngine.restorePointStatus.created;
                }

                setProgress(0, selected.Count);
                try
                {
                    await Task.Run(() =>
                    {
                        string lastCat = null;
                        foreach (var tile in selected)
                        {
                            var entry = tile.entry;
                            Invoke(new Action(() =>
                            {
                                if (entry.category != lastCat)
                                {
                                    if (lastCat != null) appendLog(rule);
                                    appendLog($"┌─ {entry.category.ToUpper()}");
                                }
                                // Mark the tile as running right before it executes (not all at once up front)
                                tile.setStatus(tileStatus.running);
                                setProgress(ran + 1, selected.Count);
                                setStatus($"[{ran + 1}/{selected.Count}]  {entry.category} → {entry.name}", theme.warning);
                                appendLog($"  → {entry.name}…");
                                _tileGrid.ScrollControlIntoView(tile);
                            }));
                            lastCat = entry.category;

                            var res = tweakEngine.apply(entry);
                            results.AddRange(res);
                            tileOk[tile] = res.All(r => r.success);
                            ran++;
                            Invoke(new Action(() => { foreach (var r in res) appendLog(r.success ? $"  ✔  {r.name}" : $"  ✘  {r.name}: {r.error}"); }));
                        }
                        if (lastCat != null) Invoke(new Action(() => appendLog(rule)));
                    });
                }
                catch (Exception ex)
                {
                    // Record whatever did run below instead of leaving the app stuck mid-run
                    sessionLog.write("RUN", ex);
                    appendLog($"✘ Run aborted: {ex.Message}");
                }

                var done = selected.Take(ran).ToList();
                int fail = results.Count(r => !r.success), pass = results.Count - fail;
                // A tweak with a failed step used to get "✔ Done" and be saved as applied anyway
                var succeeded = done.Where(t => tileOk.TryGetValue(t, out bool ok) && ok).ToList();
                foreach (var t in done)
                {
                    bool ok = succeeded.Contains(t);
                    t.setStatus(ok ? tileStatus.done : tileStatus.failed);
                    if (ok) t.setApplied(appliedSource.appliedByApp);
                }
                appliedState.markApplied(succeeded.Select(t => t.entry.tweakKey));   // persist per-tweak applied state

                setProgress(1, 1);
                setStatus($"Complete — {pass} succeeded, {fail} failed.", fail == 0 ? theme.success : theme.warning);

                // Classify exactly what's pending instead of a blanket "reboot recommended"
                (needReboot, needSignOut, needExplorer) = notePending(done.Select(t => t.entry));
                string pendingNote = pendingSummary(needReboot, needSignOut, needExplorer);

                // Anything just re-applied is no longer "undone by Windows"
                if (_drift != null && _drift.reverted.RemoveAll(t => succeeded.Any(x => x.entry.tweakKey == t.tweakKey)) > 0) refreshDriftBadge();
                appendLog($"══ COMPLETE: {pass} succeeded, {fail} failed.{pendingNote} ══");

                changeLog.addEntry(new changeLog.runEntry
                {
                    categories   = string.Join(", ", done.Select(t => t.entry.category).Distinct()),
                    passed       = pass,
                    failed       = fail,
                    restorePoint = rpCreated,
                    details      = results.Select(r => r.line).ToList()
                });
            }
            finally { setRunning(false, runText); }

            if (IsDisposed) return;
            promptPending(needReboot, needSignOut, needExplorer);
        }

        // ── RESTART LEVELS ────────────────────────────────────────────────
        // Records what a batch of applied (or undone) tweaks is waiting on and refreshes the badge
        private (List<string> reboot, List<string> signOut, List<string> explorer) notePending(IEnumerable<tweakEntry> entries)
        {
            var (reboot, signOut, explorer) = rebootInfo.split(entries);
            _pendingReboot.AddRange(reboot.Except(_pendingReboot).ToList());
            _pendingSignOut.AddRange(signOut.Except(_pendingSignOut).ToList());
            _pendingExplorer.AddRange(explorer.Except(_pendingExplorer).ToList());
            refreshRebootBadge();
            return (reboot, signOut, explorer);
        }

        private static string pendingSummary(List<string> reboot, List<string> signOut, List<string> explorer) =>
            reboot.Count   > 0 ? $" {reboot.Count} tweak(s) need a reboot."
          : signOut.Count  > 0 ? $" {signOut.Count} tweak(s) need you to sign out."
          : explorer.Count > 0 ? $" {explorer.Count} tweak(s) need an Explorer restart."
          : " No restart needed.";

        // Asks for the strongest restart that's needed — a reboot also covers sign-out and Explorer,
        // and signing out also restarts Explorer — so you're only ever asked once.
        private void promptPending(List<string> reboot, List<string> signOut, List<string> explorer)
        {
            if (reboot.Count > 0) promptReboot(reboot);
            else if (signOut.Count > 0) promptSignOut(signOut);
            else if (explorer.Count > 0 && MessageBox.Show(
                         $"{explorer.Count} tweak(s) take effect after an Explorer restart.\n\n" +
                         "Restart Explorer now? (Taskbar and folder windows reload — other apps are unaffected.)",
                         "Explorer Restart", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                         MessageBoxDefaultButton.Button1) == DialogResult.Yes)
                restartExplorer();
        }

        private void promptSignOut(List<string> pendingNames)
        {
            string list = pendingNames.Count <= 6
                ? "\n\nWaiting on the sign-out:" + bullets(pendingNames)
                : $"\n\n{pendingNames.Count} applied tweaks are waiting on the sign-out.";
            if (MessageBox.Show($"Some tweaks take effect the next time you sign in.{list}\n\n" +
                                "Sign out now? Save your work in other apps first — they will be closed.",
                    "Sign Out Required", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            if (!signOutHelper.signOut(out string err)) appendLog($"✘ Sign-out failed: {err}");
        }

        // ── RESTORE POINT ─────────────────────────────────────────────────
        // Returns the result to carry on with, or null when the user cancelled the run. A failed
        // restore point used to be logged as "failed or skipped" while the run went ahead anyway.
        private async Task<tweakEngine.restorePointResult> createRestorePointAsync()
        {
            bool triedEnabling = false;
            while (true)
            {
                setStatus("Creating System Restore Point…", theme.warning);
                appendLog("🛡 Creating System Restore Point…");
                var rp = await Task.Run(() => tweakEngine.createRestorePoint("Win11Optimizer — before tweaks"));
                if (rp.ok)
                {
                    appendLog("🛡 " + rp.detail);
                    return rp;
                }
                appendLog("⚠ Restore point failed: " + rp.detail);

                switch (askRestorePointFailed(rp.detail, offerEnable: !triedEnabling))
                {
                    case restorePointChoice.enableAndRetry:
                        triedEnabling = true;
                        setStatus("Turning on System Protection…", theme.warning);
                        string err = null;
                        if (await Task.Run(() => tweakEngine.enableSystemProtection(out err))) appendLog("🛡 System Protection turned on for the system drive.");
                        else appendLog($"✘ Couldn't turn on System Protection: {err}");
                        continue;
                    case restorePointChoice.retry:
                        continue;
                    case restorePointChoice.continueWithout:
                        appendLog("⚠ Continuing without a restore point (your choice).");
                        return rp;
                    default:
                        return null;
                }
            }
        }

        private enum restorePointChoice { cancel, enableAndRetry, retry, continueWithout }

        private restorePointChoice askRestorePointFailed(string reason, bool offerEnable)
        {
            var enable   = new TaskDialogCommandLinkButton("Turn on System Protection and try again",
                               "Enables restore points for the system drive (uses a few % of the disk), then retries.");
            var retry    = new TaskDialogCommandLinkButton("Try again");
            var proceed  = new TaskDialogCommandLinkButton("Continue without a restore point",
                               "Every change is still backed up for Undo, but you won't have a Windows restore point to fall back on.");
            var cancel   = new TaskDialogCommandLinkButton("Cancel the run", "Nothing is changed.");

            var page = new TaskDialogPage
            {
                Caption = "Win11 Optimizer", Icon = TaskDialogIcon.Warning,
                Heading = "The System Restore Point couldn't be created",
                Text    = reason + "\n\nA restore point lets you roll the whole system back if something goes wrong.",
                AllowCancel = true, DefaultButton = cancel,
            };
            if (offerEnable) page.Buttons.Add(enable); else page.Buttons.Add(retry);
            page.Buttons.Add(proceed);
            page.Buttons.Add(cancel);

            var clicked = TaskDialog.ShowDialog(this, page, TaskDialogStartupLocation.CenterOwner);
            return clicked == enable  ? restorePointChoice.enableAndRetry
                 : clicked == retry   ? restorePointChoice.retry
                 : clicked == proceed ? restorePointChoice.continueWithout
                 : restorePointChoice.cancel;
        }

        // ── PREVIEW (DRY RUN) ─────────────────────────────────────────────
        private async void onPreviewClicked(object sender, EventArgs e)
        {
            if (_isRunning) return;
            var selected = _tiles.Where(t => t.isChecked).OrderBy(t => tweakCatalog.orderOf(t.entry.category)).Select(t => t.entry).ToList();
            if (selected.Count == 0) return;

            setRunning(true);
            setStatus($"Previewing {selected.Count} tweak(s)… nothing is being changed", theme.warning);
            List<(tweakEntry entry, List<string> changes)> plan;
            try { plan = await Task.Run(() => tweakEngine.preview(selected)); }
            catch (Exception ex)
            {
                sessionLog.write("PREVIEW", ex);
                appendLog($"✘ Preview failed: {ex.Message}");
                return;
            }
            finally { setRunning(false); }

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Dry run of {selected.Count} tweak(s) on this PC — nothing below has been changed.");
            sb.AppendLine("Lines show what each tweak would write, and what it is set to now.").AppendLine();
            string lastCat = null;
            foreach (var (entry, changes) in plan)
            {
                if (entry.category != lastCat) { sb.AppendLine($"┌─ {entry.category.ToUpper()}"); lastCat = entry.category; }
                string level = rebootInfo.of(entry.tweakKey) switch
                {
                    restartLevel.reboot   => "  [needs reboot]",
                    restartLevel.signOut  => "  [needs sign-out]",
                    restartLevel.explorer => "  [needs Explorer restart]",
                    _                     => ""
                };
                sb.AppendLine($"│ ▸ {entry.name}{level}{(entry.category == "Bloatware" ? "  [can't be undone]" : "")}");
                foreach (var c in changes.DefaultIfEmpty("(nothing to change)")) sb.AppendLine($"│     {c}");
            }
            sb.AppendLine("└─");

            setStatus("Preview ready.", theme.textSec);
            if (reportDialog.show(this, "Preview Changes", $"// PREVIEW — {selected.Count} TWEAK(S), NOTHING CHANGED YET", sb.ToString(),
                    ("run", runText.Trim(), true), ("close", "Close", false)) == "run")
                onRunClicked(this, EventArgs.Empty);
        }

        // A tile can be undone when its own tweak has backups (1.6.0+), or when its category still
        // holds per-category backups an older version wrote.
        private static bool canUndo(tweakTile t) =>
            tweakEngine.canUndo(t.entry.tweakKey) || tweakEngine.hasLegacyBackup(t.entry.category);

        private async void onUndoClicked(object sender, EventArgs e)
        {
            if (_isRunning) return;

            var checkedTiles = _tiles.Where(t => t.isChecked).ToList();
            var tweakKeys    = checkedTiles.Where(t => tweakEngine.canUndo(t.entry.tweakKey)).Select(t => t.entry.tweakKey).ToList();
            var legacyCats   = checkedTiles.Select(t => t.entry.category).Distinct().Where(tweakEngine.hasLegacyBackup).ToList();
            if (tweakKeys.Count == 0 && legacyCats.Count == 0) return;

            var names = tweakKeys.Select(k => tweakCatalog.byKey(k)?.name ?? k).ToList();
            string msg = (names.Count > 0 ? $"Undo {names.Count} tweak(s):" + bullets(names.Take(12)) + (names.Count > 12 ? $"\n  … and {names.Count - 12} more" : "") : "")
                       + (legacyCats.Count > 0
                           ? (names.Count > 0 ? "\n\n" : "") + "These categories were applied by an older version, which kept one backup per category, " +
                             "so everything it changed in them is undone together:" + bullets(legacyCats)
                           : "")
                       + "\n\nContinue?";
            if (MessageBox.Show(msg, "Undo Tweaks", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            setRunning(true);
            var undone = new List<string>();
            List<string> needReboot = new(), needSignOut = new(), needExplorer = new();
            try
            {
                foreach (var key in tweakKeys)
                {
                    string name = tweakCatalog.byKey(key)?.name ?? key;
                    appendLog($"↩ Undoing {name}…");
                    var res = await Task.Run(() => tweakEngine.undoTweak(key));
                    foreach (var r in res) appendLog(r.success ? $"  ✔  {r.name}" : $"  ✘  {r.name}: {r.error}");
                    undone.Add(key);
                }
                foreach (var cat in legacyCats)
                {
                    appendLog($"↩ Undoing everything an older version changed in {cat}…");
                    var res = await Task.Run(() => tweakEngine.undoLegacyCategory(cat));
                    foreach (var r in res.Where(r => !r.success)) appendLog($"  ✘  {r.name}: {r.error}");
                    appendLog($"  ↩ {cat} done — {res.Count(r => r.success)} restored, {res.Count(r => !r.success)} failed.");
                    undone.AddRange(tweakCatalog.allKeysIn(cat));
                }

                appliedState.markUndone(undone);
                var undoneSet = new HashSet<string>(undone, StringComparer.OrdinalIgnoreCase);
                foreach (var t in _tiles.Where(t => undoneSet.Contains(t.entry.tweakKey)))
                {
                    t.setApplied(appliedSource.none);
                    t.setStatus(tileStatus.none);
                }
                if (_drift != null && _drift.reverted.RemoveAll(t => undoneSet.Contains(t.tweakKey)) > 0) refreshDriftBadge();

                // Undoing needs the same restart as applying did
                (needReboot, needSignOut, needExplorer) = notePending(undone.Select(tweakCatalog.byKey).Where(t => t != null));
                setStatus("Undo complete." + pendingSummary(needReboot, needSignOut, needExplorer), theme.success);
            }
            catch (Exception ex)
            {
                sessionLog.write("UNDO", ex);
                appendLog($"✘ Undo aborted: {ex.Message}");
            }
            finally { setRunning(false); }

            if (!IsDisposed) promptPending(needReboot, needSignOut, needExplorer);
        }

        // ── STATUS / LOG ──────────────────────────────────────────────────
        private void onUiThread(Action a)
        {
            if (InvokeRequired) Invoke(a); else a();
        }

        private void setStatus(string msg, Color col = default) => onUiThread(() =>
        {
            _statusLabel.Text      = msg;
            _statusLabel.ForeColor = col == default ? theme.textSec : col;
        });

        private void setProgress(int done, int total) =>
            onUiThread(() => _progInner.Width = total == 0 ? 0 : (int)((double)_progOuter.Width * done / total));

        private void appendLog(string msg) => onUiThread(() =>
        {
            _logBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}\n");
            _logBox.ScrollToCaret();
        });

        private void promptReboot(List<string> pendingNames)
        {
            string list = pendingNames.Count <= 6
                ? "\n\nWaiting on the reboot:" + bullets(pendingNames)
                : $"\n\n{pendingNames.Count} applied tweaks are waiting on the reboot.";
            if (MessageBox.Show($"Some tweaks require a reboot to take full effect.{list}\n\nWould you like to reboot now?",
                    "Reboot Required", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            try
            {
                var (code, _, err) = proc.run("shutdown.exe", "/r /t 10 /c \"Win11 Optimizer: Rebooting to apply tweaks.\"");
                if (code != 0) appendLog($"✘ Reboot failed: {err.Trim()} (exit code {code})");
            }
            catch (Exception ex)
            {
                sessionLog.write("REBOOT", ex);
                appendLog($"✘ Reboot failed: {ex.Message}");
            }
        }

        // Off the UI thread — the helper now waits (up to ~5 s) for Windows to bring the shell back
        private async void restartExplorer()
        {
            appendLog("⟳ Restarting Explorer…");
            string err = null;
            bool ok;
            try { ok = await Task.Run(() => explorerHelper.restart(out err)); }
            catch (Exception ex) { (ok, err) = (false, ex.Message); }
            if (IsDisposed) return;
            if (!ok)
            {
                appendLog($"✘ Explorer restart failed: {err}");
                return;
            }
            appendLog("⟳ Explorer restarted.");
            _pendingExplorer.Clear();
            refreshRebootBadge();
        }

        // Creates the God Mode folder on the desktop, or opens the one that's already there
        private void onGodModeClicked()
        {
            string existing = godMode.findExisting();
            if (existing != null)
            {
                if (MessageBox.Show("God Mode is already on your desktop.\n\nOpen it now?",
                        "God Mode", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                    proc.open(existing);
                return;
            }

            string path = godMode.create(out string err);
            if (path == null)
            {
                appendLog($"✘ God Mode folder couldn't be created: {err}");
                setStatus("✘ God Mode folder couldn't be created — see log", theme.danger);
                return;
            }

            appendLog($"🛠 God Mode folder created: {path}");
            setStatus("✔ God Mode added to your desktop", theme.success);
            if (MessageBox.Show("God Mode is on your desktop — every Control Panel setting in one list.\n\n" +
                    "Delete the folder any time to remove it.\n\nOpen it now?",
                    "God Mode", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                proc.open(path);
        }

        private void refreshRebootBadge()
        {
            var parts = new List<string>();
            if (_pendingReboot.Count   > 0) parts.Add($"{_pendingReboot.Count} awaiting reboot");
            if (_pendingSignOut.Count  > 0) parts.Add($"{_pendingSignOut.Count} awaiting sign-out");
            if (_pendingExplorer.Count > 0) parts.Add($"{_pendingExplorer.Count} awaiting Explorer restart");
            _rebootBadge.Text    = "⚠ " + string.Join("  ·  ", parts) + "  (click for list)";
            _rebootBadge.Visible = parts.Count > 0;
        }
    }
}
