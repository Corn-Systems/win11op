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
        private const int historyShown = 100;   // each card is several windows, so a long history would take seconds to open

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
                Anchor = AnchorStyles.Right | AnchorStyles.Top
            }.fit(32);
            clearBtn.Location = new Point(w - clearBtn.Width, Dpi.S(6));
            clearBtn.Click += (s, e) =>
            {
                if (MessageBox.Show("Clear all run history?", "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                changeLog.clear();
                BeginInvoke(new Action(buildHistoryContent));   // rebuilding disposes this button — let its click finish first
            };
            topRow.Controls.AddRange(new Control[] { uiHelpers.lbl("// RUN HISTORY", theme.mono(11f, true), theme.textPri, 0, 13), clearBtn });
            _histPanel.Controls.Add(topRow);

            int y = Dpi.S(60);
            if (changeLog.entries.Count == 0)
                _histPanel.Controls.Add(uiHelpers.lbl("No runs recorded yet. Apply some tweaks to start tracking history.", theme.ui(10f), theme.textSec, 20, 70));

            foreach (var entry in changeLog.entries.Take(historyShown))
            {
                var card = new Panel
                {
                    Bounds = new Rectangle(pad, y, w, Dpi.S(98)), BackColor = theme.surface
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
                    uiHelpers.lbl(entry.timestamp,                   theme.ui(10f, true), theme.accent,   14, 10),
                    uiHelpers.lbl(entry.windowsVer,                  theme.ui(10f),       theme.textDim,  14, 30),
                    uiHelpers.lbl($"Categories: {entry.categories}", theme.ui(10f),       theme.textPri,  14, 50),
                    uiHelpers.lbl(stats, theme.ui(10f, true), entry.failed == 0 ? theme.success : theme.warning, 14, 70),
                });

                var details = entry.details ?? new();   // null when hand-edited JSON drops the field
                if (details.Count > 0)
                {
                    var dl = uiHelpers.lbl(string.Join("  ·  ", details.Take(8)) + (details.Count > 8 ? $"  … +{details.Count - 8} more" : ""),
                                           theme.f("Consolas", 9f), theme.textSec, 14, 94, 34);
                    dl.Width  = card.Width - Dpi.S(30);
                    dl.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                    card.Controls.Add(dl);
                    card.Height = Dpi.S(134);
                }

                _histPanel.Controls.Add(card);
                y += card.Height + Dpi.S(8);
            }
            if (changeLog.entries.Count > historyShown)
            {
                var more = uiHelpers.lbl($"Showing the last {historyShown} of {changeLog.entries.Count} runs.", theme.ui(10f), theme.textSec, 20, 0);
                more.Top = y;
                _histPanel.Controls.Add(more);
            }
            _histPanel.ResumeLayout(true);
        }
    }
}
