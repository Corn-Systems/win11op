# ⚡ Win11 Optimizer

> A clean, open-source Windows 10/11 optimizer built in C# / WinForms.  
> Drop it on a fresh Windows install, run it once as Administrator, and apply exactly the tweaks you want — with full per-tweak undo support.

**Version:** `1.5.2`  
**Platform:** Windows 10 / 11 (64-bit)  
**Runtime:** Self-contained — no .NET install required  
**License:** MIT

---

## Features

### 🔍 Live System State Detection
Win11 Optimizer scans your system on startup and automatically detects tweaks that are already applied — even ones you configured manually before ever running the app. Detected tweaks show a purple **applied** indicator so you know what's already done before running anything.

### 💾 Per-Tweak Applied State Persistence
Applied state is tracked at the individual tweak level and remembered across app restarts via `applied_tweaks.json`. Returning after a reboot shows exactly which tweaks were already run.

### 📦 Tweak Profiles (Export & Import)
Save your current tweak selection to a `.w11profile` file and load it on any machine. Profiles include a name, creation timestamp, and version — the importer reports how many tweaks matched when loading a profile from an older version.

### 🚀 Startup Manager
A dedicated tab to view, enable, disable, and delete startup entries from both the registry and startup folders.

### 🛠 Services Manager
A curated list of genuinely optional Windows services — telemetry (DiagTrack, WAP Push), legacy leftovers (Fax, Retail Demo, WMP Network Sharing), Xbox services, and more — each with a plain-English description of what breaks if you disable it. Disabling records the service's original startup type to `services_backup.json`, so **Restore** puts back exactly what the machine had, not a guess. Protected or in-use services report the failure instead of silently pretending.

### 💻 Headless CLI Mode
Apply a profile on a fresh install without ever opening the GUI — pairs perfectly with CornDownloader for one-command machine setup:

```
Win11Optimizer.exe --apply gaming.w11profile [--silent] [--no-restore-point]
Win11Optimizer.exe --list-tweaks
Win11Optimizer.exe --help
```

Output goes to the console you launched from and to `cli_run.log`. Exit codes: `0` all succeeded, `1` some tweaks failed, `2` bad usage/input. Run from an elevated prompt.

### ⬆ Update Notifications
On launch the app silently checks GitHub Releases; if a newer version exists, a gold badge appears in the top bar linking straight to the release. Works alongside the existing What's New dialog — no nagging, no auto-download.

### ⚠ Smart Reboot Tracking
Every tweak is tagged with what it actually needs to take effect: nothing, an Explorer restart, or a full reboot. After a run the app tells you exactly which tweaks are waiting on what (amber badge in the bottom bar — click for the list), only prompts for a reboot when one is genuinely required, and offers a one-click **⟳ Restart Explorer** for shell-level tweaks like visual effects and menu delay.

### 🛠 God Mode
One click in the bottom bar drops the `GodMode.{ED7BA470-8E54-465E-825C-99712043E01C}` folder on your desktop: Windows' hidden All Tasks view, with every Control Panel setting in one searchable list. If it's already there, the button opens it. Nothing touches the registry; delete the folder to remove it.


### 🔧 Driver Cleanup
Scans the Windows Driver Store (`pnputil /enum-drivers`) and cross-references every published driver package against the drivers actually bound to a device right now. Packages that are currently in use are locked and can't be selected; unused/orphaned packages (old GPU driver versions left behind by updates, drivers for devices you no longer own, etc.) can be selected and removed in a batch, with an estimated space freed before you confirm.

### 🧹 Disk Cleanup
A thorough cleanup pass across the categories the built-in Disk Cleanup tool misses or hides: Windows Update cache, Delivery Optimization cache, temp files, DirectX shader cache, WER/crash dumps, thumbnail cache, browser caches (Chrome / Edge / Firefox — caches only, cookies and passwords untouched), the Component Store (WinSxS via DISM `StartComponentCleanup` — often frees multiple GB), prefetch files, the Recycle Bin, `Windows.old`, and Application/System event logs. Each category is scanned for reclaimable space before you pick what to clean, and is flagged **Safe** or **Caution** — Caution items (Recycle Bin, `Windows.old`, Prefetch, Event Logs) are off by default. The "freed" number reported after cleaning is measured for real (before/after), not estimated — locked files that got skipped no longer inflate it.

### 🆕 What's New Dialog
Win11 Optimizer detects version changes on launch and offers to open the release notes on GitHub, so you always know what changed.

### ↩ Per-Tweak Undo
Every registry change is backed up before being applied. The **↩ Undo Selected** button in the bottom bar fully restores any category to its pre-tweak state. Backups persist across app restarts via `tweaks_backup.json`.

### ⭐ Presets
One-click presets to quickly select tweaks for common configurations:

| Preset | Description |
|--------|-------------|
| ⭐ Recommended | Safe default-on tweaks only. Disabling SmartScreen, blocking app camera access and blocking location are **no longer** default-on — they're opt-in |
| 🎮 Gaming PC | Recommended + all Gaming + all Network tweaks + Fast Startup off. Leaves out DNS-over-HTTPS (it changes your DNS provider, which has nothing to do with gaming) |
| 🔒 Privacy | Recommended + every Privacy tweak, except OneDrive sync (a workflow decision, not a privacy default) |
| 🛡 Security | Recommended + every Security tweak. Never includes *Disable SmartScreen* or the telemetry hosts block — a security preset shouldn't weaken Windows or trip Defender |
| 🪶 Minimal | Conservative subset: menu/shutdown timings, tips and suggestions, nag screens, advertising ID, Bing and cloud search, Recall and Click to Do, and a few more |
| 💻 Laptop ▾ | Opens a tier menu — **Light** (invisible battery tweaks only), **Balanced** (Recommended + Privacy/Responsiveness/Security + the everyday battery set, excludes tweaks that cost battery), or **Max battery** (Balanced + dimmer screen, passive cooling, no background Store apps). Cosmetic and security-trading tweaks (SmartScreen off, OneDrive off, taskbar/Explorer/lock-screen/Settings layout, seconds in the clock, file extensions) are never part of it |
| 🧹 Clean Install | Bloatware + Privacy + a security baseline (Defender, NetBIOS, LLMNR, RDP, Remote Assistance, firewall, PUA protection, PowerShell 2.0, file extensions) + tidy-up (nag screens, no forced restarts, Explorer opens to This PC, clean taskbar, Reserved Storage). Never includes *Disable SmartScreen* |
| 🔬 Dev Machine | Performance + Responsiveness + Network + advanced CPU tweaks, keeps Search and Hibernate. Leaves out DNS-over-HTTPS (breaks VPN / split-DNS), Reserved Storage and the taskbar cleanup |
| ☢ Nuclear | Everything except Bloatware, Advanced & Laptop |

--------|-------------|
| ⭐ Recommended | Safe default-on tweaks only |
| 🎮 Gaming PC | Recommended + Gaming + Network |
| 🔒 Privacy | Recommended + all Privacy tweaks |
| 🛡 Security | Recommended + all Security tweaks |
| 🪶 Minimal | Conservative subset of safe tweaks |
| 💻 Laptop ▾ | Opens a tier menu — **Light** (invisible battery tweaks only), **Balanced** (Recommended + Privacy/Responsiveness/Security + the everyday battery set, excludes tweaks that cost battery), or **Max battery** (Balanced + dimmer screen, passive cooling, no background Store apps) |
| 🧹 Clean Install | Bloatware + Privacy + security baseline |
| 🔬 Dev Machine | Performance + Network + advanced CPU tweaks |
| ☢ Nuclear | Everything except Bloatware, Advanced & Laptop |

---

## Tweak Categories

### ⚡ Performance
| Tweak | What It Does |
|-------|-------------|
| Maximum Performance Power Plan | Activates the Ultimate Performance plan (High Performance where Windows doesn't offer it) |
| Disable Power Throttling | Prevents Windows throttling background CPU usage |
| Disable SysMain (Superfetch) | Stops RAM preloading — negligible benefit on SSDs |
| Disable Windows Search Indexer | Removes background disk I/O from search indexing |
| Remove Startup Delay | Eliminates the artificial Explorer startup pause |
| Visual Effects: Best Performance | Turns off animations, shadows, and fancy rendering |
| Disable NTFS Last-Access Timestamps | Reduces filesystem writes on every file read |
| Disable 8.3 Filenames | Removes legacy short filename generation on NTFS |
| Disable Hibernation | Frees several GB of disk space, speeds shutdown |
| Disable Memory Compression | Reduces CPU overhead; also disables page combining |
| Global 1ms Timer Resolution | Lets 1ms timer requests apply system-wide again (Win11 22H2+) |
| Disable Widgets Board | Removes Widgets and its background WebView processes |
| Disable Fast Startup | Makes *Shut down* a real cold boot — clears stale driver and device state. Off by default |
| Disable Reserved Storage | Gives back the ~7 GB Windows keeps in reserve for updates. Off by default; takes effect after a restart |

### 🔒 Privacy & Telemetry
| Tweak | What It Does |
|-------|-------------|
| Disable Telemetry | Blocks Microsoft data collection at the registry level |
| Disable DiagTrack Service | Stops Connected User Experiences & related telemetry services |
| Disable Advertising ID | Prevents apps from accessing your ad tracking ID |
| Disable Bing in Start Menu | Removes web search results from the Start search bar |
| Disable Cortana Consent | Turns off Cortana data collection |
| Disable Activity Feed | Stops Windows logging app and file activity history |
| Disable Location Tracking | Blocks apps from accessing your physical location |
| Block App Camera Access | Prevents UWP apps from using the webcam by default |
| Disable Windows Error Reporting | Stops crash dumps and disables the WER upload queue task |
| Disable SmartScreen (Explorer) | Removes SmartScreen cloud checks in File Explorer |
| Disable Scheduled Telemetry Tasks | Kills CEIP, AppraiserV2, DiskDiag, DiagnosticInvoker, push notification, and WindowsUpdate app auto-update tasks |
| Disable App Launch Tracking | Stops Windows logging which apps you open and when |
| Disable Feedback Requests | Prevents Windows asking you to rate features |
| Disable Chat / Teams Taskbar Icon | Removes the Teams/Chat icon from the taskbar |
| Disable Windows Recall | Kills the AI screenshot feature on Copilot+ PCs (no-op otherwise) |
| Disable Windows Copilot | Blocks Copilot from launching system-wide via policy |
| Disable Click to Do | Turns off the Copilot+ on-screen AI actions overlay (no-op on other PCs) |
| Disable AI in Paint | Removes Cocreator, Generative Fill and Image Creator via Microsoft's Paint policies |
| Disable AI in Notepad | Removes the Copilot writing tools (Rewrite, Summarize, Write) via the Notepad policy |
| Disable Cloud Content & Delivery Manager | Kills Spotlight lock screen ads, silent app installs, OEM app promotions, and Start suggestions |
| Block Telemetry Hosts | Adds 35 Microsoft telemetry domains to the hosts file (`0.0.0.0`) |
| Disable Tailored Experiences | Stops diagnostic data being used for personalised tips & ads |
| Disable Inking & Typing Data Collection | Stops Windows harvesting typed/inked text for a personal dictionary |
| Disable App-Compat Telemetry & Steps Recorder | Application inventory, Steps Recorder and CEIP policy switches |
| Disable Cloud Search & Search History | Search stops querying your Microsoft/work account and remembering searches |
| Disable Online Speech Recognition | Keeps voice clips off Microsoft's servers (breaks cloud voice typing, Win+H) |
| Disable Clipboard Sync | Stops the clipboard syncing across devices; Win+V history stays local |
| Disable Edge Telemetry & Recommendations | Edge usage reporting, shopping assistant, sidebar, recommendations (Edge will say it's "managed by your organization") |
| Block App Diagnostics & Call History Access | Store apps can't read other apps' diagnostics, call history or tasks |
| Hide Recent Files & Frequent Folders | Quick Access and Start stop listing what you opened |
| Disable OneDrive File Sync | Stops syncing and hides OneDrive; files already on disk stay put. Off by default |

> **Off by default:** *Disable SmartScreen*, *Block App Camera Access* and *Disable Location Tracking* are no longer part of Recommended — they trade security or functionality (Store camera/location apps) for privacy, so they're opt-in. They're still included in the Privacy preset (SmartScreen only in Privacy and Nuclear).

### 🖥 Responsiveness
| Tweak | What It Does |
|-------|-------------|
| Instant Menu Show | Sets menu open delay to 0ms |
| Fast App Kill Timeout | Reduces wait before force-killing frozen apps |
| Fast Service Kill Timeout | Cuts shutdown wait for slow-stopping services |
| Auto End Tasks on Shutdown | Automatically kills hung apps instead of prompting |
| Platform Tick (High-Res Timer) | Forces constant-rate platform tick + disables HPET override |
| Disable Windows Tips | Stops "Did you know..." popups and suggestions |
| Disable Suggested Content | Removes suggestions from Start and the Settings app |
| Classic Right-Click Menu | Restores the full Windows 10 context menu — no more "Show more options" |
| Add 'End Task' to Taskbar | Right-click a taskbar app → End task (Win11 23H2+) |
| Verbose Boot/Shutdown Status | Shows real service names during boot/shutdown instead of a spinner |
| Disable Nag Screens & Explorer Ads | No "finish setting up your device" prompts, sync-provider ads in Explorer, or Start account notifications |
| No Automatic Restart While Signed In | Updates install, but Windows won't reboot you while you're working |
| File Explorer Opens to This PC | Starts in your drives instead of Quick Access |
| Clean Taskbar (No Search Box / Task View) | Hides the taskbar search box and Task View button |
| Show Seconds in the Taskbar Clock | Adds seconds to the tray clock (costs a little battery) |
| Taskbar Click Opens Last Active Window | Clicking a grouped app jumps to the window you used last instead of showing thumbnails |
| Skip the Lock Screen | Straight to the sign-in prompt; your password/PIN is still required. Not guaranteed on Home/Pro |
| Skip the Settings Home Page | Settings opens on System; merges with any pages you already hide via policy |
| Clean Up the Right-Click Menu | Removes Ask Copilot, Edit with Clipchamp, Edit with Paint and Edit with Notepad |
| Hide Gallery in File Explorer | Removes Gallery from the navigation pane |
| Faster Folder Browsing | Stops Explorer sniffing folder contents to choose a Pictures/Music layout; big folders open faster |

### 🎮 Gaming
| Tweak | What It Does |
|-------|-------------|
| Enable HAGS | Hardware-Accelerated GPU Scheduling — reduces GPU latency |
| Enable Game Mode | Tells Windows to prioritize foreground game processes |
| Disable Mouse Acceleration | Removes pointer precision for 1:1 raw mouse input |
| CPU Foreground Priority Boost | Increases CPU time slice for the active window/game |
| Disable Game DVR / Capture | Turns off Xbox Game Bar background recording, the controller shortcut and the startup panel (also stops the `ms-gamingoverlay` pop-up after removing the Xbox apps) |
| Disable Fullscreen Optimisations | Forces exclusive fullscreen for lower input latency |
| GPU Power: Prefer Maximum Performance | Sets D3D power policy to never downclock the GPU; also keeps the display on while plugged in (the old timeout is saved and restored by Undo) |
| Disable NVIDIA Telemetry Services | Stops NvTelemetryContainer & NvDisplayContainerLS |
| Disable Sticky / Filter Keys Hotkeys | Stops the 5×Shift popup interrupting games |
| Optimizations for Windowed Games | Borderless/windowed games present with the lower-latency flip model |
| Desktop Latency Power Settings (Plugged In) | USB selective suspend and PCIe link power management off while plugged in — battery untouched |

### 🌐 Network
| Tweak | What It Does |
|-------|-------------|
| Disable Nagle's Algorithm | Reduces TCP packet buffering — lowers game ping |
| Enable Receive-Side Scaling | Spreads network processing across CPU cores |
| TCP Auto-Tuning: Normal | Enables adaptive TCP receive buffer scaling |
| Disable Network Throttling Index | Removes multimedia network rate caps |
| Max Multimedia Responsiveness | `SystemResponsiveness = 0` + tunes MMCSS Games & Pro Audio task priorities |
| Disable Large Send Offload (LSO) | Disables LSO v2 on all physical adapters — reduces NIC-driver jitter |
| Reduce TCP TIME_WAIT Delay | Cuts TIME_WAIT hold from 240s to 30s — frees ports faster |
| DNS over HTTPS (Cloudflare 1.1.1.1) | Enables DoH **and** points every connected physical adapter at 1.1.1.1 / 1.0.0.1 (their previous DNS is saved for Undo). Adapters already using a local DNS proxy such as Cloudflare WARP are skipped |
| Disable Delivery Optimization P2P | Stops Windows seeding updates to other PCs over your connection |
| Network Adapter: No Power Saving | Stops Windows powering the NIC down and disables Energy-Efficient Ethernet where the driver has it (restart needed) |

### 🗑 Bloatware Removal
Removes pre-installed Microsoft and third-party UWP packages from both user and provisioned scopes, including: Bing News & Weather, Zune Music/Video, Solitaire Collection, Windows Maps, Phone Link, Clipchamp, Xbox apps & overlays, third-party ad tiles (LinkedIn, Disney, Spotify, TikTok, Instagram, Facebook, Candy Crush, Netflix, Prime Video, Duolingo, Hulu, Pandora, Twitter, Adobe Express), Office Hub & OneNote, 3D Viewer & Print 3D, the Copilot app, Cortana, Get Help / Tips / Feedback Hub, New Outlook & Mail and Calendar, and Mixed Reality Portal / Dev Home / Power Automate.

> ⚠ Bloatware removal cannot be undone — removed apps must be reinstalled from the Microsoft Store.

### 🔐 Security Hardening
| Tweak | What It Does |
|-------|-------------|
| Disable AutoRun / AutoPlay | Blocks `autorun.inf` and AutoPlay on all drive types |
| Disable Remote Desktop (RDP) | Refuses all inbound RDP connections |
| Disable SMBv1 | Removes the WannaCry/EternalBlue-vulnerable protocol |
| Disable NetBIOS over TCP/IP | Stops NetBIOS broadcasts — prevents NBNS poisoning |
| Ensure Defender Real-Time Protection | Forces Defender real-time monitoring ON via policy + cmdlet |
| Disable LLMNR | Closes the multicast name lookup used for Responder-style credential capture |
| Ensure Windows Firewall Is On | Turns on any firewall profile (Domain/Private/Public) that's off; each profile's old state is saved for Undo |
| Defender: Block Unwanted Apps & Network Protection | Potentially-unwanted-app blocking and Network Protection via policy |
| Remove PowerShell 2.0 | Removes the old engine that malware downgrades to in order to dodge logging (reported as already done on builds that no longer ship it) |
| Disable Remote Assistance | Refuses "invite someone to help you" sessions (Quick Assist is unaffected) |
| Always Show File Extensions | Stops `invoice.pdf.exe` passing for a PDF |
| Disable Teredo, 6to4 & ISATAP Tunnelling | Turns off the IPv6-over-IPv4 tunnels. ⚠ Some Xbox Live / peer-to-peer games use Teredo for NAT traversal — Undo it if matchmaking breaks |

### ⚠ Advanced Tweaks
Lower-level tweaks for power users. Off by default.

| Tweak | What It Does |
|-------|-------------|
| Processor Scheduling: Programs | `Win32PrioritySeparation = 38` — max foreground CPU boost |
| Disable Dynamic Tick | Forces constant high-res IRQ8 timer, reduces micro-stutter |
| Disable CPU Throttling | Prevents Windows pulling background process CPU clocks |
| Ensure SSD TRIM Enabled | Sets `disabledeletenotify = 0` — keeps SSD write speeds consistent |
| Aggressive Animation Disabling | Kills `UserPreferencesMask`, TaskbarAnim, MinAnimate bits |
| Disable CPU Core Parking | Forces all cores active via `CPMINCORES = 100` — prevents park-induced stutter |
| Enable MSI Mode (GPU) | Switches every GPU to Message Signaled Interrupts — reduces DPC latency |
| IRQ Affinity — Spread GPU Interrupts | Spreads MSI-X GPU interrupts across all processors |
| TSC Sync Policy: Legacy | Reduces scheduling micro-jitter on multi-core systems |
| Enable x2APIC Mode | Improves interrupt delivery on many-core CPUs (HEDT, Ryzen) |
| Unhide Processor Boost Mode | Reveals the hidden "Processor performance boost mode" dropdown in Advanced Power Settings — doesn't force a value, just lets you choose one yourself |
| Disable VBS & Memory Integrity | ⚠ Turns off virtualization-based security and HVCI — can raise FPS on some CPUs, but removes protection against vulnerable drivers. In no preset; pick it on purpose |
| Disable Multiplane Overlay | Workaround for flicker / black screens on some NVIDIA and multi-monitor setups. In no preset |

### 💻 Laptop (Battery Life)
Battery-focused tweaks. Off by default — use the **💻 Laptop** preset or pick them individually. Power-plan tweaks only change the **on battery** side of the active plan, so plugged-in performance is untouched, and every value is backed up for Undo.

| Tweak | What It Does |
|-------|-------------|
| Energy Saver at 30% | Energy Saver kicks in at 30% (not 20%) and dims the screen harder |
| Disable Turbo Boost on Battery | No CPU boost clocks when unplugged — typically 15–30% more battery on light work |
| CPU Energy Preference: Efficiency | EPP = 80% on battery (incl. E-cores on hybrid CPUs) |
| Shorter Screen & Sleep Timeouts | Screen off after 3 min, sleep after 10 min on battery (never lengthens yours) |
| Adaptive Brightness on Battery | Ambient light sensor can dim the screen when unplugged |
| PCIe Link Power: Maximum Savings | ASPM lets NVMe / Wi-Fi / dGPU links idle in low-power states |
| Wi-Fi Maximum Power Saving | Deepest wireless power-save mode on battery |
| USB Selective Suspend on Battery | Idle USB devices power down (re-enables it if a gaming tweak pack turned it off) |
| Disable Wake Timers on Battery | Stops scheduled tasks waking the laptop in your bag |
| No Network in Modern Standby | Disconnects Wi-Fi while asleep on battery (Modern Standby laptops) |
| Video Playback: Optimise for Battery | Power-saving video processing when unplugged |
| Hibernate on Critical Battery | Saves your session instead of dying at 0% (needs hibernation on) |
| Pause Search Indexing on Battery | Indexer waits until you're plugged in — search still works |
| Block Background Store Apps | Store apps can't run in the background (applies on AC too) |
| Stop Edge Running in Background | Disables Edge Startup Boost + keep-running-after-close |
| Disable Transparency Effects | Turns off Mica/acrylic blur to cut GPU work |
| Hibernate After 60 Min Asleep | A sleeping laptop hibernates after an hour instead of draining 1–2%/hour (needs hibernation on) |
| Re-Sleep Fast After Auto-Wakes | Goes back to sleep 1 min after a scheduled wake |
| Dim Screen After 1 Min | Dims the display well before it switches off |
| Cap Battery Brightness at 40% | Lowers (never raises) the brightness Windows uses on battery |
| Lock Screen Off After 30 Sec | Screen switches off 30 s after locking |
| Passive Cooling & 5% Min CPU | CPU throttles before the fan spins up |
| Lid Close = Sleep on Battery | Only changes a lid action that's set to "Do nothing" |
| Earlier Low-Battery Warnings | Warns at 15%, critical action at 7% (never lowers your levels) |
| Pause Slideshow, Allow Media Sleep | Pauses the wallpaper slideshow; lets sleep happen while media sharing is on |
| Spin Down Hard Disk After 5 Min | HDD stops spinning when idle (only shown if you have a hard disk) |
| Graphics Power Slider: Battery | Intel/AMD driver power slider → its battery-saving option (only shown if the driver exposes one) |
| Browsers & Teams on Integrated GPU | Edge/Chrome/Firefox/Brave/Teams use the low-power GPU (only shown on hybrid-graphics PCs) |
| Block Voice Activation | Stops apps listening for wake words |
| Disable Cross-Device Sync | Turns off Nearby Sharing / Connected Devices background sync |
| Disable Search Highlights | Stops the search box fetching daily illustrations |
| Disable Settings Sync | Stops Windows settings roaming via your Microsoft account |
| No Maintenance Wake-Ups | Automatic Maintenance can't wake the PC |
| Network Adapter: No Wake-on-LAN | Wake-on-packet off, idle adapters may power down (original values saved for Undo) |

**Made for your hardware.** The app checks what your PC actually has. Tweaks for hardware you don't have (no ambient light sensor, no hard disk, no Wi-Fi, no second GPU, no Intel/AMD power slider) are hidden. Tweaks that can't work here are greyed out with the reason — battery-only tweaks on a desktop, and *No Network in Modern Standby* on a PC that uses S3 sleep. Hovering a power-plan tweak also shows what that setting is **right now** (for example `Screen off after 10 min → 3 min`). Every timeout, brightness and battery-level tweak only *tightens* your existing value — it never loosens one you already set stricter.

---

## Requirements

- Windows 10 or 11 (64-bit)
- Administrator privileges (required for registry, service, and hosts file changes)
- No .NET runtime required — the exe is self-contained

---

## Installation

1. Go to [Releases](https://github.com/Corn-Systems/win11op/releases) and download the latest `.exe`
2. Right-click → **Run as Administrator**

## Build from Source

1. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
2. Clone the repo:
   ```
   git clone https://github.com/Corn-Systems/win11op.git
   ```
3. Publish (self-contained single exe):
   ```
   cd win11op/buildwinop
   dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o ./publish
   ```
4. Run as Administrator:
   ```
   publish\Win11Optimizer.exe
   ```

### Building the Installer

Win11 Optimizer ships two ways: the portable single-file exe above, and a proper installer built with [Inno Setup](https://jrsoftware.org/isinfo.php) (free, 6.x+).

1. Publish the portable build first (step 3 above) into `.\publish`
2. Install Inno Setup, then compile `Win11Optimizer.iss`:
   ```
   "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" Win11Optimizer.iss
   ```
3. The installer is produced at `installer_output\Win11Optimizer-Setup.exe` — it installs to Program Files, creates Start Menu/desktop shortcuts, and registers a proper uninstaller. The app itself still requires Administrator every launch (declared in `App.manifest`), same as the portable build.

A GitHub release should include both `Win11Optimizer-Portable.exe` (the raw publish output, renamed) and `Win11Optimizer-Setup.exe`.

---

## Notes

- The app now reports **per-tweak** reboot impact — a reboot is only prompted when an applied tweak genuinely needs one (HAGS, timer resolution, SMBv1, bcdedit-level tweaks, core parking, MSI mode, etc.); shell-level tweaks just need the built-in **⟳ Restart Explorer** button
- Bloatware removal cannot be undone — reinstall from the Microsoft Store if needed
- All registry changes are backed up to `Data\tweaks_backup.json` before being applied, and are loaded back on startup so per-category Undo works across app restarts
- Applied tweak state is tracked per-tweak in `Data\applied_tweaks.json`
- Service startup types changed in the Services tab are recorded in `Data\services_backup.json` for exact restore
- Component Store cleanup runs DISM and can take several minutes; it deliberately does **not** use `/ResetBase`, so installed updates stay uninstallable
- Browser cache cleanup touches caches only — cookies, passwords, and history are never deleted; close browsers first for a fuller clean (in-use files are skipped)
- Windows Recall tweaks are a no-op on non-Copilot+ PCs — safe to apply on any hardware
- NVIDIA telemetry tweaks are a no-op if NVIDIA drivers are not installed
- The hosts file block list is cleanly removed by the Privacy undo function
- Startup folder shortcuts can be disabled as well as deleted — the Startup Manager uses the same `StartupApproved` flag as Task Manager, so a change made in either shows up in the other
- Per-category Undo only reverts the command-based tweaks (services, scheduled tasks, `bcdedit`, `fsutil`, hibernation…) that a run actually applied, not everything in the category
- MSI Mode and IRQ Affinity tweaks target the primary GPU adapter slot (0000) only
- "Unhide Processor Boost Mode" only reveals the setting in Control Panel's Advanced Power Settings — it does not itself change boost behavior. Pick the mode yourself once it's visible; the "aggressive" values mean different things across Intel/AMD/laptop hardware, so this app won't pick one for you
- Disabling Windows Copilot only blocks it from launching — it does not remove the taskbar icon (pair with the existing Chat/Teams icon tweak if you want the icon gone too)
- Driver Cleanup only ever removes packages the app confirms are **not** currently bound to a device — "Select Unused" respects the same lock — if you plug that device back in, Windows will need to reinstall the driver
- Disk Cleanup skips any locked/in-use files automatically rather than failing the whole pass; the freed total shown after cleaning is measured, not estimated
- DNS-over-HTTPS changes the DNS servers of connected physical adapters only; VPN/virtual adapters and adapters already pointed at a local resolver (`127.x`) are left alone. Undo puts each adapter's previous servers back, or resets it to automatic (DHCP)
- Firewall, DNS, Reserved Storage and PowerShell 2.0 changes are backed up as structured entries in `tweaks_backup.json` and validated before Undo runs them, so a hand-edited backup file can't inject commands
- *Disable VBS & Memory Integrity* won't take effect if Windows has it locked by firmware (UEFI lock)
- *Optimizations for Windowed Games* merges into the existing `DirectXUserGlobalSettings` list, so Auto HDR and VRR choices already stored there are kept

---

## License

MIT — see [LICENSE](LICENSE)

---

## AI Disclosure

> ⚠ This project contains code written with the assistance of **Claude by Anthropic** (claude.ai).  All readmes were made by Claude Sonnet, as I am too lazy to make publishes this good.  
> The **Startup Manager** feature and the **v1.0.0 UI rework** was developed with Claude Sonnet. All code has been reviewed and tested by me.