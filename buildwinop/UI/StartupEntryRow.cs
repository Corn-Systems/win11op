using System;
using System.Drawing;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    public class startupEntryRow : cardRow
    {
        private readonly CheckBox _toggle;
        private readonly Label    _nameLbl, _pubLbl, _cmdLbl, _sourceBadge, _impactBadge;
        private readonly Button   _deleteBtn;
        private bool _syncing;

        public startupEntry entry { get; }
        public event EventHandler<startupEntry> toggleRequested, deleteRequested;

        public startupEntryRow(startupEntry entry) : base(84)
        {
            this.entry = entry;

            _toggle = new CheckBox
            {
                Checked = entry.isEnabled, Size = new Size(Dpi.S(44), Dpi.S(44)), Location = new Point(Dpi.S(10), Dpi.S(20)),
                FlatStyle = FlatStyle.Flat, Appearance = Appearance.Button, TextAlign = ContentAlignment.MiddleCenter,
                Font = theme.f("Segoe UI Emoji", 14f), Cursor = Cursors.Hand, BackColor = Color.Transparent
            };
            _toggle.FlatAppearance.BorderSize = 0;
            _toggle.FlatAppearance.CheckedBackColor = _toggle.FlatAppearance.MouseOverBackColor = Color.Transparent;
            // Programmatic syncs (refreshState) must not raise toggleRequested — they used to, which
            // re-toggled the entry straight back, and Enable/Disable All recursed through it until
            // the stack overflowed.
            _toggle.CheckedChanged += (s, e) =>
            {
                updateToggleText();
                if (!_syncing) toggleRequested?.Invoke(this, this.entry);
            };

            _nameLbl = uiHelpers.lbl(entry.name, theme.mono(10f, true), theme.textPri, 60, 9, 20);
            _pubLbl  = uiHelpers.lbl(entry.publisher, theme.ui(10f), theme.textDim, 60, 31, 20);
            _cmdLbl  = uiHelpers.lbl(entry.command, theme.f("Consolas", 9f), theme.textSec, 60, 55, 18);

            Color src = entry.source switch
            {
                startupSource.registryCurrentUser  => theme.skyPurple,
                startupSource.registryLocalMachine => theme.warning,
                _                                  => theme.success,
            };
            Color imp = entry.impactColor;
            _sourceBadge = uiHelpers.makeBadge(entry.sourceLabel, Color.FromArgb(30, src), Color.FromArgb(180, src));
            _impactBadge = uiHelpers.makeBadge($"⚡ {entry.impactLabel} impact", Color.FromArgb(30, imp), Color.FromArgb(180, imp));

            _deleteBtn = new Button
            {
                Text = "🗑", Font = theme.f("Segoe UI Emoji", 11f), FlatStyle = FlatStyle.Flat, Size = new Size(Dpi.S(32), Dpi.S(32)),
                BackColor = Color.Transparent, ForeColor = theme.danger, Cursor = Cursors.Hand
            };
            _deleteBtn.FlatAppearance.BorderSize         = 0;
            _deleteBtn.FlatAppearance.MouseOverBackColor = Color.FromArgb(40, theme.danger);
            _deleteBtn.Click += (s, e) => deleteRequested?.Invoke(this, this.entry);

            if (string.IsNullOrWhiteSpace(entry.publisher))
            {
                // No publisher line, so close the gap it would leave
                _pubLbl.Visible = false;
                _cmdLbl.Top     = Dpi.S(34);
                Height          = Dpi.S(64);
                _toggle.Top     = Dpi.S(10);
            }

            Controls.AddRange(new Control[] { _toggle, _nameLbl, _pubLbl, _cmdLbl, _sourceBadge, _impactBadge, _deleteBtn });
            refreshState();
            layoutRow();
        }

        protected override Color stripe => entry.isEnabled ? theme.success : theme.border;

        protected override void layoutRow()
        {
            int r = place(Width - Dpi.S(8), _deleteBtn) - Dpi.S(8);
            r = place(r, _impactBadge) - Dpi.S(6);
            r = place(r, _sourceBadge) - Dpi.S(8);
            _nameLbl.Width = _pubLbl.Width = _cmdLbl.Width = Math.Max(Dpi.S(50), r - Dpi.S(60));
        }

        private void updateToggleText() => _toggle.Text = _toggle.Checked ? "✅" : "⬜";

        public void refreshState()
        {
            if (InvokeRequired) { Invoke(new Action(refreshState)); return; }
            _syncing = true;
            _toggle.Checked = entry.isEnabled;
            _syncing = false;
            _nameLbl.ForeColor = entry.isEnabled ? theme.textPri : theme.textDim;
            updateToggleText();
            Invalidate();
        }
    }
}
