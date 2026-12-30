# Win11 Optimizer 1.6.1 — CornClean

Win11 Optimizer now has **CornClean**, the Corn Systems disk cleaner, built in. It replaces the old Disk Cleanup tab with a cleaner designed so you can trust it: it shows you exactly what it will remove, keeps what it cleaned for 7 days so you can put it back, and refuses to touch anything outside the folders it knows.

## 🧹 New: the Clean tab

**Scan → Preview → Clean.** Scan shows what each item would remove and how big it is. Clean removes exactly that list and nothing the scan didn't show you.

What it cleans:
- Temp files (anything from the last 24 hours is left alone)
- Windows Update cache and Delivery Optimization cache (their services are paused while it runs, then started again)
- Thumbnail cache, error reports and crash dumps
- DirectX, NVIDIA and AMD shader caches
- Chrome, Edge and Firefox caches, only while that browser is closed (cookies, passwords and history are never touched)

**Permanent** items start unticked and always ask first: Recycle Bin, Component Store cleanup (DISM `StartComponentCleanup`, never `/ResetBase`) and `Windows.old`.

### ♻ Holding area
Cleaned files wait in `Data\CornClean\Holding\` for 7 days. **↩ Restore All** puts them back if something turns out to need them, and **🗑 Purge Now** frees the space straight away. Held files still use disk space until they're purged, and the app tells you so instead of pretending:

> Freed: 1.2 GB · Held for restore: 3.4 GB · purges in 7 days

Prefer to delete right away? Untick *Hold cleaned files* (or use `--no-hold` on the command line).

### 🔒 Built to be trusted
- **Never follows junctions or symlinks.** Following a link out of a temp folder and deleting what's on the other side is the classic cleaner bug. CornClean skips links completely.
- **Only touches files inside the folders it knows**, and re-checks every path right before acting, so a folder swapped for a link after the scan is refused.
- **Files in use are skipped and counted**, never a reason for the whole run to fail. Files that changed since the scan are left alone too.
- **Restore only puts a file back where it came from**, so an edited holding manifest can't be used to move files anywhere else.
- **Never cleans itself.** The app's own folder and the holding area are off-limits, even for a portable copy run from `%TEMP%`.

Left out on purpose: Prefetch, registry cleaning and "RAM boost". They don't help, and they don't belong in a cleaner you're meant to trust.

## ⌨️ Command line

```
Win11Optimizer.exe --clean [temp,wucache,...] [--dry-run] [--no-hold] [--silent]
Win11Optimizer.exe --clean-restore [--silent]
Win11Optimizer.exe --list-clean
```

- `--clean` with no ids cleans the recommended set. `--list-clean` shows every id.
- `--clean --dry-run` only scans and reports sizes. Nothing is changed.
- Permanent items (`recyclebin`, `winsxs`, `windowsold`) only run when you name them, so `--clean --silent` in a setup script can never empty someone's Recycle Bin.

## 🗑 Removed
- **The Disk Cleanup tab.** CornClean covers everything it did except Prefetch (deleting it only slows down your next app launches) and clearing the Application/System event logs (it frees almost nothing and throws away troubleshooting history).

## 🛠 Under the hood
CornClean's engine is its own class library, `CornClean.Core`, with no UI. The Clean tab and the command line both use it, and it compiles into the same single-file exe, so there's still just one download.

## ⬇️ Downloads

| File | What it is |
|------|------------|
| `Win11Optimizer-Setup.exe` | Installer: Program Files, Start menu shortcut, uninstaller |
| `Win11Optimizer-Portable.exe` | Single self-contained exe, no install needed |
| `SHA256SUMS.txt` | Checksums for both files |

Both need Administrator, and neither needs .NET installed.

**Upgrading:** run the new installer over the old one, or replace the portable exe in the same folder. Your Undo backups and history in `Data\` are kept.

**Checking a download:**
```powershell
Get-FileHash .\Win11Optimizer-Portable.exe -Algorithm SHA256
```
The hash should match the line for that file in `SHA256SUMS.txt`.

---

**Full changelog:** [CHANGELOG.md](https://github.com/Corn-Systems/win11op/blob/main/CHANGELOG.md) · [v1.6.0...v1.6.1](https://github.com/Corn-Systems/win11op/compare/v1.6.0...v1.6.1)
