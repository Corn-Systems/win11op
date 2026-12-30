using System.Drawing;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    // A themed, scrollable text report with a row of buttons — used by Preview Changes and the
    // "reverted by Windows" check, where a MessageBox would be far too long to read.
    // show() returns the key of the button that was clicked, or null when the window was closed.
    public class reportDialog : Form
    {
        private string _choice;

        private reportDialog(string title, string heading, RichTextBox box, (string key, string text, bool primary)[] buttons)
        {
            // No Dpi.Update here: before the window exists it reports the system DPI, not this monitor's.
            // Dpi.Current already matches the main window, and this opens on top of it.
            AutoScaleMode   = AutoScaleMode.None;
            Text            = title;
            BackColor       = theme.bg;
            ForeColor       = theme.textPri;
            Font            = theme.ui(10f);
            StartPosition   = FormStartPosition.CenterParent;
            ShowInTaskbar   = false;
            MinimizeBox     = false;
            Size            = new Size(Dpi.S(860), Dpi.S(620));
            MinimumSize     = new Size(Dpi.S(480), Dpi.S(320));
            DarkTitleBar.Apply(this, theme.dusk, theme.textPri, theme.duskLine);

            var header = new Panel { Dock = DockStyle.Top, Height = Dpi.S(52), BackColor = theme.dusk };
            uiHelpers.bottomBorder(header);
            var headLbl = uiHelpers.lbl(heading, theme.mono(11f, true), theme.accent, 18, 0);
            headLbl.AutoSize    = false;
            headLbl.Bounds      = new Rectangle(Dpi.S(18), 0, Dpi.S(700), Dpi.S(52));
            headLbl.TextAlign   = ContentAlignment.MiddleLeft;
            headLbl.AutoEllipsis = true;
            headLbl.Anchor      = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            header.Controls.Add(headLbl);

            var boxHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Dpi.S(14), Dpi.S(10), Dpi.S(6), Dpi.S(6)), BackColor = box.BackColor };
            boxHost.Controls.Add(box);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = Dpi.S(58), BackColor = theme.surface };
            footer.Paint += (s, e) =>
            {
                using var p = new Pen(theme.border);
                e.Graphics.DrawLine(p, 0, 0, footer.Width, 0);
            };
            var row = new FlowLayoutPanel
            {
                Dock = DockStyle.Right, FlowDirection = FlowDirection.RightToLeft, WrapContents = false,
                AutoSize = true, BackColor = Color.Transparent, Padding = new Padding(0, Dpi.S(10), Dpi.S(10), 0)
            };
            // RightToLeft flow: add in reverse so the buttons read left-to-right as given
            for (int i = buttons.Length - 1; i >= 0; i--)
            {
                var (key, text, primary) = buttons[i];
                var b = new flatButton(text, primary ? theme.accent : theme.surface2)
                {
                    Margin = new Padding(Dpi.S(6), 0, 0, 0), UseMnemonic = false,
                    Font = primary ? theme.mono(9.5f, true) : theme.ui(10f)
                }.fit(36);
                b.Click += (s, e) => { _choice = key; Close(); };
                row.Controls.Add(b);
            }
            footer.Controls.Add(row);

            Controls.AddRange(new Control[] { boxHost, footer, header });
        }

        public static string show(IWin32Window owner, string title, string heading, string body,
                                  params (string key, string text, bool primary)[] buttons) =>
            show(owner, title, heading, new darkRichTextBox
            {
                Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.None,
                BackColor = theme.bg, ForeColor = theme.textDim, Font = theme.f("Consolas", 10f),
                ScrollBars = RichTextBoxScrollBars.Vertical, DetectUrls = false, Text = body   // last, so it takes the colours above
            }, buttons);

        // For text with its own formatting, such as the privacy policy
        public static string show(IWin32Window owner, string title, string heading, RichTextBox box,
                                  params (string key, string text, bool primary)[] buttons)
        {
            using var dlg = new reportDialog(title, heading, box, buttons);
            dlg.ShowDialog(owner);
            return dlg._choice;
        }
    }
}
