using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    // One setting: title, description, a switch on the right and an optional status line. The two
    // online features are described here once, so the start-up dialog and ⚙ Settings always match.
    public class optionCard : cardRow
    {
        private readonly Label _title, _desc, _note;
        private readonly toggleSwitch _switch = new();

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden), Browsable(false)]
        public bool isOn { get => _switch.Checked; set => _switch.Checked = value; }

        private optionCard(string title, string desc, bool on) : base(92)
        {
            _title = uiHelpers.lbl(title, theme.mono(9f, true), theme.textPri, 16, 10, 18);
            _desc  = uiHelpers.lbl(desc, theme.ui(8.5f), theme.textDim, 16, 31, 36);
            _note  = uiHelpers.lbl("", theme.mono(7.5f), theme.textDim, 16, 70, 16);
            _switch.Checked        = on;
            _switch.AccessibleName = title;
            _switch.CheckedChanged += (s, e) => { Invalidate(); onChanged(); };
            Controls.AddRange(new Control[] { _title, _desc, _note, _switch });
            layoutRow();
        }

        public static optionCard updates(bool on) => new("Check online for updates",
            "At launch, asks GitHub whether a newer version is out. Nothing is downloaded or installed. " +
            "GitHub sees your IP address and this app's version.", on);

        public static optionCard discord(bool on) => new("Discord Rich Presence",
            "Shows Win11 Optimizer on your Discord profile while it's open: the version and how long it's been running. " +
            "Your tweaks and PC details are never shared.", on);

        public void setNote(string text, Color col)
        {
            _note.Text      = text;
            _note.ForeColor = col;
        }

        protected override Color stripe => _switch.Checked ? theme.success : theme.border;

        protected override void layoutRow()
        {
            int r = place(Width - Dpi.S(16), _switch) - Dpi.S(16);
            _title.Width = _desc.Width = _note.Width = Math.Max(Dpi.S(60), r - Dpi.S(16));
        }
    }
}
