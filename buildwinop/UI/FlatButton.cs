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
            Font      = theme.ui(9.5f);
            FlatAppearance.BorderSize         = accent ? 0 : 1;
            FlatAppearance.BorderColor        = theme.border;
            FlatAppearance.MouseDownBackColor = bg;
            FlatAppearance.MouseOverBackColor = accent ? theme.accentHov
                : Color.FromArgb(Math.Min(bg.R + 15, 255), Math.Min(bg.G + 15, 255), Math.Min(bg.B + 15, 255));
        }

        // Sized to the text at the given height, so it fits whatever the font or scaling. Call it after setting Font.
        public flatButton fit(int height)
        {
            Size = new Size(TextRenderer.MeasureText(Text, Font).Width + Dpi.S(24), Dpi.S(height));
            return this;
        }

        // Windows draws disabled text in a dark grey that can't be read on this palette
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Enabled) return;
            var inside = Rectangle.Inflate(ClientRectangle, -1, -1);
            using var back = new SolidBrush(BackColor == theme.surface2 ? theme.surface : theme.surface2);
            e.Graphics.FillRectangle(back, inside);
            TextRenderer.DrawText(e.Graphics, Text, Font, inside, theme.textSec,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }
}
