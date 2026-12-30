using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    // Sidebar: categories, count badges, switching pages
    public partial class mainForm
    {
        private void buildSidebar()
        {
            // AutoScroll: with 15 category buttons plus the Select All/None row, the stack is taller
            // than the sidebar at minimum window height — without it the bottom entries clip off-screen.
            _sidebar     = new Panel { BackColor = theme.surface, AutoScroll = true };
            _sidebarHost = new CornScrollHost(_sidebar) { Width = Dpi.S(226), Dock = DockStyle.Left };
            _sidebarHost.SizeChanged += (s, e) => settleScroll(_sidebarHost);
            _sidebar.Paint += (s, e) =>
            {
                using var p = new Pen(theme.border);
                e.Graphics.DrawLine(p, _sidebar.ClientSize.Width - 1, 0, _sidebar.ClientSize.Width - 1, _sidebar.Height);
                // Subtle purple gradient at top — matches website section hero
                using var grad = new LinearGradientBrush(new Rectangle(0, 0, _sidebar.ClientSize.Width, Dpi.S(80)),
                    Color.FromArgb(18, theme.skyPurple), Color.Transparent, LinearGradientMode.Vertical);
                e.Graphics.FillRectangle(grad, 0, 0, _sidebar.ClientSize.Width, Dpi.S(80));
            };

            // "// CATEGORIES" — website section-label mono style with gold accent
            _sidebar.Controls.Add(uiHelpers.lbl("// CATEGORIES", theme.mono(9f, true), theme.accent, 14, 12));

            int y = Dpi.S(38);
            foreach (var cat in sidebarCategories)
            {
                if (cat is "Startup" or "History" or "Driver Cleanup")
                {
                    _sidebar.Controls.Add(new Panel { BackColor = theme.border, Bounds = new Rectangle(Dpi.S(8), y + Dpi.S(2), Dpi.S(210), 1) });
                    y += Dpi.S(10);
                }
                var btn = makeSidebarBtn(cat);
                btn.SetBounds(Dpi.S(8), y, Dpi.S(210), Dpi.S(36));
                _sidebar.Controls.Add(btn);
                y += Dpi.S(38);
            }

            y += Dpi.S(8);
            var selAll  = new flatButton("✔ Select All", theme.accent)  { Bounds = new Rectangle(Dpi.S(8),   y, Dpi.S(108), Dpi.S(32)) };
            var selNone = new flatButton("✘ None",       theme.surface2) { Bounds = new Rectangle(Dpi.S(122), y, Dpi.S(96), Dpi.S(32)) };
            selAll.Click  += (s, e) => setAllInView(true);
            selNone.Click += (s, e) => setAllInView(false);
            _sidebar.Controls.AddRange(new Control[] { selAll, selNone });
        }

        private static string emoji(string cat) => catEmoji.TryGetValue(cat, out var em) ? em : "📦";

        private Button makeSidebarBtn(string cat)
        {
            var btn = new Button
            {
                Text = $"  {emoji(cat)}  {cat}", TextAlign = ContentAlignment.MiddleLeft,
                FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Tag = cat
            };
            btn.FlatAppearance.BorderSize = 0;
            styleSidebarBtn(btn);

            // Badge paint — small pill with the selection count on the right
            btn.Paint += (s, e) =>
            {
                int count = _tiles.Count(t => t.isChecked && (cat == "All" || t.entry.category == cat));
                if (count == 0) return;

                bool   active = cat == _activeCategory;
                string badge  = count.ToString();
                var    font   = theme.ui(8.5f, true);
                var    g      = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                SizeF sz = g.MeasureString(badge, font);
                int pw = (int)sz.Width + Dpi.S(10), ph = Dpi.S(18), px = btn.Width - pw - Dpi.S(8), py = (btn.Height - ph) / 2;
                using var pill = new SolidBrush(active ? theme.accent : Color.FromArgb(50, theme.accent));
                g.fillRoundedRect(pill, px, py, pw, ph, ph / 2);
                using var text = new SolidBrush(active ? theme.accentText : theme.accent);
                g.DrawString(badge, font, text, px + (pw - sz.Width) / 2f, py + (ph - sz.Height) / 2f);
            };

            btn.Click += (s, e) => openCategory(cat);
            return btn;
        }

        private void openCategory(string cat)
        {
            _activeCategory = cat;
            clearSearch();
            refreshSidebar();
            if (cat == "History")                         showView(_histHost, buildHistoryContent);
            else if (_tabs.TryGetValue(cat, out var tab)) showView(tab, tab.activate);
            else                                          populateGrid(cat);
        }

        private void styleSidebarBtn(Button btn)
        {
            bool active   = (string)btn.Tag == _activeCategory;
            btn.BackColor = active ? theme.accent : Color.Transparent;
            btn.ForeColor = active ? theme.accentText : theme.textDim;
            btn.Font      = theme.mono(9.5f, active);
            btn.FlatAppearance.MouseOverBackColor = active ? theme.accentHov : theme.surface2;
        }

        private void refreshSidebar()
        {
            foreach (var btn in _sidebar.Controls.OfType<Button>().Where(b => b.Tag is string)) styleSidebarBtn(btn);
            bool open = _activeCategory == settingsKey;
            _settingsBtn.BackColor = _settingsBtn.FlatAppearance.MouseDownBackColor = open ? theme.accent : theme.surface2;
            _settingsBtn.ForeColor = open ? theme.accentText : theme.textPri;
            _settingsBtn.FlatAppearance.MouseOverBackColor = open ? theme.accentHov : theme.border;
        }

        // Hides every full-page view in the main area, then shows the requested one.
        private void showView(Control view, Action init)
        {
            foreach (Control c in _mainArea.Controls) c.Visible = c == view;
            init?.Invoke();
        }
    }
}
