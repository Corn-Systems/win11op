using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    // Running, previewing and undoing the selected tweaks
    public partial class mainForm
    {
        private void setRunning(bool running, string runText = null)
        {
            _isRunning      = running;
            if (!running) _nowCache.Clear();   // a run/undo just changed the power plan — re-read the tooltip values
            _runBtn.Enabled = !running;
            if (runText != null) _runBtn.Text = runText;
            // Switching category, applying a preset or importing a profile mid-run rebuilt the grid
            // and disposed the tiles the run loop was still updating and scrolling to.
            _sidebar.Enabled = _searchBar.Enabled = !running;
            foreach (var c in _lockWhileRunning) c.Enabled = !running;
            updateSelCount();   // also gates Undo on _isRunning
            if (!running && _dpiCheck != null) BeginInvoke(_dpiCheck);   // a DPI rebuild may have been postponed
        }

        private async void onRunClicked(object sender, EventArgs e)
        {
            if (_isRunning) return;

            var selected = _tiles.Where(t => t.isChecked).OrderBy(t => tweakCatalog.orderOf(t.entry.category)).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("Please select at least one tweak to run.", "Nothing selected", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            setRunning(true, "⏳ Running...");
            var results = new List<tweakEngine.tweakResult>();
            var tileOk  = new Dictionary<tweakTile, bool>();
            List<string> needReboot = new(), needSignOut = new(), needExplorer = new();
            int ran = 0;
            try
            {
                tweakEngine.clearResults();
                bool rpCreated = false;
                if (_restoreChk.Checked)
                {
                    var rp = await createRestorePointAsync();
                    if (rp == null)
                    {
                        appendLog("✘ Run cancelled — no restore point.");
                        setStatus("Run cancelled.", theme.textSec);
                        return;
                    }
                    rpCreated = rp.status == tweakEngine.restorePointStatus.created;
                }

                setProgress(0, selected.Count);
                try
                {
                    await Task.Run(() =>
                    {
                        string lastCat = null;
                        foreach (var tile in selected)
                        {
                            var entry = tile.entry;
                            Invoke(new Action(() =>
                            {
                                if (entry.category != lastCat)
                                {
                                    if (lastCat != null) appendLog(rule);
                                    appendLog($"┌─ {entry.category.ToUpper()}");
                                }
                                // Mark the tile as running right before it executes (not all at once up front)
                                tile.setStatus(tileStatus.running);
                                setProgress(ran + 1, selected.Count);
                                setStatus($"[{ran + 1}/{selected.Count}]  {entry.category} → {entry.name}", theme.warning);
                                appendLog($"  → {entry.name}…");
                                _tileGrid.ScrollControlIntoView(tile);
                            }));
                            lastCat = entry.category;

                            var res = tweakEngine.apply(entry);
                            results.AddRange(res);
                            tileOk[tile] = res.All(r => r.success);
                            ran++;
                            Invoke(new Action(() => { foreach (var r in res) appendLog(r.success ? $"  ✔  {r.name}" : $"  ✘  {r.name}: {r.error}"); }));
                        }
                        if (lastCat != null) Invoke(new Action(() => appendLog(rule)));
                    });
                }
                catch (Exception ex)
                {
                    // Record whatever did run below instead of leaving the app stuck mid-run
                    sessionLog.write("RUN", ex);
                    appendLog($"✘ Run aborted: {ex.Message}");
                }

                var done = selected.Take(ran).ToList();
                int fail = results.Count(r => !r.success), pass = results.Count - fail;
                // A tweak with a failed step used to get "✔ Done" and be saved as applied anyway
                var succeeded = done.Where(t => tileOk.TryGetValue(t, out bool ok) && ok).ToList();
                foreach (var t in done)
                {
                    bool ok = succeeded.Contains(t);
                    t.setStatus(ok ? tileStatus.done : tileStatus.failed);
                    if (ok) t.setApplied(appliedSource.appliedByApp);
                }
                appliedState.markApplied(succeeded.Select(t => t.entry.tweakKey));   // persist per-tweak applied state

                setProgress(1, 1);
                setStatus($"Complete — {pass} succeeded, {fail} failed.", fail == 0 ? theme.success : theme.warning);

                // Classify exactly what's pending instead of a blanket "reboot recommended"
                (needReboot, needSignOut, needExplorer) = notePending(done.Select(t => t.entry));
                string pendingNote = pendingSummary(needReboot, needSignOut, needExplorer);

                // Anything just re-applied is no longer "undone by Windows"
                if (_drift != null && _drift.reverted.RemoveAll(t => succeeded.Any(x => x.entry.tweakKey == t.tweakKey)) > 0) refreshDriftBadge();
                appendLog($"══ COMPLETE: {pass} succeeded, {fail} failed.{pendingNote} ══");

                changeLog.addEntry(new changeLog.runEntry
                {
                    categories   = string.Join(", ", done.Select(t => t.entry.category).Distinct()),
                    passed       = pass,
                    failed       = fail,
                    restorePoint = rpCreated,
                    details      = results.Select(r => r.line).ToList()
                });
            }
            finally { setRunning(false, runText); }

            if (IsDisposed) return;
            promptPending(needReboot, needSignOut, needExplorer);
        }

        // ── RESTORE POINT ─────────────────────────────────────────────────
        // Returns the result to carry on with, or null when the user cancelled the run. A failed
        // restore point used to be logged as "failed or skipped" while the run went ahead anyway.
        private async Task<tweakEngine.restorePointResult> createRestorePointAsync()
        {
            bool triedEnabling = false;
            while (true)
            {
                setStatus("Creating System Restore Point…", theme.warning);
                appendLog("🛡 Creating System Restore Point…");
                var rp = await Task.Run(() => tweakEngine.createRestorePoint("Win11Optimizer — before tweaks"));
                if (rp.ok)
                {
                    appendLog("🛡 " + rp.detail);
                    return rp;
                }
                appendLog("⚠ Restore point failed: " + rp.detail);

                switch (askRestorePointFailed(rp.detail, offerEnable: !triedEnabling))
                {
                    case restorePointChoice.enableAndRetry:
                        triedEnabling = true;
                        setStatus("Turning on System Protection…", theme.warning);
                        string err = null;
                        if (await Task.Run(() => tweakEngine.enableSystemProtection(out err))) appendLog("🛡 System Protection turned on for the system drive.");
                        else appendLog($"✘ Couldn't turn on System Protection: {err}");
                        continue;
                    case restorePointChoice.retry:
                        continue;
                    case restorePointChoice.continueWithout:
                        appendLog("⚠ Continuing without a restore point (your choice).");
                        return rp;
                    default:
                        return null;
                }
            }
        }

        private enum restorePointChoice { cancel, enableAndRetry, retry, continueWithout }

        private restorePointChoice askRestorePointFailed(string reason, bool offerEnable)
        {
            var enable   = new TaskDialogCommandLinkButton("Turn on System Protection and try again",
                               "Enables restore points for the system drive (uses a few % of the disk), then retries.");
            var retry    = new TaskDialogCommandLinkButton("Try again");
            var proceed  = new TaskDialogCommandLinkButton("Continue without a restore point",
                               "Every change is still backed up for Undo, but you won't have a Windows restore point to fall back on.");
            var cancel   = new TaskDialogCommandLinkButton("Cancel the run", "Nothing is changed.");

            var page = new TaskDialogPage
            {
                Caption = "Win11 Optimizer", Icon = TaskDialogIcon.Warning,
                Heading = "The System Restore Point couldn't be created",
                Text    = reason + "\n\nA restore point lets you roll the whole system back if something goes wrong.",
                AllowCancel = true, DefaultButton = cancel,
            };
            if (offerEnable) page.Buttons.Add(enable); else page.Buttons.Add(retry);
            page.Buttons.Add(proceed);
            page.Buttons.Add(cancel);

            var clicked = TaskDialog.ShowDialog(this, page, TaskDialogStartupLocation.CenterOwner);
            return clicked == enable  ? restorePointChoice.enableAndRetry
                 : clicked == retry   ? restorePointChoice.retry
                 : clicked == proceed ? restorePointChoice.continueWithout
                 : restorePointChoice.cancel;
        }

        // ── PREVIEW (DRY RUN) ─────────────────────────────────────────────
        private async void onPreviewClicked(object sender, EventArgs e)
        {
            if (_isRunning) return;
            var selected = _tiles.Where(t => t.isChecked).OrderBy(t => tweakCatalog.orderOf(t.entry.category)).Select(t => t.entry).ToList();
            if (selected.Count == 0) return;

            setRunning(true);
            setStatus($"Previewing {selected.Count} tweak(s)… nothing is being changed", theme.warning);
            List<(tweakEntry entry, List<string> changes)> plan;
            try { plan = await Task.Run(() => tweakEngine.preview(selected)); }
            catch (Exception ex)
            {
                sessionLog.write("PREVIEW", ex);
                appendLog($"✘ Preview failed: {ex.Message}");
                return;
            }
            finally { setRunning(false); }

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Dry run of {selected.Count} tweak(s) on this PC — nothing below has been changed.");
            sb.AppendLine("Lines show what each tweak would write, and what it is set to now.").AppendLine();
            string lastCat = null;
            foreach (var (entry, changes) in plan)
            {
                if (entry.category != lastCat) { sb.AppendLine($"┌─ {entry.category.ToUpper()}"); lastCat = entry.category; }
                string level = rebootInfo.of(entry.tweakKey) switch
                {
                    restartLevel.reboot   => "  [needs reboot]",
                    restartLevel.signOut  => "  [needs sign-out]",
                    restartLevel.explorer => "  [needs Explorer restart]",
                    _                     => ""
                };
                sb.AppendLine($"│ ▸ {entry.name}{level}{(entry.category == "Bloatware" ? "  [can't be undone]" : "")}");
                foreach (var c in changes.DefaultIfEmpty("(nothing to change)")) sb.AppendLine($"│     {c}");
            }
            sb.AppendLine("└─");

            setStatus("Preview ready.", theme.textSec);
            if (reportDialog.show(this, "Preview Changes", $"// PREVIEW — {selected.Count} TWEAK(S), NOTHING CHANGED YET", sb.ToString(),
                    ("run", runText.Trim(), true), ("close", "Close", false)) == "run")
                onRunClicked(this, EventArgs.Empty);
        }

        // A tile can be undone when its own tweak has backups (1.6.0+), or when its category still
        // holds per-category backups an older version wrote.
        private static bool canUndo(tweakTile t) =>
            tweakEngine.canUndo(t.entry.tweakKey) || tweakEngine.hasLegacyBackup(t.entry.category);

        private async void onUndoClicked(object sender, EventArgs e)
        {
            if (_isRunning) return;

            var checkedTiles = _tiles.Where(t => t.isChecked).ToList();
            var tweakKeys    = checkedTiles.Where(t => tweakEngine.canUndo(t.entry.tweakKey)).Select(t => t.entry.tweakKey).ToList();
            var legacyCats   = checkedTiles.Select(t => t.entry.category).Distinct().Where(tweakEngine.hasLegacyBackup).ToList();
            if (tweakKeys.Count == 0 && legacyCats.Count == 0) return;

            var names = tweakKeys.Select(k => tweakCatalog.byKey(k)?.name ?? k).ToList();
            string msg = (names.Count > 0 ? $"Undo {names.Count} tweak(s):" + bullets(names.Take(12)) + (names.Count > 12 ? $"\n  … and {names.Count - 12} more" : "") : "")
                       + (legacyCats.Count > 0
                           ? (names.Count > 0 ? "\n\n" : "") + "These categories were applied by an older version, which kept one backup per category, " +
                             "so everything it changed in them is undone together:" + bullets(legacyCats)
                           : "")
                       + "\n\nContinue?";
            if (MessageBox.Show(msg, "Undo Tweaks", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            setRunning(true);
            var undone = new List<string>();
            int failed = 0;
            List<string> needReboot = new(), needSignOut = new(), needExplorer = new();
            try
            {
                foreach (var key in tweakKeys)
                {
                    string name = tweakCatalog.byKey(key)?.name ?? key;
                    appendLog($"↩ Undoing {name}…");
                    var res = await Task.Run(() => tweakEngine.undoTweak(key));
                    foreach (var r in res) appendLog(r.success ? $"  ✔  {r.name}" : $"  ✘  {r.name}: {r.error}");
                    failed += res.Count(r => !r.success);
                    if (!tweakEngine.canUndo(key)) undone.Add(key);   // still undoable = something couldn't be restored, so it stays applied
                }
                foreach (var cat in legacyCats)
                {
                    appendLog($"↩ Undoing everything an older version changed in {cat}…");
                    var res = await Task.Run(() => tweakEngine.undoLegacyCategory(cat));
                    foreach (var r in res.Where(r => !r.success)) appendLog($"  ✘  {r.name}: {r.error}");
                    appendLog($"  ↩ {cat} done — {res.Count(r => r.success)} restored, {res.Count(r => !r.success)} failed.");
                    failed += res.Count(r => !r.success);
                    undone.AddRange(tweakCatalog.allKeysIn(cat));
                }

                appliedState.markUndone(undone);
                var undoneSet = new HashSet<string>(undone, StringComparer.OrdinalIgnoreCase);
                foreach (var t in _tiles.Where(t => undoneSet.Contains(t.entry.tweakKey)))
                {
                    t.setApplied(appliedSource.none);
                    t.setStatus(tileStatus.none);
                }
                if (_drift != null && _drift.reverted.RemoveAll(t => undoneSet.Contains(t.tweakKey)) > 0) refreshDriftBadge();

                // Undoing needs the same restart as applying did
                (needReboot, needSignOut, needExplorer) = notePending(undone.Select(tweakCatalog.byKey).Where(t => t != null));
                setStatus((failed == 0 ? "Undo complete." : $"Undo finished, {failed} step(s) failed (see the log).")
                          + pendingSummary(needReboot, needSignOut, needExplorer), failed == 0 ? theme.success : theme.warning);
            }
            catch (Exception ex)
            {
                sessionLog.write("UNDO", ex);
                appendLog($"✘ Undo aborted: {ex.Message}");
            }
            finally { setRunning(false); }

            if (!IsDisposed) promptPending(needReboot, needSignOut, needExplorer);
        }
    }
}
