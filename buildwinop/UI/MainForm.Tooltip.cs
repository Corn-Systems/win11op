using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    // Hover tooltip with the live "now" values
    public partial class mainForm
    {
        private void buildTooltip()
        {
            _ttTitle = new Label
            {
                Font = theme.f("Segoe UI Semibold", 11f), ForeColor = theme.textPri, BackColor = Color.Transparent,
                Location = new Point(Dpi.S(16), Dpi.S(10)), Size = new Size(Dpi.S(332), Dpi.S(22)),
                UseMnemonic = false   // "Inking & Typing" etc. — the & was being eaten as a mnemonic
            };
            _ttWhat = new Label
            {
                Font = theme.f("Consolas", 9.5f), ForeColor = theme.textDim, BackColor = Color.Transparent,
                Location = new Point(Dpi.S(16), Dpi.S(38)), Size = new Size(Dpi.S(332), Dpi.S(120)), UseMnemonic = false
            };
            _tooltip = new Panel { BackColor = theme.surface2, Size = new Size(Dpi.S(360), 0), Visible = false };
            _tooltip.Paint += (s, e) =>
            {
                using var pen = new Pen(Color.FromArgb(80, theme.accent), 1f);
                e.Graphics.DrawRectangle(pen, 0, 0, _tooltip.Width - 1, _tooltip.Height - 1);
                using var bar = new SolidBrush(theme.accent);
                e.Graphics.FillRectangle(bar, 0, 0, Dpi.S(3), _tooltip.Height);
            };
            _tooltip.Controls.AddRange(new Control[] { _ttTitle, _ttWhat });

            // Hide timer — small delay so moving between tiles doesn't flicker
            _ttHideTimer = new System.Windows.Forms.Timer { Interval = 120 };
            _ttHideTimer.Tick += (s, e) => { _ttHideTimer.Stop(); _tooltip.Visible = false; };

            Controls.Add(_tooltip);
            _tooltip.BringToFront();
        }

        // Live "what is it set to right now" lines for power-plan tweaks. Read off the UI thread the
        // first time a tile is hovered, cached until the next run/undo. "" = nothing to show.
        private readonly Dictionary<string, string> _nowCache = new();
        private readonly HashSet<string> _nowPending = new();
        private tweakTile _ttTile;

        private async void loadCurrentValueAsync(string key)
        {
            if (!_nowPending.Add(key)) return;
            try
            {
                string now = await Task.Run(() => tweakDetector.currentSummary(key));
                _nowCache[key] = now ?? "";
                if (_ttTile?.entry.tweakKey == key && _tooltip.Visible) showTooltip(_ttTile);
            }
            catch (Exception ex) { sessionLog.write("TOOLTIP NOW", ex); }   // form closed mid-read
            finally { _nowPending.Remove(key); }
        }

        private void showTooltip(tweakTile tile)
        {
            _ttHideTimer.Stop();
            string raw = tile.entry.whatItChanges;
            if (string.IsNullOrEmpty(raw)) return;

            _ttTile       = tile;
            _ttTitle.Text = tile.entry.name;
            // First line is the command / registry change, the rest explains it
            int split = raw.IndexOf('\n');
            _ttWhat.Text = split < 0 ? raw : raw[..split].Trim() + "\n\n" + raw[(split + 1)..].Trim();

            if (tile.unavailableReason != null) _ttWhat.Text += "\n\n⛔ Not available here: " + tile.unavailableReason;
            else if (tweakEngine.powerTweaks.ContainsKey(tile.entry.tweakKey))
            {
                string side = tile.entry.tweakKey.StartsWith("Lap_", StringComparison.Ordinal) ? "battery" : "plugged in";
                if (_nowCache.TryGetValue(tile.entry.tweakKey, out string now)) { if (now.Length > 0) _ttWhat.Text += $"\n\nNow ({side}): " + now; }
                else loadCurrentValueAsync(tile.entry.tweakKey);
            }
            using (var g = _ttWhat.CreateGraphics())
                _ttWhat.Height = Math.Max((int)g.MeasureString(_ttWhat.Text, _ttWhat.Font, _ttWhat.Width).Height + Dpi.S(8), Dpi.S(30));
            _tooltip.Height = _ttWhat.Bottom + Dpi.S(12);
            _tooltip.Invalidate();   // or the old bottom border stays behind as a line across the text

            // Right of the tile, flipped left if it would overflow; clamped above the bottom bar,
            // and below the top bar (a tall tooltip on a short window used to go off the top)
            Point pt = PointToClient(tile.PointToScreen(Point.Empty));
            int x = pt.X + tile.Width + Dpi.S(6);
            if (x + _tooltip.Width > ClientSize.Width - Dpi.S(10)) x = pt.X - _tooltip.Width - Dpi.S(6);
            int y = Math.Min(pt.Y, ClientSize.Height - _bottomBar.Height - _tooltip.Height - Dpi.S(10));
            y = Math.Max(y, _topBar.Bottom + Dpi.S(4));

            _tooltip.Location = new Point(x, y);
            _tooltip.Visible  = true;
            _tooltip.BringToFront();
        }

        private void hideTooltip() => _ttHideTimer.Start();
    }
}
