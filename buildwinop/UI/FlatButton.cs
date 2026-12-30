using System;
using System.Drawing;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    public class flatButton : Button
    {
        public flatButton(string text, Color bg)
        {
            // Dark text on gold, orange and red, light text on dark surfaces
            bool accent = bg.ToArgb() == theme.accent.ToArgb();
            Text      = text;
            BackColor = bg;
            ForeColor = accent || bg == theme.meteor || bg == theme.danger ? theme.accentText : theme.textPri;
            FlatStyle = FlatStyle.Flat;
            Cursor    = Cursors.Hand;
            Font      = theme.ui(8.5f);
            FlatAppearance.BorderSize         = accent ? 0 : 1;
            FlatAppearance.BorderColor        = theme.border;
            FlatAppearance.MouseDownBackColor = bg;
            FlatAppearance.MouseOverBackColor = accent ? theme.accentHov
                : Color.FromArgb(Math.Min(bg.R + 15, 255), Math.Min(bg.G + 15, 255), Math.Min(bg.B + 15, 255));
        }
    }
}
