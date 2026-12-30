using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    public enum appliedSource { none, appliedByApp, detectedOnSystem }
    public enum tileStatus    { none, running, done, failed }

    public class tweakTile : Panel
    {
        private bool          _checked;
        private appliedSource _applied;
        private tileStatus    _status;
        private string        _statusText = "";
        private Color         _statusColor;
        private Label         _nameLabel, _descLabel;

        public tweakEntry entry { get; }
        public tileStatus status => _status;
        public event EventHandler checkedChanged;

        // Why this tweak can't be used on this PC (null = usable). An unavailable tile can never be
        // checked, so presets, Select All and profile imports all skip it without special-casing.
        public string unavailableReason { get; private set; }
        // Hardware isn't present at all — the grid hides the tile instead of greying it
        public bool hiddenByHardware { get; private set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool isChecked
        {
            get => _checked;
            set
            {
                _checked  = value && unavailableReason == null;
                value     = _checked;
                // Subtle gold-tinted warm surface when selected — matches website featured card
                BackColor = value ? theme.accentGlow : theme.card;
                Invalidate();
                checkedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        // Palette colours only: gold = speed, lavender = protection, orange / red = take care
        private static readonly Dictionary<string, Color> catAccent = new()
        {
            ["Performance"]    = theme.accent,
            ["Privacy"]        = theme.skyPurple,
            ["Responsiveness"] = theme.accent,
            ["Gaming"]         = theme.accent,
            ["Network"]        = theme.accent,
            ["Bloatware"]      = theme.danger,
            ["Advanced"]       = theme.meteor,
            ["Security"]       = theme.skyPurple,
            ["Laptop"]         = theme.textDim,
        };

        public const int minWidth = 270;   // logical pixels; the grid widens tiles from here to fill the row

        public tweakTile(tweakEntry entry)
        {
            this.entry     = entry;
            Size      = new Size(Dpi.S(minWidth), Dpi.S(136));
            BackColor = theme.card;
            Margin    = new Padding(Dpi.S(5));
            Cursor    = Cursors.Hand;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

            Color ac = catAccent.TryGetValue(entry.category, out var c) ? c : theme.accent;

            Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var border = new Pen(_checked ? Color.FromArgb(120, ac) : theme.border, 1f);
                g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
                using var accent = new SolidBrush(_checked ? ac : Color.FromArgb(60, ac));
                g.FillRectangle(accent, 0, 0, Dpi.S(2), Height);

                if (_checked)
                {
                    // Checkmark indicator — filled accent circle with a dark check
                    g.FillEllipse(accent, Width - Dpi.S(20), Dpi.S(8), Dpi.S(12), Dpi.S(12));
                    using var tick = new Pen(theme.accentText, Dpi.S(1.5f));
                    g.DrawLines(tick, new[]
                    {
                        new Point(Width - Dpi.S(18), Dpi.S(14)), new Point(Width - Dpi.S(15), Dpi.S(17)), new Point(Width - Dpi.S(11), Dpi.S(11))
                    });
                }

                // "Already applied" indicator — dot + label at the right end of the category row
                if (_applied != appliedSource.none && _status == tileStatus.none)
                {
                    Color dot = _applied == appliedSource.detectedOnSystem ? theme.skyPurple : theme.success;
                    using var dotBr = new SolidBrush(dot);
                    using var txtBr = new SolidBrush(Color.FromArgb(200, dot));
                    float x = Width - Dpi.S(8) - g.MeasureString("applied", theme.mono(8f)).Width;
                    g.FillEllipse(dotBr, x - Dpi.S(8), Dpi.S(62), Dpi.S(6), Dpi.S(6));
                    g.DrawString("applied", theme.mono(8f), txtBr, x, Dpi.S(57));
                }

                if (_statusText.Length > 0)
                {
                    using var sb = new SolidBrush(_statusColor);
                    g.DrawString(_statusText, theme.mono(8f), sb, Width - Dpi.S(8) - g.MeasureString(_statusText, theme.mono(8f)).Width, Dpi.S(57));
                }

                if (unavailableReason != null)
                {
                    using var sb  = new SolidBrush(theme.warning);
                    using var fmt = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
                    g.DrawString("⛔ " + unavailableReason, theme.mono(8f), sb,
                                 new RectangleF(Dpi.S(10), Height - Dpi.S(20), Width - Dpi.S(16), Dpi.S(17)), fmt);
                }
            };

            Controls.AddRange(new Control[]
            {
                new Label
                {
                    Text = entry.icon, Font = theme.f(theme.emojiFont, 20f), BackColor = Color.Transparent,
                    Size = new Size(Dpi.S(44), Dpi.S(44)), Location = new Point(Dpi.S(6), Dpi.S(8)),
                    TextAlign = ContentAlignment.MiddleCenter
                },
                new Label
                {
                    Text = entry.name, Font = theme.mono(10f, true), ForeColor = theme.textPri, BackColor = Color.Transparent,
                    Size = new Size(Dpi.S(194), Dpi.S(48)), Location = new Point(Dpi.S(52), Dpi.S(6)), TextAlign = ContentAlignment.MiddleLeft,
                    AutoEllipsis = true, UseMnemonic = false
                },
                new Label
                {
                    Text = entry.description, Font = theme.ui(10f), ForeColor = theme.textDim, BackColor = Color.Transparent,
                    Size = new Size(Dpi.S(256), Dpi.S(56)), Location = new Point(Dpi.S(7), Dpi.S(77)),
                    AutoEllipsis = true, UseMnemonic = false
                },
                new Label
                {
                    Text = entry.isAdvanced ? "⚠ ADV" : entry.category.ToUpper(), Font = theme.mono(8f, true),
                    ForeColor = Color.FromArgb(180, ac), BackColor = Color.FromArgb(30, ac),
                    AutoSize = true, Location = new Point(Dpi.S(10), Dpi.S(57)), Padding = new Padding(Dpi.S(3), Dpi.S(1), Dpi.S(3), Dpi.S(1))
                },
            });

            (_nameLabel, _descLabel) = ((Label)Controls[1], (Label)Controls[2]);
            SizeChanged += (s, e) =>
            {
                _nameLabel.Width = Width - _nameLabel.Left - Dpi.S(24);   // clear of the check mark
                _descLabel.Width = Width - _descLabel.Left * 2;
            };

            void toggle(object s, EventArgs e) { if (unavailableReason == null) isChecked = !_checked; }
            Click += toggle;
            foreach (Control child in Controls) child.Click += toggle;
            MouseEnter += (s, e) => { if (!_checked && unavailableReason == null) BackColor = theme.surface2; };
            MouseLeave += (s, e) => { if (!_checked && unavailableReason == null) BackColor = theme.card; };
        }

        // Marks the tile unusable (reason) or usable again (null). Unchecks it first, so a tile
        // selected before the hardware scan finished can't slip into a run.
        public void setAvailability(avail state, string reason)
        {
            unavailableReason = state == avail.ok ? null : reason ?? "not available";
            hiddenByHardware  = state == avail.hidden;
            if (unavailableReason != null && _checked) isChecked = false;
            bool off = unavailableReason != null;
            Cursor = off ? Cursors.Default : Cursors.Hand;
            _nameLabel.ForeColor = off ? theme.textSec : theme.textPri;
            _descLabel.ForeColor = off ? theme.textSec : theme.textDim;
            _descLabel.Height    = Dpi.S(off ? 38 : 56);   // two lines, leaving the bottom one for the reason
            foreach (Control c in Controls) c.Cursor = Cursor;
            Invalidate();
        }

        public void setApplied(appliedSource source)
        {
            _applied = source;
            Invalidate();
        }

        public void setStatus(tileStatus status)
        {
            _status = status;
            (_statusText, _statusColor) = status switch
            {
                tileStatus.running => ("⏳ Running...", theme.warning),
                tileStatus.done    => ("✔ Done", theme.success),
                tileStatus.failed  => ("✘ Failed — see log", theme.danger),
                _                  => ("", _statusColor)
            };
            Invalidate();
        }
    }
}
