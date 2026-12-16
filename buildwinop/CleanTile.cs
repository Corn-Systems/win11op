using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using CornSystems;   // shared Dpi helper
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

        public CleanTarget target { get; }
        public ScanItem    item   { get; private set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Browsable(false)]
        public bool isChecked { get => _checkbox.Checked; set => _checkbox.Checked = value; }

        public cleanTile(CleanTarget t) : base(62)
        {
            target     = t;
            _riskColor = riskColor(t.Risk);
            _checkbox.CheckedChanged += (s, e) => onChanged();
            _nameLbl   = uiHelpers.lbl(t.Name, theme.mono(8.5f, true), theme.textPri, 46, 8, 18);
            _descLbl   = uiHelpers.lbl(t.Description, theme.ui(7.5f), theme.textDim, 46, 27, 30);
            _sizeBadge = uiHelpers.badge("…", theme.accent);
            _riskBadge = uiHelpers.badge(riskText(t.Risk), _riskColor);
            _noteBadge = uiHelpers.badge("", theme.warning);
            _noteBadge.Visible = false;
            Controls.AddRange(new Control[] { _checkbox, _nameLbl, _descLbl, _sizeBadge, _riskBadge, _noteBadge });
            // Position once up front — if the row is created at its final width, SizeChanged never fires
            layoutRow();
        }

        public static Color riskColor(CleanRisk r) => r switch
        {
            CleanRisk.Safe     => theme.success,
            CleanRisk.Moderate => theme.warning,
            _                  => theme.danger,
        };

        private static string riskText(CleanRisk r) => r switch
        {
            CleanRisk.Safe     => "✔ Safe",
            CleanRisk.Moderate => "⚠ Moderate",
            _                  => "✘ Permanent",
        };

        protected override Color stripe => _riskColor;

        public void setScanning()
        {
            _sizeBadge.Text = "…";
            layoutRow();
        }

        public void setScan(ScanItem scanned)
        {
            item = scanned;
            _sizeBadge.Text = scanned == null ? "—"
                : !scanned.SizeKnown ? "size varies"
                : scanned.FileCount > 0 ? $"{ByteSize.Format(scanned.Bytes)} · {scanned.FileCount:N0} files"
                : ByteSize.Format(scanned.Bytes);
            _noteBadge.Text    = scanned?.BlockedReason ?? "";
            _noteBadge.Visible = scanned?.IsBlocked == true;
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
