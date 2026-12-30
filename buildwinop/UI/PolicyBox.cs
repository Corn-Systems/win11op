using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    // Shows privacyPolicy.text with its headings and bold lead-ins, in the start-up window and from ⚙ Settings.
    // "# " starts a heading; in a "• Name: text" line, the name is bold; "[words](https://…)" is a link.
    public class policyBox : darkRichTextBox
    {
        private readonly List<(int start, int end, string url)> _links = new();

        public policyBox()
        {
            ReadOnly       = true;
            BorderStyle    = BorderStyle.None;
            Dock           = DockStyle.Fill;
            BackColor      = theme.card;
            ForeColor      = theme.textDim;
            Font           = theme.ui(10f);
            ScrollBars     = RichTextBoxScrollBars.Vertical;
            AccessibleName = "Privacy policy";
            DetectUrls     = false;   // Windows draws those in a dark blue that can't be read on this palette
            MouseMove += (s, e) => Cursor = urlAt(e.Location) == null ? Cursors.IBeam : Cursors.Hand;
            MouseUp   += (s, e) =>
            {
                string url = e.Button == MouseButtons.Left && SelectionLength == 0 ? urlAt(e.Location) : null;
                if (url != null) proc.open(url);
            };
        }

        // Written once the window exists: colours and fonts set before that can be lost
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Clear();
            _links.Clear();
            foreach (var line in privacyPolicy.text.Split('\n'))
            {
                int colon = line.StartsWith("• ") ? line.IndexOf(':') : -1;
                if (line.StartsWith("# ")) add(line[2..], theme.mono(10.5f, true), theme.accent);
                else if (colon > 0)
                {
                    add(line[..(colon + 1)], theme.ui(10f, true), theme.textPri);
                    add(line[(colon + 1)..], theme.ui(10f), theme.textDim);
                }
                else addWithLinks(line);
                AppendText("\n");
            }
            Select(0, 0);
            ScrollToCaret();
        }

        private void addWithLinks(string line)
        {
            int at = 0;
            foreach (Match m in Regex.Matches(line, @"\[(.+?)\]\((https://[^)]+)\)"))
            {
                add(line[at..m.Index], theme.ui(10f), theme.textDim);
                int start = TextLength;
                add(m.Groups[1].Value, theme.f(theme.uiFont, 10f, FontStyle.Underline), theme.skyPurple);
                _links.Add((start, TextLength, m.Groups[2].Value));
                at = m.Index + m.Length;
            }
            add(line[at..], theme.ui(10f), theme.textDim);
        }

        private string urlAt(Point p)
        {
            int i = GetCharIndexFromPosition(p);
            foreach (var (start, end, url) in _links)
                if (i >= start && i < end) return url;
            return null;
        }

        private void add(string text, Font font, Color color)
        {
            Select(TextLength, 0);
            SelectionFont  = font;
            SelectionColor = color;
            AppendText(text);
        }
    }
}
