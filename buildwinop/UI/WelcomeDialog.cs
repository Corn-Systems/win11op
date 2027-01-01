using System;
using System.Drawing;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    // Shown at the first launch (and again when the privacy policy changes): the policy, and one
    // question each for the update check and Discord. Both start off. The policy has to be accepted
    // to use the app: closing the window any other way saves nothing, and mainForm then closes too.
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
            Font            = theme.ui(10f);
            StartPosition   = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox     = MinimizeBox = ShowInTaskbar = false;
            ClientSize      = new Size(Dpi.S(680), Dpi.S(620));
            DarkTitleBar.Apply(this, theme.dusk, theme.textPri, theme.duskLine);

            int x = Dpi.S(20), w = ClientSize.Width - Dpi.S(40);
            // The line break is fixed so wrapping can never separate the gear from "Settings"
            var intro = uiHelpers.lbl("Two optional features. Both are off unless you turn them on.\nYou can change them any time in ⚙ Settings, top right.",
                                      theme.ui(10f), theme.textDim, 20, 44, 40);
            intro.Width = w;
            _updates.SetBounds(x, Dpi.S(92),  w, _updates.Height);
            _discord.setNote(discordPresence.clientId.Length == 0 ? "Not available in this version yet. Your choice is saved for when it is." : "", theme.warning);
            _discord.SetBounds(x, _updates.Bottom + Dpi.S(8), w, _discord.Height);

            var policyLbl = uiHelpers.lbl("// PRIVACY POLICY", theme.mono(9f, true), theme.accent, 20, 0);
            policyLbl.Top = _discord.Bottom + Dpi.S(16);
            int policyTop = policyLbl.Top + Dpi.S(24);

            var policyHost = new Panel { BackColor = theme.card, Padding = new Padding(Dpi.S(12)), Bounds = new Rectangle(x, policyTop, w, Dpi.S(558) - policyTop) };
            policyHost.Controls.Add(new policyBox());

            var go = new flatButton("Accept", theme.accent) { Size = new Size(Dpi.S(140), Dpi.S(36)), Font = theme.mono(10f, true), DialogResult = DialogResult.OK };
            go.Location  = new Point(ClientSize.Width - go.Width - Dpi.S(20), Dpi.S(570));
            AcceptButton = go;

            Controls.AddRange(new Control[]
            {
                uiHelpers.lbl("// BEFORE YOU START", theme.mono(11f, true), theme.accent, 20, 16), intro, _updates, _discord,
                policyLbl, policyHost, go,
            });
            ActiveControl = go;
        }

        // False when the user closed it without accepting
        public static bool show(IWin32Window owner)
        {
            using var dlg = new welcomeDialog();
            if (dlg.ShowDialog(owner) != DialogResult.OK) return false;
            appSettings.current.checkForUpdates      = dlg._updates.isOn;
            appSettings.current.discordRichPresence  = dlg._discord.isOn;
            appSettings.current.privacyPolicyVersion = privacyPolicy.version;
            appSettings.save();
            return true;
        }
    }
}
