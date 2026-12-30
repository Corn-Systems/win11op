using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar
using CornSystems.CornClean;

namespace Win11Optimizer
{
    // One CornClean item in the Clean tab: checkbox, name and description, with badges for its
    // size, its risk and anything blocking it right now ("Close Chrome first").
    public class cleanTile : cardRow
    {
        private readonly CheckBox _checkbox = new() { Size = new Size(Dpi.S(24), Dpi.S(24)), Location = new Point(Dpi.S(10), Dpi.S(19)), Cursor = Cursors.Hand };
        private readonly Label    _nameLbl, _descLbl, _sizeBadge, _riskBadge, _noteBadge;
        private readonly Color    _riskColor;

        public cleanTarget target { get; }
        public scanItem    item   { get; private set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Browsable(false)]
        public bool isChecked { get => _checkbox.Checked; set => _checkbox.Checked = value; }

        public cleanTile(cleanTarget t) : base(62)
        {
            target     = t;
            _riskColor = riskColor(t.risk);
            _checkbox.CheckedChanged += (s, e) => onChanged();
            _nameLbl   = uiHelpers.lbl(t.name, theme.mono(8.5f, true), theme.textPri, 46, 8, 18);
            _descLbl   = uiHelpers.lbl(t.description, theme.ui(7.5f), theme.textDim, 46, 27, 30);
            _sizeBadge = uiHelpers.badge("…", theme.accent);
            _riskBadge = uiHelpers.badge(riskText(t.risk), _riskColor);
            _noteBadge = uiHelpers.badge("", theme.warning);
            _noteBadge.Visible = false;
            Controls.AddRange(new Control[] { _checkbox, _nameLbl, _descLbl, _sizeBadge, _riskBadge, _noteBadge });
            // Position once up front — if the row is created at its final width, SizeChanged never fires
            layoutRow();
        }

        public static Color riskColor(cleanRisk r) => r switch
        {
            cleanRisk.safe     => theme.success,
            cleanRisk.moderate => theme.warning,
            _                  => theme.danger,
        };

        private static string riskText(cleanRisk r) => r switch
        {
            cleanRisk.safe     => "✔ Safe",
            cleanRisk.moderate => "⚠ Moderate",
            _                  => "✘ Permanent",
        };

        protected override Color stripe => _riskColor;

        public void setScanning()
        {
            _sizeBadge.Text = "…";
            layoutRow();
        }

        public void setScan(scanItem scanned)
        {
            item = scanned;
            _sizeBadge.Text = scanned == null ? "—"
                : !scanned.sizeKnown ? "size varies"
                : scanned.fileCount > 0 ? $"{byteSize.format(scanned.bytes)} · {scanned.fileCount:N0} files"
                : byteSize.format(scanned.bytes);
            _noteBadge.Text    = scanned?.blockedReason ?? "";
            _noteBadge.Visible = scanned?.isBlocked == true;
            layoutRow();
        }

        protected override void layoutRow()
        {
            int r = Width - Dpi.S(10);
            place(r, _riskBadge, -12);
            place(r, _sizeBadge, 12);
            r -= Math.Max(_riskBadge.Width, _sizeBadge.Width) + Dpi.S(10);
            if (_noteBadge.Visible) r = place(r, _noteBadge) - Dpi.S(10);
            _nameLbl.Width = _descLbl.Width = Math.Max(Dpi.S(60), r - Dpi.S(46));
        }
    }
}
