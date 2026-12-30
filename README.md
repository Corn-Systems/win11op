# Win11 Optimizer

An open-source Windows 11 optimizer written in C# and WinForms. Run it as Administrator on a fresh install (or an old one), pick the tweaks you want, and undo any of them later.

**Version:** `1.7.0`  
**Platform:** Windows 11 (64-bit). Windows 10 still runs it, with the Windows 11-only tweaks greyed out  
**Runtime:** Self-contained, so you don't need .NET installed  
**License:** MIT

---

## Features

### Live system state detection
On startup the app checks which tweaks are already in place, including ones you set by hand before you ever ran it. Those tiles get a purple **applied** marker, so you can see what's done before you run anything.

### Applied state is remembered
The app keeps track of which tweaks it applied, one by one, in `applied_tweaks.json`. After a reboot you can still see exactly what was run.

### Tweak profiles
Save your current selection to a `.w11profile` file and load it on another PC. A profile stores a name, the date it was made and the app version. When you load one from an older version, the app tells you how many of its tweaks still matched.

### Startup Manager
A tab for viewing, enabling, disabling and deleting startup entries from the registry and the startup folders.

### Services Manager
A short list of Windows services that are safe to turn off: telemetry (DiagTrack, WAP Push), old leftovers (Fax, Retail Demo, WMP Network Sharing), Xbox services and a few more. Each one says in plain English what stops working if you disable it. The original startup type is saved to `services_backup.json`, so **Restore** puts back what the PC actually had. If a service is protected or in use, you get an error instead of a fake success.

### Command-line mode
Apply a profile without opening the window. Handy with CornDownloader for setting up a new PC in one go:

```
Win11Optimizer.exe --apply gaming.w11profile [--dry-run] [--silent] [--no-restore-point | --require-restore-point]
Win11Optimizer.exe --reapply [--dry-run] [--silent]
Win11Optimizer.exe --undo <TweakKey | Category | all> [--silent]
Win11Optimizer.exe --list-tweaks
Win11Optimizer.exe --clean [temp,wucache,...] [--dry-run] [--no-hold] [--silent]
Win11Optimizer.exe --clean-restore [--silent]
Win11Optimizer.exe --list-clean
Win11Optimizer.exe --help
```

- `--dry-run` lists every change without making any.
- `--reapply` puts back the tweaks you applied that Windows has since reverted. It works well as a scheduled task that runs at sign-in.
- `--undo` takes one tweak key, a category name, or `all`.
- `--require-restore-point` stops without changing anything if a restore point can't be made.
- `--clean` runs CornClean. With no ids it cleans the recommended set; `--list-clean` shows every id. Files go to the holding area unless you add `--no-hold`, and `--clean-restore` puts them back. `--clean --dry-run` only scans and reports sizes. Permanent items (`recyclebin`, `winsxs`, `windowsold`) only run when you name them, so `--clean --silent` in a setup script can never empty someone's Recycle Bin.

Output goes to the console and to `cli_run.log`. Run it from an elevated prompt.

| Exit code | Meaning |
|-----------|---------|
| `0` | Everything worked |
| `1` | Some tweaks failed |
| `2` | Bad arguments or input |
| `4` | `--require-restore-point` was given and no restore point could be made |
| `5` | Win11 Optimizer is already running |
| `3010` | Everything worked, and a reboot is needed to finish (the standard "reboot required" code) |

### Preview Changes
**👁 Preview Changes** in the bottom bar does a dry run of your selection. For every tweak it lists the registry value it would write next to what it's set to now, the command it would run, or the power setting it would change (`Screen off after 10 min → 3 min`). It also says which tweaks need a restart and which can't be undone. Nothing is changed, backed up or marked as applied, and you can run the selection straight from the preview.

### Undone by Windows
Feature updates and Settings resets sometimes put Windows defaults back. At every launch the app compares the tweaks it applied with what the system shows now. If some are no longer in effect, an amber badge in the top bar says how many and whether Windows was updated in between. Click it to see the list, then re-apply them in one go or just select them. From the command line, `--reapply` does the same thing.

### Restore point
If the restore point can't be made, the run stops and asks what to do. Usually that's because System Protection is off for C:, which is common on new installs. You can turn it on and try again, carry on without one, or cancel. Windows only makes one restore point every 24 hours, so if there's already a recent one it's used and the log says how old it is.

### Update notifications
The app asks before it goes online. If you allow it, it checks GitHub Releases at launch, and a gold badge in the top bar links to a newer version. **⚙ Settings → Check Now** checks once whenever you want. It never downloads anything on its own and doesn't nag.

### Settings and privacy
The first launch shows the privacy policy and asks two questions: check online for updates, and use Discord Rich Presence. Both are off until you turn them on, and you can change them later in **⚙ Settings**, top right.

Discord Rich Presence shows Win11 Optimizer, its version and how long it's been open on your Discord profile. The app only talks to the Discord app on your PC, and never sends your tweaks or PC details.

> The privacy policy is a placeholder (`buildwinop/Core/PrivacyPolicy.cs`), and Discord Rich Presence stays inactive until a Discord application ID is set in `buildwinop/Core/DiscordPresence.cs`.

### Reboot tracking
Each tweak knows what it needs to take effect: nothing, an Explorer restart, signing out or a full reboot. After a run (or an Undo), an amber badge in the bottom bar shows what's waiting on what (click it for the list). You're only asked for the strongest one that's needed, because a reboot also signs you out and signing out also restarts Explorer. Per-user settings like visual effects, menu delay, mouse acceleration and shutdown timeouts take effect when you sign in again. Shell tweaks just need the **⟳ Restart Explorer** button.

### God Mode
The **🛠 God Mode** button in the bottom bar puts a `GodMode.{ED7BA470-8E54-465E-825C-99712043E01C}` folder on your desktop. It's the hidden All Tasks view in Windows: every Control Panel setting in one list you can search. If the folder is already there, the button opens it. It doesn't touch the registry, and you can delete the folder whenever you want.

### Driver Cleanup
Lists the packages in the Windows Driver Store (`pnputil /enum-drivers`) and checks each one against the drivers your devices are using right now. Packages in use are locked. Unused ones, like old GPU drivers left behind by updates or drivers for hardware you no longer have, can be removed in a batch. You see roughly how much space you'll get back before you confirm.

### 🧹 Clean (CornClean)
The Clean tab is **CornClean**, the Corn Systems disk cleaner, built into the app. Its engine lives in its own project (`CornClean.Core`) and has no UI, so the tab, the `--clean` command line and a future standalone CornClean all use the same cleaner. It replaces the old Disk Cleanup tab.

It works like **👁 Preview Changes**: **Scan** shows what each item would remove and how big it is, and **Clean** removes exactly that list.

- Temp files (anything from the last 24 hours is left alone), Windows Update cache, Delivery Optimization cache
- Thumbnail cache, error reports and crash dumps, DirectX / NVIDIA / AMD shader caches
- Chrome, Edge and Firefox caches, only while that browser is closed (cookies, passwords and history aren't touched)
- **Permanent**, always unticked and always confirmed: Recycle Bin, Component Store cleanup (DISM `StartComponentCleanup`, never `/ResetBase`) and `Windows.old`

**Holding area.** Cleaned files are moved to `Data\CornClean\Holding\` and kept for 7 days, so **↩ Restore All** can put them back if something misses them. Holding a file doesn't free its space until it's purged, and the tab says so: *Freed: 1.2 GB · Held for restore: 3.4 GB · purges in 7 days*. **🗑 Purge Now** frees the space straight away. Untick *Hold cleaned files* to delete instead. Permanent items never go through the holding area.

**What keeps it safe:**
- It never follows a junction or symlink. A classic cleaner bug is following a link out of a temp folder and deleting what's on the other side; CornClean skips links completely.
- It only touches files inside the folders it knows, and checks each path again right before acting, so a folder swapped for a link after the scan is refused.
- Files in use are skipped and counted, never a reason to fail the run. Files that changed since the scan are left alone too.
- Restore only puts a file back inside the folder it came from, so an edited holding manifest can't be used to move files anywhere else.
- The app's own folder and the holding area are never cleaned, even when a portable copy runs from `%TEMP%`.

Left out on purpose: Prefetch, registry cleaning and "RAM boost". They don't help and they don't fit a cleaner you're meant to trust.

### What's New
When the app has been updated, it offers to open the release notes on GitHub.

### Undo
Every registry value, power setting, DNS server, firewall rule and adapter setting is backed up before it's changed. **↩ Undo Selected** puts back exactly the tweaks you have selected, one by one. If two tweaks changed the same value, both keep the true original, and the value only goes back once neither of them is applied. Backups are kept in `tweaks_backup.json`, so Undo still works after you close the app.

Tweaks applied by a version older than 1.6.0 were backed up per category. Those still undo per category, and the Undo dialog tells you when that's the case.

### Presets
Presets select a set of tweaks for you in one click:

| Preset | What it selects |
|--------|-----------------|
| Recommended | The safe tweaks that are on by default. Disabling SmartScreen, the hosts-file block and blocking camera or location access are opt-in, not part of this. On a PC with a battery it also leaves out the tweaks that cost battery life (Ultimate Performance plan, 1ms timer, platform tick, hibernation off, memory compression off, power throttling off) |
| Gaming PC | Recommended, plus all Gaming and Network tweaks, plus Fast Startup off. Leaves out DNS over HTTPS, since changing your DNS provider has nothing to do with gaming |
| Privacy | Recommended plus every Privacy tweak, except OneDrive sync (that's a workflow choice, not a privacy default) |
| Security | Recommended plus every Security tweak. Never turns off SmartScreen or adds the telemetry hosts block, because a security preset shouldn't weaken Windows or set off Defender |
| Minimal | A careful subset: menu and shutdown timings, tips and suggestions, nag screens, advertising ID, Bing and cloud search, Recall, Click to Do and a few more |
| Laptop ▾ | Opens a menu with three levels. **Light** is battery tweaks you won't notice. **Balanced** adds Recommended, Privacy, Responsiveness and Security, skipping anything that costs battery or that a laptop needs (the webcam, location, Teredo and the search indexer stay on, and the hosts block is left out). **Max battery** adds a dimmer screen, passive cooling and no background Store apps. Cosmetic tweaks and ones that lower security (SmartScreen off, OneDrive off, taskbar, Explorer, lock screen and Settings layout, seconds in the clock, file extensions) are never included |
| Clean Install | Bloatware and Privacy, a security baseline (Defender, NetBIOS, LLMNR, RDP, Remote Assistance, firewall, PUA protection, PowerShell 2.0, file extensions) and some tidying (nag screens, no forced restarts, Explorer opens to This PC, clean taskbar, Reserved Storage). Never turns off SmartScreen |
| Dev Machine | Performance, Responsiveness, Network, dynamic tick and TRIM, but keeps Search and Hibernate. Leaves out DNS over HTTPS (it breaks VPNs and split DNS), Reserved Storage and the taskbar cleanup |
| Nuclear | Everything except Bloatware, Advanced and Laptop |

---

## Tweaks

### Performance
| Tweak | What it does |
|-------|--------------|
| Maximum Performance Power Plan | Switches to Ultimate Performance (High Performance if Windows doesn't offer it) |
| Disable Power Throttling | Stops Windows throttling background CPU use |
| Disable SysMain (Superfetch) | Stops apps being preloaded into RAM. Makes little difference on an SSD |
| Disable Windows Search Indexer | No more background disk activity from indexing |
| Remove Startup Delay | Removes the delay Explorer adds before starting startup apps |
| Visual Effects: Best Performance | Turns off animations, fades and shadows the same way Windows' "Adjust for best performance" does (ClearType stays on). Takes effect after you sign out |
| Disable NTFS Last-Access Timestamps | Fewer disk writes every time a file is read |
| Disable 8.3 Filenames | Stops NTFS making old-style short filenames |
| Disable Hibernation | Frees several GB of disk space and speeds up shutdown |
| Disable Memory Compression | Less CPU work when RAM is full. Also turns off page combining |
| Global 1ms Timer Resolution | Lets 1ms timer requests apply to the whole system again (Win11 22H2+) |
| Disable Widgets Board | Removes Widgets and the WebView processes behind it |
| Disable Fast Startup | Makes *Shut down* a real cold boot, which clears stuck driver and device state. Off by default |
| Disable Reserved Storage | Gives back the ~7 GB Windows keeps aside for updates. Off by default, applies after a restart |

### Privacy & Telemetry
| Tweak | What it does |
|-------|--------------|
| Disable Telemetry | Blocks Microsoft data collection in the registry |
| Disable DiagTrack Service | Stops Connected User Experiences and the related telemetry services |
| Disable Advertising ID | Apps can't read your ad tracking ID |
| Disable Bing in Start Menu | No web results in Start search |
| Disable Activity Feed | Windows stops logging your app and file history |
| Disable Location Tracking | Apps can't see your location |
| Block App Camera Access | Store apps can't use the webcam by default |
| Disable Windows Error Reporting | No crash dumps, and the WER upload task is turned off |
| Disable SmartScreen (Explorer) | Removes SmartScreen's cloud checks in File Explorer |
| Disable Scheduled Telemetry Tasks | Turns off the CEIP, AppraiserV2, DiskDiag, DiagnosticInvoker, push notification and app auto-update tasks |
| Disable App Launch Tracking | Windows stops logging which apps you open and when |
| Disable Feedback Requests | Windows stops asking you to rate features |
| Disable Windows Recall | Turns off the AI screenshot feature on Copilot+ PCs (does nothing on other PCs) |
| Disable Windows Copilot | Blocks Copilot from opening, through policy |
| Disable Click to Do | Turns off the Copilot+ overlay that suggests AI actions for what's on screen (does nothing on other PCs) |
| Disable AI in Paint | Removes Cocreator, Generative Fill and Image Creator, using Microsoft's Paint policies |
| Disable AI in Notepad | Removes the Copilot writing tools (Rewrite, Summarize, Write), using the Notepad policy |
| Disable Cloud Content & Delivery Manager | Stops Spotlight lock screen ads, silent app installs, OEM app promotions and Start suggestions |
| Block Telemetry Hosts | Adds 22 Microsoft telemetry domains to the hosts file (`0.0.0.0`). Off by default, because Defender flags hosts-file edits. No Windows Update hosts, and re-applying replaces the older 35-entry list |
| Disable Tailored Experiences | Your diagnostic data isn't used for personalised tips and ads |
| Disable Inking & Typing Data Collection | Windows stops collecting what you type and write to build a personal dictionary |
| Disable App-Compat Telemetry & Steps Recorder | Turns off app inventory, Steps Recorder and CEIP through policy |
| Disable Cloud Search & Search History | Search stops looking in your Microsoft or work account and stops remembering what you searched |
| Disable Online Speech Recognition | Voice clips aren't sent to Microsoft (cloud voice typing and Win+H stop working) |
| Disable Clipboard Sync | The clipboard stops syncing to your other devices. Win+V history still works on this PC |
| Disable Edge Telemetry & Recommendations | Turns off Edge usage reporting, the shopping assistant, the sidebar and recommendations. Edge will say it's "managed by your organization" |
| Block App Diagnostics & Call History Access | Store apps can't read other apps' diagnostics, your call history or your tasks |
| Hide Recent Files & Frequent Folders | Quick Access and Start stop showing what you opened recently |
| Disable OneDrive File Sync | Stops syncing and hides OneDrive. Files already on your PC stay where they are. Off by default |

> **Off by default:** *Disable SmartScreen*, *Block Telemetry Hosts*, *Block App Camera Access* and *Disable Location Tracking* aren't part of Recommended, because they give up some security, set off Defender, or break Store apps that need the camera or location. The Privacy preset still includes them (SmartScreen only in Privacy and Nuclear).

### Responsiveness
| Tweak | What it does |
|-------|--------------|
| Instant Menu Show | Menus open with no delay (0 ms) |
| Fast App Kill Timeout | Shorter wait before frozen apps are force-closed |
| Fast Service Kill Timeout | Shorter wait at shutdown for slow services |
| Auto End Tasks on Shutdown | Hung apps are closed at shutdown instead of asking you |
| Platform Tick (High-Res Timer) | Forces a constant-rate platform tick and turns off the HPET override |
| Disable Windows Tips | No more "Did you know..." pop-ups and suggestions |
| Disable Suggested Content | Removes suggestions from Start and from Settings |
| Classic Right-Click Menu | Brings back the full Windows 10 context menu, so there's no "Show more options" |
| Add 'End Task' to Taskbar | Right-click an app on the taskbar and choose End task (Win11 23H2+) |
| Verbose Boot/Shutdown Status | Shows what Windows is doing during boot and shutdown instead of a spinner |
| Disable Nag Screens & Explorer Ads | No "finish setting up your device" screens, sync-provider ads in Explorer or account notifications in Start |
| No Automatic Restart While Signed In | Updates still install, but Windows won't restart while you're signed in |
| File Explorer Opens to This PC | Opens on your drives instead of Quick Access |
| Clean Taskbar (No Search Box / Task View) | Hides the search box and the Task View button |
| Show Seconds in the Taskbar Clock | Adds seconds to the clock (uses a little more battery) |
| Taskbar Click Opens Last Active Window | Clicking an app with several windows open goes straight to the one you used last instead of showing thumbnails |
| Skip the Lock Screen | Goes straight to the sign-in screen. You still need your password or PIN. Not guaranteed to work on Home or Pro |
| Skip the Settings Home Page | Settings opens on System. Any pages you already hide through policy stay hidden |
| Clean Up the Right-Click Menu | Removes Ask Copilot, Edit with Clipchamp, Edit with Paint and Edit with Notepad |
| Hide Gallery in File Explorer | Removes Gallery from the left-hand pane |
| Faster Folder Browsing (No Folder-Type Sniffing) | Explorer stops scanning a folder's files to pick a Pictures or Music layout, so big folders open faster |

### Gaming
| Tweak | What it does |
|-------|--------------|
| Enable HAGS | Turns on hardware-accelerated GPU scheduling, which can lower GPU latency |
| Enable Game Mode | Windows gives priority to the game in the foreground |
| Disable Mouse Acceleration | Turns off Enhance pointer precision for 1:1 mouse movement |
| CPU Foreground Priority Boost | Gives the active window more CPU time |
| Disable Game DVR / Capture | Turns off Game Bar background recording, the controller shortcut and the startup panel. Also stops the `ms-gamingoverlay` pop-up you get after removing the Xbox apps |
| Disable Fullscreen Optimisations | Forces exclusive fullscreen for lower input lag |
| Disable Sticky / Filter Keys Hotkeys | Pressing Shift five times no longer pops up a dialog mid-game |
| Optimizations for Windowed Games | Borderless and windowed games use the flip presentation model, which has lower latency |
| Desktop Latency Power Settings (Plugged In) | Turns off USB selective suspend and PCIe link power saving while plugged in. Battery settings aren't touched |

### Network
| Tweak | What it does |
|-------|--------------|
| Disable Delayed ACK | Sets `TcpAckFrequency = 1` so every TCP packet is acknowledged straight away, which can lower ping in older online games. Each interface's old value is backed up |
| Enable Receive-Side Scaling | Spreads network work across CPU cores |
| TCP Auto-Tuning: Normal | Lets Windows size the TCP receive buffer automatically |
| Disable Network Throttling Index | Removes the network rate cap Windows applies during media playback |
| Max Multimedia Responsiveness | Sets `SystemResponsiveness = 0` and raises the MMCSS priority for Games and Pro Audio |
| Disable Large Send Offload (LSO) | Turns off LSO v2 on physical adapters to cut NIC-driver jitter |
| Reduce TCP TIME_WAIT Delay | Lowers TIME_WAIT from 240 s to 30 s so ports free up sooner |
| DNS over HTTPS (Cloudflare 1.1.1.1) | Turns on DoH **and** sets every connected physical adapter to 1.1.1.1 / 1.0.0.1. Each adapter's old DNS is saved for Undo. Adapters already using a local DNS proxy like Cloudflare WARP are skipped |
| Disable Delivery Optimization P2P | Windows stops uploading updates to other PCs over your connection |
| Network Adapter: No Power Saving | Windows stops powering the network adapter down, and Energy-Efficient Ethernet is turned off where the driver supports it (needs a restart) |

### Bloatware removal
Removes preinstalled Microsoft and third-party Store apps for your user and for new users: Bing News & Weather, Groove Music and Movies & TV, Solitaire Collection, Maps, Phone Link, Clipchamp, the Xbox apps and overlays, third-party ad tiles (LinkedIn, Disney, Spotify, TikTok, Instagram, Facebook, Candy Crush, Netflix, Prime Video, Duolingo, Hulu, Pandora, Twitter, Adobe Express), Office Hub and OneNote, 3D Viewer and Print 3D, the Copilot app, Get Help / Tips / Feedback Hub, New Outlook and Mail and Calendar, and Mixed Reality Portal / Dev Home / Power Automate.

> ⚠ App removal can't be undone. You'd have to reinstall them from the Microsoft Store.

### Security hardening
| Tweak | What it does |
|-------|--------------|
| Disable AutoRun / AutoPlay | Blocks `autorun.inf` and AutoPlay on every drive type |
| Disable Remote Desktop (RDP) | Refuses all incoming RDP connections and turns off its firewall rules. Works on every display language, and Undo turns back on exactly the rules that were on |
| Disable SMBv1 | Removes the old protocol that WannaCry and EternalBlue used |
| Disable NetBIOS over TCP/IP | Stops NetBIOS broadcasts, which blocks NBNS poisoning |
| Ensure Defender Real-Time Protection | Makes sure Defender real-time protection is on, through policy and a cmdlet |
| Disable LLMNR | Turns off the multicast name lookup that Responder-style attacks use to grab credentials |
| Ensure Windows Firewall Is On | Turns on any firewall profile (Domain, Private, Public) that's off. Each profile's old state is saved for Undo |
| Defender: Block Unwanted Apps & Network Protection | Turns on potentially unwanted app blocking and Network Protection through policy |
| Remove PowerShell 2.0 | Removes the old PowerShell engine that malware falls back to to avoid logging (shows as already done on builds that don't include it) |
| Disable Remote Assistance | Refuses "invite someone to help you" sessions. Quick Assist still works |
| Always Show File Extensions | So `invoice.pdf.exe` doesn't pass for a PDF |
| Disable Teredo, 6to4 & ISATAP Tunnelling | Turns off the IPv6-over-IPv4 tunnels. ⚠ Some Xbox Live and peer-to-peer games use Teredo to get through NAT, so undo it if matchmaking breaks |

### Advanced
Lower-level tweaks for people who know what they're changing. All off by default.

| Tweak | What it does |
|-------|--------------|
| Disable Dynamic Tick | Keeps the timer running at a constant rate, which can reduce micro-stutter |
| Ensure SSD TRIM Enabled | Sets `disabledeletenotify = 0` so SSD write speed stays consistent |
| Disable CPU Core Parking | Keeps every core awake (`CPMINCORES = 100`) to avoid stutter from cores waking up |
| Enable MSI Mode (GPU) | Switches each GPU to Message Signaled Interrupts, which lowers DPC latency |
| IRQ Affinity — Spread GPU Interrupts | Spreads MSI-X GPU interrupts across all processors |
| TSC Sync Policy: Legacy | Can reduce scheduling jitter on multi-core systems |
| Enable x2APIC Mode | Better interrupt delivery on CPUs with lots of cores (HEDT, Ryzen) |
| Unhide Processor Boost Mode | Shows the hidden "Processor performance boost mode" option in Advanced Power Settings. It doesn't change the mode; it just lets you pick one |
| Disable VBS & Memory Integrity | ⚠ Turns off virtualization-based security and HVCI. Can raise FPS on some CPUs, but you lose protection against vulnerable drivers. Not in any preset, so you have to pick it yourself |
| Disable Multiplane Overlay | A fix for flicker or black screens on some NVIDIA and multi-monitor setups. Not in any preset |

### Laptop (battery life)
Battery tweaks. All off by default: use the **💻 Laptop** preset or pick them yourself. The power plan tweaks only change the **on battery** side of your active plan, so performance when plugged in stays the same, and every value is backed up for Undo.

| Tweak | What it does |
|-------|--------------|
| Energy Saver at 30% | Energy Saver turns on at 30% instead of 20% and dims the screen more |
| Disable Turbo Boost on Battery | No boost clocks when unplugged. Usually gives 15-30% more battery on light work |
| CPU Energy Preference: Efficiency | Sets EPP to 80% on battery (E-cores too, on hybrid CPUs) |
| Shorter Screen & Sleep Timeouts | Screen off after 3 min and sleep after 10 min on battery (never makes your timeouts longer) |
| Adaptive Brightness on Battery | Lets the light sensor dim the screen when unplugged |
| PCIe Link Power: Maximum Savings | Lets NVMe, Wi-Fi and dGPU links drop into low-power states when idle (ASPM) |
| Wi-Fi Maximum Power Saving | Strongest Wi-Fi power saving on battery |
| USB Selective Suspend on Battery | Idle USB devices power down (turns it back on if a gaming tweak pack turned it off) |
| Disable Wake Timers on Battery | Scheduled tasks can't wake the laptop in your bag |
| No Network in Modern Standby | Wi-Fi disconnects while the laptop sleeps on battery (Modern Standby laptops only) |
| Video Playback: Optimise for Battery | Uses power-saving video processing when unplugged |
| Hibernate on Critical Battery | Saves your session instead of dying at 0% (needs hibernation on) |
| Pause Search Indexing on Battery | Indexing waits until you plug in. Search still works |
| Block Background Store Apps | Store apps can't run in the background (this applies when plugged in too) |
| Stop Edge Running in Background | Turns off Edge Startup Boost and stops it running after you close it |
| Disable Transparency Effects | Turns off the Mica/acrylic blur to save GPU work |
| Hibernate After 60 Min Asleep | A sleeping laptop hibernates after an hour instead of losing 1-2% an hour (needs hibernation on) |
| Re-Sleep Fast After Auto-Wakes | Goes back to sleep 1 min after a scheduled wake |
| Dim Screen After 1 Min | Dims the screen well before it turns off |
| Cap Battery Brightness at 40% | Lowers (never raises) the brightness used on battery |
| Lock Screen Off After 30 Sec | The screen turns off 30 s after you lock the PC |
| Passive Cooling & 5% Min CPU | The CPU slows down before the fan speeds up |
| Lid Close = Sleep on Battery | Only changes the lid action if it's set to "Do nothing" |
| Earlier Low-Battery Warnings | Warns at 15% and takes the critical action at 7% (never lowers your levels) |
| Pause Slideshow, Allow Media Sleep | Pauses the wallpaper slideshow, and lets the PC sleep while media sharing is on |
| Spin Down Hard Disk After 5 Min | Stops the hard drive spinning when idle (only shown if you have one) |
| Graphics Power Slider: Battery | Sets the Intel/AMD driver's power slider to its battery-saving option (only shown if your driver has one) |
| Browsers & Teams on Integrated GPU | Edge, Chrome, Firefox, Brave and Teams use the low-power GPU (only shown on PCs with two GPUs) |
| Block Voice Activation | Apps can't listen for wake words |
| Disable Cross-Device Sync | Turns off Nearby Sharing and Connected Devices syncing in the background |
| Disable Search Highlights | The search box stops downloading daily pictures |
| Disable Settings Sync | Your Windows settings stop syncing through your Microsoft account |
| No Maintenance Wake-Ups | Automatic Maintenance can't wake the PC |
| Network Adapter: No Wake-on-LAN | Network traffic can't wake the PC, and idle adapters can power down (old values saved for Undo) |

The app checks what hardware you actually have. Tweaks for hardware you don't have (light sensor, hard drive, Wi-Fi, a second GPU, an Intel/AMD power slider) are hidden. Tweaks that can't do anything on your PC are greyed out with the reason, like battery tweaks on a desktop, or *No Network in Modern Standby* on a PC that uses S3 sleep. Hovering a power plan tweak shows your current value too (for example `Screen off after 10 min → 3 min`). Timeout, brightness and battery level tweaks only ever make your setting stricter. If yours is already stricter, it's left alone.

---

## Requirements

- Windows 11 (64-bit). Windows 10 reached end of support in October 2025. The app still runs there, but Windows 11-only tweaks are greyed out with the build they need
- Administrator rights (needed for registry, service and hosts file changes)
- No .NET install needed, the exe is self-contained

---

## Installation

1. Download the latest release from [Releases](https://github.com/Corn-Systems/win11op/releases). There's an installer and a portable exe.
2. If you use the portable exe, right-click it and choose **Run as administrator**.

## Building from source

1. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and, for the installer, [Inno Setup 7](https://jrsoftware.org/isinfo.php).
2. Clone the repo:
   ```
   git clone https://github.com/Corn-Systems/win11op.git
   ```
3. Run `build-release.cmd` in the repo root. It puts the release files in `buildwinop\release\`:
   - `Win11Optimizer-Portable.exe`
   - `Win11Optimizer-Setup.exe`
   - `SHA256SUMS.txt`

   If a code-signing certificate is set up, it signs the exe, the installer and the uninstaller too. See [docs/SIGNING.md](docs/SIGNING.md).

To build only the portable exe, run this from `buildwinop`. The single-file, self-contained and win-x64 settings are already in the `.csproj`:

```
dotnet publish Win11Optimizer.csproj -c Release -o publish
```

The solution has two projects: `buildwinop` (the app) and `CornClean.Core` (CornClean's cleaning engine, a class library with no UI). The app references the engine with a `ProjectReference`, so it still publishes as one exe.

Inside `buildwinop`, logic is in `Core/` and windows and controls are in `UI/`, one class per file. To add a registry tweak, add its values to `Core/RegistryTweaks.cs` and its tile to `Core/TweakCatalog.cs`; applying, detecting, preview and undo all read that table. `Theme.cs`, `Dpi.cs`, `DarkTitleBar.cs` and `CornScrollBar.cs` are shared with the other Corn Systems apps, so copy any change to every repo.

The installer puts the app in Program Files, adds Start menu (and optionally desktop) shortcuts and registers an uninstaller. The app still asks for Administrator every time it starts (set in `App.manifest`), same as the portable exe.

When you uninstall, you're asked whether to keep the Undo backups and history (`Data\`). Keeping them is the default, so a copy you install later can still undo your tweaks.

### Releases from GitHub Actions
`.github/workflows/build.yml` builds every push and pull request. Pushing a tag like `v1.7.0` also creates a **draft** release with the portable exe, the installer and `SHA256SUMS.txt`. Once SignPath is set up (free for open source, see [docs/SIGNING.md](docs/SIGNING.md)), the workflow signs both exes before the release is drafted.

---

## Notes

- You're only asked to reboot when an applied tweak needs it (HAGS, timer resolution, SMBv1, `bcdedit` tweaks, core parking, MSI mode and so on). Shell tweaks just need **⟳ Restart Explorer**.
- App removal can't be undone. Reinstall from the Microsoft Store if you need an app back.
- Registry values are backed up to `Data\tweaks_backup.json` before they're changed and loaded again at startup, so Undo works after a restart.
- Applied tweaks are tracked one by one in `Data\applied_tweaks.json`.
- Your choices in **⚙ Settings** are saved in `Data\settings.json`.
- Startup types changed in the Services tab are saved in `Data\services_backup.json` so they can be restored exactly.
- Component Store cleanup runs DISM and can take several minutes. It doesn't use `/ResetBase`, so you can still uninstall updates afterwards.
- Browser cleanup only clears caches. Cookies, passwords and history are never deleted. A browser's cache is skipped while that browser is running.
- The Recall and Click to Do tweaks do nothing on PCs that aren't Copilot+ PCs, so they're safe to apply anywhere.
- Undoing *Block Telemetry Hosts* removes the block from the hosts file.
- Startup folder shortcuts can be disabled as well as deleted. The Startup Manager uses the same `StartupApproved` flag as Task Manager, so a change in one shows up in the other.
- Undo only reverts the command-based tweaks (services, scheduled tasks, `bcdedit`, `fsutil`, hibernation and so on) for the tweaks you actually applied and selected.
- MSI Mode and IRQ Affinity change every PCI display adapter (integrated and discrete).
- Every command the app runs has a time limit (15 minutes, or 60 for DISM component cleanup and `Windows.old`). One that hangs is stopped and reported as failed instead of freezing the run.
- Retired tweaks (Cortana consent, Chat icon, GPU PerfLevelSrc, NVIDIA telemetry, and the Advanced duplicates of CPU priority, CPU throttling and animations) are gone. Profiles that list them load the replacement or skip them, and backups made for them can still be undone.
- *Unhide Processor Boost Mode* only shows the option in Advanced Power Settings. It doesn't change how boost works. Pick a mode yourself; the "aggressive" options mean different things on Intel, AMD and laptops, so the app doesn't choose one for you.
- *Disable Windows Copilot* only stops Copilot opening. It doesn't remove the taskbar icon.
- Driver Cleanup only removes packages that aren't in use by any device, and "Select Unused" follows the same rule. If you plug that device back in, Windows will reinstall the driver.
- CornClean skips files in use instead of failing, and reports freed and held space separately. Held files still take up space until they're purged.
- DNS over HTTPS only changes the DNS of connected physical adapters. VPN and virtual adapters, and adapters pointed at a local resolver (`127.x`), are left alone. Undo puts each adapter's old servers back, or sets it back to automatic (DHCP).
- Firewall, DNS, Reserved Storage and PowerShell 2.0 changes are saved as structured entries in `tweaks_backup.json` and checked before Undo runs them, so an edited backup file can't inject commands.
- *Disable VBS & Memory Integrity* won't work if VBS is locked on in firmware (UEFI lock).
- *Optimizations for Windowed Games* adds to the existing `DirectXUserGlobalSettings` value, so your Auto HDR and VRR settings are kept.

---

## License

MIT. See [LICENSE](LICENSE).

---

## AI Disclosure

> ⚠ This project contains code written with the assistance of **Claude by Anthropic** (claude.ai).  All readmes were made by Claude Sonnet, as I am too lazy to make publishes this good.  
> The **Startup Manager** feature and the **v1.0.0 UI rework** was developed with Claude Sonnet. All code has been reviewed and tested by me.
