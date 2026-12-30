using System;
using System.Drawing;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    // Shown at the first launch (and again when the privacy policy changes): the policy, and one
    // question each for the update check and Discord. Both start off. Closing the window without
    // pressing Continue saves nothing, so the app runs with what was saved before and asks next time.
    public class welcomeDialog : Form
    {
        private readonly optionCard _updates = optionCard.updates(appSettings.current.checkForUpdates);
        private readonly optionCard _discord = optionCard.discord(appSettings.current.discordRichPresence);

        private welcomeDialog()
        {
            AutoScaleMode   = AutoScaleMode.None;
            Text            = "Win11 Optimizer";
            BackColor       = theme.bg;
            ForeColor       = theme.textPri;
            Font            = theme.ui(9f);
            StartPosition   = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox     = MinimizeBox = ShowInTaskbar = false;
            ClientSize      = new Size(Dpi.S(620), Dpi.S(520));
            DarkTitleBar.Apply(this, theme.dusk, theme.textPri, theme.duskLine);

            int x = Dpi.S(20), w = ClientSize.Width - Dpi.S(40);
            var intro = uiHelpers.lbl("Two optional features. Both are off unless you turn them on, and you can change them any time in ⚙ Settings, top right.",
                                      theme.ui(9f), theme.textDim, 20, 46, 36);
            intro.Width = w;
            _updates.SetBounds(x, Dpi.S(90),  w, _updates.Height);
            _discord.SetBounds(x, Dpi.S(190), w, _discord.Height);
            _discord.setNote(discordPresence.clientId.Length == 0 ? "Not available in this version yet. Your choice is saved for when it is." : "", theme.warning);

            var policy = new darkRichTextBox
            {
                ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = theme.card, ForeColor = theme.textDim,
                Font = theme.ui(9f), ScrollBars = RichTextBoxScrollBars.Vertical, Dock = DockStyle.Fill, AccessibleName = "Privacy policy", Text = privacyPolicy.text
            };
            policy.LinkClicked += (s, e) => { if (e.LinkText.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) proc.open(e.LinkText); };
            var policyHost = new Panel { BackColor = theme.card, Padding = new Padding(Dpi.S(12)), Bounds = new Rectangle(x, Dpi.S(320), w, Dpi.S(130)) };
            policyHost.Controls.Add(policy);

            var go = new flatButton("Continue", theme.accent) { Size = new Size(Dpi.S(130), Dpi.S(36)), Font = theme.mono(9f, true), DialogResult = DialogResult.OK };
            go.Location  = new Point(ClientSize.Width - go.Width - Dpi.S(20), Dpi.S(466));
            AcceptButton = go;

            Controls.AddRange(new Control[]
            {
                uiHelpers.lbl("// BEFORE YOU START", theme.mono(10f, true), theme.accent, 20, 18), intro, _updates, _discord,
                uiHelpers.lbl("// PRIVACY POLICY", theme.mono(8f, true), theme.accent, 20, 298), policyHost, go,
            });
            ActiveControl = go;
        }

        public static void show(IWin32Window owner)
        {
            using var dlg = new welcomeDialog();
            if (dlg.ShowDialog(owner) != DialogResult.OK) return;
            appSettings.current.checkForUpdates      = dlg._updates.isOn;
            appSettings.current.discordRichPresence  = dlg._discord.isOn;
            appSettings.current.privacyPolicyVersion = privacyPolicy.version;
            appSettings.save();
        }
    }
}
