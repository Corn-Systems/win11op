using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar
using CornSystems.CornClean;

namespace Win11Optimizer
{
    // The 🧹 Clean tab — CornClean inside win11op. The engine (CornClean.Core) does the scanning,
    // cleaning and restoring; this only draws it. Same Scan → Preview → Clean flow as Preview Changes:
    // the scan lists what each item would remove, and Clean acts on exactly that list.
    public class cleanPanel : listTab
    {
        private readonly flatButton _scanBtn, _cleanBtn, _restoreBtn, _purgeBtn;
        private readonly CheckBox   _holdChk;
        private readonly Panel      _holdCard;
        private readonly Label      _holdText;
        private readonly List<cleanTile> _rows = new();
        private List<cleanTarget> _catalog = new();
        private scanResult _scan;

        // Wired by the main form to the bottom bar's status label and progress bar
        public event Action<string, Color> statusChanged;
        public event Action<int, int>      progressChanged;

        public cleanPanel() : base("CLEAN", 110)
        {
            cleanSetup.init();
            _scanBtn  = ghost("↺ Scan", 84, async (s, e) => await scanAsync());
            _cleanBtn = primary("🧹 Clean Selected", theme.accent, async (s, e) => await cleanSelectedAsync());
            alignRight((_cleanBtn, 6), (_scanBtn, 14),
                       (ghost("✘ None", 66, (s, e) => setAllRows(false)), 6),
                       (ghost("✔ All",  60, (s, e) => setAllRows(true)),  0));

            // Holding area card, above the item list. Honest about the trade-off: held files are
            // restorable, but they still take up space until they're purged.
            _holdCard = new Panel { BackColor = theme.card, Height = Dpi.S(72) };
            _holdCard.Paint += (s, e) =>
            {
                using var pen = new Pen(theme.border);
                e.Graphics.DrawRectangle(pen, 0, 0, _holdCard.Width - 1, _holdCard.Height - 1);
                using var br = new SolidBrush(theme.accent);
                e.Graphics.FillRectangle(br, 0, 0, Dpi.S(3), _holdCard.Height);
            };
            _holdText = uiHelpers.lbl("", theme.mono(7.5f), theme.textDim, 14, 28, 16);
            _holdChk  = new CheckBox
            {
                Text = $"Hold cleaned files for {cleanSetup.holdDays} days so they can be restored",
                Checked = true, AutoSize = true, ForeColor = theme.textDim, BackColor = Color.Transparent,
                Font = theme.ui(7.5f), FlatStyle = FlatStyle.Flat, Location = new Point(Dpi.S(14), Dpi.S(47)), Cursor = Cursors.Hand,
            };
            _holdChk.FlatAppearance.BorderColor        = theme.border;
            _holdChk.FlatAppearance.CheckedBackColor   = theme.accent;
            _holdChk.FlatAppearance.MouseOverBackColor = theme.surface;
            _holdChk.CheckedChanged += (s, e) => updateSummary();
            _restoreBtn = ghost("↩ Restore All", 110, async (s, e) => await restoreAsync());
            _purgeBtn   = ghost("🗑 Purge Now", 104, async (s, e) => await purgeAsync(), theme.danger);
            _restoreBtn.Enabled = _purgeBtn.Enabled = false;
            _holdCard.Controls.AddRange(new Control[]
            {
                uiHelpers.lbl("♻  HOLDING AREA", theme.mono(8f, true), theme.accent, 14, 9), _holdText, _holdChk, _restoreBtn, _purgeBtn,
            });
            _holdCard.SizeChanged += (s, e) =>
            {
                int r = _holdCard.Width - Dpi.S(12);
                _purgeBtn.Location   = new Point(r - _purgeBtn.Width, Dpi.S(22));
                _restoreBtn.Location = new Point(_purgeBtn.Left - Dpi.S(6) - _restoreBtn.Width, Dpi.S(22));
                _holdText.Width      = Math.Max(Dpi.S(80), _restoreBtn.Left - Dpi.S(12) - _holdText.Left);
            };
            inner.Controls.Add(_holdCard);
        }

        private Control[] locked => new Control[] { _scanBtn, _cleanBtn, _restoreBtn, _purgeBtn, _holdChk };

        protected override void onFirstActivate()
        {
            _catalog = cleanCatalog.build();
            setRows(_rows, _catalog.Select(t => new cleanTile(t) { isChecked = t.defaultOn }), updateSummary);
            updateSummary();
            _ = startAsync();
        }

        // Purge what's past its holding period, then scan
        private async Task startAsync()
        {
            await busy("Checking the holding area...", () => Task.Run(() => cleanSetup.holding.purge(expiredOnly: true)), locked);
            await refreshHoldingAsync();
            await scanAsync();
        }

        protected override void reflow()
        {
            if (_holdCard == null || inner.Width < 10) return;   // listTab can reflow before this constructor has run
            _holdCard.SetBounds(0, 0, inner.Width, _holdCard.Height);
            uiHelpers.stackRows(inner, _rows, _holdCard.Bottom + Dpi.S(8));
        }

        private void setAllRows(bool check)
        {
            foreach (var row in _rows) row.isChecked = check;
            updateSummary();
        }

        private void status(string msg, Color col = default) => statusChanged?.Invoke(msg, col);
        private void progress(int done, int total) => progressChanged?.Invoke(done, total);

        private void updateSummary()
        {
            var sel = _rows.Where(r => r.isChecked).ToList();
            long bytes = sel.Where(r => r.item is { sizeKnown: true }).Sum(r => r.item.bytes);
            summary.Text = $"{sel.Count} selected  ·  ~{byteSize.format(bytes)} found" + (_holdChk.Checked ? "  ·  held, not deleted" : "  ·  deleted right away");
            _cleanBtn.Enabled = sel.Count > 0 && !isBusy;
        }

        // ── SCAN ─────────────────────────────────────────────────────────
        // quiet: keep the status line (after a clean, the result stays on screen instead of "scan complete")
        private async Task scanAsync(bool quiet = false)
        {
            foreach (var r in _rows) r.setScanning();
            progress(0, 0);
            var prog = new Progress<scanProgress>(p =>
            {
                if (!quiet && p.targetName.Length > 0)
                    status($"⏳ Scanning {p.targetName}…" + (p.filesFound > 0 ? $"  {p.filesFound:N0} files" : ""), theme.warning);
                progress(p.targetIndex, p.targetCount);
            });

            scanResult result = null;
            bool ok = await busy("Scanning...", async () => result = await scanner.scanAsync(_catalog, prog, default, cleanSetup.exclude), locked);
            if (ok) _scan = result;
            foreach (var r in _rows) r.setScan(_scan?[r.target.id]);
            updateSummary();
            if (!ok) status("✘ Scan failed — see the session log", theme.danger);
            else if (!quiet) status($"✔ Scan complete — {byteSize.format(result.totalBytes)} can be cleaned", theme.success);
            await refreshHoldingAsync();
        }

        // ── CLEAN ────────────────────────────────────────────────────────
        private async Task cleanSelectedAsync()
        {
            var ids = _rows.Where(r => r.isChecked).Select(r => r.target.id).ToList();
            if (ids.Count == 0) return;
            if (_scan == null) await scanAsync();
            if (_scan == null) return;

            var  scan = _scan.only(ids);
            bool hold = _holdChk.Checked;
            var  ready = scan.items.Where(i => !i.isBlocked).ToList();
            var  held  = ready.Where(i => hold && i.target.restorable).ToList();
            var  perm  = ready.Where(i => !hold || !i.target.restorable).ToList();
            var  blocked = scan.items.Where(i => i.isBlocked).ToList();

            var msg = new StringBuilder($"Clean {ready.Count} item(s), about {byteSize.format(ready.Where(i => i.sizeKnown).Sum(i => i.bytes))}?\n");
            if (held.Count > 0)
                msg.Append($"\n♻ Held for {cleanSetup.holdDays} days, so you can restore them:").Append(bullets(held.Select(i => i.target.name))).Append('\n');
            if (perm.Count > 0)
                msg.Append("\n✘ PERMANENT — can't be undone:").Append(bullets(perm.Select(i => i.target.name))).Append('\n');
            if (blocked.Count > 0)
                msg.Append("\n⏸ Skipped for now:").Append(bullets(blocked.Select(i => $"{i.target.name} — {i.blockedReason}"))).Append('\n');
            if (held.Count > 0)
                msg.Append($"\nHeld files still use disk space until they're purged ({cleanSetup.holdDays} days, or Purge Now).");
            if (ready.Count == 0)
            {
                MessageBox.Show("Nothing selected can be cleaned right now:" + bullets(blocked.Select(i => $"{i.target.name} — {i.blockedReason}")),
                    "CornClean", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(msg.ToString(), "Confirm Clean", MessageBoxButtons.YesNo,
                    perm.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Question,
                    perm.Count > 0 ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1) != DialogResult.Yes) return;

            progress(0, 0);
            var prog = new Progress<cleanProgress>(p =>
            {
                if (p.targetName.Length > 0)
                    status(p.total > 1 ? $"⏳ Cleaning {p.targetName}…  {p.done:N0} / {p.total:N0}" : $"⏳ Cleaning {p.targetName}…", theme.warning);
                progress(p.done, p.total);
            });
            string label = ready.Any(i => i.target.kind == cleanKind.componentStore) ? "Cleaning... (DISM can take several minutes)" : "Cleaning...";

            cleanResult res = null;
            if (!await busyChanging(label, async () => res = await new cleaner(cleanSetup.holding).cleanAsync(scan, hold, prog), locked))
            {
                status("✘ Clean failed — see the session log", theme.danger);
                await refreshHoldingAsync();
                updateSummary();
                return;
            }

            string line = res.summary();
            status((res.anyErrors ? "⚠ " : "✔ ") + line, res.anyErrors ? theme.warning : theme.success);
            MessageBox.Show(details(res), "CornClean", MessageBoxButtons.OK, res.anyErrors ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
            await scanAsync(quiet: true);
            summary.Text = line;
        }

        private static string details(cleanResult res)
        {
            var sb = new StringBuilder(res.summary());
            int inUse = res.targets.Sum(t => t.skippedInUse), denied = res.targets.Sum(t => t.skippedDenied), changed = res.targets.Sum(t => t.skippedChanged);
            if (inUse + denied + changed > 0) sb.Append("\n");
            if (inUse   > 0) sb.Append($"\n{inUse:N0} file(s) were in use and were left alone.");
            if (denied  > 0) sb.Append($"\n{denied:N0} file(s) couldn't be accessed and were left alone.");
            if (changed > 0) sb.Append($"\n{changed:N0} file(s) changed since the scan and were left alone.");
            var skipped = res.targets.Where(t => t.skippedReason != null).ToList();
            if (skipped.Count > 0) sb.Append("\n\nSkipped:").Append(bullets(skipped.Select(t => $"{t.target.name} — {t.skippedReason}")));
            var failed = res.targets.Where(t => !t.ok).ToList();
            if (failed.Count > 0) sb.Append("\n\nProblems:").Append(bullets(failed.Select(t => $"{t.target.name}: {t.error}")));
            if (res.heldBytes > 0) sb.Append("\n\nHeld files can be put back with ↩ Restore All until they're purged.");
            return sb.ToString();
        }

        private static string bullets(IEnumerable<string> items) => "\n  • " + string.Join("\n  • ", items);

        // ── HOLDING AREA ─────────────────────────────────────────────────
        private async Task refreshHoldingAsync()
        {
            holdingSummary s;
            try { s = await Task.Run(() => cleanSetup.holding.summary()); }
            catch (Exception ex) { sessionLog.write("CLEAN HOLDING", ex); return; }
            if (IsDisposed) return;
            _holdText.Text = s.isEmpty
                ? $"Empty. Cleaned files wait here for {cleanSetup.holdDays} days before they're deleted, so you can put them back."
                : $"Held for restore: {byteSize.format(s.bytes)} ({s.files:N0} files, {s.runs} clean{(s.runs == 1 ? "" : "s")})  ·  " +
                  $"purges in {byteSize.days(s.nextPurgeUtc ?? DateTime.UtcNow)}  ·  not freed until then";
            _holdText.ForeColor = s.isEmpty ? theme.textDim : theme.textPri;
            _restoreBtn.Enabled = _purgeBtn.Enabled = !s.isEmpty && !isBusy;
        }

        private async Task restoreAsync()
        {
            var s = await Task.Run(() => cleanSetup.holding.summary());
            if (s.isEmpty) return;
            if (MessageBox.Show(
                    $"Put back {s.files:N0} file(s), {byteSize.format(s.bytes)}, from {s.runs} clean(s)?\n\n" +
                    "Files Windows has already rebuilt in the meantime are kept as they are; the held copy waits for the purge.",
                    "Restore Held Files", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            progress(0, 0);
            var prog = new Progress<cleanProgress>(p => { status($"⏳ Restoring…  {p.done:N0} / {p.total:N0}", theme.warning); progress(p.done, p.total); });
            restoreResult rr = null;
            if (!await busyChanging("Restoring...", async () => rr = await Task.Run(() => cleanSetup.holding.restore(cleanCatalog.build(), prog)), locked))
            {
                status("✘ Restore failed — see the session log", theme.danger);
                await refreshHoldingAsync();
                return;
            }

            var sb = new StringBuilder($"Restored {rr.restored:N0} file(s), {byteSize.format(rr.bytes)}.");
            if (rr.conflicts > 0) sb.Append($"\n{rr.conflicts:N0} already had a newer copy in place, so the held copy stays until the purge.");
            if (rr.failed    > 0) sb.Append($"\n{rr.failed:N0} couldn't be moved back (in use or access denied) and stay held.");
            if (rr.missing   > 0) sb.Append($"\n{rr.missing:N0} were no longer in the holding area.");
            if (rr.refused   > 0) sb.Append($"\n{rr.refused:N0} were refused because their original location is no longer a folder CornClean cleans.");
            status($"✔ Restored {rr.restored:N0} file(s), {byteSize.format(rr.bytes)}", theme.success);
            MessageBox.Show(sb.ToString(), "Restore Held Files", MessageBoxButtons.OK, MessageBoxIcon.Information);
            await scanAsync(quiet: true);
        }

        private async Task purgeAsync()
        {
            var s = await Task.Run(() => cleanSetup.holding.summary());
            if (s.isEmpty) return;
            if (MessageBox.Show(
                    $"Permanently delete {byteSize.format(s.bytes)} held from {s.runs} clean(s)?\n\nThis frees the space now, and those files can't be restored afterwards.",
                    "Purge Holding Area", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;

            purgeResult pr = null;
            if (!await busyChanging("Purging...", async () => pr = await Task.Run(() => cleanSetup.holding.purge(expiredOnly: false)), locked))
                status("✘ Purge failed — see the session log", theme.danger);
            else if (pr.failed > 0)
                status($"⚠ Purged {byteSize.format(pr.bytes)} — {pr.failed} clean(s) couldn't be fully removed (files in use?)", theme.warning);
            else
                status($"✔ Purged — {byteSize.format(pr.bytes)} freed", theme.success);
            await refreshHoldingAsync();
            updateSummary();
        }
    }
}
