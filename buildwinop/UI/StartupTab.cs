using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    public class startupTab : listTab
    {
        private List<startupEntry> _entries = new();
        private readonly List<startupEntryRow> _rows = new();

        public startupTab() : base("STARTUP MANAGER", 240)
        {
            alignRight((ghost("✘ Disable All", 100, (s, e) => setAll(false), theme.danger,  theme.mono(7.5f)), 6),
                       (ghost("✔ Enable All",  96,  (s, e) => setAll(true),  theme.success, theme.mono(7.5f)), 6),
                       (ghost("↺ Refresh",     84,  (s, e) => loadEntries()), 0));
        }

        // Reloads on every visit — entries change outside the app
        public override void activate() => loadEntries();

        private void loadEntries()
        {
            uiHelpers.clearAndDispose(inner);
            _rows.Clear();
            _entries = startupManager.loadAll();

            if (_entries.Count == 0)
            {
                inner.Controls.Add(uiHelpers.lbl("No startup entries found.", theme.mono(9f), theme.textDim, 0, 20));
                summary.Text = "No entries found";
                return;
            }

            foreach (var (label, source) in new[]
            {
                ("Registry (Current User)",  startupSource.registryCurrentUser),
                ("Registry (Local Machine)", startupSource.registryLocalMachine),
                ("Startup Folder",           startupSource.startupFolder),
            })
            {
                var batch = _entries.Where(e => e.source == source).ToList();
                if (batch.Count == 0) continue;
                inner.Controls.Add(groupHeader(label));
                foreach (var entry in batch)
                {
                    var row = new startupEntryRow(entry);
                    row.toggleRequested += onToggle;
                    row.deleteRequested += onDelete;
                    _rows.Add(row);
                    inner.Controls.Add(row);
                }
            }

            fitInner();
            reflow();
            updateCountLabel();
        }

        protected override void reflow()
        {
            if (inner.Width >= 10) uiHelpers.reflowRowsVertically(inner, inner.Controls.Cast<Control>().ToList(), 0);
        }

        // Startup-folder shortcuts toggle through StartupApproved\StartupFolder, the same flag Task
        // Manager uses — they used to be delete-only here, and showed as enabled even when disabled.
        private void onToggle(object sender, startupEntry entry)
        {
            if (!startupManager.setEnabled(entry, !entry.isEnabled))
                MessageBox.Show($"Could not {(entry.isEnabled ? "disable" : "enable")} \"{entry.name}\".\n" +
                                "Make sure the app is running as Administrator.",
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);

            ((startupEntryRow)sender).refreshState();
            updateCountLabel();
        }

        private void onDelete(object sender, startupEntry entry)
        {
            if (MessageBox.Show($"Remove \"{entry.name}\" from startup?\n\nThis cannot be undone.", "Confirm Delete",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;

            if (!startupManager.delete(entry))
            {
                MessageBox.Show($"Could not delete \"{entry.name}\".\nMake sure the app is running as Administrator.",
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var row = (startupEntryRow)sender;
            _rows.Remove(row);
            inner.Controls.Remove(row);
            BeginInvoke(new Action(row.Dispose));   // we're inside the row's own button click — dispose once it returns
            _entries.Remove(entry);
            reflow();
            updateCountLabel();
        }

        private void setAll(bool enable)
        {
            var failed = new List<string>();
            foreach (var row in _rows.Where(r => r.entry.isEnabled != enable))
            {
                if (!startupManager.setEnabled(row.entry, enable)) failed.Add(row.entry.name);
                row.refreshState();
            }
            updateCountLabel();
            if (failed.Count > 0)
                MessageBox.Show($"Could not {(enable ? "enable" : "disable")}:\n\n{string.Join("\n", failed)}\n\n" +
                                "Make sure the app is running as Administrator.",
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void updateCountLabel()
        {
            int enabled = _entries.Count(e => e.isEnabled);
            summary.Text = $"{_entries.Count} items  ·  {enabled} enabled  ·  {_entries.Count - enabled} disabled";
        }
    }
}
