using System.Drawing;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    // On/off switch. A CheckBox underneath, so Space, Tab and screen readers work as usual.
    public class toggleSwitch : CheckBox
    {
        public toggleSwitch()
        {
            AutoSize = false;
            Size     = new Size(Dpi.S(44), Dpi.S(24));
            Cursor   = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? theme.bg);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int h = Height - Dpi.S(4), w = Width - Dpi.S(4), x = Dpi.S(2), y = Dpi.S(2), pad = Dpi.S(3), knob = h - pad * 2;
            using var track = new SolidBrush(Checked ? theme.accent : theme.border2);
            using var dot   = new SolidBrush(Checked ? theme.accentText : theme.textPri);
            g.fillRoundedRect(track, x, y, w, h, h / 2);
            g.FillEllipse(dot, Checked ? x + w - pad - knob : x + pad, y + pad, knob, knob);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, ClientRectangle, theme.textPri, Parent?.BackColor ?? theme.bg);
        }
    }
}
