using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    // Shared shell for the full-page tabs (Startup, Services, Driver Cleanup, Clean, Settings): a toolbar
    // with a "// TITLE" label, live summary and right-aligned buttons over an auto-scrolling row stack.
    // Sizes passed to the helpers below (button widths, gaps, row heights) are logical 96-dpi pixels.
    public abstract class listTab : Panel
    {
        protected readonly Panel toolbar  = new() { BackColor = theme.surface, Height = Dpi.S(62), Dock = DockStyle.Top };
        protected readonly Panel scroller = new()
        {
            BackColor = theme.bg, AutoScroll = true,
            Padding = new Padding(Dpi.S(16), Dpi.S(10), Dpi.S(16), Dpi.S(10))
        };
        protected readonly Panel inner    = new() { BackColor = theme.bg };   // sized by reflow; AutoSize kept it as wide as its rows when the window shrank
        protected readonly Label summary;
        private readonly CornScrollHost _host;   // clips the native scrollbar, so its width is the visible width
        private bool _loaded;
        private int  _busy, _changing;

        // A scan / clean / removal is in flight — the main form postpones a DPI rebuild until it ends.
        public bool isBusy => _busy > 0;
        // …and it's removing or moving files, so closing the app now would cut it off halfway
        public bool isChangingFiles => _changing > 0;
        public event EventHandler idle;   // the last in-flight job finished

        protected listTab(string title)
        {
            SuspendLayout();   // no layout (and so no Reflow) until the subclass has built its controls
            BackColor = theme.bg;
            Dock      = DockStyle.Fill;
            Visible   = false;
            uiHelpers.bottomBorder(toolbar);
            summary = uiHelpers.lbl("", theme.ui(9.5f), theme.textDim, 16, 34, 20);   // under the title, so long ones have room
            toolbar.Controls.AddRange(new Control[] { uiHelpers.lbl("// " + title, theme.mono(11f, true), theme.textPri, 16, 10), summary });
            toolbar.SizeChanged += (s, e) => summary.Width = Math.Max(Dpi.S(80), toolbar.Width - summary.Left * 2);   // alignRight narrows it to clear its buttons
            inner.Location = new Point(scroller.Padding.Left, scroller.Padding.Top);   // Padding only moves docked children, so rows sat flush against the sidebar
            scroller.Controls.Add(inner);
            _host = new CornScrollHost(scroller) { Dock = DockStyle.Fill };
            _host.SizeChanged += (s, e) =>
            {
                fitInner();
                reflow();
                // The native bars were worked out for the old width; settle them, then clip again
                scroller.PerformLayout();
                _host.LayoutContent();
            };
            Controls.Add(_host);
            Controls.Add(toolbar);   // docked top, added last
            ResumeLayout(false);
        }

        // First view loads the tab; startupTab overrides to reload on every visit.
        public virtual void activate()
        {
            if (_loaded) return;
            _loaded = true;
            onFirstActivate();
        }

        protected virtual void onFirstActivate() { }
        protected abstract void reflow();

        protected static flatButton ghost(string text, EventHandler click, Color? fg = null, Font font = null)
        {
            var b = new flatButton(text, theme.surface2) { ForeColor = fg ?? theme.textDim };
            if (font != null) b.Font = font;
            b.fit(32);
            b.Click += click;
            return b;
        }

        protected static flatButton primary(string text, Color bg, EventHandler click)
        {
            var b = new flatButton(text, bg) { Font = theme.mono(9f, true) }.fit(32);
            b.Click += click;
            return b;
        }

        // Adds toolbar buttons and keeps them right-aligned — pass them right-to-left, each with the gap after it.
        protected void alignRight(params (Control c, int gap)[] buttons)
        {
            foreach (var (c, _) in buttons) toolbar.Controls.Add(c);
            toolbar.SizeChanged += (s, e) =>
            {
                uiHelpers.layoutButtonsRightToLeft(toolbar, 15, buttons);
                summary.Width = Math.Max(Dpi.S(80), buttons.Min(b => b.c.Left) - summary.Left - Dpi.S(12));
            };
        }

        protected void fitInner() => inner.Width = Math.Max(Dpi.S(100), _host.Width - scroller.Padding.Horizontal);

        // Swaps in a fresh set of rows (disposing the old ones) and wires each row's Changed event.
        protected void setRows<t>(List<t> rows, IEnumerable<t> fresh, Action changed) where t : cardRow
        {
            foreach (var r in rows) r.Dispose();
            rows.Clear();
            foreach (var r in fresh)
            {
                r.changed += (s, e) => changed();
                rows.Add(r);
                inner.Controls.Add(r);
            }
            fitInner();
            reflow();
        }

        // "// TITLE" row above a group of cards
        protected static Panel groupHeader(string title)
        {
            var hdr = new Panel { Height = Dpi.S(40), BackColor = Color.Transparent };
            hdr.Controls.Add(uiHelpers.lbl($"// {title.ToUpper()}", theme.mono(9f, true), theme.accent, 0, 13));
            uiHelpers.bottomBorder(hdr);
            return hdr;
        }

        // busy() for jobs that remove or move files — the main form warns before closing during one
        protected async Task<bool> busyChanging(string status, Func<Task> work, params Control[] locked)
        {
            _changing++;
            try { return await busy(status, work, locked); }
            finally { _changing--; }
        }

        // Runs a background job with the given controls disabled. A failure is logged and shown in
        // the summary instead of escaping an async handler and leaving the buttons disabled for good.
        protected async Task<bool> busy(string status, Func<Task> work, params Control[] locked)
        {
            foreach (var c in locked) c.Enabled = false;
            summary.Text = status;
            _busy++;
            try { await work(); return true; }
            catch (Exception ex)
            {
                sessionLog.write(GetType().Name.ToUpper(), ex);
                summary.Text = "✘ " + ex.Message;
                return false;
            }
            finally
            {
                foreach (var c in locked) c.Enabled = true;
                if (--_busy == 0) idle?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}
