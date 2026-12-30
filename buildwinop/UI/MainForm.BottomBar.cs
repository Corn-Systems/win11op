using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    // Bottom bar, output log, status and progress
    public partial class mainForm
    {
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
            // Every tile in the grid, not just the visible ones: Run also applies tiles a search is hiding,
            // and with a tab open none are visible, so this button did nothing there
            clearBtn.Click += (s, e) =>
            {
                foreach (var t in _tiles) t.isChecked = false;
                updateSelCount();
            };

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

            _lockWhileRunning = new Control[] { clearBtn, exportBtn, importBtn, _settingsBtn };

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
            var bg = theme.bg;
            _logBox = new darkRichTextBox
            {
                BackColor = bg, ForeColor = theme.textDim, BorderStyle = BorderStyle.None, ReadOnly = true,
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
    }
}
