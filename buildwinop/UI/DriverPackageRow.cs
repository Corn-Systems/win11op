using System;
using System.Drawing;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    public class driverPackageRow : cardRow
    {
        private readonly CheckBox _checkbox;
        private readonly Label    _nameLbl, _providerLbl, _sizeBadge, _statusBadge;

        public driverPackage package { get; }
        public bool isSelected => _checkbox.Checked;

        public driverPackageRow(driverPackage pkg) : base(58)
        {
            package   = pkg;
            _checkbox = new CheckBox
            {
                Size = new Size(Dpi.S(24), Dpi.S(24)), Location = new Point(Dpi.S(10), Dpi.S(17)),
                Enabled = !pkg.inUse, Cursor = pkg.inUse ? Cursors.No : Cursors.Hand
            };
            _checkbox.CheckedChanged += (s, e) => onChanged();
            _nameLbl     = uiHelpers.lbl($"{pkg.originalName}  ({pkg.publishedName})", theme.mono(8.5f, true), pkg.inUse ? theme.textDim : theme.textPri, 46, 8, 18);
            _providerLbl = uiHelpers.lbl($"{pkg.providerName}  ·  {pkg.className}  ·  v{pkg.version}  ·  {pkg.dateLabel}", theme.ui(7.5f), theme.textDim, 46, 28, 16);
            _sizeBadge   = uiHelpers.badge(pkg.sizeLabel, theme.accent);
            _statusBadge = pkg.inUse ? uiHelpers.badge("🔒 In Use", theme.textDim) : uiHelpers.badge("Unused", theme.success);
            Controls.AddRange(new Control[] { _checkbox, _nameLbl, _providerLbl, _sizeBadge, _statusBadge });
            layoutRow();
        }

        // Respects the in-use lock — a disabled checkbox is never toggled.
        public void setChecked(bool value)
        {
            if (_checkbox.Enabled) _checkbox.Checked = value;
        }

        protected override Color stripe => package.inUse ? theme.border : theme.success;

        protected override void layoutRow()
        {
            int r = place(Width - Dpi.S(10), _statusBadge) - Dpi.S(8);
            r = place(r, _sizeBadge) - Dpi.S(8);
            _nameLbl.Width = _providerLbl.Width = Math.Max(Dpi.S(60), r - Dpi.S(46));
        }
    }
}
