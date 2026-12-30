using System;
using System.Drawing;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    public class sectionHeader : Panel
    {
        private static int _index;
        private Control _host;
        public static void resetIndex() => _index = 0;

        public sectionHeader(string title, string emoji)
        {
            Height    = Dpi.S(58);
            Margin    = new Padding(Dpi.S(5), Dpi.S(20), Dpi.S(5), Dpi.S(4));
            BackColor = Color.Transparent;
            Controls.AddRange(new Control[]
            {
                // "01 — CATEGORY" monospace label, website style
                uiHelpers.lbl($"{++_index:D2} — {title.ToUpper()}", theme.mono(9f, true), theme.accent, 6, 7),
                uiHelpers.lbl($"{emoji}  {title}", theme.mono(11f, true), theme.textPri, 4, 26),
            });
            uiHelpers.bottomBorder(this);
        }

        // Tracks exactly one parent. This used to add a SizeChanged handler on every re-parent and
        // never remove it, so each grid rebuild leaked every header into the grid's event list.
        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            if (_host != null) _host.SizeChanged -= fitToParent;
            if ((_host = Parent) != null) _host.SizeChanged += fitToParent;
            fitToParent(this, e);
        }

        private void fitToParent(object s, EventArgs e)
        {
            if (Parent == null) return;
            // Leaves room for the overlay scrollbar (CornScrollBar)
            int w = (Parent.Parent ?? Parent).ClientSize.Width - Parent.Padding.Horizontal - Margin.Horizontal
                  - Dpi.S(11);
            if (w > 0) Width = w;
            Invalidate();
        }
    }
}
