using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    // Main area: search and the tweak tiles
    public partial class mainForm
    {
        private void buildMainArea()
        {
            _mainArea = new Panel { BackColor = theme.bg, Dock = DockStyle.Fill };
            buildSearchBar();

            _tileGrid = new FlowLayoutPanel { AutoScroll = true, BackColor = theme.bg, Padding = new Padding(Dpi.S(12)) };
            _tileGrid.HorizontalScroll.Enabled = false;
            _tileGrid.HorizontalScroll.Visible = false;
            // Stock FlowLayoutPanel isn't double-buffered; with ~90 tiles repainting at once
            // (Select All / None) that can flash the grid mid-redraw. DoubleBuffered is protected.
            typeof(Panel).GetProperty("DoubleBuffered", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(_tileGrid, true);

            _histPanel = new Panel { AutoScroll = true, BackColor = theme.bg, Padding = new Padding(Dpi.S(20)) };
            _gridHost  = new CornScrollHost(_tileGrid)  { Dock = DockStyle.Fill };
            _histHost  = new CornScrollHost(_histPanel) { Dock = DockStyle.Fill, Visible = false };
            _gridHost.SizeChanged += (s, e) =>
            {
                fitTiles();
                settleScroll(_gridHost);
            };
            _histHost.SizeChanged += (s, e) =>
            {
                foreach (var row in _histPanel.Controls.OfType<Panel>()) row.Width = _histHost.Width - _histPanel.Padding.Horizontal;
            };
            _tabs = new()
            {
                ["Startup"]        = new startupTab(),
                ["Services"]       = new servicesTab(),
                ["Driver Cleanup"] = new driverCleanupTab(),
                ["Clean"]          = new cleanPanel(),
                [settingsKey]      = new settingsTab(),
            };
            ((settingsTab)_tabs[settingsKey]).updateFound += showUpdateBadge;
            // CornClean reports through the bottom bar's status label and progress bar
            if (_tabs["Clean"] is cleanPanel clean)
            {
                clean.statusChanged   += setStatus;
                clean.progressChanged += setProgress;
            }

            _mainArea.Controls.Add(_histHost);
            _mainArea.Controls.AddRange(_tabs.Values.ToArray<Control>());
            _mainArea.Controls.Add(_gridHost);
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
                _searchQuery = _searchBox.Text.Trim();
                _clearSearchBtn.Visible = _searchQuery.Length > 0;
                applySearchFilter();
            };

            _clearSearchBtn = new flatButton("✕", theme.surface2)
            {
                Size = new Size(Dpi.S(22), Dpi.S(22)), Location = new Point(Dpi.S(326), Dpi.S(11)),
                Font = theme.ui(9f), ForeColor = theme.textSec, Visible = false
            };
            _clearSearchBtn.Click += (s, e) => clearSearch();

            var rowDivider = new Panel
            {
                BackColor = theme.border, Bounds = new Rectangle(0, Dpi.S(42), _searchBar.Width, 1),
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };

            // ── Row 2: preset strip (FlowLayoutPanel — wraps to a second row when the window is narrow)
            var presetStrip = new FlowLayoutPanel
            {
                BackColor = Color.Transparent, WrapContents = true,
                Bounds = new Rectangle(0, Dpi.S(43), _searchBar.Width, Dpi.S(44)),
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            };
            // One fixed row used to cut off the last presets at the minimum window width
            void fitPresets()
            {
                rowDivider.Width   = presetStrip.Width = _searchBar.Width;
                presetStrip.Height = Math.Max(Dpi.S(44), presetStrip.GetPreferredSize(new Size(_searchBar.Width, 0)).Height + Dpi.S(8));
                _searchBar.Height  = presetStrip.Top + presetStrip.Height + 1;
            }
            _searchBar.SizeChanged += (s, e) => fitPresets();
            presetStrip.Controls.Add(new Label
            {
                Text = "PRESETS", Font = theme.mono(9f, true), ForeColor = theme.accent, BackColor = Color.Transparent,
                AutoSize = true, Margin = new Padding(Dpi.S(8), Dpi.S(14), Dpi.S(4), 0)
            });

            flatButton makePreset(string label, string key, Color fg, Color bg, Color border, Color hover, int gap = 4)
            {
                var b = new flatButton(label, bg)
                {
                    Size      = new Size(TextRenderer.MeasureText(label, theme.ui(9.5f)).Width + Dpi.S(20), Dpi.S(30)),
                    Margin    = new Padding(0, Dpi.S(7), Dpi.S(gap), 0),
                    ForeColor = fg
                };
                b.FlatAppearance.BorderColor        = border;
                b.FlatAppearance.MouseOverBackColor = hover;
                if (key != "LaptopMenu") b.Click += (s, e) => applyPreset(key);   // that one opens the tier menu instead
                return b;
            }

            // Laptop is three presets behind one button — a small menu picks the tier
            var laptopMenu = new ContextMenuStrip { BackColor = theme.surface2, ForeColor = theme.textPri, ShowImageMargin = false, Font = theme.ui(10f) };
            foreach (var (text, key) in new[]
            {
                ("🔋  Light — invisible tweaks only",              "LaptopLight"),
                ("💻  Balanced — the everyday battery set",        "Laptop"),
                ("🪫  Max battery — also dims screen & blocks background apps", "LaptopMax"),
            })
                laptopMenu.Items.Add(text, null, (s, e) => applyPreset(key));

            foreach (var (label, key) in new[]
            {
                ("⭐ Recommended", "Recommended"), ("🎮 Gaming PC", "Gaming"), ("🔒 Privacy", "Privacy"),
                ("🛡 Security", "Security"), ("🪶 Minimal", "Minimal"), ("💻 Laptop ▾", "LaptopMenu"),
                ("🧹 Clean Install", "CleanInstall"), ("🔬 Dev Machine", "DevMachine"),
            })
            {
                var btn = makePreset(label, key, theme.accent, theme.surface2, theme.accent, Color.FromArgb(30, theme.accent));
                if (key == "LaptopMenu")
                {
                    btn.Click += (s, e) => laptopMenu.Show(btn, new Point(0, btn.Height));
                    btn.Disposed += (s, e) => laptopMenu.Dispose();
                }
                presetStrip.Controls.Add(btn);
            }
            // Nuclear stays red — intentionally different to signal danger
            presetStrip.Controls.Add(makePreset("☢ Nuclear", "Nuclear", theme.danger, theme.dangerGlow, theme.dangerLine, theme.dangerLine, gap: 8));

            _searchBar.Controls.AddRange(new Control[] { searchIcon, _searchBox, _clearSearchBtn, rowDivider, presetStrip });
        }

        private bool matches(tweakEntry e) =>
            _searchQuery.Length == 0 ||
            new[] { e.name, e.description, e.category, e.whatItChanges }.Any(f => f?.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase) == true);

        // Hides non-matching tiles, and any section header left with no visible tile under it
        private void applySearchFilter()
        {
            sectionHeader header = null;
            bool headerHasHit = false;
            _tileGrid.SuspendLayout();   // or every tile that changes lays out the whole grid again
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
            _tileGrid.ResumeLayout(true);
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

        // Shows every tweak and checks exactly these keys
        private void selectOnly(IEnumerable<string> keys)
        {
            showAllTweaks();
            clearSearch();
            var set = new HashSet<string>(keys, StringComparer.OrdinalIgnoreCase);
            bulkSelect(t => set.Contains(t.entry.tweakKey));
        }

        private void populateGrid(string filter)
        {
            showView(_gridHost, null);
            _searchBar.Visible = true;

            _tileGrid.SuspendLayout();
            uiHelpers.clearAndDispose(_tileGrid);
            _tiles.Clear();
            sectionHeader.resetIndex();

            foreach (var group in tweakCatalog.forCategory(filter).GroupBy(t => t.category).OrderBy(g => tweakCatalog.orderOf(g.Key)))
            {
                var header = new sectionHeader(group.Key, emoji(group.Key));
                _tileGrid.Controls.Add(header);
                _tileGrid.SetFlowBreak(header, true);   // tiles always start below it, even while the window is being resized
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

            fitTiles();
            _tileGrid.ResumeLayout(true);
            applyHardwareState();   // also refreshes the counter; the slow probes re-run it once they finish
            _ = runDetectionScanAsync();
        }

        // As many columns as fit, with the tiles widened to share what's left, so a row always ends level
        // with the line under its section header. Uses the host's width, which the scrollbar can't change.
        private void fitTiles()
        {
            int gap     = Dpi.S(5) * 2;   // each tile's left + right margin
            int room    = _gridHost.Width - _tileGrid.Padding.Horizontal - Dpi.S(11);   // 11: overlay scrollbar, as in sectionHeader
            int columns = Math.Max(1, room / (Dpi.S(tweakTile.minWidth) + gap));
            int width   = Math.Max(Dpi.S(tweakTile.minWidth), room / columns - gap);
            if (_tiles.All(t => t.Width == width)) return;

            _tileGrid.SuspendLayout();
            foreach (var t in _tiles) t.Width = width;
            _tileGrid.ResumeLayout(true);
        }

        // After shrinking a window, the content is first laid out for its old, wider area, which left tiles in the
        // wrong place and native scrollbars showing. A second layout at the new size clears both.
        private static void settleScroll(CornScrollHost host)
        {
            host.Content.PerformLayout();
            host.LayoutContent();
            host.Content.PerformLayout();
        }

        private void setAllInView(bool check) => bulkSelect(t => t.Visible ? check : t.isChecked);

        // Each tile change recounts everything and repaints the sidebar badges, so for many
        // tiles at once hold that back and do it a single time at the end.
        private void bulkSelect(Func<tweakTile, bool> check)
        {
            _bulkSelecting = true;
            try { foreach (var t in _tiles) t.isChecked = check(t); }
            finally { _bulkSelecting = false; }
            updateSelCount();
        }

        private void updateSelCount()
        {
            if (_bulkSelecting) return;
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
                        BeginInvoke(new Action(() => { if (!appliedState.isApplied(key)) tile.setApplied(appliedSource.detectedOnSystem); }));   // a run may have finished meanwhile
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
    }
}
