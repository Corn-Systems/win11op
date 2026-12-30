using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    // Run history page
    public partial class mainForm
    {
        private void buildHistoryContent()
        {
            _histPanel.SuspendLayout();
            uiHelpers.clearAndDispose(_histPanel);
            // Padding only moves docked children, so the margin has to be in the positions themselves
            int pad = _histPanel.Padding.Left, w = _histHost.Width - pad * 2;

            var topRow = new Panel
            {
                Bounds = new Rectangle(pad, Dpi.S(8), w, Dpi.S(44)), BackColor = Color.Transparent
            };
            var clearBtn = new flatButton("Clear History", theme.danger)
            {
                Size = new Size(Dpi.S(120), Dpi.S(28)), Location = new Point(w - Dpi.S(124), Dpi.S(8)),
                Anchor = AnchorStyles.Right | AnchorStyles.Top
            };
            clearBtn.Click += (s, e) =>
            {
                if (MessageBox.Show("Clear all run history?", "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                changeLog.clear();
                BeginInvoke(new Action(buildHistoryContent));   // rebuilding disposes this button — let its click finish first
            };
            topRow.Controls.AddRange(new Control[] { uiHelpers.lbl("// RUN HISTORY", theme.ui(9f, true), theme.textSec, 0, 13), clearBtn });
            _histPanel.Controls.Add(topRow);

            int y = Dpi.S(60);
            if (changeLog.entries.Count == 0)
                _histPanel.Controls.Add(uiHelpers.lbl("No runs recorded yet. Apply some tweaks to start tracking history.", theme.ui(10f), theme.textSec, 20, 70));

            foreach (var entry in changeLog.entries)
            {
                var card = new Panel
                {
                    Bounds = new Rectangle(pad, y, w, Dpi.S(86)), BackColor = theme.surface
                };
                card.Paint += (s, e) =>
                {
                    using var pen    = new Pen(theme.border);
                    using var stripe = new SolidBrush(theme.accent);
                    e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
                    e.Graphics.FillRectangle(stripe, 0, 0, Dpi.S(3), card.Height);
                };

                string stats = $"✔ {entry.passed} succeeded   ✘ {entry.failed} failed" + (entry.restorePoint ? "   🛡 Restore Point" : "");
                card.Controls.AddRange(new Control[]
                {
                    uiHelpers.lbl(entry.timestamp,                   theme.ui(9f, true), theme.accent,   14, 10),
                    uiHelpers.lbl(entry.windowsVer,                  theme.ui(8.5f),     theme.textSec, 14, 28),
                    uiHelpers.lbl($"Categories: {entry.categories}", theme.ui(9f),       theme.textPri, 14, 46),
                    uiHelpers.lbl(stats, theme.ui(9f, true), entry.failed == 0 ? theme.success : theme.warning, 14, 64),
                });

                var details = entry.details ?? new();   // null when hand-edited JSON drops the field
                if (details.Count > 0)
                {
                    var dl = uiHelpers.lbl(string.Join("  ·  ", details.Take(8)) + (details.Count > 8 ? $"  … +{details.Count - 8} more" : ""),
                                           theme.f("Consolas", 7.5f), theme.textSec, 14, 82, 30);
                    dl.Width  = card.Width - Dpi.S(30);
                    dl.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                    card.Controls.Add(dl);
                    card.Height = Dpi.S(118);
                }

                _histPanel.Controls.Add(card);
                y += card.Height + Dpi.S(8);
            }
            _histPanel.ResumeLayout(true);
        }
    }
}
