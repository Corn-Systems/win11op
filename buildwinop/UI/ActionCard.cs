using System;
using System.Drawing;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    // Title, one line of text that doubles as a status, and buttons on the right (left to right as given)
    public class actionCard : cardRow
    {
        private readonly Label     _title, _text;
        private readonly Control[] _buttons;

        public actionCard(string title, string text, params Control[] buttons) : base(70)
        {
            _buttons = buttons;
            _title   = uiHelpers.lbl(title, theme.mono(10f, true), theme.textPri, 16, 13, 20);
            _text    = uiHelpers.lbl(text, theme.ui(10f), theme.textDim, 16, 36, 20);
            Controls.AddRange(new Control[] { _title, _text });
            Controls.AddRange(buttons);
            layoutRow();
        }

        public void setStatus(string text, Color col)
        {
            _text.Text      = text;
            _text.ForeColor = col;
        }

        protected override Color stripe => theme.accent;

        protected override void layoutRow()
        {
            int r = Width - Dpi.S(16);
            for (int i = _buttons.Length - 1; i >= 0; i--) r = place(r, _buttons[i]) - Dpi.S(8);
            _title.Width = _text.Width = Math.Max(Dpi.S(60), r - Dpi.S(24));
        }
    }
}
