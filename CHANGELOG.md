# 📋 Changelog

All notable changes to **Win11 Optimizer** are listed here, newest first.
Format loosely follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

---

## [1.7.1] - Unreleased

### 🔄 Changed
- **The privacy policy has to be accepted** to use the app, as in Corn Downloader and CornWatch. Closing that window closes the app. The text is now the same as in the other apps, so you're asked once more after updating. It's also in the repo as `Corn_Systems_privacy_policy.pdf`.
- **Faster:** searching lays out the tweaks once instead of once per tile, presets and Select All update the counter once, and History shows the last 100 runs.

### 🐛 Fixed
- **Restoring a service forgot "Delayed Start".** A service that was *Automatic (Delayed Start)* came back as plain *Automatic*.
- Laptops whose battery status Windows reports as unknown were treated as desktops, so Recommended picked tweaks that cost battery life.
- Block Telemetry Hosts could damage comments in the hosts file that aren't plain English text when it was updated or undone.
- DPI scaling is now also declared in the app's manifest, as in the other Corn Systems apps.

---

## [1.7.0] - 2026-12-30

### ✨ Added
- **⚙ Settings**, top right. Holds the two online options, a **Check Now** button for updates and the privacy policy. Choices are saved in `Data\settings.json`.
- **Start-up questions.** The first launch shows the Corn Systems privacy policy and asks two things: whether the app may check online for updates, and whether to use Discord Rich Presence. Both are off until you turn them on.
- **Discord Rich Presence** (optional). Shows Win11 Optimizer, its version and how long it's been open. It talks only to the Discord app on your PC and never sends your tweaks or PC details.
- **CLI:** exit code `5` when Win11 Optimizer is already running.

### 🔄 Changed
- **Bigger, easier to read text** in every tab, dialog and button, with boxes and rows resized to match. Tweak tiles now widen to fill the row at any window size, and are shorter so more fit on screen. Disabled buttons are readable too.
- **New colours**, matching the website and the other Corn Systems apps, with themed scrollbars instead of the grey Windows ones.
- Under the hood: the code is split into `Core/` and `UI/` with one class per file, and each registry tweak is defined once in `Core/RegistryTweaks.cs` for both applying and detecting it.
- **The update check now needs your permission.** It used to contact GitHub at every launch without asking.

### 🐛 Fixed
- `crash.log` and `cli_run.log` are now deleted after 14 days like the other logs. They used to be kept forever.
- 1.6.1 was built with version number 1.6.0, so it kept reporting an update that was already installed.
- **A failed Undo step threw away the original value.** If a power setting, DNS server, firewall rule or adapter setting couldn't be put back, its backup was deleted anyway. It's now kept so you can try again, and the tweak stays marked as applied.
- **Undoing Disable SMBv1** did nothing and reported success. It now turns back on what was on before.
- Backup and settings files are written in one step, so a crash or power cut can't leave a half-written `tweaks_backup.json`. A file that can't be read is kept as `.corrupt` instead of being overwritten.
- Files held by CornClean were only purged after 7 days if you opened the Clean tab. It's now checked at every launch.
- Driver removal and DISM reported a failure when they had worked and only needed a restart (code 3010).
- Driver dates were read in the PC's own date format, which could swap day and month or lose the version and size.
- **Clear Selection** skipped tweaks hidden by a search, and did nothing while a tab like Startup was open.
- Rows in the Startup, Services, Driver Cleanup and Clean tabs got wider down the list, and those tabs and History sat flush against the sidebar.
- The sidebar showed a horizontal scrollbar and clipped its count badges whenever it needed to scroll.
- Narrow windows: the last presets (Dev Machine, Nuclear) were cut off, tabs kept a horizontal scrollbar, and Import Profile covered the restore point checkbox. The preset row now wraps, and the minimum window width is a little larger.
- Closing the app during a clean, restore, purge or driver removal now warns first, like it does during a run.
- **Restart Explorer** closed Explorer for every signed-in user, not just you.
- Command line: a crash opened a dialog that blocked scripts and still returned `0`, and the "already running" message was never shown.
- Relaunching as Administrator could say the app was already running.
- Opening a report window on a second monitor with different scaling could make tiles the wrong size afterwards.
- Reduce TCP TIME_WAIT Delay is now detected when it's already set.
- Installer: launching the app from the last page could fail with error 740, and Setup now asks you to close a running copy.

---

## [1.6.1] - 2026-12-16

### ✨ Added
- **🧹 Clean tab (CornClean).** CornClean, the Corn Systems disk cleaner, is now built into the app and replaces Disk Cleanup. Its engine is a separate class library (`CornClean.Core`) in the same solution, compiled into the same single-file exe.
  - Scan → Preview → Clean: the scan lists what each item would remove, and Clean removes exactly that list.
  - **Holding area.** Cleaned files wait in `Data\CornClean\Holding\` for 7 days. **↩ Restore All** puts them back and **🗑 Purge Now** frees the space early. The status line is honest about it: *Freed: 1.2 GB · Held for restore: 3.4 GB · purges in 7 days*.
  - Items: temp files (older than 24 hours), Windows Update and Delivery Optimization caches (their services are paused while it runs), thumbnail cache, error reports and crash dumps, DirectX/NVIDIA/AMD shader caches, and Chrome/Edge/Firefox caches (only while that browser is closed). Recycle Bin, DISM component cleanup and `Windows.old` are marked **Permanent**, start unticked and always ask first.
  - Progress and status show in the bottom bar.
- **CLI:** `--clean [ids]`, `--clean --dry-run`, `--no-hold`, `--clean-restore` and `--list-clean`. `--clean --silent` cleans the recommended set and never runs a permanent item unless it's named.

### 🔒 Safety
- CornClean never follows junctions or symlinks, only acts on files inside the folders it knows, and re-checks every path right before acting, so a folder replaced by a link after the scan is refused.
- Files in use are skipped and counted instead of failing the run. Files that changed since the scan are left alone.
- Restore only moves a file back inside the folder it came from, so an edited manifest can't move files elsewhere.
- The app's own folder and the holding area are never cleaned (a portable copy run from `%TEMP%` used to be in reach of the temp cleaner).

### 🗑 Removed
- The Disk Cleanup tab. CornClean covers it, except Prefetch (deleting it only slows the next launches) and clearing the Application/System event logs (it frees almost nothing and throws away troubleshooting history).

---

## [1.6.0] - 2026-12-12

### ✨ Added
- **Undo per tweak.** **↩ Undo Selected** now undoes exactly the tiles you select, not their whole category. Every backup belongs to the tweak that made it. When two tweaks change the same value, both keep the true original, and the value only goes back once neither is applied. Backups from older versions still undo per category, and the dialog says so.
- **👁 Preview Changes** (dry run). Lists every registry value (with its current value), command and power setting your selection would change, plus which tweaks need a restart and which can't be undone. Nothing is changed. You can run the selection straight from the preview.
- **"Undone by Windows" check.** At launch the app compares the tweaks it applied with the live system. If Windows (usually a feature update) put defaults back, an amber badge in the top bar lists them, with one-click re-apply.
- **Sign-out restart level**, alongside reboot and Explorer restart. Visual effects, menu delay, mouse acceleration, the app-kill timeouts, Sticky Keys hotkeys and the per-user policies now ask you to sign out instead of restarting Explorer (which didn't apply them) or rebooting. You're only ever asked for the strongest restart needed. Undo now asks for the restart it needs too.
- **Restore point failure prompt.** If the restore point can't be made, the run stops and offers to turn on System Protection and try again, to continue without one, or to cancel. A restore point skipped because one already exists from the last 24 hours is reported as such, not as a failure.
- **CLI:** `--undo <TweakKey | Category | all>`, `--dry-run`, `--reapply` (re-applies reverted tweaks, good for a scheduled task) and `--require-restore-point`. Exit code `3010` means it worked and needs a reboot, and `4` means no restore point could be made.
- **Code signing.** `build-release.cmd` signs the exe, the installer and the uninstaller when a certificate is configured, and now writes `release\` with `Win11Optimizer-Portable.exe`, `Win11Optimizer-Setup.exe` and `SHA256SUMS.txt`. New GitHub Actions workflow: builds every push, signs through SignPath when it's set up, and drafts a release on `v*` tags. See `docs/SIGNING.md`.
- Windows 11-only tweaks are greyed out on Windows 10 and older 11 builds, with the build they need. The CLI skips them.
- Release builds now use **Inno Setup 7**, both in `build-release.cmd` and in the GitHub Actions workflow.

### 🐛 Fixed
- **Block Telemetry Hosts could break Windows Update.** The list included the Windows Update service locators and `settings-win.data`. It also included CDN redirect targets that a hosts file can't block. It's now 22 real names, off by default (Defender flags hosts edits), and re-applying replaces the old 35-entry block.
- **Undoing the Ultimate Performance plan** always switched to Balanced. It now goes back to the plan you had.
- **Undoing Disable RDP** restored the registry value but left the firewall rules off, so RDP stayed blocked. The rules were also found by their English group name, so the tweak failed on other display languages. Both are fixed: the group is found by its resource ID, and Undo turns back on exactly the rules that were on.
- **Recommended on a laptop** turned on Ultimate Performance, the 1ms timer, platform tick and hibernation off. On a PC with a battery these now start unchecked and are left out of Recommended, Privacy and Security.
- **Laptop Balanced** blocked the webcam (new Teams is a Store app), turned off location and Teredo, added the hosts block, and turned off the search indexer while also pausing indexing on battery. Those are no longer included.
- **Every shell-out now has a time limit** (15 min, 60 for DISM component cleanup and `Windows.old`). A hung DISM or PowerShell used to freeze the run forever.
- **Uninstalling deleted the Undo backups.** The uninstaller now asks, keeping them by default (always kept on silent uninstalls).
- Visual Effects: Best Performance only set `VisualFXSetting`, which just picks the radio button in the dialog. It now clears the animation, fade and shadow bits Windows' own preset clears, leaving every other bit of `UserPreferencesMask` alone.
- Delayed ACK (`Net_Nagle`) values are now backed up per interface, and `TCPNoDelay` (ignored by the TCP stack in the registry) is no longer written.
- NTFS last-access Undo restores "system managed" (Windows' default since 1803) instead of forcing it on.

### 🗑 Removed
- **Duplicates:** Advanced → Processor Scheduling (same value as Gaming → CPU Foreground Priority Boost), Advanced → Disable CPU Throttling (set a power-plan range backwards and turned off Speed Shift / CPPC; Performance → Disable Power Throttling covers the intent), and Advanced → Aggressive Animation Disabling (merged into Visual Effects).
- **Stale:** Cortana consent and Cortana removal (Cortana is gone), the Chat taskbar icon (removed in 23H2), GPU Power (`PerfLevelSrc`, ignored by current drivers), and NVIDIA Telemetry (disabling `NvDisplayContainerLS` broke NVIDIA Control Panel, and `NvTelemetryContainer` no longer ships).
- Profiles that list a removed tweak load its replacement or skip it, with a note. Backups older versions made for them still undo.
- The in-process `timeBeginPeriod(1)` call for the timer tweak (it only lasted until the app closed). The `GlobalTimerResolutionRequests` policy is what does the work.
- `Get-WmiObject` (deprecated) for NetBIOS. It uses CIM now, like its Undo already did.

---

## [1.5.3] - 2026-12-01

### ✨ Added
- **🛠 God Mode button** (bottom bar, next to Restart Explorer). Creates the `GodMode.{ED7BA470-8E54-465E-825C-99712043E01C}` folder on your desktop: the hidden All Tasks view with every Control Panel setting in one list. If it's already on the desktop, the button offers to open it. Nothing is written to the registry; delete the folder to remove it.
- **10 new tweaks**, all registry-based, detected live and covered by Undo:
  - *Privacy (AI, on in Recommended):* **Disable Click to Do**, **Disable AI in Paint** (Cocreator, Generative Fill, Image Creator), **Disable AI in Notepad** (Rewrite / Summarize / Write). Click to Do is also in Minimal.
  - *Responsiveness, taskbar & Settings:* **Show Seconds in the Taskbar Clock**, **Taskbar Click Opens Last Active Window**, **Skip the Lock Screen**, **Skip the Settings Home Page** (adds `home` to an existing `SettingsPageVisibility` hide list instead of overwriting it).
  - *Responsiveness, File Explorer:* **Clean Up the Right-Click Menu** (Ask Copilot, Edit with Clipchamp / Paint / Notepad), **Hide Gallery**, **Faster Folder Browsing** (`FolderType = NotSpecified`).
  - The taskbar, Explorer, lock-screen and Settings tweaks are left out of the Laptop presets, like the other layout tweaks.

### 🧹 Cleanup
- Removed an unused `using` (`SystemHelpers.cs`) and a stale comment about the old lime accent (`UiControls.cs`).
- `.gitignore`: replaced the pre-1.4.2 loose state-file names with `Data/`, where the app has kept its state since 1.4.2.
- Fixed a wrong comment on `IncludeNativeLibrariesForSelfExtract` in the `.csproj` and the out-of-date build instructions at the top of the `.iss` (they now point to `build-release.cmd`).

---

## [1.5.2] - 2026-11-27

A bug-fix and DPI pass. No tweak writes different values than before; what changed is how the app tracks, reports and reverts them.

### 🖥 DPI / display scaling
- **Every screen is now per-monitor DPI aware.** Moving the window to a monitor with different scaling (or changing the scaling setting) used to resize only the four outer panels; tiles, list rows, buttons and fonts kept the old monitor's size, so text clipped at 150 % and chrome looked oversized at 100 %. The UI now rebuilds at the new scale (search, selections, log and the open view are kept). If a run or a scan is in progress, the rebuild waits until it finishes.
- Fonts are created in pixels for the current monitor instead of in points at the sign-in DPI, so text matches the controls on a second monitor.
- The Startup, Services, Driver Cleanup and Disk Cleanup tabs, the History cards, the log header, the sidebar count badges and the tile painting were drawn at fixed 100 % sizes; they now scale.
- Moving a maximized window between monitors no longer un-maximizes it.
- The Services and Driver Cleanup warning banners wrap instead of pushing the list sideways.
- The title bar now matches the top bar on Windows 11 (shared `DarkTitleBar.cs`).

### 🐛 Fixed
- **Undo reverted tweaks you never applied.** Undoing a category ran every command-based revert in it, so undoing a Privacy run that only turned off the Advertising ID also re-enabled DiagTrack and the telemetry tasks, and undoing Performance turned hibernation and Windows Search back on. Each run now records which tweaks it applied, and Undo only reverts those.
- **Failed tweaks showed "✔ Done" and were saved as applied.** Tiles with a failed step now show "✘ Failed — see log" and are not marked applied (GUI and `--apply` CLI).
- **Tweaks detected as already set were saved as "applied by app".** On the next launch they showed the green dot, were never re-checked, and still read as applied after you changed them back in Windows. Detection results are no longer saved.
- **Changing category, applying a preset or importing a profile during a run** disposed the tiles the run was still updating. Navigation is locked while a run is in progress, and closing the window mid-run asks first.
- **Startup Manager:** entries Windows had re-enabled (flag `06`) showed as disabled; the hidden `desktop.ini` was listed as a startup item; startup-folder shortcuts disabled in Task Manager showed as enabled and couldn't be toggled (they can now, using the same flag Task Manager uses); 32-bit machine-wide entries (`WOW6432Node` / `Run32`) were missing; publishers of unquoted paths with spaces were blank. Deleting an entry also removes its leftover enabled/disabled flag.
- **Restart Explorer** could open a second Explorer window, or bring the shell back elevated (it was launched from this elevated process while Windows was already restarting it). It now waits for Windows to restart the shell, and runs off the UI thread.
- **Services → Restore** forgot the recorded original start type even when the restore failed.
- **Driver Cleanup:** removal no longer uses `pnputil /force` (which removes a package even while a device is using it), and only `oem*.inf` names are passed to pnputil. When several driver-store folders share one INF name, the size now comes from the matching version instead of an arbitrary folder.
- **PowerShell calls** are passed with `-EncodedCommand` and read back as UTF-8, so adapter names with non-ASCII characters (localized Windows) no longer break the network, DNS and firewall tweaks or their Undo.
- Registry backups of DWORD/QWORD values are written and parsed culture-invariant.
- `--silent` no longer opens a console window when there is no parent console (e.g. Task Scheduler).
- Exporting a profile with nothing selected wrote a file that Import then rejected; it now asks you to select something first.
- Legacy-file migration ran before the single-instance check, so two launches could race; `services_backup.json` is now migrated too.
- The installer reads its version from the published exe, and the csproj has a single `<Version>`, so version numbers can't drift.

---

## [1.5.1] - 2026-10-10

A big release: 31 new tweaks, a new Laptop section, a preset overhaul, and a large internal refactor (≈34% less code) with a batch of crash, hang, and safety fixes found along the way. Every tweak that existed before the refactor writes the same registry values and runs the same commands as before — this was verified by running the old and new tweak engines side by side against a sandboxed registry. The tweaks added or changed afterwards are listed below.

### ✨ Added — 31 new tweaks

**Privacy (8)**
- **Disable App-Compat Telemetry & Steps Recorder** — the policy-level switches behind the Compatibility Appraiser and CEIP (`AITEnable`, `DisableInventory`, `DisableUAR`, `CEIPEnable`), which no existing tweak covered. *On by default.*
- **Disable Cloud Search & Search History** — Microsoft-account / work-or-school cloud search and on-device search history. *On by default.*
- **Disable Online Speech Recognition**, **Disable Clipboard Sync**, **Disable Edge Telemetry & Recommendations**, **Block App Diagnostics & Call History Access**, **Hide Recent Files & Frequent Folders**, **Disable OneDrive File Sync**.

**Responsiveness (4)**
- **Disable Nag Screens & Explorer Ads** ("finish setting up your device", sync-provider ads, Start account notifications) and **No Automatic Restart While Signed In** — *both on by default.*
- **File Explorer Opens to This PC**, **Clean Taskbar (No Search Box / Task View)**.

**Performance (2)** — **Disable Fast Startup** (real cold boot on shutdown) and **Disable Reserved Storage** (≈7 GB back).

**Gaming (2)** — **Optimizations for Windowed Games** (merges into the existing `DirectXUserGlobalSettings` list) and **Desktop Latency Power Settings (Plugged In)** — USB selective suspend and PCIe link power management off on the AC side only, the desktop counterpart of the Laptop tweaks.

**Network (1)** — **Network Adapter: No Power Saving**: stops Windows powering the NIC down and disables Energy-Efficient / Green Ethernet where the driver exposes it. Only the "allow the computer to turn off this device" bit is changed; Wake-on-LAN settings are left as they were.

**Security (7)**
- **Disable LLMNR** — the NetBIOS tweak's own description mentions LLMNR poisoning, but nothing actually disabled LLMNR.
- **Ensure Windows Firewall Is On**, **Defender: Block Unwanted Apps & Network Protection**, **Remove PowerShell 2.0**, **Disable Remote Assistance**, **Always Show File Extensions**.
- **Disable Teredo, 6to4 & ISATAP Tunnelling** — tooltip warns that some Xbox Live / peer-to-peer games use Teredo for NAT traversal.

**Advanced (2)** — **Disable VBS & Memory Integrity** and **Disable Multiplane Overlay**. Both are deliberately in *no* preset.

**Bloatware (5)** — **Copilot app**, **Cortana**, **Get Help / Tips / Feedback Hub**, **New Outlook & Mail and Calendar**, **Mixed Reality Portal / Dev Home / Power Automate**. *Remove Third-Party Ad Tiles* also now catches Candy Crush, Netflix, Prime Video, Duolingo, Hulu, Pandora, Twitter and Adobe Express.

All of them have live "already applied" detection (except where Windows exposes no readable state), reboot / Explorer-restart tagging, and Undo.

### ✨ Added — Laptop section

- **18 new Laptop tweaks**: Hibernate After 60 Min Asleep, Re-Sleep Fast After Auto-Wakes, Dim Screen After 1 Min, Cap Battery Brightness at 40%, Lock Screen Off After 30 Sec, Passive Cooling & 5% Min CPU, Lid Close = Sleep on Battery, Earlier Low-Battery Warnings, Pause Slideshow / Allow Media Sleep, Spin Down Hard Disk After 5 Min, Graphics Power Slider: Battery, Browsers & Teams on Integrated GPU, Block Voice Activation, Disable Cross-Device Sync, Disable Search Highlights, Disable Settings Sync, No Maintenance Wake-Ups, Network Adapter: No Wake-on-LAN. All are backed up and undoable.
- **Tiered Laptop preset.** The 💻 Laptop button now opens a menu: **Light** (invisible tweaks only), **Balanced** (what the old preset did, plus the new everyday tweaks) and **Max battery** (adds the brightness cap, passive cooling and background Store-app block).
- **Hardware-aware Laptop tiles.** Tweaks for hardware you don't have (ambient light sensor, hard disk, Wi-Fi, second GPU, Intel/AMD power slider) are hidden. Tweaks that can't work on this PC are greyed out with the reason and can't be selected — battery-only tweaks on a desktop, and *No Network in Modern Standby* on S3-sleep machines — so presets, Select All and profile imports skip them.
- **Current value in the tooltip.** Hovering a power-plan tweak shows what the setting is right now and what the tweak will change it to.

### 🔄 Changed — presets and defaults

- **The Security preset no longer weakens security.** It was built from "Recommended + Security", so it picked up *Disable SmartScreen* and the telemetry hosts block (which Defender flags as a hosts-file hijack). It now excludes both.
- **SmartScreen off, Block App Camera Access and Disable Location Tracking are no longer on by default.** They were part of "Recommended" and therefore of the Gaming, Security and Laptop presets, even though they trade security or app functionality (Store camera/location apps) for privacy. They remain in the Privacy preset; SmartScreen-off is also excluded from Clean Install and the Laptop presets.
- **Gaming preset** no longer includes DNS-over-HTTPS (it swaps your DNS provider — nothing to do with gaming) and adds Fast Startup off.
- **Privacy preset** leaves out the new OneDrive sync-off tweak (a workflow decision, not a privacy default); it's in Clean Install and Nuclear only.
- **Dev Machine preset** leaves out DNS-over-HTTPS (breaks VPN / split-DNS), Reserved Storage and the taskbar cleanup, and adds app-compat telemetry and file extensions.
- **Clean Install preset** also applies the new security baseline (LLMNR, firewall, PUA protection, PowerShell 2.0, Remote Assistance, file extensions) and tidy-ups (nag screens, no forced restart, Explorer to This PC, clean taskbar, Reserved Storage).
- **Laptop presets** take whole Privacy / Responsiveness / Security categories, so they now explicitly exclude the cosmetic and security-trading tweaks that have nothing to do with battery life (SmartScreen off, OneDrive off, This PC, taskbar cleanup, file extensions).
- **Every preset was re-audited** against the new tweaks; the README describes what each one contains.

### 🔄 Changed — existing tweaks

- **DNS over HTTPS actually encrypts your DNS now.** It used to register the Cloudflare DoH templates but never changed the adapters' DNS servers, so unless your DNS was already 1.1.1.1 nothing was encrypted. It now points every *connected physical* adapter at 1.1.1.1 / 1.0.0.1 (saving each adapter's previous servers, or "automatic", for Undo) and flushes the DNS cache. VPN / virtual adapters and adapters already using a local DNS proxy (`127.x`, e.g. Cloudflare WARP) are skipped.
- **High Performance Power Plan → Maximum Performance Power Plan.** Activates Ultimate Performance, and falls back to High Performance where Windows doesn't offer it (some Modern Standby machines hide it). Detection accepts either plan.
- **Disable Game DVR / Capture** also sets `GameDVR_Enabled = 0` and turns off the Game Bar controller shortcut and startup panel, so the `ms-gamingoverlay` pop-up no longer appears on the controller's Guide button after the Xbox apps are removed.

### 🔄 Changed (Laptop)

- Battery timeout, level and threshold tweaks now only tighten: they no longer overwrite a value you already set stricter (for example Energy Saver at 40%, or a screen timeout under 3 min), and report "already set" instead of rewriting it.
- Power settings are read from a single `powercfg /qh` snapshot instead of one process per setting, so the startup detection scan is much faster and doesn't depend on Windows' display language.

### 🐛 Fixed

- **GPU Power: Prefer Maximum Performance** set *Turn off display after* to **Never** when plugged in and Undo never restored it. The old timeout is now backed up and put back, and the tweak's tooltip says what it does. (This was the first entry under Known issues.)
- **Startup Manager — Enable All / Disable All crashed the app.** Toggling every entry re-triggered each row's own toggle handler, which flipped the entry back and recursed until the app ran out of stack. A failed toggle also showed its error message twice.
- **Launching a second copy crashed on exit.** A second instance tried to release a single-instance lock it never owned. It now exits cleanly with code `1` (CLI) or a "already running" message (GUI).
- **Relaunch as Administrator could race itself.** The unelevated copy now releases its lock *before* starting the elevated one.
- **Disk Cleanup could hang forever.** Long-running commands like DISM `StartComponentCleanup` were started with their output redirected but never read — once the output buffer filled, the command stalled and "Cleaning..." never finished. Every external command now goes through one runner that always drains its output.
- **Driver Cleanup safety:** if the check for in-use drivers failed or came back empty, *every* driver package was marked "Unused" and selectable — including drivers for devices currently plugged in. Now a failed check locks everything instead.
- **Disk Cleanup accuracy:** one protected subfolder no longer zeroes out an entire category's size or aborts its cleanup; hidden/system files are counted consistently.
- **Background detection race:** the startup detection scan and the UI could write the applied-tweaks list at the same time. Same for toggling two services at once in the Services tab. Both are now thread-safe.
- **Memory / handle leaks:** switching categories, rescanning, or reopening History created new tiles, rows and fonts without releasing the old ones. Long sessions no longer grow.
- **Buttons stuck disabled:** if a scan, run, or undo hit an unexpected error, its buttons stayed greyed out until restart. Errors are now logged and shown, and the buttons come back.
- **Driver Cleanup warning banner** was clipped at 200px wide.
- **Output log panel** didn't follow the window when resized.
- **"&" in tweak names** (e.g. *Inking & Typing*) disappeared in tooltips and history.
- **Network undo:** a failure restoring Nagle's algorithm is now reported instead of silently ignored.
- **Profile import** now matches tweak keys case-insensitively in its "X of Y matched" message, the same way it actually applies them, and reports how many tweaks were really selected.
- **History** no longer crashes on a hand-edited `changelog.json` with a missing `Details` field.

### 🔄 Changed

- **Gold buttons now use dark text** (Select All, Clean Selected, Run). A leftover colour check from the old lime theme was giving them white text and a border.
- **Undo is no longer offered for Bloatware.** App removal can't be undone, but the Undo button used to light up for it anyway.
- **Importing a profile switches to the "All" view first**, like presets already did, so tweaks in other categories get selected too.
- **Declining the UAC prompt** after choosing "relaunch as Administrator" now continues unelevated (with the warning badge) instead of silently closing.
- **Rebooting from the prompt** now reports it if `shutdown.exe` fails.
- **App version** is now read from the build itself, so `<Version>` in the `.csproj` and `MyAppVersion` in the `.iss` are the only two places to bump.
- **Output log** uses a dark scrollbar to match the rest of the UI.
- **Startup Manager** rows for disabled entries use the same dimmed text colour as other tabs.

### 🧰 Internal

- **Naming:** every type, method, property, field, constant and enum member is now camelCase; only file names are PascalCase. Exceptions forced by .NET or shared code: the two namespaces, the shared `Dpi.cs`, `Main`, and the WinForms overrides. Private fields keep their `_` prefix. Saved data is unaffected — `changelog.json`, the Undo backup and `.w11profile` files keep their existing PascalCase keys (pinned with `[JsonPropertyName]`), and P/Invoke declarations now name their native entry point explicitly.

- **Power-plan tweaks can now edit the plugged-in (AC) side** as well as the battery side — `laptopPower` became `powerTweaks`, and each part says which side it edits. Detection, the "Now (battery / plugged in)" tooltip and Undo all follow it.
- **New backup kinds** for changes that aren't registry values (adapter DNS, firewall profile state, Reserved Storage, PowerShell 2.0). Undo only reverts what the tweak really changed, and every value read back from the backup file is validated before it reaches a command line.
- Four list tabs (Startup, Services, Driver Cleanup, Disk Cleanup) now share one base layout instead of four copies.
- Registry paths are shared between applying and detecting a tweak, so the two can't drift apart.
- Laptop power-plan tweaks and their detection come from a single table.
- `TweakDetector` moved to its own file; the unused `AdminWarning` class was removed.
- Previously silent `catch { }` blocks now write to the session log in `Data\logs\`.

### ⚠ Known issues

- The Startup, Services, Driver Cleanup and Disk Cleanup tabs don't scale with display DPI yet — they look small at 150%+ scaling.

---

## Earlier versions

Release notes for 1.5.0 and earlier are on the [GitHub Releases](https://github.com/Corn-Systems/win11op/releases) page.
